//+:cnd:noEmit
using System.Security.Claims;
using Boilerplate.Shared.Features.Identity.Dtos;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
using Boilerplate.Workbench.Components.Pages.AppPages.Tenants.Data;
//#endif

namespace Boilerplate.Workbench.Components.Pages.AppPages;

public partial class NotAuthorizedHost
{
    public const string PageKey = "not-authorized";
    public const string CaseSwitch = "case";

    //#if (multitenant == true)
    public const string NoTenantCase = "no-tenant";
    public const string InvitedCase = "invited";
    public const string ManyTenantsCase = "many-tenants";
    public const string NoTenantsCase = "no-tenants";
    public const string OtherTenantCase = "other-tenant";
    //#endif
    public const string PrivilegeCase = "privilege";
    public const string PrivilegeTwoCase = "privilege-two";
    public const string PasskeyCase = "passkey";
    public const string AuthenticatorCase = "authenticator";
    public const string CodeCase = "code";
    public const string EverythingCase = "everything";
    public const string ForbiddenCase = "forbidden";
    public const string SignedOutCase = "signed-out";

    [AutoInject] private WorkbenchAccess access = default!;

    private int run;
    private bool isOpened;
    private Type? pageType;
    private string? pageCase;
    private Task<AuthenticationState> authenticationState = default!;

    protected override void OnInitialized()
    {
        base.OnInitialized();
        access.Changed += OnAccessChanged;
    }

    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        var chosenCase = WorkbenchPageCatalog.Find(PageKey)!.Switches.Single(s => s.Key == CaseSwitch).Resolve(Scenario).Value;

        if (chosenCase != pageCase)
        {
            pageCase = chosenCase;
            access.Open(CaseOf(chosenCase));
        }

