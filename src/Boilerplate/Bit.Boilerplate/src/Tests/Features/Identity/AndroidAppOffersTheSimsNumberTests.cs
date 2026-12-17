using System.Collections.Concurrent;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// In the Android app, the first tap into an empty phone field that asks for the user's own number opens Android's list
/// of the SIM's numbers, and the one picked fills the field, country and number, as a browser's autofill does. Each field
/// asks once, and once the list is closed without a pick it isn't offered again until the app starts again. Here the
/// app's client runs on the server, so a stand-in answers for Android's list in a real browser: each of its answers can
/// reach only the field its tap was for, so a tap that asked when it shouldn't have hands every later field the wrong one.
/// </summary>
[TestClass, TestCategory("UITest"), Retry(2)]
public class AndroidAppOffersTheSimsNumberTests : AppPageTest
{
    [TestMethod]
    public async Task TheSimsNumber_Should_FillAnEmptyPhoneField_OnItsFirstTap()
    {
        var cancellationToken = TestContext.CancellationToken;
        string[] simNumbers = [NewDutchMobileNumber(), NewDutchMobileNumber(), NewDutchMobileNumber()];
        var simList = new SimListStandIn(simNumbers[0], simNumbers[1], null, simNumbers[2]);

        await using var server = new AppTestServer(Context);
        await server.Build(
            configureTestWebAppServices: services => services.AddSingleton<IAndroidAppPhoneNumberHintService>(simList),
            configureTestConfiguration: configuration => configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer))
            .Start(cancellationToken);

        // Switching to the Phone tab opens nothing; the tap does.
        await OpenTheApp(new Uri(server.WebAppAddress, PageUrls.SignIn));
        await Page.GetByRole(AriaRole.Tab, new() { Name = AppStrings.Phone, Exact = true }).ClickAsync();
        var phoneField = Page.GetByPlaceholder(AppStrings.PhoneNumberPlaceholder);
        await phoneField.ClickAsync();
        await Expect(phoneField).ToHaveValueAsync(LocalNumber(simNumbers[0]));

        // A field asks once: emptied, its next tap leaves it to the keyboard.
        await Page.GoToInApp(PageUrls.ForgotPassword);
        await Page.GetByRole(AriaRole.Tab, new() { Name = AppStrings.PhoneNumber, Exact = true }).ClickAsync();
        await phoneField.ClickAsync();
        await Expect(phoneField).ToHaveValueAsync(LocalNumber(simNumbers[1]));
        await phoneField.FillAsync("");
        await phoneField.ClickAsync();

        // The list closed without a pick...
        await Page.GoToInApp(PageUrls.SignUp);
        await Page.GetByRole(AriaRole.Tab, new() { Name = AppStrings.Phone, Exact = true }).ClickAsync();
        await phoneField.ClickAsync();
        await Eventually(() => simList.Asked is 3, "The sign-up page's phone field didn't ask for the SIM's number.");
        await Expect(phoneField).ToHaveValueAsync("");

        // ...isn't offered again, on any field, until the app starts again.
        await Page.GoToInApp(PageUrls.ForgotPassword);
        await Page.GetByRole(AriaRole.Tab, new() { Name = AppStrings.PhoneNumber, Exact = true }).ClickAsync();
        await phoneField.ClickAsync();

        await OpenTheApp(new Uri(server.WebAppAddress, PageUrls.SignIn));
        await Page.GetByRole(AriaRole.Tab, new() { Name = AppStrings.Phone, Exact = true }).ClickAsync();
        await phoneField.ClickAsync();
        await Expect(phoneField).ToHaveValueAsync(LocalNumber(simNumbers[2]));

        // The number filled in is the one the code goes to, with its country.
        await Page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SendOtpButtonText }).ClickAsync();
        await server.WaitForCapturedSms(simNumbers[2], cancellationToken);

        Assert.AreEqual(4, simList.Asked, "A phone field asked for the SIM's number when it shouldn't have.");
    }

    private async Task OpenTheApp(Uri url)
    {
        await Page.GotoAsync(url.ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });
        await Page.WaitForBlazorInteractive();

        // The fields listen from the moment the app's bridge to its native services is up (See AppJsBridge).
        await Page.WaitForFunctionAsync("() => !!window.App?.jsBridgeObj");
    }

    private static async Task Eventually(Func<bool> condition, string message)
    {
        var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(30);

        while (condition() is false)
        {
            if (DateTimeOffset.UtcNow >= deadline)
                Assert.Fail(message);

            await Task.Delay(100);
        }
    }

    /// <summary>What the field keeps once the number's country moved into the country button.</summary>
    private static string LocalNumber(string dutchNumber) => dutchNumber["+31".Length..];

    /// <summary>A Dutch mobile number, so the country the number picks isn't the field's default one.</summary>
    private static string NewDutchMobileNumber() => FormattableString.Invariant($"+316{Random.Shared.Next(10_000_000, 100_000_000)}");

    /// <summary>Android's list of the SIM's numbers, answering each tap that asks with the next answer: a number picked, or null for a list closed.</summary>
    private sealed class SimListStandIn(params string?[] answers) : IAndroidAppPhoneNumberHintService
    {
        private readonly ConcurrentQueue<string?> answers = new(answers);
        private int asked;

        public int Asked => asked;

        public bool IsSupported => true;

        public Task<string?> GetPhoneNumber(CancellationToken cancellationToken)
        {
            Interlocked.Increment(ref asked);

            return Task.FromResult(answers.TryDequeue(out var answer) ? answer : null);
        }
    }
}
