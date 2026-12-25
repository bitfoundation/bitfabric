using Boilerplate.Shared.Features.Products;
using Boilerplate.Shared.Features.Categories;

namespace Boilerplate.Workbench.Components.Pages.AppPages.Catalog.Data;

/// <summary>
/// The sample store every page of the Workbench that shows products reads: things for the home at everyday prices, with
/// their pictures (See SampleProductImages) and their reviews. The same on every run of a day, as the times count back from
/// today.
/// </summary>
public static class SampleCatalog
{
    /// <summary>The categories, by the number of their id (See <see cref="CategoryId"/>).</summary>
    public static readonly (int Number, string Name, string Color, string Cover)[] Categories =
    [
        (1, "Kitchen", "#2A9D8F", "bowls"),
        (2, "Lighting", "#E9A23B", "pendant"),
        (3, "Bags", "#B5545C", "backpack-rose"),
        (4, "Decor", "#6D8B74", "vase"),
        (5, "Desk", "#5B7DB1", "clock-wood")
    ];

    private static readonly Item[] items =
    [
        new("Stoneware cup set", "Kitchen", 48, "Five hand-thrown cups and a lidded jar, speckled and glazed in warm white.")
        {
            PreviousPrice = 60, Stock = 14, DaysAgo = 4, Featured = true, Ratings = [1, 2, 6, 31, 88], Reviews = 7,
            Images =
            [
                ("cup-set", "Speckled stoneware cups beside a tall jar with an amber base"),
                ("cup-set-2", "Two speckled cups next to a white bottle vase"),
                ("cup-set-3", "The cups on a wooden shelf among bowls and cutting boards")
            ],
            Highlights = ["Thrown by hand, so no two are the same", "Safe in the dishwasher and the microwave", "Glazed without lead or cadmium"],
            Specifications = [("Material", "Stoneware"), ("Pieces", "5 cups, 1 jar"), ("Capacity", "180 ml a cup"), ("Weight", "1.9 kg"), ("Made in", "Portugal")],
            Description = """
                          <p>A quiet, everyday set for coffee, tea or a small dessert. Each cup is thrown on the wheel, dipped in a warm white glaze and fired twice, which leaves the speckles you see and a rim that feels smooth.</p>
                          <h3>Good to know</h3>
                          <p>The cups stack in pairs. The jar holds 400 grams of coffee beans and closes with a cork lid.</p>
                          """
        },
        new("Brushed dome pendant", "Lighting", 96, "A brushed metal shade that throws a warm, wide pool of light over a table.")
        {
            Stock = 9, DaysAgo = 11, Featured = true, Ratings = [0, 1, 3, 12, 41], Reviews = 5,
            Images = [("pendant", "Five dome pendants in brushed gold hanging at different heights")],
            Highlights = ["Dims with any wall dimmer", "Two metres of cable, cut to length", "Ceiling cup included"],
            Specifications = [("Material", "Brushed aluminium"), ("Diameter", "28 cm"), ("Bulb", "E27, up to 40 W"), ("Cable", "2 m")]
        },
        new("Leather day backpack", "Bags", 104, "Soft full-grain leather with a padded pocket for a 14-inch laptop.")
        {
            PreviousPrice = 130, Stock = 3, DaysAgo = 9, Featured = true, Ratings = [1, 1, 4, 19, 52], Reviews = 6,
            Images = [("backpack-rose", "A rose leather backpack with a zipped front pocket")],
            Highlights = ["Padded sleeve for a 14-inch laptop", "Pocket at the back for a phone or a passport", "Ages well: the leather darkens as you use it"],
            Specifications = [("Material", "Full-grain leather"), ("Capacity", "16 litres"), ("Size", "40 × 30 × 13 cm"), ("Weight", "1.1 kg")]
        },
        new("Potted aloe", "Decor", 28, "A living aloe that asks for light, a little water and nothing else.")
        {
            Stock = 40, DaysAgo = 0, Featured = true, Ratings = [0, 2, 5, 14, 37], Reviews = 4,
            Images = [("aloe", "An aloe in a pale stone pot"), ("aloe-2", "A small aloe in a mint green pot")],
            Highlights = ["Water it every two weeks", "Arrives potted, 25 cm tall"],
            Specifications = [("Height", "25 cm"), ("Pot", "Ceramic, 12 cm"), ("Light", "Bright, not direct")]
        },
        new("Everyday mug", "Kitchen", 18, "The mug you reach for first: light, thin at the rim, 350 ml.")
        {
            Stock = 120, DaysAgo = 45, Ratings = [2, 3, 9, 44, 118], Reviews = 9,
            Images = [("mug", "A round white mug on a white table"), ("mug-2", "The mug in front of a blue background"), ("mug-3", "The mug full of tea with two cookies")],
            Highlights = ["Safe in the dishwasher and the microwave", "Stays cool at the handle"],
            Specifications = [("Material", "Porcelain"), ("Capacity", "350 ml")]
        },
        new("Blue glaze plates", "Kitchen", 89, "Six wide plates in a cloudy blue glaze, for the table and the everyday.")
        {
            Stock = 18, DaysAgo = 30, Ratings = [0, 1, 2, 9, 33], Reviews = 3,
            Images = [("plates", "A stack of blue glazed plates on a wooden table"), ("plates-2", "Plates of several colors from above")],
            Highlights = ["Six plates, 26 cm wide", "Stack low and steady"],
            Specifications = [("Material", "Stoneware"), ("Pieces", "6"), ("Diameter", "26 cm")]
        },
        new("Tripod table lamp", "Lighting", 79, "Oak legs, a linen shade and a light that is easy on the eyes.")
        {
            PreviousPrice = 95, Stock = 11, DaysAgo = 20, Featured = true, Ratings = [0, 0, 4, 16, 45], Reviews = 5,
            Images = [("table-lamp", "A lit table lamp with a linen shade on wooden tripod legs")],
            Highlights = ["Three levels of light with a touch", "Solid oak legs"],
            Specifications = [("Material", "Oak and linen"), ("Height", "52 cm"), ("Bulb", "E27, included")]
        },
        new("Waxed canvas backpack", "Bags", 115, "Waxed canvas and leather that shrug off rain, with room for a weekend.")
        {
            Stock = 7, DaysAgo = 60, Ratings = [1, 0, 3, 21, 64], Reviews = 6,
            Images = [("backpack-canvas", "A dark green canvas backpack with brown leather straps")],
            Highlights = ["Keeps the rain out", "Two side pockets for bottles"],
            Specifications = [("Material", "Waxed canvas, leather"), ("Capacity", "22 litres")]
        },
        new("Stone vase", "Decor", 58, "A full, matte vase that holds a branch as well as it stands alone.")
        {
            Stock = 6, DaysAgo = 6, Featured = true, Ratings = [0, 1, 1, 8, 29], Reviews = 3,
            Images = [("vase", "A cream vase on a wooden block beside a green branch"), ("vase-2", "A row of vases of different shapes")],
            Highlights = ["Watertight, so it takes fresh flowers", "Matte finish that hides fingerprints"],
            Specifications = [("Material", "Ceramic"), ("Height", "31 cm"), ("Opening", "9 cm")]
        },
        new("Oak wall clock", "Desk", 52, "A silent movement behind an oak face, readable from across the room.")
        {
            Stock = 22, DaysAgo = 33, Ratings = [0, 1, 4, 11, 26], Reviews = 2,
            Images = [("clock-wood", "A round clock with a wooden face on a white wall")],
            Highlights = ["No ticking", "Runs a year on one battery"],
            Specifications = [("Material", "Oak veneer"), ("Diameter", "30 cm")]
        },
        new("Stovetop kettle", "Kitchen", 64, "Polished steel that boils a litre in four minutes and lasts for decades.")
        {
            Stock = 13, DaysAgo = 70, Ratings = [1, 2, 4, 12, 30], Reviews = 3,
            Images = [("kettle", "A steel kettle with a black handle")],
            Specifications = [("Material", "Stainless steel"), ("Capacity", "1.8 litres")]
        },
        new("Walnut knife set", "Kitchen", 119, "Three knives, a fork and a steel in a leather roll.")
        {
            PreviousPrice = 149, Stock = 0, DaysAgo = 80, Ratings = [0, 1, 2, 14, 51], Reviews = 5,
            Images = [("knives", "Knives with walnut handles above a rolled leather case")],
            Highlights = ["Balanced at the handle", "Comes in a leather roll"],
            Specifications = [("Material", "Carbon steel, walnut"), ("Pieces", "5 and a roll")]
        },
        new("Patterned bowls", "Kitchen", 34, "Two bowls, one amber and one blue, printed by hand.")
        {
            Stock = 31, DaysAgo = 25, Ratings = [0, 1, 3, 10, 22], Reviews = 2,
            Images = [("bowls", "An amber bowl stacked on a blue patterned one")],
            Specifications = [("Material", "Porcelain"), ("Pieces", "2"), ("Diameter", "15 cm")]
        },
        new("Reading floor lamp", "Lighting", 129, "A steel lamp whose head turns to wherever you sit with a book.")
        {
            Stock = 5, DaysAgo = 50, Ratings = [0, 1, 2, 9, 24], Reviews = 2,
            Images = [("floor-lamp", "The grey head of a floor lamp against a white wall")],
            Specifications = [("Material", "Steel"), ("Height", "146 cm"), ("Bulb", "E27, up to 60 W")]
        },
        new("Matte pendant light", "Lighting", 72, "A plain metal shade for over the sink, the desk or the hall.")
        {
            Stock = 16, DaysAgo = 40, Ratings = [0, 2, 3, 13, 21], Reviews = 2,
            Images = [("pendant-matte", "A grey metal pendant light from below"), ("pendant-matte-2", "A pale pendant light in front of a teal wall")],
            Specifications = [("Material", "Steel"), ("Diameter", "24 cm")]
        },
        new("Amber candle", "Decor", 26, "Soy wax with cedar and orange peel, forty hours in a glass you keep.")
        {
            Stock = 55, DaysAgo = 14, Ratings = [1, 1, 5, 17, 43], Reviews = 4,
            Images = [("candle", "A lit candle in amber glass among small lights"), ("candle-2", "The candle from another side, with a small tree behind it")],
            Highlights = ["Burns for forty hours", "Cedar, orange peel and a little smoke"],
            Specifications = [("Wax", "Soy"), ("Burning time", "40 hours"), ("Weight", "220 g")]
        },
        new("City backpack", "Bags", 68, "A light black backpack for the commute, with a pocket for everything small.")
        {
            Stock = 27, DaysAgo = 55, Ratings = [1, 3, 7, 22, 40], Reviews = 4,
            Images = [("backpack", "A hand holding up a black backpack")],
            Specifications = [("Material", "Recycled polyester"), ("Capacity", "18 litres")]
        },
        new("Market tote", "Bags", 22, "Folds flat, carries fifteen kilos and stands up while you fill it.")
        {
            Stock = 80, DaysAgo = 65, Ratings = [1, 2, 6, 15, 28], Reviews = 2,
            Images = [("tote", "A brown tote bag hanging on a wall")],
            Specifications = [("Material", "Jute"), ("Carries", "15 kg")]
        },
        new("Cactus in terracotta", "Decor", 19, "Small, blue and hard to kill.")
        {
            Stock = 34, DaysAgo = 21, Ratings = [0, 1, 2, 9, 31], Reviews = 2,
            Images = [("cactus", "A small blue cactus in a terracotta pot")],
            Specifications = [("Height", "14 cm"), ("Pot", "Terracotta, 8 cm")]
        },
        new("Walnut bud vases", "Decor", 44, "Two turned walnut vases with a glass tube inside for water.")
        {
            Stock = 12, DaysAgo = 28, Ratings = [0, 0, 2, 7, 25], Reviews = 2,
            Images = [("bud-vases", "Two wooden vases holding long green leaves")],
            Specifications = [("Material", "Walnut, glass"), ("Pieces", "2")]
        },
        new("Station wall clock", "Desk", 46, "Big numbers, a black rim and a thin red second hand.")
        {
            Stock = 19, DaysAgo = 75, Ratings = [0, 2, 3, 10, 19], Reviews = 1,
            Images = [("clock", "A round white clock with black numbers and a red second hand")],
            Specifications = [("Material", "Steel, glass"), ("Diameter", "32 cm")]
        },
        new("Twin-bell alarm clock", "Desk", 38, "Loud enough for the heaviest sleeper, and handsome the rest of the day.")
        {
            Stock = 24, DaysAgo = 90, Ratings = [2, 3, 4, 9, 20], Reviews = 2,
            Images = [("alarm", "A bronze alarm clock with Roman numerals")],
            Specifications = [("Material", "Steel"), ("Height", "17 cm"), ("Battery", "1 × AA")]
        },
        new("Insulated bottle", "Desk", 36, "Cold for a day, hot for twelve hours, and it never sweats on the desk.")
        {
            Stock = 64, DaysAgo = 17, Ratings = [1, 2, 5, 26, 71], Reviews = 5,
            Images = [("bottle", "A matte green bottle"), ("bottle-2", "Three bottles in orange, turquoise and pink"), ("bottle-wood", "The bottle with a wood grain finish")],
            Highlights = ["Cold for 24 hours, hot for 12", "Fits a car's cup holder"],
            Specifications = [("Material", "Stainless steel"), ("Capacity", "500 ml")]
        },
        new("Dotted sketchbook", "Desk", 16, "A hundred dotted pages that lie flat, bound with a black wire.")
        {
            Stock = 0, DaysAgo = 38, Ratings = [0, 1, 2, 12, 34], Reviews = 2,
            Images = [("sketchbook", "An open wire-bound notebook with a pen beside it")],
            Specifications = [("Pages", "100"), ("Size", "A5")]
        }
    ];

