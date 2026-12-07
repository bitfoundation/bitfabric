namespace Boilerplate.Client.Core.Components.Pages.Dashboard;

/// <summary>
/// The dashboard's figures until the app has real ones: a car dealer's last 30 days, on the brands and models of the sample
/// catalog, each after a short wait as a call to the server would take. To give a widget real data, replace its method's body
/// with a call to a controller of your own.
/// </summary>
public static class DashboardSampleData
{
    private static readonly TimeSpan latency = TimeSpan.FromMilliseconds(50);

    /// <summary>The amounts are in US dollars, whatever the app's language.</summary>
    public static readonly CultureInfo Currency = CultureInfo.GetCultureInfo("en-US");

    public static async Task<DashboardKpis> GetKpis(CancellationToken cancellationToken)
    {
        await Task.Delay(latency, cancellationToken);

        return new(Revenue: new(4_826_400, 0.124),
                   CarsSold: new(86, 0.081),
                   TestDrives: new(214, -0.032),
                   Conversion: new(0.402m, 0.026));
    }

    /// <summary>The last 12 months, the oldest first, beside the same months a year before.</summary>
    public static async Task<DashboardMonthlyRevenue[]> GetMonthlyRevenue(CancellationToken cancellationToken)
    {
        await Task.Delay(latency, cancellationToken);

        decimal[] thisYear = [3_120_000, 2_980_000, 3_410_000, 3_760_000, 3_590_000, 4_020_000, 4_310_000, 3_980_000, 4_240_000, 4_560_000, 4_390_000, 4_826_400];
        decimal[] lastYear = [2_640_000, 2_710_000, 2_930_000, 3_180_000, 3_240_000, 3_390_000, 3_620_000, 3_470_000, 3_560_000, 3_810_000, 3_920_000, 4_294_000];

        var firstMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-11);

        return [.. thisYear.Select((amount, i) => new DashboardMonthlyRevenue(firstMonth.AddMonths(i), amount, lastYear[i]))];
    }

    public static async Task<DashboardBrandShare[]> GetSalesByBrand(CancellationToken cancellationToken)
    {
        await Task.Delay(latency, cancellationToken);

        return [new("Tesla", 27), new("BMW", 21), new("Benz", 18), new("Ford", 13), new("Nissan", 7)];
    }

    public static async Task<DashboardTopModel[]> GetTopModels(CancellationToken cancellationToken)
    {
        await Task.Delay(latency, cancellationToken);

        return
        [
            new("Tesla Model Y", "Tesla", 14, 770_000),
            new("BMW X5 SAV", "BMW", 9, 630_000),
            new("GLC SUV", "Benz", 8, 471_200),
            new("Ford F-150", "Ford", 7, 315_000),
            new("Nissan Rogue", "Nissan", 5, 160_000)
        ];
    }

    public static async Task<DashboardOrder[]> GetRecentOrders(CancellationToken cancellationToken)
    {
        await Task.Delay(latency, cancellationToken);

        var now = DateTimeOffset.UtcNow;

        return
        [
            new("SO-10486", "Emma Johnson", "Tesla Model Y", 55_000, DashboardOrderStatus.Pending, now.AddMinutes(-18)),
            new("SO-10485", "Liam Chen", "BMW i4 Gran Coupe", 60_000, DashboardOrderStatus.Paid, now.AddHours(-2)),
            new("SO-10484", "Sofia Rossi", "EQE SUV", 79_050, DashboardOrderStatus.Delivered, now.AddHours(-5)),
            new("SO-10483", "Noah Weber", "Ford Mustang Mach-E", 55_000, DashboardOrderStatus.Paid, now.AddHours(-9)),
            new("SO-10482", "Ava Kowalski", "Nissan Ariya", 50_000, DashboardOrderStatus.Cancelled, now.AddDays(-1)),
            new("SO-10481", "Lucas Martin", "Tesla Model 3", 45_000, DashboardOrderStatus.Delivered, now.AddDays(-1).AddHours(-3))
        ];
    }
}

/// <param name="Change">The change since the 30 days before, as a fraction: 0.124 is 12.4% more.</param>
public record DashboardKpi(decimal Value, double Change);

/// <param name="Conversion">The share of test drives that ended in a sale, as a fraction; its change is in points.</param>
public record DashboardKpis(DashboardKpi Revenue, DashboardKpi CarsSold, DashboardKpi TestDrives, DashboardKpi Conversion);

public record DashboardMonthlyRevenue(DateTime Month, decimal Revenue, decimal RevenueAYearBefore);

public record DashboardBrandShare(string Brand, int CarsSold);

public record DashboardTopModel(string Name, string Brand, int CarsSold, decimal Revenue);

public record DashboardOrder(string Number, string Customer, string Model, decimal Amount, DashboardOrderStatus Status, DateTimeOffset PlacedOn);

public enum DashboardOrderStatus
{
    Pending,
    Paid,
    Delivered,
    Cancelled
}
