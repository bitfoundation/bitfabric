//+:cnd:noEmit
using Boilerplate.Shared.Features.Tenants.Dtos;
using Microsoft.Extensions.Localization;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;

/// <summary>
/// The view's tenants and the one its session is in, which every stand-in answers from: what a page switches to, creates,
/// changes or leaves stays that way in the view until it reloads, and which sample tenant it's in is saved with it.
/// </summary>
public sealed class WorkbenchTenants(WorkbenchScenarioState scenarioState,
                                     ChromeStore chromeStore,
                                     Boilerplate.Client.Core.ClientCoreSettings settings,
                                     IStringLocalizer<WorkbenchStrings> localizer)
{
    private List<TenantDto>? all;

    /// <summary>The tenant a page entered, one the view created included, which <see cref="ChromeStore.TenantKey"/> can't name.</summary>
    private Guid? entered;

    private readonly HashSet<Guid> left = [];
    //#if (signalR == true)

    /// <summary>The assistant's name each tenant saved, and the whole app's under an empty id.</summary>
    private readonly Dictionary<Guid, string?> assistantNames = [];
    //#endif

    public event Action? Changed;

    /// <summary>Every tenant of the app, as the server stores it.</summary>
    public List<TenantDto> All
    {
        get
        {
            all ??= TenantSamples.All(key => localizer[key]);

            foreach (var tenant in all)
            {
                tenant.LogoId = WorkbenchTenantLogos.IdOf(tenant.Id);
                tenant.CanCurrentUserEdit = WorkbenchDemoUsers.Find(scenarioState.Scenario.User).Role is not AppRoles.Members;
            }

            return all;
        }
    }

    /// <summary>The tenants the view's user belongs to or was invited to.</summary>
    public IEnumerable<TenantDto> Mine => All.Where(tenant => left.Contains(tenant.Id) is false);

    /// <summary>The tenant the session is in; null when signed out, or once the user left every tenant.</summary>
    public TenantDto? Current => scenarioState.Scenario.Auth is WorkbenchAuthState.SignedOut
        ? null
        : Mine.FirstOrDefault(tenant => tenant.Id == (entered ?? SampleOf(chromeStore.TenantKey))) ?? Members.FirstOrDefault();

    public IEnumerable<TenantDto> Members => Mine.Where(tenant => tenant.CurrentUserMembershipStatus is TenantMembershipStatus.Member);

    /// <summary>What the app shows of the current tenant (See TenantController.GetProfile); the app's own brand when there is none.</summary>
    public TenantProfileDto Profile
    {
        get
        {
            var current = Current;

            return new()
            {
                Id = current?.Id ?? WorkbenchClaims.TenantId,
                LogoId = current?.LogoId,
                AccentColor = current?.AccentColor,
                //#if (signalR == true)
                AssistantName = (current is null ? null : assistantNames.GetValueOrDefault(current.Id)) ?? assistantNames.GetValueOrDefault(Guid.Empty) ?? settings.AssistantName,
                //#endif
                FeatureSwitches = settings.FeatureSwitches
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
            chromeStore.SwitchTenant(key);
        }

        Changed?.Invoke();
    }

    public void Leave(Guid tenantId)
    {
        left.Add(tenantId);

        if (entered == tenantId)
        {
            entered = null;
        }

        Changed?.Invoke();
    }

    public TenantDto Add(TenantDto tenant)
    {
        All.Add(tenant);

        return tenant;
    }

    public TenantDto Replace(TenantDto tenant)
    {
        var index = All.FindIndex(t => t.Id == tenant.Id);

        if (string.Equals(tenant.Domain, all![index].Domain, StringComparison.OrdinalIgnoreCase) is false)
        {
            tenant.DomainVerifiedOn = null;
            tenant.DomainVerificationToken = string.IsNullOrWhiteSpace(tenant.Domain) ? null : TenantSamples.VerificationToken;
        }

        tenant.Version++;

        return all[index] = tenant;
    }

    public TenantDto VerifyDomain(Guid tenantId)
    {
        var tenant = All.Single(tenant => tenant.Id == tenantId);

        tenant.DomainVerifiedOn = DateTimeOffset.UtcNow;

        return tenant;
    }
    //#if (signalR == true)

    public void NameAssistant(Guid? tenantId, string? name) => assistantNames[tenantId ?? Guid.Empty] = name;
    //#endif

    private static Guid SampleOf(string tenantKey) => tenantKey == WorkbenchDemoUsers.TenantKeys[1] ? WorkbenchTenantLogos.BrandedTenantId : WorkbenchClaims.TenantId;
}