    /// <summary>What shoppers say about any of the products, each a different few of these.</summary>
    private static readonly (string Author, int Rating, string Text)[] reviewTexts =
    [
        ("Emma Larsen", 5, "Even nicer than in the pictures. I use it every day and it still looks new after two months."),
        ("Daniel Weber", 5, "Bought one for myself, then two more as gifts. Everyone asked where they were from."),
        ("Sofia Rossi", 4, "Lovely quality. It is a little smaller than I imagined, so check the size first."),
        ("Omid Karimi", 5, "Arrived two days early and packed so well that nothing could break."),
        ("Anna Lindqvist", 4, "Simple and well made. I would have liked a second color to choose from."),
        ("Lucas Martin", 5, "Exactly what our apartment needed. Feels far more expensive than it was."),
        ("Priya Shah", 3, "Good, though the color is a bit darker in daylight than on my screen."),
        ("Jonas de Vries", 5, "I wrote to the store with a question and had an answer in an hour. The product is great too."),
        ("Layla Haddad", 5, "A gift for my mother, who called me the same evening to say how much she likes it.")
    ];

    private static readonly (string Author, int Rating, string Text)[] waitingReviewTexts =
    [
        ("Mia Johansen", 5, "My morning coffee tastes better from these, and I know that makes no sense."),
        ("Karim Aziz", 2, "One of them arrived with a small chip. I sent a photo and am waiting for an answer."),
        ("Elena Petrova", 4, "Beautiful glaze. They get warm, so hold them by the rim when the tea is fresh.")
    ];

