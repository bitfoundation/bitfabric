using System.Diagnostics.CodeAnalysis;

namespace Bit.Fabric.LandingPage.Client.Infrastructure;

// [mirror] AppPlatform.IsAot - keep in sync with:
// - src/Shared/Infrastructure/Services/AppPlatform.cs
public static class LandingPlatform
{
    /// <summary>An AOT build loads every assembly up front, so there is nothing to load lazily.</summary>
    [FeatureSwitchDefinition("Bit.Fabric.IsAot")]
    public static bool IsAot => AppContext.TryGetSwitch("Bit.Fabric.IsAot", out var isAot) && isAot;
}
