//+:cnd:noEmit
using Boilerplate.Shared.Features.Identity.Dtos;
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Workbench.Infrastructure.Services.StandIns;

/// <summary>
/// What the view's session still lacks for the page the not-authorized page stands in for, while that page is on the
/// screen: the stand-ins of the app's controllers answer from it, and what the user does on the page - switching to a
/// tenant, signing out of a device, confirming it's them - is taken off it, so the page opens once nothing is left.
/// </summary>
public sealed class WorkbenchAccess
{
    /// <summary>The code that is refused, so the wrong code's message can be seen.</summary>
    public const string WrongCode = "000000";

    public WorkbenchAccessCase? Case { get; private set; }

    /// <summary>Whether the device holds a passkey, as the sign-in page's switch says, while that page is on the screen; null leaves it to the view's account.</summary>
    public bool? DevicePasskey { get; set; }

    public bool LacksPrivilege => Case is not null && Case.Devices.Count(device => device.Privileged && device.Id != WorkbenchClaims.CurrentSessionId) >= Case.MaxDevices;

    public event Action? Changed;

    public void Open(WorkbenchAccessCase accessCase) => Case = accessCase;

    public void Close() => Case = null;

    //#if (multitenant == true)
    /// <summary>The tenants of a case are only as many as it shows, and any of them gives what the page asks for.</summary>
    public void EnterTenant(Guid tenantId) => Change(accessCase => accessCase with { TenantId = tenantId, LacksFeature = false });
    //#endif

    /// <summary>The page hears of the free place at its next refresh, as the app does (See <see cref="Refresh"/>).</summary>
    public void RemoveDevice(Guid sessionId) => Case = Case is null ? null : Case with { Devices = [.. Case.Devices.Where(device => device.Id != sessionId)] };

    public void Refresh() => Change(accessCase => accessCase);

    public void Confirm() => Change(accessCase => accessCase with { LacksElevation = false });

    private void Change(Func<WorkbenchAccessCase, WorkbenchAccessCase> change)
    {
        if (Case is null) return;

        Case = change(Case);
        Changed?.Invoke();
    }
}

/// <summary>One case of the not-authorized page: what the session has and lacks.</summary>
public sealed record WorkbenchAccessCase
{
    //#if (multitenant == true)
    /// <summary>The tenant the session is in, or null.</summary>
    public Guid? TenantId { get; init; } = WorkbenchClaims.TenantId;

    public TenantDto[] Tenants { get; init; } = [];

    /// <summary>A global admin is listed every tenant, with no invitation among them.</summary>
    public bool IsGlobalAdmin { get; init; }
    //#endif

    public bool LacksFeature { get; init; }

    public bool LacksElevation { get; init; }

    public int MaxDevices { get; init; } = 3;

    public UserSessionDto[] Devices { get; init; } = [];

    public bool HasPasskey { get; init; }

    public bool HasAuthenticatorApp { get; init; }
}
