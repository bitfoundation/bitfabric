using Bunit;
using System.Text.Json.Nodes;
using System.Collections.Concurrent;
using Microsoft.Extensions.Time.Testing;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Server.Api;
using Boilerplate.Server.Api.Infrastructure.Services;
using Boilerplate.Server.Api.Infrastructure.HealthChecks;
using Boilerplate.Client.Core.Components.Common;
using Boilerplate.Client.Core.Components.Pages.Identity;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The code a step texts can also go by WhatsApp or Telegram when the page asks: the same code, once per channel, so it
/// confirms or signs in like the SMS's and nothing waits on another code. WhatsApp's Cloud API and Telegram's Gateway are
/// stood in for, keeping every code the app hands them.
/// </summary>
[TestClass]
public class PhoneCodeByWhatsAppOrTelegramTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task PhoneCodeByWhatsAppOrTelegram()
    {
        var cancellationToken = TestContext.CancellationToken;

        var numberWithoutTelegram = NewNumber();
        var whatsApp = new WhatsAppStandIn();
        var telegram = new TelegramStandIn(numberWithoutTelegram);

        await using var server = await StartServer(whatsApp, telegram, configureTestServices: null, cancellationToken);

        await using var client = server.CreateAppClient();
        var identityController = client.GetController<IIdentityController>();

        // Both channels are offered, except WhatsApp to a country its Business Platform doesn't deliver to.
        var number = NewNumber();
        Assert.AreSequenceEqual([PhoneCodeChannel.WhatsApp, PhoneCodeChannel.Telegram], await identityController.GetPhoneCodeChannels(number, cancellationToken));
        Assert.AreSequenceEqual([PhoneCodeChannel.Telegram], await identityController.GetPhoneCodeChannels($"+98912{Random.Shared.Next(1000000, 10000000)}", cancellationToken));

        // A new number's confirmation code goes by both, as it is: the code that came by Telegram confirms the number.
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendOtp(new() { PhoneNumber = number }, null, cancellationToken));
        var confirmationCode = await TextedCode(server, number, cancellationToken);

        await identityController.SendPhoneCode(new() { Channel = PhoneCodeChannel.WhatsApp, Purpose = PhoneCodePurpose.ConfirmPhoneNumber, PhoneNumber = number }, cancellationToken);
        await identityController.SendPhoneCode(new() { Channel = PhoneCodeChannel.Telegram, Purpose = PhoneCodePurpose.ConfirmPhoneNumber, PhoneNumber = number }, cancellationToken);

        await whatsApp.WaitFor(number, confirmationCode);
        await telegram.WaitFor(number, confirmationCode);

        // A second tap on the same channel is refused, even straight at the api.
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendPhoneCode(new() { Channel = PhoneCodeChannel.WhatsApp, Purpose = PhoneCodePurpose.ConfirmPhoneNumber, PhoneNumber = number }, cancellationToken));
        Assert.HasCount(1, whatsApp.CodesTo(number));

        await identityController.ConfirmPhone(new() { PhoneNumber = number, Token = telegram.LastCodeTo(number) }, cancellationToken);

        // A sign-in code that came by WhatsApp signs in, with no wait for another code.
        await identityController.SendOtp(new() { PhoneNumber = number }, null, cancellationToken);
        var signInCode = await TextedCode(server, number, cancellationToken);

        await identityController.SendPhoneCode(new() { Channel = PhoneCodeChannel.WhatsApp, Purpose = PhoneCodePurpose.SignIn, PhoneNumber = number }, cancellationToken);
        Assert.AreEqual(signInCode, whatsApp.LastCodeTo(number));

        // A channel failing on the app's side says so, and a later tap tries it again.
        telegram.Broken = true;
        var unavailable = await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendPhoneCode(new() { Channel = PhoneCodeChannel.Telegram, Purpose = PhoneCodePurpose.SignIn, PhoneNumber = number }, cancellationToken));
        Assert.AreEqual(AppStrings.PhoneCodeTelegramUnavailable, unavailable.Message);

        telegram.Broken = false;
        await identityController.SendPhoneCode(new() { Channel = PhoneCodeChannel.Telegram, Purpose = PhoneCodePurpose.SignIn, PhoneNumber = number }, cancellationToken);
        Assert.AreEqual(signInCode, telegram.LastCodeTo(number));

        var tokens = await identityController.SignIn(new() { PhoneNumber = number, Otp = whatsApp.LastCodeTo(number) }, cancellationToken);
        await client.AuthManager.StoreTokens(tokens);

        // A step that texted nothing has nothing to send: the answer is the same, and nothing goes out.
        var telegramCodes = telegram.CodesTo(number).Length;
        await identityController.SendPhoneCode(new() { Channel = PhoneCodeChannel.Telegram, Purpose = PhoneCodePurpose.TwoFactor, PhoneNumber = number }, cancellationToken);
        Assert.HasCount(telegramCodes, telegram.CodesTo(number));

        // A channel or a step the api doesn't know is a bad request.
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendPhoneCode(new() { Channel = (PhoneCodeChannel)42, Purpose = PhoneCodePurpose.SignIn, PhoneNumber = number }, cancellationToken));
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendPhoneCode(new() { Channel = PhoneCodeChannel.WhatsApp, Purpose = (PhoneCodePurpose)42, PhoneNumber = number }, cancellationToken));

        // Anyone can ask for a password reset for any number, so a number without an account is answered as one with it,
        // the second time too.
        var numberWithoutAccount = NewNumber();
        string[] refusals = new string[2];

        foreach (var (resetNumber, index) in new[] { (numberWithoutAccount, 0), (number, 1) })
        {
            await identityController.SendResetPasswordToken(new() { PhoneNumber = resetNumber }, cancellationToken);
            await identityController.SendPhoneCode(new() { Channel = PhoneCodeChannel.WhatsApp, Purpose = PhoneCodePurpose.ResetPassword, PhoneNumber = resetNumber }, cancellationToken);

            refusals[index] = (await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendPhoneCode(new() { Channel = PhoneCodeChannel.WhatsApp, Purpose = PhoneCodePurpose.ResetPassword, PhoneNumber = resetNumber }, cancellationToken))).Message;
        }

        Assert.AreEqual(refusals[0], refusals[1]);
        await whatsApp.WaitFor(number, await TextedCode(server, number, cancellationToken));
        Assert.IsEmpty(whatsApp.CodesTo(numberWithoutAccount));

        // A step-up code goes to the signed-in user's own number, and another user asking for it for that number gets nothing.
        Assert.IsTrue((await client.GetController<IUserController>().SendElevatedAccessToken(cancellationToken)).SentToPhoneNumber);
        var stepUpCode = await TextedCode(server, number, cancellationToken);
        var codesBefore = whatsApp.CodesTo(number).Length;

        await using (var otherClient = server.CreateAppClient())
        {
            await TestAccountUtils.CreateAndSignIn(otherClient, cancellationToken);
            await otherClient.GetController<IIdentityController>().SendPhoneCode(new() { Channel = PhoneCodeChannel.WhatsApp, Purpose = PhoneCodePurpose.ElevatedAccess, PhoneNumber = number }, cancellationToken);
        }

        Assert.HasCount(codesBefore, whatsApp.CodesTo(number), "Another user's request sent the step-up code.");

        await identityController.SendPhoneCode(new() { Channel = PhoneCodeChannel.WhatsApp, Purpose = PhoneCodePurpose.ElevatedAccess }, cancellationToken);
        Assert.AreEqual(stepUpCode, whatsApp.LastCodeTo(number));

        // A number without Telegram is told so once it has an account, and answered like any number while anyone could ask.
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendOtp(new() { PhoneNumber = numberWithoutTelegram }, null, cancellationToken));
        await identityController.SendPhoneCode(new() { Channel = PhoneCodeChannel.Telegram, Purpose = PhoneCodePurpose.ConfirmPhoneNumber, PhoneNumber = numberWithoutTelegram }, cancellationToken);
        await identityController.ConfirmPhone(new() { PhoneNumber = numberWithoutTelegram, Token = await TextedCode(server, numberWithoutTelegram, cancellationToken) }, cancellationToken);

        await identityController.SendOtp(new() { PhoneNumber = numberWithoutTelegram }, null, cancellationToken);
        var noTelegram = await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendPhoneCode(new() { Channel = PhoneCodeChannel.Telegram, Purpose = PhoneCodePurpose.SignIn, PhoneNumber = numberWithoutTelegram }, cancellationToken));
        Assert.AreEqual(AppStrings.PhoneNumberHasNoTelegram, noTelegram.Message);

        // Both health checks run, and pass while each service answers.
        var report = await server.ApiApp.Services.GetRequiredService<HealthCheckService>().CheckHealthAsync(registration => registration.Name is "whatsapp" or "telegram", cancellationToken);
        Assert.AreEqual(HealthStatus.Healthy, report.Entries["whatsapp"].Status, report.Entries["whatsapp"].Description);
        Assert.AreEqual(HealthStatus.Healthy, report.Entries["telegram"].Status, report.Entries["telegram"].Description);

        // A number Meta limits still sends the codes, and one it blocks doesn't. Both reports say why.
        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var whatsAppHealthCheck = ActivatorUtilities.CreateInstance<WhatsAppHealthCheck>(scope.ServiceProvider);
        foreach (var (healthStatus, expected, reason) in new[]
        {
            ("""{ "can_send_message": "LIMITED", "entities": [{ "additional_info": ["The display name isn't approved yet."] }] }""", HealthStatus.Healthy, "The display name isn't approved yet."),
            ("""{ "can_send_message": "BLOCKED", "entities": [{ "errors": [{ "error_description": "The template is paused." }] }] }""", HealthStatus.Degraded, "The template is paused."),
        })
        {
            whatsApp.HealthStatus = healthStatus;
            var result = await whatsAppHealthCheck.CheckHealthAsync(new() { Registration = new("whatsapp", whatsAppHealthCheck, HealthStatus.Degraded, tags: null) }, cancellationToken);

            Assert.AreEqual(expected, result.Status, result.Description);
            Assert.Contains(reason, result.Description!);
        }

        // On the page, a few seconds after the text both links show, disabled and counting down, then a tap sends the code
        // and says where it went.
        var pageNumber = NewNumber();
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendOtp(new() { PhoneNumber = pageNumber }, null, cancellationToken));
        var pageCode = await TextedCode(server, pageNumber, cancellationToken);

        var clock = new CountdownClock(DateTimeOffset.UtcNow);
        await using var ctx = server.CreateBunitContext(services =>
        {
            services.RemoveAll<TimeProvider>();
            services.AddSingleton<TimeProvider>(clock);
        });
        ctx.Services.GetRequiredService<NavigationManager>().NavigateTo($"{PageUrls.Confirm}?phoneNumber={Uri.EscapeDataString(pageNumber)}");
        var cut = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<ConfirmPage>());

        await Eventually(() => clock.Countdowns > 0, "The page never started its countdown.");
        Assert.IsEmpty(Links(cut), "The links showed before the SMS had its chance.");

        var countDownFrom = (int)PhoneCodeChannels.CountDownFrom.TotalSeconds;
        clock.Advance(PhoneCodeChannels.ShowAfter);
        await cut.WaitForAssertionAsync(() => AssertLinks(cut, disabled: true, string.Format(AppStrings.SendPhoneCodeByWhatsAppCountdown, countDownFrom), string.Format(AppStrings.SendPhoneCodeByTelegramCountdown, countDownFrom)), timeout: TimeSpan.FromSeconds(30));

        clock.Advance(PhoneCodeChannels.CountDownFrom - TimeSpan.FromSeconds(1));
        await cut.WaitForAssertionAsync(() => AssertLinks(cut, disabled: true, string.Format(AppStrings.SendPhoneCodeByWhatsAppCountdown, 1), string.Format(AppStrings.SendPhoneCodeByTelegramCountdown, 1)), timeout: TimeSpan.FromSeconds(30));

        clock.Advance(TimeSpan.FromSeconds(1));
        await cut.WaitForAssertionAsync(() => AssertLinks(cut, disabled: false, AppStrings.SendPhoneCodeByWhatsApp, AppStrings.SendPhoneCodeByTelegram), timeout: TimeSpan.FromSeconds(30));

        await Links(cut)[0].ClickAsync(new());
        await cut.WaitForAssertionAsync(() => Assert.Contains(AppStrings.PhoneCodeSentToWhatsApp, cut.Markup), timeout: TimeSpan.FromSeconds(30));
        await whatsApp.WaitFor(pageNumber, pageCode);
        AssertLinks(cut, disabled: false, AppStrings.SendPhoneCodeByTelegram);
    }

    /// <summary>
    /// Anyone can ask for a password reset for any number, so a number without an account must answer a tap as one with
    /// it does: while the code lives, once it expires, and while a channel fails on the app's side.
    /// </summary>
    [TestMethod]
    public async Task ResetCodeTapsAnswerAlikeForAnyNumber()
    {
        var cancellationToken = TestContext.CancellationToken;

        var clock = new FakeTimeProvider(DateTimeOffset.UtcNow);
        var whatsApp = new WhatsAppStandIn();
        var telegram = new TelegramStandIn(numberWithoutTelegram: null) { Broken = true };

        await using var server = await StartServer(whatsApp, telegram, services => services.Replace(ServiceDescriptor.Singleton<TimeProvider>(clock)), cancellationToken);
        await using var client = server.CreateAppClient();
        var identityController = client.GetController<IIdentityController>();

        var number = NewNumber();
        await Assert.ThrowsExactlyAsync<BadRequestException>(() => identityController.SendOtp(new() { PhoneNumber = number }, null, cancellationToken));
        await identityController.ConfirmPhone(new() { PhoneNumber = number, Token = await TextedCode(server, number, cancellationToken) }, cancellationToken);

        string[] numbers = [NewNumber(), number];
        Dictionary<string, List<string>> answers = numbers.ToDictionary(n => n, _ => new List<string>());

        async Task Tap(PhoneCodeChannel channel)
        {
            foreach (var n in numbers)
            {
                try
                {
                    await identityController.SendPhoneCode(new() { Channel = channel, Purpose = PhoneCodePurpose.ResetPassword, PhoneNumber = n }, cancellationToken);
                    answers[n].Add("sent");
                }
                catch (KnownException exp)
                {
                    answers[n].Add(exp.Message);
                }
            }
        }

        foreach (var n in numbers)
        {
            await identityController.SendResetPasswordToken(new() { PhoneNumber = n }, cancellationToken);
        }

        clock.Advance(server.ApiApp.Services.GetRequiredService<IOptions<ServerApiSettings>>().Value.Identity.ResetPasswordTokenLifetime - TimeSpan.FromSeconds(5));
        await Tap(PhoneCodeChannel.WhatsApp);
        await Tap(PhoneCodeChannel.Telegram);

        clock.Advance(TimeSpan.FromSeconds(10));
        await Tap(PhoneCodeChannel.WhatsApp);
        await Tap(PhoneCodeChannel.WhatsApp);

        Assert.AreSequenceEqual(answers[number], answers[numbers[0]]);
        Assert.AreSequenceEqual(["sent", "sent", "sent", "sent"], answers[number]);
    }

    private static async Task<AppTestServer> StartServer(WhatsAppStandIn whatsApp, TelegramStandIn telegram, Action<IServiceCollection>? configureTestServices, CancellationToken cancellationToken)
    {
        var server = new AppTestServer();

        await server.Build(
            configureTestServices: configureTestServices,
            configureTestApiAppServices: services =>
            {
                services.AddHttpClient(WhatsAppCodeSender.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => whatsApp);
                services.AddHttpClient(TelegramCodeSender.HttpClientName).ConfigurePrimaryHttpMessageHandler(() => telegram);
            },
            configureTestConfiguration: configuration =>
            {
                configuration["WhatsApp:PhoneNumberId"] = "100000000000001";
                configuration["WhatsApp:AccessToken"] = "not-a-real-token";
                configuration["WhatsApp:TemplateName"] = "verification_code";
                configuration["Telegram:AccessToken"] = "not-a-real-token";
            }).Start(cancellationToken);

        return server;
    }

    private static string NewNumber() => $"+1{Random.Shared.Next(200, 1000)}{Random.Shared.Next(200, 1000)}{Random.Shared.Next(1000, 10000)}";

    private static async Task<string> TextedCode(AppTestServer server, string phoneNumber, CancellationToken cancellationToken)
    {
        return Regex.Match((await server.WaitForCapturedSms(phoneNumber, cancellationToken)).MessageText, @"#(\d{6})").Groups[1].Value;
    }

    private static async Task Eventually(Func<bool> condition, string because)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (condition() is false)
        {
            if (DateTimeOffset.UtcNow >= deadline)
                Assert.Fail(because);

            await Task.Delay(TimeSpan.FromMilliseconds(50));
        }
    }

    private static IReadOnlyList<AngleSharp.Dom.IElement> Links(IRenderedComponent<CascadingAuthenticationState> cut)
    {
        return [.. cut.FindAll("button").Where(button => NameOf(button).StartsWith(AppStrings.SendPhoneCodeByWhatsApp, StringComparison.Ordinal) || NameOf(button).StartsWith(AppStrings.SendPhoneCodeByTelegram, StringComparison.Ordinal))];
    }

    /// <summary>What a screen reader calls it; on screen it shows only its service's name.</summary>
    private static string NameOf(AngleSharp.Dom.IElement button) => button.GetAttribute("aria-label") ?? "";

    private static void AssertLinks(IRenderedComponent<CascadingAuthenticationState> cut, bool disabled, params string[] texts)
    {
        var links = Links(cut);

        Assert.AreSequenceEqual(texts, links.Select(NameOf));
        Assert.IsTrue(links.All(link => link.GetAttribute("aria-disabled") is "true" == disabled), $"The links aren't {(disabled ? "disabled" : "enabled")}.");
        Assert.IsTrue(links.All(link => link.QuerySelector("svg") is not null), "A link shows no logo of its service.");
        Assert.IsTrue(links.All(link => link.GetAttribute("type") is "button"), "A link would submit the form it sits in.");
    }

    /// <summary>Counts the page's one-second countdowns, so the test moves the clock only once one is waiting.</summary>
    private sealed class CountdownClock(DateTimeOffset start) : FakeTimeProvider(start)
    {
        private int countdowns;

        public int Countdowns => countdowns;

        public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
        {
            if (period == TimeSpan.FromSeconds(1))
            {
                Interlocked.Increment(ref countdowns);
            }

            return base.CreateTimer(callback, state, dueTime, period);
        }
    }

    private abstract class CodeStandIn : HttpMessageHandler
    {
        private readonly ConcurrentQueue<(string PhoneNumber, string Code)> sent = [];

        public string[] CodesTo(string phoneNumber) => [.. sent.Where(s => s.PhoneNumber == phoneNumber).Select(s => s.Code)];

        public string LastCodeTo(string phoneNumber) => CodesTo(phoneNumber).Last();

        /// <summary>A step anyone can start sends its code in the background.</summary>
        public Task WaitFor(string phoneNumber, string code) => Eventually(() => CodesTo(phoneNumber).Contains(code), $"{code} never reached {phoneNumber}.");

        protected void Keep(string phoneNumber, string code) => sent.Enqueue((phoneNumber, code));

        protected abstract string Answer(HttpRequestMessage request, JsonObject? body);

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var body = request.Content is null ? null : JsonNode.Parse(await request.Content.ReadAsStringAsync(cancellationToken)) as JsonObject;

            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(Answer(request, body), System.Text.Encoding.UTF8, "application/json") };
        }
    }

    private sealed class WhatsAppStandIn : CodeStandIn
    {
        public string HealthStatus { get; set; } = """{ "can_send_message": "AVAILABLE" }""";

        protected override string Answer(HttpRequestMessage request, JsonObject? body)
        {
            if (request.Method == HttpMethod.Get)
                return $$"""{ "health_status": {{HealthStatus}} }""";

            Keep((string)body!["to"]!, (string)body["template"]!["components"]![0]!["parameters"]![0]!["text"]!);

            return """{ "messaging_product": "whatsapp", "messages": [{ "id": "wamid.test" }] }""";
        }
    }

    private sealed class TelegramStandIn(string? numberWithoutTelegram) : CodeStandIn
    {
        /// <summary>Answers as Telegram does to an account without balance.</summary>
        public bool Broken { get; set; }

        protected override string Answer(HttpRequestMessage request, JsonObject? body)
        {
            if (request.RequestUri!.AbsolutePath.EndsWith("/checkVerificationStatus", StringComparison.Ordinal))
                return """{ "ok": false, "error": "REQUEST_ID_INVALID" }""";

            if (Broken)
                return """{ "ok": false, "error": "BALANCE_NOT_ENOUGH" }""";

            var phoneNumber = (string)body!["phone_number"]!;

            if (phoneNumber == numberWithoutTelegram)
                return """{ "ok": false, "error": "PHONE_NUMBER_INVALID" }""";

            Keep(phoneNumber, (string)body["code"]!);

            return """{ "ok": true, "result": { "request_id": "test" } }""";
        }
    }
}