    private static readonly (string Author, int Rating, string Text) rejectedReviewText = ("Best Deals 24", 5, "Get the same thing for half the price on our site, link in my profile!");

    public static Guid ProductId(int number) => new(number, 0, 0, [0, 0, 0, 0, 0, 0, 0, 1]);

    public static Guid CategoryId(int number) => new(number, 0, 0, [0, 0, 0, 0, 0, 0, 0, 2]);

    public static Guid CategoryIdOf(string name) => CategoryId(Categories.First(category => category.Name == name).Number);

    /// <summary>A new copy of every product, for a stand-in to change as its view does.</summary>
    public static List<ProductDto> Products() => [.. items.Select((item, index) => item.ToProduct(index + 1))];

    /// <summary>A new copy of a product's reviews, newest first: the approved ones, and for the first product some waiting and a rejected one too.</summary>
    public static List<ProductReviewDto> ReviewsOf(int productNumber)
    {
        ProductReviewDto Review((string Author, int Rating, string Text) review, int number, int daysAgo, ProductReviewStatus status) => new()
        {
            Id = new(productNumber, (short)number, 0, [0, 0, 0, 0, 0, 0, 0, 5]),
            AuthorName = review.Author,
            Rating = review.Rating,
            Text = review.Text,
            CreatedOn = DateTimeOffset.Now.Date.AddDays(-daysAgo).AddHours(9 + (number % 9)),
            Status = status
        };

        List<ProductReviewDto> reviews = [];

        if (productNumber is 1)
        {
            reviews.AddRange(waitingReviewTexts.Select((text, index) => Review(text, 100 + index, index, ProductReviewStatus.Pending)));
            reviews.Add(Review(rejectedReviewText, 200, 5, ProductReviewStatus.Rejected));
        }

        reviews.AddRange(Enumerable.Range(0, items[productNumber - 1].Reviews)
            .Select(index => Review(reviewTexts[(productNumber - 1 + index) % reviewTexts.Length], index, 3 + (index * 9), ProductReviewStatus.Approved)));

        return reviews;
    }

