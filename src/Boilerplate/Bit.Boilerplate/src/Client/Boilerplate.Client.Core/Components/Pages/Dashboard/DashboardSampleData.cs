namespace Boilerplate.Client.Core.Components.Pages.Dashboard;

/// <summary>Sample figures until the app has real ones; ProductsPerCategoryWidget shows how a widget loads its own.</summary>
public static class DashboardSampleData
{
    private static readonly TimeSpan latency = TimeSpan.FromMilliseconds(50);

    public static readonly CultureInfo Currency = CultureInfo.GetCultureInfo("en-US");

    public static async Task<DashboardKpis> GetKpis(CancellationToken cancellationToken)
    {
        await Task.Delay(latency, cancellationToken);

        return new(Revenue: new(96_480, 0.124),
                   Orders: new(1_286, 0.081),
                   Visits: new(48_620, -0.032),
                   Conversion: new(0.026m, 0.003));
    }

    public static async Task<DashboardMonthlyRevenue[]> GetMonthlyRevenue(CancellationToken cancellationToken)
    {
        await Task.Delay(latency, cancellationToken);

        decimal[] thisYear = [62_400, 59_600, 68_200, 75_200, 71_800, 80_400, 86_200, 79_600, 84_800, 91_200, 87_800, 96_480];
        decimal[] lastYear = [52_800, 54_200, 58_600, 63_600, 64_800, 67_800, 72_400, 69_400, 71_200, 76_200, 78_400, 85_840];

        var firstMonth = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-11);

        return [.. thisYear.Select((amount, i) => new DashboardMonthlyRevenue(firstMonth.AddMonths(i), amount, lastYear[i]))];
    }

    public static async Task<DashboardTopProduct[]> GetTopProducts(CancellationToken cancellationToken)
    {
        await Task.Delay(latency, cancellationToken);

        return
        [
            new("Stoneware cup set", "Kitchen", 142, 6_816),
            new("Cordless table lamp", "Lighting", 97, 6_693),
            new("Leather day backpack", "Bags", 63, 6_552),
            new("Potted aloe", "Decor", 58, 1_624),
            new("Wool desk mat", "Desk", 41, 2_009)
        ];
    }

    public static async Task<DashboardOrder[]> GetRecentOrders(CancellationToken cancellationToken)
    {
        await Task.Delay(latency, cancellationToken);

        var now = DateTimeOffset.UtcNow;

        return
        [
            new("SO-10486", "Emma Johnson", "Leather day backpack", 104, DashboardOrderStatus.Pending, now.AddMinutes(-18)),
            new("SO-10485", "Liam Chen", "Tripod table lamp", 79, DashboardOrderStatus.Paid, now.AddHours(-2)),
            new("SO-10484", "Sofia Rossi", "Wool throw", 89, DashboardOrderStatus.Delivered, now.AddHours(-5)),
            new("SO-10483", "Noah Weber", "Stoneware cup set", 48, DashboardOrderStatus.Paid, now.AddHours(-9)),
            new("SO-10482", "Ava Kowalski", "Brushed dome pendant", 96, DashboardOrderStatus.Cancelled, now.AddDays(-1)),
            new("SO-10481", "Lucas Martin", "Stone vase", 58, DashboardOrderStatus.Delivered, now.AddDays(-1).AddHours(-3))
        ];
    }
}

/// <param name="Change">A fraction: 0.124 is 12.4% more.</param>
public record DashboardKpi(decimal Value, double Change);

public record DashboardKpis(DashboardKpi Revenue, DashboardKpi Orders, DashboardKpi Visits, DashboardKpi Conversion);

public record DashboardMonthlyRevenue(DateTime Month, decimal Revenue, decimal RevenueAYearBefore);

public record DashboardTopProduct(string Name, string Category, int UnitsSold, decimal Revenue);

public record DashboardOrder(string Number, string Customer, string Product, decimal Amount, DashboardOrderStatus Status, DateTimeOffset PlacedOn);

public enum DashboardOrderStatus
{
    Pending,
    Paid,
    Delivered,
    Cancelled
}
