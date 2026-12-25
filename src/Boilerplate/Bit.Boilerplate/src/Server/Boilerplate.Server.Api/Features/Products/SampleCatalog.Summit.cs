//+:cnd:noEmit
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Server.Api.Features.Categories;

namespace Boilerplate.Server.Api.Features.Products;

public static partial class SampleCatalog
{
    private static readonly Category packs = new()
    {
        Id = Guid.Parse("2c1f5b7e-6a43-4f0d-9a51-3f8e7b1c4d20"),
        Name = "Packs",
        Color = "#C8622D",
        Version = 1,
        TenantId = TenantConfiguration.SummitTenantId,
    };

    private static readonly Category camp = new()
    {
        Id = Guid.Parse("8d3b9e14-52c7-4b6f-8e0a-1d7c5f2a9b31"),
        Name = "Camp",
        Color = "#3F7D58",
        Version = 1,
        TenantId = TenantConfiguration.SummitTenantId,
    };

    private static readonly Category cook = new()
    {
        Id = Guid.Parse("b75e2a90-1f38-4c9d-a6b4-7e0d3c8f1a42"),
        Name = "Cook",
        Color = "#D9A441",
        Version = 1,
        TenantId = TenantConfiguration.SummitTenantId,
    };

    private static readonly Category trail = new()
    {
        Id = Guid.Parse("e49c6d03-8b2e-4a75-9f17-5c3a0b6d2e53"),
        Name = "Trail",
        Color = "#4A7BA6",
        Version = 1,
        TenantId = TenantConfiguration.SummitTenantId,
    };

