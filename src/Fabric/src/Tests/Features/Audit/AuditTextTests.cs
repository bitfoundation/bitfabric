using Bit.Fabric.Client.Core.Components.Common;

namespace Bit.Fabric.Tests.Features.Audit;

[TestClass]
public class AuditTextTests
{
    [TestMethod, TestCategory("FastTest")]
    public async Task AValue_Should_BeInTheReadersWordsAndTimeZone()
    {
        CultureInfo.CurrentCulture = CultureInfo.CurrentUICulture = CultureInfoManager.CreateCultureInfo("fa-IR");

        var storage = A.Fake<IStorageService>();
        A.CallTo(() => storage.GetItem("time-zone")).Returns("Asia/Tehran");

        await using var services = new ServiceCollection()
            .AddLogging().AddLocalization()
            .AddSingleton(storage)
            .AddSingleton(A.Fake<ITelemetryContext>())
            .AddSingleton<IConfiguration>(new ConfigurationBuilder().Build())
            .AddSingleton(TimeProvider.System)
            .AddSingleton<PubSubService>().AddSingleton<TimeZoneService>().AddSingleton<AuditText>()
            .BuildServiceProvider();

        await services.GetRequiredService<TimeZoneService>().ApplyPreferredTimeZone();
        var text = services.GetRequiredService<AuditText>();

        var values = new (string Field, string Stored)[]
        {
            ("Channel", "Email"), ("WebhookFormat", "Teams"), ("StartsAt", "2026-12-27 10:00 UTC"), ("EndsAt", "2026-12-28"),
            ("ExpiresOn", "2027-01-05 22:00 UTC"), ("Languages", "en-US, fa-IR"), ("Updates", "Identified: The database is full: we make room.")
        }.ToDictionary(value => value.Field, value => text.Value(value.Field, value.Stored)!);

        Assert.AreEqual(AppStrings.Email, values["Channel"]);
        Assert.AreEqual("Microsoft Teams", values["WebhookFormat"]);
        Assert.Contains("13:30", values["StartsAt"], "10:00 UTC is 13:30 in Tehran.");
        Assert.Contains("3:30", values["EndsAt"], "Midnight UTC, stored as a day alone, is 3:30 in Tehran.");
        Assert.DoesNotContain("UTC", values["ExpiresOn"]);
        Assert.Contains("فارسی", values["Languages"]);
        Assert.AreEqual($"{AppStrings.MonitoringIdentified}: The database is full: we make room.", values["Updates"]);
    }
}
