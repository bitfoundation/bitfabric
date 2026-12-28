using Bit.Fabric.Shared.Features.Licensing;
using Bit.Fabric.Shared.Features.Licensing.Dtos;
using Bit.Fabric.Shared.Features.Tenants;
using Bit.Fabric.Shared.Features.Tenants.Dtos;

namespace Bit.Fabric.Client.Core.Components.Pages.Licensing;

/// <summary>
/// Where the link bit CLI prints leads (bitfabric-internal/specs/product.md, A License belongs to a Team): one of the
/// signed-in account's teams gets a free license for the project the link names, the first team picked for them, the only
/// one without asking, and a new one, named here with no elevated session, for someone in none. bit picks the license up by
/// itself when it waits with the link's one-time code; otherwise the page gives a prompt for the customer's own AI first and
/// the command second.
/// </summary>
public partial class LicensePage
{
    [AutoInject] private ILicenseController licenseController = default!;
    [AutoInject] private ClientCoreSettings clientCoreSettings = default!;

    [AutoInject] private ITenantController tenantController = default!;

    [AutoInject] private Clipboard clipboard = default!;

    /// <summary>The project's name in its bit.json.</summary>
    [Parameter, SupplyParameterFromQuery(Name = "project")]
    public string? ProjectName { get; set; }

    /// <summary>A string, not a <see cref="Guid"/>: a malformed one shows a line on this page rather than failing to bind.</summary>
    [Parameter, SupplyParameterFromQuery(Name = "id")]
    public string? Id { get; set; }

    [Parameter, SupplyParameterFromQuery(Name = "commit")]
    public string? Commit { get; set; }

    /// <summary>The one-time code bit CLI waits for the license with; empty when nothing waits.</summary>
    [Parameter, SupplyParameterFromQuery(Name = "code")]
    public string? Code { get; set; }

    /// <summary>The version of the bit CLI that printed the link.</summary>
    [Parameter, SupplyParameterFromQuery(Name = "cli")]
    public string? CliVersion { get; set; }

    /// <summary>The project's bit Boilerplate version.</summary>
    [Parameter, SupplyParameterFromQuery(Name = "template")]
    public string? TemplateVersion { get; set; }

    /// <summary>The options in the project's bit.json, as <c>name:value,...</c>; empty while bit CLI's telemetry is off.</summary>
    [Parameter, SupplyParameterFromQuery(Name = "options")]
    public string? Options { get; set; }

    private bool isLoading = true;
    private bool loadFailed;
    private bool redirectToSignIn;
    private bool isIssuing;
    private string? missing;
    private string? error;
    private bool freeLicensesUsed;
    private string? copied;
    private IssuedLicenseDto? issued;

    private List<LicenseTeamDto> teams = [];
    private string? selectedTeamId;
    private readonly TenantDto newTeam = new();

    private BitText? issuedTitle;
    private bool focusIssuedTitle;

    private BitDropdownItem<string>[] TeamItems => [.. teams.Select(team => new BitDropdownItem<string> { Text = team.Title, Value = team.Id.ToString() })];

    private bool CanIssue => teams.Count > 0
        ? Guid.TryParse(selectedTeamId, out _)
        : string.IsNullOrWhiteSpace(newTeam.Title) is false && string.IsNullOrWhiteSpace(newTeam.Name) is false;

    private string Prompt => LicensePrompt.For(issued?.ProjectName, issued?.License ?? "");

    private string Command => LicensePrompt.Command(issued?.License ?? "");

    protected override async Task OnInitAsync()
    {
        await base.OnInitAsync();

        if (Guid.TryParse(Id, out var id) is false || id == Guid.Empty || string.IsNullOrWhiteSpace(ProjectName))
        {
            missing = Localizer[nameof(AppStrings.LicenseOpensFromTheLink)];
        }
        else if (string.IsNullOrWhiteSpace(Commit))
        {
            missing = Localizer[nameof(AppStrings.LicenseLinkHasNoFirstCommit)];
        }
        else if (LicenseProjectName.IsValid(ProjectName.Trim()) is false)
        {
            missing = Localizer[nameof(AppStrings.LicenseProjectNameInvalid)];
        }

        redirectToSignIn = missing is null && (await AuthenticationStateTask).User.IsAuthenticated() is false;

        if (missing is null && redirectToSignIn is false)
        {
            await Load();
        }
        else
        {
            isLoading = redirectToSignIn;
        }
    }

