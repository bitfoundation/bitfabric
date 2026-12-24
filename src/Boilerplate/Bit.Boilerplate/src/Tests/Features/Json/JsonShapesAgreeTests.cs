//+:cnd:noEmit
using Boilerplate.Server.Api.Infrastructure.Services;
//#if (offlineDb == true)
using Boilerplate.Shared.Features.OfflineSync;
//#endif

namespace Boilerplate.Tests.Features.Json;

[TestClass]
public class JsonShapesAgreeTests
{
    /// <summary>
    /// The app's json setups - <see cref="AppJsonContext"/>, <see cref="IdentityJsonContext"/>,
    /// <see cref="ServerJsonContext"/> and <c>ApplyDefaultOptions</c> - are kept in step by a comment alone, and the client
    /// and the server read each other's json only while they agree. None of them renames a dictionary's keys, which are
    /// data: a key policy rewrites them on write and never back on read, which is how the Windows app lost the user's
    /// language on every restart.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void JsonShapesAgree()
    {
        var applyDefaultOptions = new JsonSerializerOptions();
        applyDefaultOptions.ApplyDefaultOptions();

        (string Name, JsonSerializerOptions Options)[] shapes =
        [
            (nameof(AppJsonContext), AppJsonContext.Default.Options),
            (nameof(IdentityJsonContext), IdentityJsonContext.Default.Options),
            (nameof(ServerJsonContext), ServerJsonContext.Default.Options),
            //#if (offlineDb == true)
            (nameof(OfflineSyncJsonContext), OfflineSyncJsonContext.Default.Options),
            //#endif
            ("ApplyDefaultOptions", applyDefaultOptions)
        ];

        var (_, first) = shapes[0];

        foreach (var (name, options) in shapes)
        {
            Assert.IsNull(options.DictionaryKeyPolicy, $"{name} renames a dictionary's keys on write, and they don't come back on read.");
            Assert.AreEqual(first.PropertyNamingPolicy, options.PropertyNamingPolicy, $"{name} names properties unlike {shapes[0].Name}, so one DTO has two wire formats.");
            Assert.AreEqual(first.PropertyNameCaseInsensitive, options.PropertyNameCaseInsensitive, $"{name} reads property names unlike {shapes[0].Name}.");
            Assert.AreEqual(first.AllowTrailingCommas, options.AllowTrailingCommas, $"{name} reads trailing commas unlike {shapes[0].Name}.");
        }

        // What the apps store on the device, as WindowsStorageService saves and restores it.
        var saved = new Dictionary<string, string?>
        {
            ["access_token"] = "at",
            ["Culture"] = "fa-IR",
            [ThemeService.THEME_STORAGE_KEY] = nameof(AppThemeType.Dark),
        };

        var json = JsonSerializer.Serialize(saved, AppJsonContext.Default.DictionaryStringString);
        var restored = JsonSerializer.Deserialize(json, AppJsonContext.Default.DictionaryStringString)!;

        Assert.AreSequenceEqual(saved.Keys.ToArray(), restored.Keys.ToArray(), Microsoft.VisualStudio.TestTools.UnitTesting.SequenceOrder.InAnyOrder,
            $"A saved preference's key comes back renamed, so the app no longer finds it. Written json: {json}");
    }
}
