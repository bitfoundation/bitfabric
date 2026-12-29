//+:cnd:noEmit
using Boilerplate.Server.Api.Features.Audit;
//#if (signalR == true)
using Boilerplate.Server.Api.Features.Chatbot;
//#endif
using Boilerplate.Server.Api.Features.Identity.Models;
using Boilerplate.Server.Api.Features.Identity.OAuth.Models;
using Boilerplate.Server.Api.Features.PersonalData;
//#if (notification == true)
using Boilerplate.Server.Api.Features.PushNotification;
//#endif
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif
//#if (module == "Admin" || module == "Sales")
using Boilerplate.Server.Api.Features.Products;
//#endif
//#if (sample == true || offlineDb == true)
using Boilerplate.Server.Api.Features.Todo;
//#endif
//#if (offlineDb == true)
using Boilerplate.Server.Api.Features.OfflineSync;
//#endif

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The export of a person's data and the deletion of an account go over the registered <see cref="IPersonalDataSource"/>s,
/// so neither misses a source that was never written. A new table about a person fails here until it is in one of the lists.
/// </summary>
[TestClass]
public class EveryTableAboutAPersonIsInTheirExportTests
{
    /// <summary>The <see cref="IPersonalDataSource.Key"/> of the source that exports the table.</summary>
    private static readonly Dictionary<Type, string> exportedIn = new()
    {
        [typeof(UserRole)] = "account",
        [typeof(UserLogin)] = "account",
        [typeof(WebAuthnCredential)] = "account",
        [typeof(UserSession)] = "sessions",
        [typeof(OAuthGrant)] = "sessions",
        [typeof(AuditEntry)] = "activity",
        //#if (notification == true)
        [typeof(PushNotificationSubscription)] = "pushSubscriptions",
        //#endif
        //#if (multitenant == true)
        [typeof(TenantMembership)] = "tenants",
        //#endif
        //#if (module == "Admin" || module == "Sales")
        [typeof(ProductRating)] = "productReviews",
        [typeof(ProductReview)] = "productReviews",
        //#endif
        //#if (sample == true || offlineDb == true)
        [typeof(TodoItem)] = "todoItems",
        //#endif
        //#if (offlineDb == true)
        [typeof(SyncedFile)] = "syncedFiles",
        //#endif
        //#if (signalR == true)
        [typeof(SupportRequest)] = "supportRequests",
        //#endif
    };

    private static readonly Dictionary<Type, string> leftOutBecause = new()
    {
        [typeof(UserToken)] = "It holds what proves who they are: the authenticator's key and the recovery codes.",
        [typeof(OAuthAuthorizationCode)] = "It is a code an app exchanges within minutes.",
        [typeof(UserClaim)] = "It says what an admin lets them do in the app, nothing about them.",
    };

    [TestMethod]
    public async Task ATableAboutAPerson_Should_BeExportedOrSayWhyNot()
    {
        await using var server = new AppTestServer();
        server.Build();

        await using var scope = server.ApiApp.Services.CreateAsyncScope();

        var aboutAPerson = scope.ServiceProvider.GetRequiredService<AppDbContext>().Model.GetEntityTypes()
            .Where(table => table.GetForeignKeys().Any(key => key.PrincipalEntityType.ClrType == typeof(User) || key.PrincipalEntityType.ClrType == typeof(UserSession))
                         || table.GetProperties().Any(property => property.Name.EndsWith("UserId", StringComparison.Ordinal)))
            .Select(table => table.ClrType);

        Assert.AreEqual("", string.Join(", ", aboutAPerson.Where(table => exportedIn.ContainsKey(table) is false && leftOutBecause.ContainsKey(table) is false).Select(table => table.Name)),
            "The export of a person's data doesn't know these tables. Write an IPersonalDataSource for them, or say in this test why they are left out.");

        var sources = scope.ServiceProvider.GetServices<IPersonalDataSource>().Select(source => source.Key);

        Assert.IsEmpty(exportedIn.Values.Except(sources), "These sources aren't registered (See AddPersonalDataServices).");
    }
}
