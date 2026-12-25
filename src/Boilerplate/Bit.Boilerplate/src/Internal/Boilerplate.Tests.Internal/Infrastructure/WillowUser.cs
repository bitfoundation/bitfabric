namespace Boilerplate.Tests.Internal.Infrastructure;

/// <summary>
/// The seeded non-admin member of the default store tenant (See UserConfiguration), present in every deployment. The
/// identity to sign in as when a test needs somebody and doesn't care who: no privileges, nothing to disturb.
/// </summary>
public static class WillowUser
{
    public const string Email = "willow-user@bitfabric.co";
    public const string Password = "12345678";
}
