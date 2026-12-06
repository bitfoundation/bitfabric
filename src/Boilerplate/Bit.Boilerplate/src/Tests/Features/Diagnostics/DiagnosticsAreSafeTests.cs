//+:cnd:noEmit
using FluentEmail.Core;
using FluentEmail.Core.Models;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Boilerplate.Shared.Features.Diagnostic;
using Boilerplate.Tests.Features.DevMcp;
using Boilerplate.Server.Shared.Infrastructure.HealthChecks;
using Boilerplate.Client.Core.Infrastructure.Services.HttpMessageHandlers;
//#if (signalR == true)
using Microsoft.AspNetCore.SignalR.Client;
using Microsoft.AspNetCore.Http.Connections;
using Boilerplate.Shared.Infrastructure.Services;
//#endif
//#if (notification == true)
using Boilerplate.Shared.Features.PushNotification;
//#endif

namespace Boilerplate.Tests.Features.Diagnostics;

[TestClass]
public class DiagnosticsAreSafeTests
{
    private static readonly Regex ClientIpLine = new(@"Client IP:\s*(\S+)", RegexOptions.Compiled);

    private static readonly Regex UserSessionIdLine = new(@"UserSessionId:\s*([0-9a-fA-F-]{36})", RegexOptions.Compiled);

    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// What the app tells about itself to diagnose a problem - the deployment's configuration, the health report, the
    /// diagnostic report over each way in and Dev MCP's deployment info - is pasted into issues and handed to AI models, so it
    /// carries no secret; it is only for the people it is for; and the test messages it sends reach only the caller's own
    /// address and device.
    /// </summary>
    [TestMethod]
    public async Task DiagnosticsAreSafe()
    {
        var fluentEmail = A.Fake<IFluentEmail>();
        A.CallTo(fluentEmail).WithReturnType<IFluentEmail>().Returns(fluentEmail);
        A.CallTo(() => fluentEmail.SendAsync(A<CancellationToken?>._)).Returns(new SendResponse());
        //#if (notification == true)
        var pushSender = new FakePushSender();
        //#endif

        await using var server = new AppTestServer();
        await server.Build(
            configureTestServices: services =>
            {
                services.Replace(ServiceDescriptor.Transient(_ => fluentEmail));
                //#if (notification == true)
                pushSender.ReplaceIn(services);
                //#endif
            },
            configureTestApiAppServices: services => services.AddHealthChecks()
                .AddCheck("paymentGateway", () => HealthCheckResult.Healthy(), tags: [HealthCheckCategories.Integrations])
                .TalksTo("paymentGateway", "Stripe", HealthCheckDependency.HostOf("https://user:secret@api.stripe.com:443/v1?key=sk_test")))
            .Start(TestContext.CancellationToken);

        const string deploymentConfigurationUrl = "api/v1/Diagnostic/GetDeploymentConfiguration";

        using (var anonymousHttpClient = server.CreateRawHttpClient())
        {
            using var configurationResponse = await anonymousHttpClient.GetAsync(deploymentConfigurationUrl, TestContext.CancellationToken);
            Assert.AreEqual(HttpStatusCode.Unauthorized, configurationResponse.StatusCode, "Anyone reads the deployment's configuration.");

            foreach (var action in new[] { "SendTestEmail", "SendTestSms" })
            {
                using var response = await anonymousHttpClient.PostAsync($"api/v1/Diagnostic/{action}", null, TestContext.CancellationToken);
                Assert.AreEqual(HttpStatusCode.Unauthorized, response.StatusCode, $"Anyone runs {action} on the customer's mail and SMS account.");
            }
        }

        await using (var anonymousClient = server.CreateAppClient())
        {
            var anonymousReport = await PerformDiagnostic(anonymousClient);

            Assert.IsEmpty(UserSessionIdLine.Matches(anonymousReport), $"An anonymous call is reported as a user's session.{Environment.NewLine}{anonymousReport}");
        }

        await using (var userClient = server.CreateAppClient())
        {
            var (email, userId) = await TestAccountUtils.CreateAndSignIn(userClient, TestContext.CancellationToken);
            var diagnosticController = userClient.GetController<IDiagnosticController>();

            await Assert.ThrowsExactlyAsync<ForbiddenException>(() => userClient.HttpClient.GetAsync(deploymentConfigurationUrl, TestContext.CancellationToken),
                "A signed-in user without the feature reads the deployment's configuration.");
            await Assert.ThrowsExactlyAsync<ForbiddenException>(() => diagnosticController.SendTestEmail(TestContext.CancellationToken),
                "A signed-in user without the feature sends test e-mails.");
            A.CallTo(() => fluentEmail.SendAsync(A<CancellationToken?>._)).MustNotHaveHappened();
            //#if (notification == true)

            var deviceId = $"push-test-{Guid.NewGuid():N}";

            Assert.IsFalse(await diagnosticController.SendTestPushNotification(deviceId, TestContext.CancellationToken), "A device that never subscribed is reported as reached.");

            await userClient.GetController<IPushNotificationController>()
                .Subscribe(new() { DeviceId = deviceId, Platform = "fcmV1", PushChannel = "test-channel" }, TestContext.CancellationToken);

            Assert.IsTrue(await diagnosticController.SendTestPushNotification(deviceId, TestContext.CancellationToken));

            await using (var otherClient = server.CreateAppClient())
            {
                await TestAccountUtils.CreateAndSignIn(otherClient, TestContext.CancellationToken);

                await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => otherClient.GetController<IDiagnosticController>().SendTestPushNotification(deviceId, TestContext.CancellationToken),
                    "Someone else sends test pushes to this user's device.");
            }
            //#endif

            await using var grant = await TestAccountUtils.MakeGlobalAdmin(userClient, userId, TestContext.CancellationToken);

            Assert.IsTrue(await diagnosticController.SendTestEmail(TestContext.CancellationToken));
            A.CallTo(() => fluentEmail.To(email, A<string>._)).MustHaveHappenedOnceExactly();
            A.CallTo(() => fluentEmail.To(A<string>.That.Not.IsEqualTo(email), A<string>._)).MustNotHaveHappened();
            Assert.IsFalse(await diagnosticController.SendTestSms(TestContext.CancellationToken), "A test SMS went out to an account with no phone number.");

            using var configurationResponse = await userClient.HttpClient.GetAsync(deploymentConfigurationUrl, TestContext.CancellationToken);
            var configurationBody = await configurationResponse.Content.ReadAsStringAsync(TestContext.CancellationToken);

            Assert.AreEqual(HttpStatusCode.OK, configurationResponse.StatusCode, configurationBody);
            AssertCarriesNoSecret(server, configurationBody, "The deployment configuration");

            using HttpRequestMessage reportRequest = new(HttpMethod.Get, new Uri(server.ApiAppAddress, BitFabricPaths.HealthV1.TrimStart('/')));
            reportRequest.Options.Set(new HttpRequestOptionsKey<HttpStatusCode[]>(RequestOptionNames.AllowedStatusCodes), [HttpStatusCode.ServiceUnavailable]);
            using var reportResponse = await userClient.HttpClient.SendAsync(reportRequest, TestContext.CancellationToken);

            var report = await reportResponse.Content.ReadFromJsonAsync(userClient.Services.GetRequiredService<JsonSerializerOptions>().GetTypeInfo<HealthReportDto>(), TestContext.CancellationToken);
            Assert.IsNotNull(report);

            Assert.AreEqual("api.stripe.com", report.Entries["paymentGateway"].Host, "What a check talks to carries the user name, password or key of its address.");

            foreach (var (name, entry) in report.Entries.Where(entry => entry.Value.Host is not null))
            {
                Assert.IsLessThan(0, entry.Host!.IndexOfAny(['@', ':', '/', '?', '=']), $"The '{name}' check reports more than a host name: {entry.Host}");
            }
        }

