using Bit.Fabric.Shared.Features.Diagnostic;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Infrastructure.Dtos;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// A project's settings on its Deployments tab come in the order BitFabricSettingsDto declares them, so a setting the
/// template adds has its place among the ones it belongs with.
/// </summary>
[TestClass, TestCategory("FastTest")]
public class ProjectSettingsJsonTests
{
    [TestMethod]
    public void EverySetting_Should_ComeWhereTheSettingsDeclareIt()
    {
        var json = JsonSerializer.SerializeToNode(new BitFabricSettingsDto(), AppJsonContext.Default.BitFabricSettingsDto)!.AsObject();

        var declared = json.SelectMany(group => group.Value!.AsObject().Select(setting => $"{group.Key}.{setting.Key}"))
            .Where(path => path != ProjectSettingsJson.OptionsPath)
            .ToArray();

        Assert.Contains("apps.minimumLinuxVersion", declared);
        Assert.AreSequenceEqual(declared, ProjectSettingsJson.KnownPaths.Where(path => path != ProjectSettingsJson.OptionsPath).ToArray());
        Assert.AreSequenceEqual(declared, ProjectSettingsJson.Values(json.ToJsonString()).Select(setting => setting.Path).ToArray());
    }
}
