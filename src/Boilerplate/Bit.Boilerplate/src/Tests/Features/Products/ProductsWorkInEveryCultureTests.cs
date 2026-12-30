using Boilerplate.Shared.Features.Products;

namespace Boilerplate.Tests.Features.Products;

/// <summary>
/// <c>DoNotParallelize</c>: it swaps the process's culture, which every test running beside it would read.
/// </summary>
[TestClass, DoNotParallelize]
public class ProductsWorkInEveryCultureTests
{
    /// <summary>
    /// Culture bugs a machine set to en-US never shows. The model, whose seed dates entity configuration parses, builds on a
    /// Persian, Arabic or Thai machine, where the app and its migrations would otherwise fail to start or seed the year
    /// 2643; every such parse names the invariant culture, the entities a customer adds included. And a price keeps its
    /// amount and currency in every language: the viewer's culture formats the number, never re-denominates it or rounds
    /// cents away.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public void ProductsWorkInEveryCulture()
    {
        var serverApi = FindServerApiDirectory();
        var unprovidered = new Regex(@"Date(?:Time|TimeOffset)\.Parse(?:Exact)?\(", RegexOptions.Compiled);

        // Only the invariant culture is right for a seed literal: naming CultureInfo.CurrentCulture is as wrong as naming none.
        string[] offenders = [.. Directory.EnumerateFiles(serverApi, "*Configuration.cs", SearchOption.AllDirectories)
            .SelectMany(file => File.ReadLines(file).Select((line, index) => (file, line, number: index + 1)))
            .Where(entry => unprovidered.IsMatch(entry.line) && entry.line.Contains("InvariantCulture", StringComparison.Ordinal) is false)
            .Select(entry => $"{Path.GetRelativePath(serverApi, entry.file)}:{entry.number} -> {entry.line.Trim()}")];

        Assert.IsEmpty(offenders, $"A date parsed in entity configuration follows the developer's OS locale:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");

        if (CultureInfoManager.InvariantGlobalization)
            return;

        foreach (var cultureName in new[] { "ar-SA", "fa-IR", "th-TH" })
        {
            Under(cultureName, () =>
            {
                // Building the model is what runs every entity configuration, and Sqlite builds one without a connection.
                using var dbContext = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite("DataSource=:memory:").Options);

                Assert.IsNotNull(dbContext.Model, $"The app can't build its model on a machine set to {cultureName}.");
            });
        }

        var product = new ProductDto { Price = 12_345M };

        Under("de-DE", () =>
        {
            var formatted = product.FormattedPrice;

            Assert.Contains("12.345,00", formatted, "The viewer's culture doesn't format the number.");
            Assert.Contains("$", formatted, "The price changes currency with the viewer's language.");
            Assert.DoesNotContain("€", formatted, "The price changes currency with the viewer's language.");

            product.CurrencyIso = "CHF";
            product.CurrencySymbol = null;
            Assert.Contains("CHF", product.FormattedPrice, "A product with no symbol isn't shown in its own currency.");
        });

        var cents = new ProductDto { Price = 19.99M };

        Under("en-US", () => Assert.Contains("19", cents.FormattedPrice));
        Under("ar-SA", () => Assert.Contains("19", cents.FormattedPrice, "Arabic viewers see the cents rounded away."));
        // The Rial and the Yen have no decimals, but this price isn't in them.
        Under("fa-IR", () => Assert.Contains(19.99M.ToString("N2"), cents.FormattedPrice, "Persian viewers see the cents rounded away."));
        Under("ja-JP", () => Assert.Contains("19.99", cents.FormattedPrice, "Japanese viewers see the cents rounded away."));
        Under("fa-IR", () => Assert.DoesNotContain(NumberFormatInfo.CurrentInfo.NumberDecimalSeparator, product.FormattedPrice, "A whole price has decimals."));
    }

    private static void Under(string cultureName, Action action)
    {
        var originalCulture = CultureInfo.CurrentCulture;

        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(cultureName);
            action();
        }
        finally
        {
            CultureInfo.CurrentCulture = originalCulture;
        }
    }

    private static string FindServerApiDirectory()
    {
        for (var directory = new DirectoryInfo(AppContext.BaseDirectory); directory is not null; directory = directory.Parent)
        {
            var serverApi = Path.Combine(directory.FullName, "src", "Server", "Boilerplate.Server.Api");

            if (Directory.Exists(serverApi))
                return serverApi;
        }

        Assert.Inconclusive($"No src/Server/Boilerplate.Server.Api was found above {AppContext.BaseDirectory}.");
        return default!;
    }
}
