namespace Boilerplate.Tests.Internal.Infrastructure;

/// <summary>
/// The seeded t-admin of the default store tenant - the tenant whose catalogue the Sales demo shows. See
/// UserConfiguration. The deployment has two factor authentication turned on for it, so signing in takes a mailed code.
/// </summary>
public static class WillowAdmin
{
    public const string Email = "willow-admin@bitfabric.co";
    public const string Password = "12345678";
}