        ApplyAccess();
    }

    private void StartOver()
    {
        run++;
        access.Open(CaseOf(pageCase!));
        ApplyAccess();
    }

    private void OnAccessChanged() => _ = InvokeAsync(() =>
    {
        ApplyAccess();
        StateHasChanged();
    });

    private void ApplyAccess()
    {
        var lacks = access.Case!;

        pageType = pageCase is ForbiddenCase ? typeof(NeedsAGlobalAdmin) : typeof(NeedsEverything);

        isOpened = pageCase is not (SignedOutCase or ForbiddenCase)
            && lacks is { LacksFeature: false, LacksElevation: false }
            //#if (multitenant == true)
            && lacks.TenantId is not null
            //#endif
            && access.LacksPrivilege is false;

        authenticationState = Task.FromResult(new AuthenticationState(pageCase is SignedOutCase ? new(new ClaimsIdentity()) : UserOf(lacks)));
    }

    /// <summary>The view's own user by name, with what a tenant's admin may do and what the case takes away.</summary>
    private ClaimsPrincipal UserOf(WorkbenchAccessCase lacks)
    {
        var viewUser = WorkbenchClaims.Of(Scenario with { Auth = WorkbenchAuthState.SignedIn });
        string[] identity = [ClaimTypes.NameIdentifier, ClaimTypes.Name, ClaimTypes.Email];
        string[] session = [AppClaimTypes.PRIVILEGED_SESSION, AppClaimTypes.MAX_PRIVILEGED_SESSIONS];

        var admin = 1;
        //#if (multitenant == true)
        admin = lacks.IsGlobalAdmin ? 0 : 1;
        //#endif

        List<Claim> claims =
        [
            .. viewUser.Where(claim => identity.Contains(claim.Type)),
            .. WorkbenchClaims.Of(Scenario with { Auth = WorkbenchAuthState.SignedIn, User = admin }).Where(claim => identity.Contains(claim.Type) is false
                && session.Contains(claim.Type) is false
                //#if (multitenant == true)
                && claim.Type is not AppClaimTypes.TENANT_ID
                //#endif
                && (claim.Type is not (AppClaimTypes.FEATURES or ClaimTypes.Role) || GivesFeatures(lacks))),
            new(AppClaimTypes.PRIVILEGED_SESSION, access.LacksPrivilege ? "false" : "true"),
            new(AppClaimTypes.MAX_PRIVILEGED_SESSIONS, lacks.MaxDevices.ToString(CultureInfo.InvariantCulture))
        ];

        //#if (multitenant == true)
        if (lacks.TenantId is { } tenantId)
        {
            claims.Add(new(AppClaimTypes.TENANT_ID, tenantId.ToString()));
        }
        //#endif

        if (lacks.LacksElevation is false)
        {
            claims.Add(new(AppClaimTypes.ELEVATED_SESSION, DateTimeOffset.UtcNow.AddMinutes(30).ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture)));
        }

        if (lacks.HasAuthenticatorApp)
        {
            claims.Add(new(AppClaimTypes.AMR, "mfa"));
        }

        return new(new ClaimsIdentity(claims, authenticationType: "Workbench", nameType: ClaimTypes.Name, roleType: ClaimTypes.Role));
    }

    private static bool GivesFeatures(WorkbenchAccessCase lacks)
    {
        //#if (multitenant == true)
        // As the server's: without a tenant a tenant's groups give nothing, and a global admin's group is no tenant's.
        if (lacks.TenantId is null && lacks.IsGlobalAdmin is false) return false;
        //#endif
        return lacks.LacksFeature is false;
    }

    private WorkbenchAccessCase CaseOf(string chosenCase) => chosenCase switch
    {
        //#if (multitenant == true)
        NoTenantCase => new() { TenantId = null, Tenants = [Store(TenantMembershipStatus.Member), HeadOffice(TenantMembershipStatus.Member), Tenant(3, "Leiden shop", TenantMembershipStatus.Invited)] },
        InvitedCase => new() { TenantId = null, Tenants = [HeadOffice(TenantMembershipStatus.Invited)] },
        ManyTenantsCase => new() { TenantId = null, IsGlobalAdmin = true, Tenants = [.. ManyTenants()] },
        NoTenantsCase => new() { TenantId = null },
        OtherTenantCase => new() { LacksFeature = true, Tenants = [Store(TenantMembershipStatus.Member), HeadOffice(TenantMembershipStatus.Member), Tenant(3, "Leiden shop", TenantMembershipStatus.Disabled)] },
        EverythingCase => new() { TenantId = null, LacksElevation = true, Devices = Devices(3), Tenants = [Store(TenantMembershipStatus.Member), HeadOffice(TenantMembershipStatus.Member)] },
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        EverythingCase => new() { LacksElevation = true, Devices = Devices(3) },
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif
        PrivilegeCase => new() { Devices = Devices(3) },
        PrivilegeTwoCase => new() { Devices = Devices(4), LacksElevation = true },
        PasskeyCase => new() { LacksElevation = true, HasPasskey = true },
        AuthenticatorCase => new() { LacksElevation = true, HasAuthenticatorApp = true },
        CodeCase => new() { LacksElevation = true },
        ForbiddenCase => new() { LacksFeature = true },
        _ => new()
    };

    //#if (multitenant == true)
    private TenantDto Store(TenantMembershipStatus status) => Of(TenantSamples.All(key => Localizer[key])[0], status);

    private TenantDto HeadOffice(TenantMembershipStatus status) => Of(TenantSamples.All(key => Localizer[key])[1], status);

    private static TenantDto Of(TenantDto tenant, TenantMembershipStatus status)
    {
        tenant.CurrentUserMembershipStatus = status;
        return tenant;
    }

    private static TenantDto Tenant(int id, string title, TenantMembershipStatus status = TenantMembershipStatus.None)
        => new() { Id = new(id, 0, 0, new byte[8]), Name = title.ToLowerInvariant().Replace(' ', '-'), Title = title, CurrentUserMembershipStatus = status };

    private static IEnumerable<TenantDto> ManyTenants()
    {
        string[] cities = ["Alkmaar", "Amersfoort", "Amsterdam", "Arnhem", "Breda", "Delft", "Den Haag", "Eindhoven", "Enschede", "Gouda", "Groningen", "Haarlem",
                           "Leiden", "Maastricht", "Nijmegen", "Rotterdam", "Tilburg", "Utrecht", "Zwolle"];

        return cities.Select((city, index) => Tenant(index + 10, $"{city} shop"));
    }
    //#endif

    private static UserSessionDto[] Devices(int count)
    {
        var now = DateTimeOffset.UtcNow;

        UserSessionDto[] devices =
        [
            Device(2, "Safari on iPhone", "Rotterdam, Netherlands", now.AddMinutes(-9)),
            Device(3, "Firefox on Linux", "Berlin, Germany", now.AddDays(-4)),
            Device(4, "App on Google Android 16", "Utrecht, Netherlands", now.AddHours(-26)),
            Device(5, "Edge on Windows", "Amsterdam, Netherlands", now.AddDays(-12))
        ];

        return devices[..count];
    }

    private static UserSessionDto Device(int id, string device, string address, DateTimeOffset lastSeen)
        => new() { Id = new(id, 0, 0, new byte[8]), DeviceInfo = device, Address = address, IP = "203.0.113.24", RenewedOn = lastSeen.ToUnixTimeSeconds(), Privileged = true };

    public override ValueTask DisposeAsync()
    {
        access.Changed -= OnAccessChanged;
        access.Close();

        return base.DisposeAsync();
    }

    //#if (multitenant == true)
    [Authorize(Policy = AuthPolicies.TENANT_SELECTED)]
    //#endif
    [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS)]
    [Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    [Authorize(Policy = AppFeatures.Management.Users_View)]
    private sealed class NeedsEverything { }

    [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS)]
    [Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    [Authorize(Policy = AppFeatures.System.Jobs_Manage)]
    private sealed class NeedsAGlobalAdmin { }
}
