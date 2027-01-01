//+:cnd:noEmit
using Boilerplate.Shared.Features.Tenants.Dtos;
using Boilerplate.Shared.Infrastructure.Exceptions;
using Microsoft.Extensions.Localization;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;

/// <summary>
/// The view's tenants and the one its session is in, which every stand-in answers from: what a page switches to, creates,
/// changes or leaves stays that way in the view until it reloads, and which sample tenant it's in is saved with it.
/// </summary>
public sealed class WorkbenchTenants(WorkbenchScenarioState scenarioState,
                                     WorkbenchDeviceStore deviceStore,
                                     Boilerplate.Client.Core.ClientCoreSettings settings,
                                     IStringLocalizer<AppStrings> appLocalizer,
                                     IStringLocalizer<WorkbenchStrings> localizer)
{
    private const string TenantItem = "tenant";

    /// <summary>The sample tenant the view is in, kept with what its device keeps.</summary>
    private string TenantKey => deviceStore.Items.GetValueOrDefault(TenantItem) ?? WorkbenchDemoUsers.TenantKeys[0];

    private List<TenantDto>? all;

    /// <summary>The switch's value <see cref="all"/> was made for: a view reads its sign-in, and so its tenant, before its scenario is set.</summary>
    private string? tenantsCase;

    /// <summary>The tenant a page entered, one the view created included, which <see cref="TenantKey"/> can't name.</summary>
    private Guid? entered;

    private readonly HashSet<Guid> left = [];
    private readonly HashSet<Guid> lookedUp = [];
    //#if (signalR == true)

    /// <summary>What the App settings page saved, by its tenant, or an empty id for the whole app, and its key.</summary>
    private readonly Dictionary<(Guid TenantId, string Key), string?> savedSettings = [];
    //#endif

    public event Action? Changed;

    /// <summary>Every tenant of the app, as the server stores it.</summary>
    public List<TenantDto> All
    {
        get
        {
            if (all is null || tenantsCase != scenarioState.Scenario.GetSwitch(TenantSamples.Switch))
            {
                tenantsCase = scenarioState.Scenario.GetSwitch(TenantSamples.Switch);
                all = TenantSamples.Of(tenantsCase, key => localizer[key]);
            }

            foreach (var tenant in all)
            {
                tenant.LogoId = WorkbenchTenantLogos.IdOf(tenant.Id);
                var isAdmin = WorkbenchDemoUsers.Find(scenarioState.Scenario.User).Role is AppRoles.GlobalAdmin or AppRoles.TenantAdmin;
                tenant.CanCurrentUserEdit = isAdmin;
                tenant.ClosingDays = isAdmin && tenant.CurrentUserMembershipStatus is TenantMembershipStatus.Member ? 30 : null;
            }

            return all;
        }
    }

    /// <summary>The active and the closed tenants the view's user belongs to, was invited to or is disabled in.</summary>
    public IEnumerable<TenantDto> Mine => All.Where(tenant => (tenant.IsActive || tenant.DeletionOn is not null) && left.Contains(tenant.Id) is false);

    /// <summary>As the server lists them for the view's user, by name: a global admin gets every tenant, with no membership in one they never joined.</summary>
    public List<TenantDto> Listed => [.. Mine.OrderBy(tenant => tenant.Name, StringComparer.Ordinal).Select(tenant =>
    {
        var listed = WorkbenchStandIn.Copy(tenant);

        if (listed.CurrentUserMembershipStatus is not TenantMembershipStatus.Member && WorkbenchDemoUsers.Find(scenarioState.Scenario.User).Role is AppRoles.GlobalAdmin)
        {
            listed.CurrentUserMembershipStatus = TenantMembershipStatus.None;
        }

        return listed;
    })];

    /// <summary>The tenant the session is in; null when signed out, or once the user left every tenant.</summary>
    public TenantDto? Current => scenarioState.Scenario.Auth is WorkbenchAuthState.SignedOut
        ? null
        : Members.FirstOrDefault(tenant => tenant.Id == (entered ?? SampleOf(TenantKey))) ?? Members.FirstOrDefault();

    public IEnumerable<TenantDto> Members => Mine.Where(tenant => tenant.DeletionOn is null && tenant.CurrentUserMembershipStatus is TenantMembershipStatus.Member);

    /// <summary>
    /// What the app shows of the current tenant, or a visitor of the one the view was last in, as if they opened its address
    /// (See TenantController.GetProfile); the app's own brand when there is none.
    /// </summary>
    public TenantProfileDto Profile
    {
        get
        {
            var current = scenarioState.Scenario.Auth is WorkbenchAuthState.SignedOut
                ? All.Find(tenant => tenant.Id == SampleOf(TenantKey))
                : Current;

            return new()
            {
                Id = current?.Id ?? WorkbenchClaims.TenantId,
                LogoId = current?.LogoId,
                AccentColor = current?.AccentColor,
                //#if (signalR == true)
                AssistantName = SavedSetting(nameof(SharedSettings.AssistantName)) ?? settings.AssistantName,
                //#endif
                FeatureSwitches = new()
                {
                    //#if (signalR == true)
                    AiChat = SavedAccess(nameof(FeatureSwitches.AiChat)) ?? settings.FeatureSwitches.AiChat,
                    VoiceCalls = SavedAccess(nameof(FeatureSwitches.VoiceCalls)) ?? settings.FeatureSwitches.VoiceCalls,
                    //#endif
                    SignUp = settings.FeatureSwitches.SignUp,
                    BirthDateAndGender = settings.FeatureSwitches.BirthDateAndGender
                }
            };
        }
    }

    /// <summary>Entering a tenant that invited the user accepts the invitation, as on the server.</summary>
    public void Enter(Guid tenantId)
    {
        var tenant = All.Single(tenant => tenant.Id == tenantId);

        entered = tenantId;
        tenant.CurrentUserMembershipStatus = TenantMembershipStatus.Member;

        if (WorkbenchDemoUsers.TenantKeys.FirstOrDefault(key => SampleOf(key) == tenantId) is { } key)
        {
            deviceStore.SetItem(TenantItem, key);
        }

        Changed?.Invoke();
    }

    /// <summary>A tenant that is left stays as an invitation, and an invitation that is declined goes, as on the server.</summary>
    public void Leave(Guid tenantId)
    {
        var tenant = All.Single(tenant => tenant.Id == tenantId);

        if (tenant.CurrentUserMembershipStatus is TenantMembershipStatus.Member)
        {
            tenant.CurrentUserMembershipStatus = TenantMembershipStatus.Invited;
        }
        else
        {
            left.Add(tenantId);
        }

        if (entered == tenantId)
        {
            entered = null;
        }

        Changed?.Invoke();
    }

    public TenantDto Close(Guid tenantId)
    {
        var tenant = All.Single(tenant => tenant.Id == tenantId);

        tenant.IsActive = false;
        tenant.DeletionOn = DateTimeOffset.UtcNow.AddDays(30);

        if (entered == tenantId)
        {
            entered = null;
        }

        Changed?.Invoke();

        return tenant;
    }

    public TenantDto OpenAgain(Guid tenantId)
    {
        var tenant = All.Single(tenant => tenant.Id == tenantId);

        tenant.IsActive = true;
        tenant.DeletionOn = null;

        return tenant;
    }

    public TenantDto Add(TenantDto tenant)
    {
        EnsureNameIsFree(tenant);

        All.Add(tenant);

        return tenant;
    }

    public TenantDto Replace(TenantDto tenant)
    {
        EnsureNameIsFree(tenant);

        var index = All.FindIndex(t => t.Id == tenant.Id);

        if (string.Equals(tenant.Domain, all![index].Domain, StringComparison.OrdinalIgnoreCase) is false)
        {
            tenant.DomainVerifiedOn = null;
            tenant.DomainRecordMissingSince = null;
            tenant.DomainVerificationToken = string.IsNullOrWhiteSpace(tenant.Domain) ? null : TenantSamples.VerificationToken;
        }

        tenant.Version++;

        return all[index] = tenant;
    }

    /// <summary>The first look finds no record, as it mostly does before a new one has spread, and the next one finds it.</summary>
    public TenantDto VerifyDomain(Guid tenantId)
    {
        var tenant = All.Single(tenant => tenant.Id == tenantId);

        if (lookedUp.Add(tenantId))
            throw new BadRequestException(appLocalizer[nameof(AppStrings.TenantDomainRecordNotFound), TenantDto.DomainVerificationRecordNameOf(tenant.Domain!)]);

        tenant.DomainVerifiedOn = DateTimeOffset.UtcNow;
        tenant.DomainRecordMissingSince = null;

        return tenant;
    }
    //#if (signalR == true)

    public void SaveSetting(Guid? tenantId, string key, string? value) => savedSettings[(tenantId ?? Guid.Empty, key)] = value;

    private string? SavedSetting(string key) => (Current is { } current ? savedSettings.GetValueOrDefault((current.Id, key)) : null) ?? savedSettings.GetValueOrDefault((Guid.Empty, key));

    private FeatureAccess? SavedAccess(string name) => Enum.TryParse<FeatureAccess>(SavedSetting($"{nameof(SharedSettings.FeatureSwitches)}:{name}"), out var access) ? access : null;
    //#endif

    /// <summary>The server also refuses the names it reserves.</summary>
    private void EnsureNameIsFree(TenantDto tenant)
    {
        if (All.Any(other => other.Id != tenant.Id && other.Name == tenant.Name))
            throw new ResourceValidationException((nameof(TenantDto.Name), [appLocalizer[nameof(AppStrings.DuplicateTenantName), tenant.Name!]]));
    }

    private static Guid SampleOf(string tenantKey) => tenantKey == WorkbenchDemoUsers.TenantKeys[1] ? WorkbenchTenantLogos.BrandedTenantId : WorkbenchClaims.TenantId;
}
