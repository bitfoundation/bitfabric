using Boilerplate.Shared.Features.Chatbot;
using Boilerplate.Workbench.Components.Pages.AppPages.Chatbot.Data;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Chatbot;

/// <summary>Hosts the app's Support requests page on sample requests (See WorkbenchChatbotController). The Open request switch opens one of them.</summary>
public partial class SupportRequestsHost
{
    public const string PageKey = "support-requests";
    public const string OpenSwitch = "open";
    public const string Waiting = "waiting";
    public const string PhoneOnly = "phone";
    public const string Answered = "answered";

    private List<SupportRequestDto> Requests => field ??= SupportRequestSamples.All(Localizer);

    private SupportRequestDto? OpenRequest => Scenario.GetSwitch(OpenSwitch) switch
    {
        Waiting => Requests[0],
        PhoneOnly => Requests[1],
        Answered => Requests[2],
        _ => null
    };

    private async Task CloseRequest(SupportRequestDto? request)
    {
        if (request is null)
        {
            await ReportScenario(Scenario.WithSwitch(OpenSwitch, null));
        }
    }
}
