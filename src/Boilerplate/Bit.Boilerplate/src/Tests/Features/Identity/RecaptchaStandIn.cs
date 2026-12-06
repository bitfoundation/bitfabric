using System.Text;
using Boilerplate.Server.Api.Features.Identity.Services;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// Google's siteverify answering every captcha as solved, for a test that signs up through the api: whether a captcha
/// was solved is Google's to judge, and a test has no browser to solve one in.
/// </summary>
public static class RecaptchaStandIn
{
    public static void AcceptEveryAnswer(IServiceCollection services)
    {
        services.AddHttpClient<GoogleRecaptchaService>().ConfigurePrimaryHttpMessageHandler(() => new SolvedHandler());
    }

    private sealed class SolvedHandler : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent("""{"success":true}""", Encoding.UTF8, "application/json")
            });
        }
    }
}
