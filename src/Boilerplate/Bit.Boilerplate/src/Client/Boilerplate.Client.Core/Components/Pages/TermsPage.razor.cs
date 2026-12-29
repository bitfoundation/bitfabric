namespace Boilerplate.Client.Core.Components.Pages;

public partial class TermsPage
{
    [AutoInject] private ClientCoreSettings settings = default!;

    private CompanyOptions Company => settings.Company;

    private string PhoneLink => $"tel:{Company.Phone.Replace(" ", "")}";

    private static readonly IBitComponentParams[] linkParams = [new BitLinkParams { Underlined = true }];
}