        // The diagnostic report, over each way into the app: the http endpoint behind the /diagnostic page, the hub, and
        // /dev-mcp. Each describes its own request and names the caller's session, without the caller's token.
        await using var adminClient = server.CreateAppClient();
        var (_, devMcpGrant) = await DevMcpTestUtils.SignInAsGlobalAdmin(adminClient, TestContext.CancellationToken);
        await using var _ = devMcpGrant;
        var accessToken = await DevMcpTestUtils.AccessToken(adminClient);
        var sessionId = IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).GetSessionId();

        List<(string Via, string Report)> reports = [("Http", await PerformDiagnostic(adminClient))];
        //#if (signalR == true)

        await using (var hubConnection = new HubConnectionBuilder()
            .WithUrl(new Uri(server.ApiAppAddress, "app-hub"), options =>
            {
                // The upgrade is the point: long polling would travel the same path as the http call above.
                options.Transports = HttpTransportType.WebSockets;
                options.AccessTokenProvider = () => Task.FromResult<string?>(accessToken);
            })
            .Build())
        {
            await hubConnection.StartAsync(TestContext.CancellationToken);

            reports.Add(("SignalR", string.Join(Environment.NewLine, await hubConnection.InvokeAsync<string[]>(SharedAppMessages.GetDiagnosticReport, TestContext.CancellationToken))));
        }
        //#endif

        await using var mcp = await DevMcpTestUtils.Connect(server, accessToken, "dev-mcp", TestContext.CancellationToken);

        reports.Add(("DevMcp", await DevMcpTestUtils.CallText(mcp, "GetDiagnosticReport", [], TestContext.CancellationToken)));

        foreach (var (via, report) in reports)
        {
            Assert.DoesNotContain("No request is in flight", report, $"{via} built its report with no request, so it describes nothing.{Environment.NewLine}{report}");

            var clientIp = ClientIpLine.Match(report);
            Assert.IsTrue(clientIp.Success && IPAddress.TryParse(clientIp.Groups[1].Value, out var ip) && IPAddress.IsLoopback(ip),
                $"{via} names someone other than this machine as the caller.{Environment.NewLine}{report}");

            Assert.AreSequenceEqual(new[] { sessionId }, UserSessionIdLine.Matches(report).Select(match => Guid.Parse(match.Groups[1].Value)).Distinct().ToArray(),
                $"{via} doesn't name the caller's own session.{Environment.NewLine}{report}");

            Assert.DoesNotContain(accessToken, report, $"{via} puts the caller's access token in a report that is pasted into issues and handed to a model.");
        }

        var deploymentInfo = await DevMcpTestUtils.CallText(mcp, "GetDeploymentInfo", [], TestContext.CancellationToken);
        AssertCarriesNoSecret(server, deploymentInfo, "Dev MCP's deployment info");

        foreach (var credential in new[] { "authorization", "bearer ", "apikey", "privatekey", "clientsecret" })
        {
            Assert.DoesNotContain(credential, deploymentInfo, StringComparison.OrdinalIgnoreCase, $"Dev MCP's deployment info, which an AI agent reads, carries a credential ('{credential}').");
        }
    }

    private async Task<string> PerformDiagnostic(AppClient client)
    {
        // Both ids null, so none of the endpoint's side effects run.
        return string.Join(Environment.NewLine, await client.GetController<IDiagnosticController>()
            .PerformDiagnostic(signalRConnectionId: null, pushNotificationSubscriptionDeviceId: null, TestContext.CancellationToken)
            .ToArrayAsync(TestContext.CancellationToken));
    }

    /// <summary>
    /// Asserts <paramref name="body"/> holds none of the deployment's connection strings, nor what spells out a credential in
    /// one wherever it appears.
    /// </summary>
    private static void AssertCarriesNoSecret(AppTestServer server, string body, string what)
    {
        var secrets = server.ApiApp.Services.GetRequiredService<IConfiguration>().GetSection("ConnectionStrings").GetChildren()
            .Select(entry => entry.Value)
            .Where(value => string.IsNullOrWhiteSpace(value) is false)
            .Concat(["Password=", "Pwd=", "AccountKey=", "AccessKey=", "SecretKey=", "SharedAccessKey", "InstrumentationKey"]);

        foreach (var secret in secrets)
        {
            Assert.DoesNotContain(secret!, body, StringComparison.OrdinalIgnoreCase, $"{what} carries a secret: '{secret}'.");
        }
    }
}
