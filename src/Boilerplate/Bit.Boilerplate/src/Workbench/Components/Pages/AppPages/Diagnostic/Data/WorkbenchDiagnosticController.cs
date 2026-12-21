//+:cnd:noEmit
using System.Runtime.CompilerServices;
using Boilerplate.Shared.Features.Diagnostic;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Diagnostic.Data;

/// <summary>
/// The stand-in for the app's <see cref="IDiagnosticController"/>: the server's sections of the Diagnostic page, as the
/// server writes them (ServerDiagnosticService), for a request of the view's demo user. The tests it can run send nothing.
/// </summary>
public sealed class WorkbenchDiagnosticController(WorkbenchScenarioState scenarioState)
    : WorkbenchStandIn(scenarioState, "diagnostic"), IDiagnosticController
{
    public async IAsyncEnumerable<string> PerformDiagnostic(string? signalRConnectionId, string? pushNotificationSubscriptionDeviceId, [EnumeratorCancellation] CancellationToken cancellationToken)
    {
        foreach (var section in await Load("report", Sections, () => [], cancellationToken))
        {
            yield return section;
        }
    }

    //#if (notification == true)
    public Task<bool> SendTestPushNotification(string deviceId, CancellationToken cancellationToken) => Save(() => true, cancellationToken);
    //#endif

    public Task<DeploymentConfigurationDto> GetDeploymentConfiguration(CancellationToken cancellationToken)
        => Load("deployment", () => new DeploymentConfigurationDto
        {
            InstanceName = "app-1",
            Environment = "Production",
            ApplicationVersion = "1.0.0",
            TimeZone = "UTC",
            Runtime = System.Runtime.InteropServices.RuntimeInformation.FrameworkDescription
        }, () => new DeploymentConfigurationDto(), cancellationToken);

    public Task<bool> SendTestEmail(CancellationToken cancellationToken) => Save(() => true, cancellationToken);

    public Task<bool> SendTestSms(CancellationToken cancellationToken) => Save(() => true, cancellationToken);

    private string[] Sections()
    {
        var signedIn = ScenarioState.Scenario.Auth is not WorkbenchAuthState.SignedOut;

        return
        [
            string.Join(Environment.NewLine,
                "Via: Http",
                "Client IP: 203.0.113.24",
                "IsFromCDN: false",
                "Protocol: HTTP/2",
                "Endpoint: GET https://app.example.com/api/v1/Diagnostic/PerformDiagnostic"),
            string.Join(Environment.NewLine,
                $"IsAuthenticated: {signedIn.ToString().ToLowerInvariant()}",
                signedIn ? $"UserSessionId: {WorkbenchClaims.CurrentSessionId}" : "UserSessionId: -",
                $"Culture => C: {CultureInfo.CurrentCulture.Name}, UC: {CultureInfo.CurrentUICulture.Name}")
        ];
    }
}
