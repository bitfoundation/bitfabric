//+:cnd:noEmit
namespace Boilerplate.Tests.Features.Identity;

/// <summary>What the admin groups hold by their names, and which names are kept for the built-in groups.</summary>
[TestClass, TestCategory("FastTest")]
public class AppFeaturesTests
{
    //#if (multitenant == true)
    [TestMethod]
    public void ExportingAUsersData_Should_BeOnlyAGlobalAdmins()
    {
        Assert.Contains(AppFeatures.System.PersonalData_Export, AppFeatures.GetGlobalAdminFeatures().Select(feature => feature.Value));
        Assert.DoesNotContain(AppFeatures.System.PersonalData_Export, AppFeatures.GetTenantAdminFeatures().Select(feature => feature.Value));
    }

    //#endif
    [TestMethod]
    [DataRow("G-Admin", true)]
    [DataRow("Members", true)]
    [DataRow("admins", false)]
    public void ABuiltInGroupsName_Should_BeKeptInAnyCapitals(string name, bool isBuiltIn)
    {
        Assert.AreEqual(isBuiltIn, AppRoles.IsBuiltInRole(name));
    }
}