    private sealed record Item(string Name, string Category, decimal Price, string Summary)
    {
        public decimal? PreviousPrice { get; init; }
        public int Stock { get; init; }
        public int DaysAgo { get; init; }
        public bool Featured { get; init; }
        public int[] Ratings { get; init; } = [];
        public int Reviews { get; init; }
        public (string File, string AltText)[] Images { get; init; } = [];
        public string[] Highlights { get; init; } = [];
        public (string Name, string Value)[] Specifications { get; init; } = [];
        public string? Description { get; init; }

        public ProductDto ToProduct(int number) => new()
        {
            Id = ProductId(number),
            ShortId = number,
            Name = Name,
            Summary = Summary,
            CategoryId = CategoryIdOf(Category),
            CategoryName = Category,
            Price = Price,
            PreviousPrice = PreviousPrice,
            CurrencyIso = "USD",
            CurrencySymbol = "$",
            DescriptionHTML = Description ?? $"<p>{Summary}</p><p>We picked it for how it is made and how long it lasts, and use one ourselves.</p>",
            DescriptionText = Summary,
            Highlights = [.. Highlights],
            Specifications = [.. Specifications.Select(row => new ProductSpecificationDto { Name = row.Name, Value = row.Value })],
            StockQuantity = Stock,
            DeliveryDays = 3,
            ReturnDays = 30,
            WarrantyMonths = Category is "Lighting" or "Bags" ? 24 : 12,
            IsFeatured = Featured,
            CreatedOn = DateTimeOffset.Now.Date.AddDays(-DaysAgo),
            RatingCounts = [.. Ratings],
            RatingsCount = Ratings.Sum(),
            AverageRating = Ratings.Sum() is 0 ? null : Ratings.Select((count, index) => count * (index + 1d)).Sum() / Ratings.Sum(),
            ReviewsCount = Reviews,
            PendingReviewsCount = number is 1 ? waitingReviewTexts.Length : 0,
            Images = [.. Images.Select(image => new ProductImageDto { Id = SampleProductImages.IdOf(image.File), AltText = image.AltText })],
            Version = 1
        };
    }
}
