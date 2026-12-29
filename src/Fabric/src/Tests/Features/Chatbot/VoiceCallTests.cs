using Bit.Fabric.Server.Api;
using Bit.Fabric.Server.Api.Features.Chatbot.VoiceCall;
using Bit.Fabric.Shared.Features.Chatbot;
using Bit.Fabric.Shared.Features.Tenants;
using Bit.Fabric.Shared.Infrastructure.Services;
using Microsoft.AspNetCore.SignalR.Client;
using static Bit.Fabric.Tests.Features.Chatbot.TestVoiceCall;

namespace Bit.Fabric.Tests.Features.Chatbot;

[TestClass]
public class VoiceCallTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A voice call is opened by the server, with the server's instructions and tools. The server runs the tools the model calls and hands their results back into the call - only tools it has, none of a
    /// response the user talked over, nothing destructive without a tap on the screen, and to the tab even after it
    /// reconnected. A call that ends, or is still open when the app stops, is hung up, so the provider stops billing it.
    /// </summary>
    [TestMethod]
    public async Task VoiceCall()
    {
        var cancellationToken = TestContext.CancellationToken;
        var realtime = new TestRealtimeCallClient();

        await using var server = new AppTestServer();
        await server.Build(configureTestApiAppServices: services => ReplaceTheProvider(services, realtime),
                           configureTestConfiguration: configuration => configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests").Start(cancellationToken);

        await using var client = server.CreateAppClient();

        var (_, userId) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);

        // ---- The call opens with the server's instructions and tools; the user's tab is open as it starts ----
        StartVoiceCallResponseDto answer;

        await using (await ConnectTab(client, cancellationToken))
        {
            answer = await Start(client, cancellationToken);
        }

        var call = realtime.Calls.Single();

        Assert.AreEqual(TestRealtimeCallClient.AnswerSdp, answer.Sdp);
        Assert.AreEqual(VoiceCallRunner.GetDefaultMaxCallDuration(server.ApiApp.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<ServerApiSettings>>().Value), answer.MaxDuration,
            "Without a quota of her own the call lasts the app's default, which the panel counts down from.");
        Assert.AreEqual(OfferSdp, call.OfferSdp);
        Assert.IsFalse(string.IsNullOrWhiteSpace((string?)call.Session["instructions"]), "The call gets the store's system prompt, which never leaves the server.");

        CollectionAssert.IsSubsetOf(new[] { "SetApplicationTheme", "SetApplicationCulture", "GetCurrentDateTime", "NavigateToPage", "ClearAppFiles", "RequestHumanFollowUp", "ShowFollowUpSuggestions" },
            call.Session["tools"]!.AsArray().Select(tool => (string?)tool!["name"]).ToArray(),
            "The call offers the text chat's tools, the ones that show cards and suggestions on the screen included.");

        // ---- A tool the model calls runs on the server, and its result goes back into the call, which the model then speaks ----
        await call.Sideband.Receive(ResponseDone(FunctionCall("call-1", "GetCurrentDateTime", """{"timeZoneId":"UTC"}""")));

        var result = await call.Sideband.NextToolResult(cancellationToken);
        Assert.AreEqual("call-1", (string?)result["item"]!["call_id"]);
        Assert.IsFalse(string.IsNullOrWhiteSpace((string?)result["item"]!["output"]));
        Assert.AreEqual("response.create", (string?)(await call.Sideband.NextSent(cancellationToken))["type"], "Without a new response the model never speaks the result.");

        // ---- A tool the browser declared, which the server doesn't have, isn't run ----
        await call.Sideband.Receive(ResponseDone(FunctionCall("call-2", "DeleteEveryUser", "{}")));

        result = await call.Sideband.NextToolResult(cancellationToken);
        Assert.AreEqual("call-2", (string?)result["item"]!["call_id"], "The model is answered, rather than left waiting on a tool.");
        Assert.Contains("DeleteEveryUser", (string?)result["item"]!["output"] ?? "", "The model is told the tool it named doesn't exist.");

        // ---- Clearing the app's files takes a tap on the approval card, and no app is open to show one ----
        await call.Sideband.Receive(ResponseDone(FunctionCall("call-3", "ClearAppFiles", "{}")));

        result = await call.Sideband.NextToolResult(cancellationToken);
        Assert.AreEqual("call-3", (string?)result["item"]!["call_id"]);
        Assert.Contains("nothing was cleared", (string?)result["item"]!["output"] ?? "", StringComparison.OrdinalIgnoreCase);

        // ---- A response the user talked over runs none of its half-formed calls ----
        var cancelled = ResponseDone(FunctionCall("call-4", "SetApplicationTheme", """{"theme":"da"""));
        cancelled["response"]!["status"] = "cancelled";

        await call.Sideband.Receive(cancelled);
        await call.Sideband.Receive(ResponseDone(FunctionCall("call-5", "GetCurrentDateTime", """{"timeZoneId":"UTC"}""")));

        Assert.AreEqual("call-5", (string?)(await call.Sideband.NextToolResult(cancellationToken))["item"]!["call_id"], "The cancelled response's call was run.");

        // ---- An app-side tool reaches the tab that reconnected during the call, under its new connection ----
        await using (await ConnectTab(client, cancellationToken))
        {
            await call.Sideband.Receive(ResponseDone(FunctionCall("call-6", "SetApplicationTheme", """{"theme":"dark"}""")));

            result = await call.Sideband.NextToolResult(cancellationToken);
            Assert.AreEqual("call-6", (string?)result["item"]!["call_id"]);
            Assert.Contains("changed", (string?)result["item"]!["output"] ?? "", StringComparison.OrdinalIgnoreCase, $"The tool went to the connection the call started with: {result}");
        }

        // ---- The call the provider ends is hung up ----
        call.Sideband.End();
        await call.HungUp.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);

        // ---- A user given more minutes gets a longer call ----
        await using (var scope = server.ApiApp.Services.CreateAsyncScope())
        {
            var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            await dbContext.UserClaims.AddAsync(new() { UserId = userId, ClaimType = AppClaimTypes.MAX_VOICE_CALL_MINUTES, ClaimValue = "7" }, cancellationToken);
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        await client.AuthManager.RefreshToken(requestedBy: nameof(VoiceCallTests));

        // ---- So is one still open when the app stops ----
        Assert.AreEqual(TimeSpan.FromMinutes(7), (await Start(client, cancellationToken)).MaxDuration);
        var openCall = realtime.Calls.Last();

        await server.ApiApp.StopAsync(cancellationToken);
        await openCall.HungUp.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);
    }

    /// <summary>
    /// A call reads the activity log once the caller confirmed it's them in the app's window, as the chat does (See
    /// <see cref="AiChatConfirmsTheUserTests"/>), and isn't asked again in the same call.
    /// </summary>
    [TestMethod]
    public async Task ACallConfirmsTheCaller()
    {
        var cancellationToken = TestContext.CancellationToken;
        var realtime = new TestRealtimeCallClient();

        await using var server = new AppTestServer();
        await server.Build(configureTestApiAppServices: services => ReplaceTheProvider(services, realtime),
                           configureTestConfiguration: configuration => configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests").Start(cancellationToken);

        // With her password, which confirms nothing: a mailed code would.
        var user = await TestUser.Create(server, cancellationToken);
        await using var client = server.CreateAppClient();
        await client.AuthManager.SignIn(new() { Email = user.Email, Password = user.Password }, cancellationToken);
        var team = await client.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}"[..20], Title = "Test team" }, cancellationToken);
        Assert.IsTrue(await client.AuthManager.SwitchTenant(team.Id, cancellationToken));

        await using var tab = await ConnectTab(client, cancellationToken);
        var timesAsked = 0;
        string? confirmedToken = null;
        tab.On(SharedAppMessages.SHOW_ELEVATED_ACCESS_MODAL, () =>
        {
            timesAsked++;
            return Task.FromResult(confirmedToken);
        });

        await Start(client, cancellationToken);
        var sideband = realtime.Calls.Single().Sideband;

        // ---- Turned down ----
        Assert.DoesNotContain("\"rows\"", await ReadActivity("call-1"), "The activity log was read without a confirmation.");

        // ---- Confirmed ----
        await TestAccountUtils.Elevate(client, user.Email, cancellationToken);
        confirmedToken = await client.Services.GetRequiredService<IAuthTokenProvider>().GetAccessToken();

        Assert.Contains("\"rows\"", await ReadActivity("call-2"));
        Assert.Contains("\"rows\"", await ReadActivity("call-3"));
        Assert.AreEqual(2, timesAsked, "The caller was asked again after confirming.");

        async Task<string> ReadActivity(string callId)
        {
            await sideband.Receive(ResponseDone(FunctionCall(callId, "GetActivity", "{}")));

            var result = await sideband.NextToolResult(cancellationToken);
            Assert.AreEqual(callId, (string?)result["item"]!["call_id"]);

            return (string?)result["item"]!["output"] ?? "";
        }
    }

    /// <summary>
    /// A visitor calls too, while the switch lets everyone in (bitfabric-internal/specs/ai-chat.md): for the app's default
    /// length, with the model told they aren't signed in, the tools showing what they show on the connection the visitor
    /// named, and one call at a time from one address, a new one hanging up the old.
    /// </summary>
    [TestMethod]
    public async Task AVisitorCalls()
    {
        var cancellationToken = TestContext.CancellationToken;
        var realtime = new TestRealtimeCallClient();

        await using var server = new AppTestServer();
        await server.Build(configureTestApiAppServices: services => ReplaceTheProvider(services, realtime),
                           configureTestConfiguration: configuration => configuration["AI:OpenAI:ChatApiKey"] = "fake-key-never-used-by-these-tests").Start(cancellationToken);

        await using var client = server.CreateAppClient();
        await using var tab = await ConnectVisitorTab(client, cancellationToken);
        var connectionId = await tab.InvokeAsync<string>("GetConnectionId", cancellationToken);

        var answer = await Start(client, cancellationToken, signalRConnectionId: connectionId);
        var call = realtime.Calls.Single();

        Assert.AreEqual(VoiceCallRunner.GetDefaultMaxCallDuration(server.ApiApp.Services.GetRequiredService<Microsoft.Extensions.Options.IOptions<ServerApiSettings>>().Value), answer.MaxDuration);
        Assert.Contains("{{IsAuthenticated}}: \"False\"", (string?)call.Session["instructions"] ?? "", "The model is told a visitor is signed in.");

        // ---- An app-side tool reaches the connection the visitor named ----
        await call.Sideband.Receive(ResponseDone(FunctionCall("call-1", "SetApplicationTheme", """{"theme":"dark"}""")));

        var result = await call.Sideband.NextToolResult(cancellationToken);
        Assert.Contains("changed", (string?)result["item"]!["output"] ?? "", StringComparison.OrdinalIgnoreCase, $"The tool missed the visitor's connection: {result}");

        // ---- A second call from the same address hangs up the first ----
        await Start(client, cancellationToken, signalRConnectionId: connectionId);
        await call.HungUp.Task.WaitAsync(TimeSpan.FromSeconds(10), cancellationToken);

        Assert.HasCount(2, realtime.Calls);
    }

    /// <summary>
    /// A call never outlasts the ceiling in the settings: neither a user's number, stored before the ceiling was lowered,
    /// nor a default set above it.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void ACallNeverOutlastsTheCeiling()
    {
        ServerApiSettings settings = new() { MaxVoiceCallMinutes = 30, AI = new() { OpenAI = new() { RealtimeMaxCallDuration = TimeSpan.FromMinutes(90) } } };

        Assert.AreEqual(TimeSpan.FromMinutes(20), VoiceCallRunner.GetMaxCallDuration(settings, quotaMinutes: 20));
        Assert.AreEqual(TimeSpan.FromMinutes(30), VoiceCallRunner.GetMaxCallDuration(settings, quotaMinutes: 45), "A number above the ceiling is cut to it.");
        Assert.AreEqual(TimeSpan.FromMinutes(30), VoiceCallRunner.GetDefaultMaxCallDuration(settings), "A default above the ceiling is cut to it.");
    }
}