    private async Task Load()
    {
        try
        {
            // The first is picked, a team that already holds the project's license before the others; with one there is nothing to ask.
            teams = await licenseController.GetTeams(Guid.Parse(Id!), CurrentCancellationToken);
            selectedTeamId = teams.FirstOrDefault()?.Id.ToString();
            loadFailed = false;
        }
        catch (Exception exp) when (exp is not OperationCanceledException)
        {
            loadFailed = true;
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
        }
        finally
        {
            isLoading = false;
        }
    }

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        if (redirectToSignIn)
        {
            // Relative, query string and all: the sign-in page only honours an app-relative return url.
            NavigationManager.NavigateTo($"{PageUrls.SignIn}?return-url={Uri.EscapeDataString(NavigationManager.GetRelativePath())}", replace: true);
        }
    }

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        // The button that was pressed is gone with its form, and the focus with it.
        if (focusIssuedTitle && issuedTitle is not null)
        {
            focusIssuedTitle = false;
            await issuedTitle.RootElement.FocusAsync();
        }
    }

    private static Dictionary<string, string>? OptionsOf(string? options)
    {
        var pairs = (options ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(pair => pair.Split(':', 2))
            .Where(pair => pair is [{ Length: > 0 }, _])
            .DistinctBy(pair => pair[0], StringComparer.OrdinalIgnoreCase)
            .ToDictionary(pair => pair[0], pair => pair[1], StringComparer.OrdinalIgnoreCase);

        return pairs.Count > 0 ? pairs : null;
    }

    /// <summary>
    /// The short name follows the team's name until someone edits it: lowercase letters, digits and dashes, or the project's
    /// name when the team's has none of them, as in Persian or Chinese.
    /// </summary>
    private void TitleChanged(string? title)
    {
        if (string.IsNullOrEmpty(newTeam.Name) || newTeam.Name == ShortNameOf(newTeam.Title))
        {
            newTeam.Name = ShortNameOf(title);
        }

        newTeam.Title = title;
    }

    private string ShortNameOf(string? title)
    {
        var letters = ShortNameLetters(title);

        return letters.Length is 0 && string.IsNullOrWhiteSpace(title) is false ? ShortNameLetters(ProjectName) : letters;
    }

    private static string ShortNameLetters(string? name)
    {
        var letters = string.Join('-', (name ?? "").ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(word => new string([.. word.Where(c => c is (>= 'a' and <= 'z') or (>= '0' and <= '9')).Take(30)]))
            .Where(word => word.Length > 0));

        return letters.Length > 40 ? letters[..40].TrimEnd('-') : letters;
    }

    private async Task Issue()
    {
        if (isIssuing || CanIssue is false) return;

        isIssuing = true;
        error = null;
        freeLicensesUsed = false;

        try
        {
            if (teams.Count is 0)
            {
                // Making a team asks for no elevated session (bitfabric-internal/specs/monitoring.md, Decisions).
                var team = await tenantController.Create(new() { Name = newTeam.Name!.Trim(), Title = newTeam.Title!.Trim() }, CurrentCancellationToken);
                teams = [new() { Id = team.Id, Title = team.Title ?? team.Name }];
                selectedTeamId = team.Id.ToString();
            }

            issued = await licenseController.Issue(new()
            {
                Project = Guid.Parse(Id!),
                Name = ProjectName,
                Commit = Commit,
                Code = Code,
                TeamId = Guid.Parse(selectedTeamId!),
                CliVersion = CliVersion,
                TemplateVersion = TemplateVersion,
                Options = OptionsOf(Options)
            }, CurrentCancellationToken);
            focusIssuedTitle = true;
        }
        catch (ConflictException exception) when (exception.Key is nameof(AppStrings.LicenseFreeLicenseUsed) or nameof(AppStrings.LicenseFreeLicensesUsed))
        {
            error = exception.Message;
            freeLicensesUsed = true;
        }
        catch (ResourceValidationException exception)
        {
            error = string.Join(" ", exception.Payload.Details.SelectMany(detail => detail.Errors).Select(validation => validation.Message));
        }
        catch (KnownException exception)
        {
            error = exception.Message;
        }
        finally
        {
            isIssuing = false;
        }
    }

    private async Task Copy(string text)
    {
        await clipboard.WriteText(text);
        copied = text;
    }
}
