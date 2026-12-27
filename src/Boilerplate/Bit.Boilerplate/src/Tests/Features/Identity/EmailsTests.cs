//+:cnd:noEmit
using Boilerplate.Server.Api.Features.Identity.Components;
using Boilerplate.Server.Api.Resources;
using Microsoft.AspNetCore.Components.Web;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>Renders every email the app sends; the other tests capture its token before any template runs.</summary>
[TestClass]
public class EmailsTests
{
    private const string Code = "482913";

    [TestMethod]
    [DataRow("en-US")]
    [DataRow("fa-IR")]
    public async Task EveryEmail_Should_RenderInTheSharedFrame_WithItsCodeAndLink_InTheReadersLanguage(string culture)
    {
        await using var server = new AppTestServer();
        server.Build();

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        httpContext.Request.Scheme = server.ApiAppAddress.Scheme;
        httpContext.Request.Host = new(server.ApiAppAddress.Authority);
        var renderer = scope.ServiceProvider.GetRequiredService<HtmlRenderer>();
        var link = new Uri($"{server.WebAppAddress}{culture}/sign-in?otp={Code}&return-url=%2Fsettings");

        var (originalCulture, originalUICulture) = (CultureInfo.CurrentCulture, CultureInfo.CurrentUICulture);
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfoManager.SupportedCultures.Single(c => c.Culture.Name == culture).Culture;

        try
        {
            var appName = ApiStrings.ResourceManager.GetString(nameof(ApiStrings.AppName), CultureInfo.CurrentUICulture)!;

            (string Name, string Html, bool HasCode, Uri? Link)[] emails =
            [
                ("confirm-email", await Render<EmailTokenTemplate>(renderer, new EmailTokenTemplateModel { Email = "sara@example.com", Token = Code, Link = link, ValidFor = TimeSpan.FromMinutes(2) }, httpContext), true, link),
                ("reset-password", await Render<ResetPasswordTokenTemplate>(renderer, new ResetPasswordTokenTemplateModel { DisplayName = "Sara", Token = Code, Link = link, ValidFor = TimeSpan.FromMinutes(2) }, httpContext), true, link),
                ("sign-in-code", await Render<OtpTemplate>(renderer, new OtpTemplateModel { DisplayName = "Sara", Token = Code, Link = link, ValidFor = TimeSpan.FromMinutes(2) }, httpContext), true, link),
                ("two-factor", await Render<TwoFactorTokenTemplate>(renderer, new TwoFactorTokenTemplateModel { DisplayName = "Sara", Token = Code, ValidFor = TimeSpan.FromMinutes(2) }, httpContext), true, null),
                ("elevated-access", await Render<ElevatedAccessTokenTemplate>(renderer, new ElevatedAccessTokenTemplateModel { DisplayName = "Sara", Token = Code, ValidFor = TimeSpan.FromMinutes(5) }, httpContext), true, null),
                ("account-exists", await Render<AccountAlreadyExistsTemplate>(renderer, new AccountAlreadyExistsTemplateModel { DisplayName = "Sara", SignInLink = link, ForgotPasswordLink = link }, httpContext), false, link),
                //#if (multitenant == true)
                ("tenant-invitation", await Render<TenantInvitationTemplate>(renderer, new TenantInvitationTemplateModel { DisplayName = "Sara", InviterDisplayName = "Daan", TenantTitle = "Bluebird", Link = link }, httpContext), false, link),
                ("tenant-domain-record-missing", await Render<TenantDomainRecordMissingTemplate>(renderer, new TenantDomainRecordMissingTemplateModel { DisplayName = "Sara", TenantTitle = "Bluebird", Domain = "bluebird.example.com", ServesUntil = new DateTime(2027, 1, 3).ToString("D", CultureInfo.CurrentUICulture), WebAppUrl = server.WebAppAddress, Link = link }, httpContext: null), false, link),
                //#endif
            ];

            foreach (var (name, html, hasCode, emailLink) in emails)
            {
                var file = Path.Combine(TestContext.TestRunResultsDirectory ?? Path.GetTempPath(), "emails", $"{name}.{culture}.html");
                Directory.CreateDirectory(Path.GetDirectoryName(file)!);
                await File.WriteAllTextAsync(file, html, TestContext.CancellationToken);
                TestContext.AddResultFile(file);

                Assert.Contains($"src=\"{server.WebAppAddress.AbsoluteUri.TrimEnd('/')}/", html, $"{name}: its pictures load from the web app's full address.");
                Assert.Contains(appName, html, $"{name}: the app's name beside its logo.");
                Assert.Contains(culture == "fa-IR" ? "dir=\"rtl\"" : "dir=\"ltr\"", html, $"{name}: in the reader's direction.");

                if (hasCode)
                    Assert.Contains($">{Code}<", html, $"{name}: shows its code.");

                if (emailLink is not null)
                    Assert.Contains($"href=\"{emailLink.AbsoluteUri.Replace("&", "&amp;")}\"", html, $"{name}: links to the page with nothing unescaped.");
            }
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
            CultureInfo.CurrentUICulture = originalUICulture;
        }
    }

    private static Task<string> Render<TTemplate>(HtmlRenderer renderer, object model, HttpContext? httpContext)
        where TTemplate : IComponent
    {
        var parameters = new Dictionary<string, object?> { ["Model"] = model };

        if (httpContext is not null)
        {
            parameters["HttpContext"] = httpContext;
        }

        return renderer.Dispatcher.InvokeAsync(async () =>
            (await renderer.RenderComponentAsync<TTemplate>(ParameterView.FromDictionary(parameters))).ToHtmlString());
    }

    public TestContext TestContext { get; set; } = default!;
}
