using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization.Metadata;
using Bunit;
using Microsoft.JSInterop;
using Microsoft.Extensions.Logging;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Core.Components;
using Boilerplate.Client.Core.Components.Pages.Identity.SignUp;
using Boilerplate.Server.Api;
using Boilerplate.Server.Api.Features.Identity.Services;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Tests.Features.Diagnostics;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Whoever can't get past the captcha, or never sees it because their network blocks Google, is told so and offered the
/// code, which makes an account without one. When it is the app's own key Google refuses, the log says it.
/// </summary>
[TestClass, TestCategory("FastTest")]
public class SignUpWithoutTheCaptchaTests
{
    [TestMethod]
    public async Task ABlockedCaptcha_Should_BeAnsweredLikeAnUnsolvedOne()
    {
        var identityController = A.Fake<IIdentityController>();
        A.CallTo(() => identityController.GetSupportedExternalAuthSchemes(A<CancellationToken>._)).Returns(Array.Empty<string>());

        await using var ctx = AppFeaturesPanelTests.CreateContext(configuration => configuration["FeatureSwitches:SignUp"] = "true", services => services.AddSingleton(identityController));
        ctx.RenderTree.Add<AppBitParams>();
        ctx.JSInterop.Setup<string>("grecaptcha.getResponse").SetException(new JSException("grecaptcha is not defined"));
        List<string> snacks = [];
        ctx.Services.GetRequiredService<PubSubService>().Subscribe(ClientAppMessages.SHOW_SNACK, async payload => snacks.Add(payload!.ToString()!));

        var page = ctx.Render<CascadingAuthenticationState>(parameters => parameters.AddChildContent<SignUpPage>());
        await page.Find($"input[placeholder='{AppStrings.EmailPlaceholder}']").ChangeAsync(new() { Value = "sara@example.com" });
        await page.Find("input[type='password']").ChangeAsync(new() { Value = "P@ssw0rdP@ssw0rd" });
        await page.Find("form").SubmitAsync();

        Assert.Contains(AppStrings.InvalidGoogleRecaptchaChallenge, string.Join(Environment.NewLine, snacks));
        A.CallTo(() => identityController.SignUp(A<SignUpRequestDto>._, A<CancellationToken>._)).MustNotHaveHappened();

        var withCode = page.FindAll("a").Single(link => link.TextContent.Trim() == AppStrings.SignUpWithCodeInstead);
        Assert.StartsWith($"{PageUrls.SignIn}?email=sara%40example.com", withCode.GetAttribute("href"));
    }

    [TestMethod]
    [DataRow(HttpStatusCode.OK, "invalid-input-secret", true)]
    [DataRow(HttpStatusCode.ServiceUnavailable, "", true)]
    [DataRow(HttpStatusCode.OK, "invalid-input-response", false)]
    public async Task TheLog_Should_SayThatGoogleRefusesTheAppItself(HttpStatusCode status, string error, bool isLogged)
    {
        var logger = A.Fake<ILogger<GoogleRecaptchaService>>();
        await using var services = new ServiceCollection()
            .AddSingleton(logger)
            .AddSingleton(new ServerApiSettings { GoogleRecaptchaSecretKey = "a-mistyped-key" })
            .AddSingleton(new JsonSerializerOptions(JsonSerializerDefaults.Web) { TypeInfoResolver = new DefaultJsonTypeInfoResolver() })
            .AddSingleton(new HttpClient(new GoogleAnswering(status, error)) { BaseAddress = new("https://www.google.com/recaptcha/") })
            .AddSingleton<GoogleRecaptchaService>()
            .BuildServiceProvider();

        Assert.IsFalse(await services.GetRequiredService<GoogleRecaptchaService>().Verify("solved", default));

        A.CallTo(logger).Where(call => call.Method.Name == nameof(ILogger.Log) && call.GetArgument<LogLevel>(0) == LogLevel.Error)
            .MustHaveHappened(isLogged ? 1 : 0, Times.Exactly);
    }

    private sealed class GoogleAnswering(HttpStatusCode status, string error) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(status) { Content = new StringContent($$"""{"success":false,"error-codes":["{{error}}"]}""", Encoding.UTF8, "application/json") });
        }
    }
}