    /// <summary>Things for the outdoors.</summary>
    private static readonly Item[] summit =
    [
        new("Ridge 45 pack", packs, 139, "Three days on your back, with the weight on your hips where it belongs.")
        {
            Stock = 11, IsFeatured = true,
            Description = ["A pack should disappear by the second hour. An aluminium frame carries the load to your hips, and the mesh back lets the air through.", "Fits a sleeping bag below and three days of food above."],
            Highlights = ["The back adjusts to your height", "A rain cover in the bottom pocket", "Opens from the front too"],
            Specifications = [("Capacity", "45 litres"), ("Weight", "1.4 kg"), ("Material", "Recycled ripstop nylon"), ("Back length", "42 to 54 cm")],
            Reviews =
            [
                (5, "Fourteen kilos for four days, and no sore shoulders."),
                (5, "The front zipper saves me from unpacking everything for one sock."),
                (4, "Excellent. The lid pocket could be bigger.")
            ]
        },
        new("Day pack 20", packs, 74, "Water, lunch, a jacket and room for what you find on the way.")
        {
            PreviousPrice = 89, Stock = 28,
            Description = ["Light enough to live in your suitcase, strong enough for a summit before lunch."],
            Highlights = ["Takes a two-litre water bladder", "Folds into its own lid"],
            Specifications = [("Capacity", "20 litres"), ("Weight", "0.6 kg"), ("Material", "Recycled nylon")],
            Reviews =
            [
                (5, "My work bag on weekdays, my hiking bag on weekends."),
                (4, "The side pockets are tight with big bottles."),
                (5, "Weighs nothing and holds everything.")
            ]
        },
        new("Roll-top dry bag", packs, 28, "Roll it three times, clip it, and let it fall in the river.")
        {
            Stock = 57,
            Description = ["Phone, clothes, sandwiches: what goes in dry comes out dry."],
            Highlights = ["Floats when it's closed", "Welded seams, nothing to leak"],
            Specifications = [("Capacity", "15 litres"), ("Weight", "290 g"), ("Material", "Coated polyester")],
            Reviews =
            [
                (5, "Capsized. My lunch was fine. I was not."),
                (5, "Also the best beach bag there is."),
                (4, "Bright yellow means yellow.")
            ]
        },
        new("Trail vest", packs, 68, "Sits still while you run, with water where your hand already is.")
        {
            Stock = 16,
            Description = ["Stretch mesh hugs you as you breathe. Poles go on the front without stopping."],
            Highlights = ["Two 500 ml soft flasks included", "No bounce, even downhill"],
            Specifications = [("Capacity", "8 litres"), ("Weight", "240 g"), ("Sizes", "S to XL")],
            Reviews =
            [
                (5, "Thirty kilometres and I forgot I was wearing it."),
                (4, "Take a size up if you're between two."),
                (5, "The flasks don't taste of plastic.")
            ]
        },
        new("Hip pack", packs, 32, "For the walk that needs a phone, a snack and nothing on your back.")
        {
            Stock = 49,
            Description = ["Turn it round and your snacks are in front of you without breaking stride."],
            Highlights = ["Water-resistant zippers", "Turns into a shoulder bag"],
            Specifications = [("Capacity", "2 litres"), ("Weight", "160 g"), ("Material", "Recycled nylon")],
            Reviews =
            [
                (5, "Dog treats, keys, phone. Perfect."),
                (4, "Snug fit for a large phone."),
                (5, "I wear it in the city as well.")
            ]
        },
        new("Two-person tent", camp, 139, "Up in four minutes, dry in a storm, and light enough to share the load.")
        {
            PreviousPrice = 179, Stock = 7, IsFeatured = true,
            Description = ["The inner tent and the fly go up together, so the inside stays dry when you pitch it in the rain.", "Each of you carries less than a kilo."],
            Highlights = ["Two doors, so nobody climbs over anybody", "Stands without pegs", "Keeps out 3,000 mm of rain"],
            Specifications = [("Sleeps", "2"), ("Weight", "1.9 kg"), ("Packed size", "44 × 14 cm"), ("Seasons", "3")],
            Reviews =
            [
                (5, "A night of wind on the coast, and we slept."),
                (5, "Four minutes is true. The second time."),
                (4, "Great tent. The bag it comes in is a tight fit.")
            ]
        },
        new("Down sleeping bag", camp, 128, "Warm to minus five, and it packs down to the size of a loaf.")
        {
            Stock = 14, IsFeatured = true,
            Description = ["Down holds more warmth for its weight than anything made in a lab. Keep it loose at home and it stays lofty for years."],
            Highlights = ["Down from farms that treat their birds well", "Two zip together into one"],
            Specifications = [("Comfort", "−5 °C"), ("Weight", "980 g"), ("Filling", "650 fill down"), ("Length", "Up to 190 cm")],
            Reviews =
            [
                (5, "Frost on the tent, warm feet inside."),
                (4, "Roomy for a mummy bag, and I'm broad."),
                (5, "I didn't believe the packed size. It's true.")
            ]
        },
        new("Trail sleeping mat", camp, 64, "Six centimetres of air between you and the stones.")
        {
            Stock = 33,
            Description = ["A thin layer of insulation inside keeps the cold of the ground where it is."],
            Highlights = ["Up in twelve breaths", "Doesn't crackle when you turn"],
            Specifications = [("Size", "183 × 55 × 6 cm"), ("Weight", "470 g"), ("Warmth", "R-value 3.2")],
            Reviews =
            [
                (5, "I sleep on my side, and I slept."),
                (4, "Twelve breaths if you have lungs. Sixteen for me."),
                (5, "Quiet, which my tent partner appreciates.")
            ]
        },
        new("Rechargeable lantern", camp, 38, "Enough light for a card game, and enough power for a flat phone.")
        {
            Stock = 45,
            Description = ["Warm light for the evening, white for finding the tent peg you dropped."],
            Highlights = ["Eighty hours on low", "Charges your phone once"],
            Specifications = [("Brightness", "10 to 400 lumens"), ("Charging", "USB-C"), ("Weight", "250 g"), ("Protection", "IPX5")],
            Reviews =
            [
                (5, "It has moved into our kitchen for power cuts."),
                (5, "A whole week on one charge."),
                (4, "The magnet at the bottom is a nice surprise.")
            ]
        },
        new("Headlamp", camp, 42, "Light where you look, and a red one that lets the others sleep.")
        {
            Stock = 61,
            Description = ["One button, no menu. Hold it for dim, tap it for bright."],
            Highlights = ["Red light for the tent", "Locks, so it can't turn on in your bag"],
            Specifications = [("Brightness", "Up to 450 lumens"), ("Range", "90 m"), ("Weight", "78 g"), ("Charging", "USB-C")],
            Reviews =
            [
                (5, "Ran home in the dark, saw every root."),
                (4, "The strap needs a wash after summer, and it survives it."),
                (5, "One button! Thank you.")
            ]
        },
        new("Packable camp chair", camp, 58, "A real chair in a bag the size of a water bottle.")
        {
            PreviousPrice = 72, Stock = 22, IsFeatured = true,
            Description = ["The poles find each other by themselves. Sit down before the water boils."],
            Highlights = ["Holds 120 kg", "One piece of cord inside, so no part gets lost"],
            Specifications = [("Weight", "890 g"), ("Packed size", "35 × 11 cm"), ("Carries", "120 kg")],
            Reviews =
            [
                (5, "Everyone laughs until they've sat in it."),
                (4, "Low, so getting up is a small exercise."),
                (5, "It comes to every concert in the park.")
            ]
        },
        new("Canister stove", cook, 46, "Boils half a litre in under three minutes and fits in a mug.")
        {
            Stock = 38,
            Description = ["Steady enough for a pot for two, small enough to forget in a pocket."],
            Highlights = ["Lights itself with a click", "Folds into a mug"],
            Specifications = [("Weight", "83 g"), ("Power", "2,600 W"), ("Fuel", "Screw-on gas canister, not included")],
            Reviews =
            [
                (5, "Coffee at sunrise in three minutes."),
                (4, "In strong wind, find a rock."),
                (5, "Smaller than my egg.")
            ]
        },
        new("Titanium pot", cook, 54, "A pot, a pan and two bowls that weigh as much as an apple.")
        {
            Stock = 25,
            Description = ["Titanium turns blue and gold over a flame. That's a medal, not damage."],
            Highlights = ["Doesn't rust or taste of metal", "Litre marks on the inside"],
            Specifications = [("Capacity", "900 ml"), ("Weight", "148 g"), ("Material", "Titanium")],
            Reviews =
            [
                (5, "Two years of noodles, and it looks proud."),
                (4, "Food sticks if you don't stir. Stir."),
                (5, "The stove and the gas fit inside. Brilliant.")
            ]
        },
        new("Enamel camp mug", cook, 12, "Falls on stones, gets a chip, tells a story.")
        {
            Stock = 140,
            Description = ["The mug your grandparents had, for the same reasons."],
            Highlights = ["Goes straight on the fire", "Doesn't break"],
            Specifications = [("Capacity", "350 ml"), ("Weight", "130 g"), ("Material", "Enamelled steel")],
            Reviews =
            [
                (5, "Dropped it off a cliff. Went down, got it, drank from it."),
                (4, "The rim gets hot over a fire. Of course it does."),
                (5, "Four, one for each of us, all chipped by now.")
            ]
        },
        new("Steel flask", cook, 34, "Tea from the kitchen, still hot at the top.")
        {
            Stock = 52,
            Description = ["Fill it with boiling water for five minutes first, and it keeps its promise until night."],
            Highlights = ["Hot for 18 hours", "The cap is a cup"],
            Specifications = [("Capacity", "750 ml"), ("Weight", "420 g"), ("Material", "Stainless steel")],
            Reviews =
            [
                (5, "Burned my tongue at 2,600 metres. Happily."),
                (4, "Not the lightest, but nothing keeps tea like it."),
                (5, "The cap doesn't leak, even lying down.")
            ]
        },
        new("Rain shell", trail, 119, "Three layers against the rain, and air holes for the climb.")
        {
            PreviousPrice = 149, Stock = 18, IsFeatured = true,
            Description = ["Good rain gear is mostly about not getting wet from the inside. Open the zips under your arms and climb on."],
            Highlights = ["Zips under the arms", "The hood fits over a helmet", "Repaired for free, for life"],
            Specifications = [("Waterproof", "20,000 mm"), ("Weight", "340 g"), ("Material", "Recycled three-layer nylon"), ("Sizes", "XS to XXL")],
            Reviews =
            [
                (5, "Two days of Norway. Dry."),
                (5, "Packs into its own pocket, which lives in my bag."),
                (4, "Rustles a little. All of them do.")
            ]
        },
        new("Trekking poles", trail, 78, "Your knees will notice them on the way down.")
        {
            Stock = 30,
            Description = ["They take a fifth of the load off your knees downhill, and hold up a tarp at lunch."],
            Highlights = ["Cork grips that don't get slippery", "Fold to 37 cm"],
            Specifications = [("Length", "110 to 130 cm"), ("Weight", "480 g a pair"), ("Material", "Aluminium, cork")],
            Reviews =
            [
                (5, "My knees wrote this review."),
                (4, "The straps are a bit stiff at first."),
                (5, "Click, click, and they're in the bag.")
            ]
        },
        new("Merino beanie", trail, 26, "Warm when it's wet, and it doesn't itch.")
        {
            Stock = 73,
            Description = ["Merino is thin, warm and keeps working when it's soaked. Wear it under a helmet or under the stars."],
            Highlights = ["Doesn't itch", "Doesn't smell after three days"],
            Specifications = [("Material", "100% merino wool"), ("Weight", "55 g"), ("Size", "One size")],
            Reviews =
            [
                (5, "I sleep in it. No shame."),
                (5, "Fits my big head and my daughter's small one."),
                (4, "Wash it cold. I know why I say that.")
            ]
        },
        new("Hiking socks", trail, 19, "Cushioned at the heel, thin on top, and no blisters.")
        {
            Stock = 95,
            Description = ["If you wear a hole in them, send us the hole and we send you a pair."],
            Highlights = ["Guaranteed for life", "No seam at the toes"],
            Specifications = [("Material", "Merino wool, nylon"), ("Height", "Mid-calf"), ("Sizes", "36 to 47")],
            Reviews =
            [
                (5, "New boots, 20 kilometres, no blister."),
                (5, "They did replace my old pair. No questions."),
                (4, "Warm. Take the thin ones for August.")
            ]
        },
        new("Field compass", trail, 24, "It never needs a signal, a battery or an update.")
        {
            Stock = 42,
            Description = ["Learn it once on a Sunday. It might be the most useful thing in your bag, and it's certainly the lightest."],
            Highlights = ["Glows in the dark", "Scales for the common hiking maps"],
            Specifications = [("Size", "11 × 6 cm"), ("Weight", "36 g"), ("Accuracy", "±2°")],
            Reviews =
            [
                (5, "Taught my son to use it. He taught his class."),
                (4, "Small numbers. Bring your glasses."),
                (5, "Phone died at the fork. This didn't.")
            ]
        }
    ];
}
