//+:cnd:noEmit
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif
using Boilerplate.Server.Api.Features.Categories;

namespace Boilerplate.Server.Api.Features.Products;

public static partial class SampleCatalog
{
    private static readonly Category kitchen = new()
    {
        Id = Guid.Parse("31d78bd0-0b4f-4e87-b02f-8f66d4ab2845"),
        Name = "Kitchen",
        Color = "#2A9D8F",
        Version = 1,
        //#if (multitenant == true)
        TenantId = TenantConfiguration.FallbackTenantId,
        //#endif
    };

    private static readonly Category lighting = new()
    {
        Id = Guid.Parse("582b8c19-0709-4dae-b7a6-fa0e704dad3c"),
        Name = "Lighting",
        Color = "#E9A23B",
        Version = 1,
        //#if (multitenant == true)
        TenantId = TenantConfiguration.FallbackTenantId,
        //#endif
    };

    private static readonly Category bags = new()
    {
        Id = Guid.Parse("6fae78f3-b067-40fb-a2d5-9c8dd5eb2e08"),
        Name = "Bags",
        Color = "#B5545C",
        Version = 1,
        //#if (multitenant == true)
        TenantId = TenantConfiguration.FallbackTenantId,
        //#endif
    };

    private static readonly Category decor = new()
    {
        Id = Guid.Parse("ecf0496f-f1e3-4d92-8fe4-0d7fa2b4ffa4"),
        Name = "Decor",
        Color = "#6D8B74",
        Version = 1,
        //#if (multitenant == true)
        TenantId = TenantConfiguration.FallbackTenantId,
        //#endif
    };

    private static readonly Category desk = new()
    {
        Id = Guid.Parse("747f6d66-7524-40ca-8494-f65e85b5ee5d"),
        Name = "Desk",
        Color = "#5B7DB1",
        Version = 1,
        //#if (multitenant == true)
        TenantId = TenantConfiguration.FallbackTenantId,
        //#endif
    };

    /// <summary>Things for the home.</summary>
    private static readonly Item[] willow =
    [
        new("Stoneware cup set", kitchen, 48, "Five hand-thrown cups and a lidded jar, speckled and glazed in warm white.")
        {
            PreviousPrice = 60, Stock = 14, IsFeatured = true,
            Description = ["A quiet, everyday set for coffee, tea or a small dessert. Each cup is thrown on the wheel, dipped in a warm white glaze and fired twice, which leaves the speckles you see and a rim that feels smooth.", "The cups stack in pairs. The jar holds 400 grams of coffee beans and closes with a cork lid."],
            Highlights = ["Thrown by hand, so no two are the same", "Safe in the dishwasher and the microwave", "Glazed without lead or cadmium"],
            Specifications = [("Material", "Stoneware"), ("Pieces", "5 cups, 1 jar"), ("Capacity", "180 ml a cup"), ("Weight", "1.9 kg"), ("Made in", "Portugal")],
            Reviews =
            [
                (5, "My morning coffee tastes better from these, and I know that makes no sense."),
                (4, "Beautiful glaze. They get warm, so hold them by the rim when the tea is fresh."),
                (5, "The jar alone is worth it. My beans have never looked this good.")
            ]
        },
        new("Everyday mug", kitchen, 18, "The mug you reach for first: light, thin at the rim, 350 ml.")
        {
            Stock = 120,
            Description = ["Porcelain keeps the wall thin and the mug light, so it feels good at six in the morning.", "Sold one by one, so a broken one is easy to replace."],
            Highlights = ["Safe in the dishwasher and the microwave", "Stays cool at the handle"],
            Specifications = [("Material", "Porcelain"), ("Capacity", "350 ml"), ("Height", "9.5 cm")],
            Reviews =
            [
                (5, "I bought one to try and six the week after."),
                (5, "Light, and it doesn't drip. That is all I ask of a mug."),
                (4, "I'd love it in a dark color too.")
            ]
        },
        new("Blue glaze plates", kitchen, 89, "Six wide plates in a cloudy blue glaze, for the table and the everyday.")
        {
            Stock = 18,
            Description = ["The glaze moves in the kiln, so every plate dries into its own sky.", "Made for daily use: they go in the dishwasher and the oven up to 180 °C."],
            Highlights = ["Six plates, 26 cm wide", "Stack low and steady", "The glaze comes out different on each one"],
            Specifications = [("Material", "Stoneware"), ("Pieces", "6"), ("Diameter", "26 cm")],
            Reviews =
            [
                (5, "Even leftovers look like a restaurant."),
                (5, "Heavy enough to feel solid, and they stack neatly."),
                (4, "Two are darker than the others. I like it, but you should know.")
            ]
        },
        new("Stovetop kettle", kitchen, 64, "Polished steel that boils a litre in four minutes and lasts for decades.")
        {
            Stock = 13,
            Description = ["A thick base spreads the heat, and the handle stays cool enough to pour without a towel."],
            Highlights = ["Works on gas, electric and induction", "Whistles when it boils"],
            Specifications = [("Material", "Stainless steel"), ("Capacity", "1.8 litres"), ("Weight", "0.9 kg")],
            Reviews =
            [
                (5, "Faster than my electric one, and far nicer to look at."),
                (4, "The whistle means business. The neighbors know when I have tea."),
                (5, "Three years with my first one, now one for my sister.")
            ]
        },
        new("Walnut knife set", kitchen, 119, "Three knives, a fork and a steel in a leather roll.")
        {
            PreviousPrice = 149, Stock = 0,
            Description = ["Carbon steel takes a finer edge than stainless and darkens with use. Wipe it dry and it outlives you."],
            Highlights = ["Balanced at the handle", "Comes in a leather roll", "Sharpened again for free, once a year"],
            Specifications = [("Material", "Carbon steel, walnut"), ("Pieces", "5 and a roll"), ("Longest blade", "21 cm")],
            Reviews =
            [
                (5, "I finally understand why people talk about knives."),
                (5, "The roll makes it a present nobody needs to wrap."),
                (4, "Superb, but do dry them at once. Mine got a spot on the first day.")
            ]
        },
        new("Patterned bowls", kitchen, 34, "Two bowls, one amber and one blue, printed by hand.")
        {
            Stock = 31,
            Description = ["Each pattern is stamped by hand before the glaze, so the lines are never quite straight."],
            Highlights = ["Printed by hand", "The right size for nuts, olives and ice cream"],
            Specifications = [("Material", "Porcelain"), ("Pieces", "2"), ("Diameter", "15 cm")],
            Reviews =
            [
                (5, "Small, cheerful, and always the first thing guests pick up."),
                (4, "A bit smaller than I thought, perfect for olives."),
                (5, "The blue one is my cereal bowl now.")
            ]
        },
        new("Olive wood board", kitchen, 42, "One solid piece of olive wood for bread, cheese and everything after.")
        {
            Stock = 23,
            Description = ["Olive wood is dense, so it hardly takes a scratch or a smell. The grain of yours won't look like any other."],
            Highlights = ["Cut from a single piece", "Kind to a knife's edge", "Oiled and ready to use"],
            Specifications = [("Material", "Olive wood"), ("Size", "42 × 20 × 2 cm"), ("Care", "By hand, oil it now and then")],
            Reviews =
            [
                (5, "Too pretty to cut on. I cut on it every day anyway."),
                (5, "Arrived oiled and wrapped in paper. Lovely touch."),
                (4, "Heavier than it looks, which I ended up liking.")
            ]
        },
        new("Linen tea towels", kitchen, 24, "Three washed linen towels that dry a glass without leaving a trace.")
        {
            Stock = 66,
            Description = ["Linen drinks more water than cotton and dries in half the time. Wash them at 60 °C and never iron them."],
            Highlights = ["Leaves no lint on glass", "Softer with every wash"],
            Specifications = [("Material", "100% linen"), ("Pieces", "3"), ("Size", "50 × 70 cm")],
            Reviews =
            [
                (5, "No more fluff on the wine glasses."),
                (4, "Stiff at first. After three washes they are perfect."),
                (5, "The green is exactly the green in the picture.")
            ]
        },
        new("Pour-over coffee set", kitchen, 54, "A glass carafe, a steel filter and a slow, clean cup of coffee.")
        {
            PreviousPrice = 65, Stock = 17,
            Description = ["Pour slowly, wait three minutes, and taste what was in the beans. The oak collar keeps your fingers off the hot glass."],
            Highlights = ["No paper filters to buy", "Makes four cups at once"],
            Specifications = [("Material", "Borosilicate glass, steel, oak"), ("Capacity", "800 ml"), ("Filter", "Steel, washable")],
            Reviews =
            [
                (5, "Replaced a machine four times the price."),
                (5, "The steel filter rinses clean in seconds."),
                (4, "A little fine coffee gets through. I don't mind it.")
            ]
        },
        new("Cast iron skillet", kitchen, 58, "Seasoned with oil, ready for eggs on Sunday and steak on Monday.")
        {
            Stock = 29,
            Description = ["We season it three times with flaxseed oil, so you can cook in it the day it comes. Rinse, dry, a drop of oil, done."],
            Highlights = ["Goes from the stove to the oven", "Gets less sticky the more you cook"],
            Specifications = [("Material", "Cast iron"), ("Diameter", "26 cm"), ("Weight", "2.4 kg")],
            Reviews =
            [
                (5, "Best crust I have ever had on a potato."),
                (4, "It is heavy. That is the point, but it is heavy."),
                (5, "Eggs slide right off after a month of use.")
            ]
        },
        new("Brushed dome pendant", lighting, 96, "A brushed metal shade that throws a warm, wide pool of light over a table.")
        {
            Stock = 9, IsFeatured = true,
            Description = ["The inside of the shade is painted white, which turns one small bulb into a wide, soft circle.", "Hang it 60 to 70 cm above the table."],
            Highlights = ["Dims with any wall dimmer", "Two metres of cable, cut to length", "Ceiling cup included"],
            Specifications = [("Material", "Brushed aluminium"), ("Diameter", "28 cm"), ("Bulb", "E27, up to 40 W"), ("Cable", "2 m")],
            Reviews =
            [
                (5, "Three over our table, and dinner takes an hour longer now."),
                (4, "Lovely light. The ceiling cup is a bit fiddly to fit."),
                (5, "Looks much more expensive than it was.")
            ]
        },
        new("Tripod table lamp", lighting, 79, "Oak legs, a linen shade and a light that is easy on the eyes.")
        {
            PreviousPrice = 95, Stock = 11, IsFeatured = true,
            Description = ["Touch the fitting once, twice or three times for reading, talking or falling asleep."],
            Highlights = ["Three levels of light with a touch", "Solid oak legs"],
            Specifications = [("Material", "Oak and linen"), ("Height", "52 cm"), ("Bulb", "E27, included")],
            Reviews =
            [
                (5, "The lowest level is perfect beside a cradle."),
                (5, "Took two minutes to put together, no tools."),
                (4, "The cable could be half a metre longer.")
            ]
        },
        new("Reading floor lamp", lighting, 129, "A steel lamp whose head turns to wherever you sit with a book.")
        {
            Stock = 5,
            Description = ["A heavy base keeps it standing where children and dogs run."],
            Highlights = ["The head turns all the way round", "A foot switch, so nobody has to get up"],
            Specifications = [("Material", "Steel"), ("Height", "146 cm"), ("Bulb", "E27, up to 60 W")],
            Reviews =
            [
                (5, "My reading corner finally is one."),
                (4, "Very solid. The gray is warmer than I expected."),
                (5, "The foot switch is a small stroke of genius.")
            ]
        },
        new("Matte pendant light", lighting, 72, "A plain metal shade for over the sink, the desk or the hall.")
        {
            Stock = 16,
            Description = ["The lamp for the places nobody photographs: the sink, the hall, the corner where you sort the post."],
            Highlights = ["Easy to wipe clean", "Bright enough to work under"],
            Specifications = [("Material", "Steel"), ("Diameter", "24 cm"), ("Bulb", "E27, up to 40 W")],
            Reviews =
            [
                (4, "Simple and good. It does what it should."),
                (5, "Two of them in our hall, and it looks planned now."),
                (4, "Slightly greener than on my screen.")
            ]
        },
        new("Paper globe lamp", lighting, 39, "A light as soft as the moon, folded flat until you hang it.")
        {
            Stock = 48,
            Description = ["Rice paper scatters the light in every direction, so a room has no hard shadows. Use an LED bulb, which stays cool."],
            Highlights = ["Weighs less than an apple", "Arrives flat, opens in a minute"],
            Specifications = [("Material", "Rice paper, bamboo"), ("Diameter", "50 cm"), ("Bulb", "E27, LED only")],
            Reviews =
            [
                (5, "The biggest change to our bedroom for the smallest price."),
                (4, "Delicate to unfold, so take your time."),
                (5, "Guests think it came from a design shop.")
            ]
        },
        new("Brass wall light", lighting, 84, "A small brass arm with an opal glass ball, for beside a bed or a mirror.")
        {
            Stock = 15,
            Description = ["Unlacquered brass turns from gold to honey over the years. Polish it if you'd rather it didn't."],
            Highlights = ["Safe in a bathroom", "The brass darkens with age"],
            Specifications = [("Material", "Brass, opal glass"), ("Depth", "18 cm"), ("Bulb", "G9, included"), ("Protection", "IP44")],
            Reviews =
            [
                (5, "Flattering light, which is all a mirror needs."),
                (5, "The electrician asked where we got them."),
                (4, "Check the size of your wall box first.")
            ]
        },
        new("Cordless table lamp", lighting, 69, "Charge it by day, and take the light to the table, the balcony or the tent.")
        {
            PreviousPrice = 85, Stock = 37, IsFeatured = true,
            Description = ["No cable to hide and no socket to find. Press it for warm, warmer or candlelight."],
            Highlights = ["Twelve hours on one charge", "Shrugs off a little rain"],
            Specifications = [("Material", "Aluminium"), ("Height", "26 cm"), ("Charging", "USB-C, 3 hours"), ("Protection", "IP54")],
            Reviews =
            [
                (5, "It has been to the garden, the bath and a camping trip."),
                (4, "Eleven hours, not twelve. Still impressive."),
                (5, "Restaurant feeling on our tiny balcony.")
            ]
        },
        new("Leather day backpack", bags, 104, "Soft full-grain leather with a padded pocket for a 14-inch laptop.")
        {
            PreviousPrice = 130, Stock = 3, IsFeatured = true,
            Description = ["Tanned with bark instead of chrome, so it smells like leather and softens in a month.", "The zippers are brass and can be replaced."],
            Highlights = ["Padded sleeve for a 14-inch laptop", "Pocket at the back for a phone or a passport", "Ages well: the leather darkens as you use it"],
            Specifications = [("Material", "Full-grain leather"), ("Capacity", "16 litres"), ("Size", "40 × 30 × 13 cm"), ("Weight", "1.1 kg")],
            Reviews =
            [
                (5, "Carried it every day for four months, and it only got better."),
                (5, "Someone asks about it once a week."),
                (4, "Stiff at first. Give it two weeks.")
            ]
        },
        new("Waxed canvas backpack", bags, 115, "Waxed canvas and leather that shrug off rain, with room for a weekend.")
        {
            Stock = 7,
            Description = ["Canvas soaked in wax is what sailors wore before plastic. It creases, it marks, and it keeps your things dry."],
            Highlights = ["Keeps the rain out", "Two side pockets for bottles", "Wax it again and it's new"],
            Specifications = [("Material", "Waxed canvas, leather"), ("Capacity", "22 litres"), ("Weight", "1.3 kg")],
            Reviews =
            [
                (5, "An hour in the rain, and my laptop was bone dry."),
                (5, "It looks better now than when it arrived."),
                (4, "Smells of wax for a week. Then it doesn't.")
            ]
        },
        new("City backpack", bags, 68, "A light black backpack for the commute, with a pocket for everything small.")
        {
            Stock = 27,
            Description = ["Seven pockets inside, none outside that a hand could reach on a crowded train."],
            Highlights = ["Made from 28 plastic bottles", "Opens flat at airport security"],
            Specifications = [("Material", "Recycled polyester"), ("Capacity", "18 litres"), ("Weight", "0.7 kg")],
            Reviews =
            [
                (4, "Light and clever. The black collects cat hair."),
                (5, "The pocket for cables changed my mornings."),
                (4, "Room for a laptop and lunch, not for gym shoes.")
            ]
        },
        new("Market tote", bags, 22, "Folds flat, carries fifteen kilos and stands up while you fill it.")
        {
            Stock = 80,
            Description = ["The last shopping bag you buy. It has a flat bottom, so the eggs stay on top."],
            Highlights = ["Stands up by itself", "Wipes clean inside"],
            Specifications = [("Material", "Jute, cotton"), ("Carries", "15 kg"), ("Size", "42 × 33 × 19 cm")],
            Reviews =
            [
                (5, "Four years of Saturdays and not one broken seam."),
                (4, "Jute loses a few hairs in the beginning."),
                (5, "Stands in the car without falling over. Finally.")
            ]
        },
        new("Leather crossbody", bags, 74, "Phone, keys, wallet and nothing else, on a strap that stays put.")
        {
            Stock = 19,
            Description = ["Small on purpose. It holds what you need for an evening and keeps both hands free."],
            Highlights = ["Closes with a hidden magnet", "The strap adjusts from 90 to 130 cm"],
            Specifications = [("Material", "Vegetable-tanned leather"), ("Size", "21 × 15 × 5 cm"), ("Weight", "0.4 kg")],
            Reviews =
            [
                (5, "I sold two bigger bags after this one."),
                (5, "The magnet is strong but doesn't bother my cards."),
                (4, "A large phone fits, just.")
            ]
        },
        new("Weekend duffel", bags, 98, "Two nights' clothes in a cotton canvas bag that fits over your head on a plane.")
        {
            PreviousPrice = 120, Stock = 12,
            Description = ["The shoe pocket opens from the end and has air holes. Your shirts will thank it."],
            Highlights = ["Cabin size on every airline", "A separate pocket for shoes"],
            Specifications = [("Material", "Cotton canvas, leather"), ("Capacity", "34 litres"), ("Size", "50 × 28 × 24 cm")],
            Reviews =
            [
                (5, "Three trips, and the zipper runs like the first day."),
                (4, "Sand shows dirt, but it wipes off."),
                (5, "It fits under the seat if you don't overpack.")
            ]
        },
        new("Canvas wash bag", bags, 29, "A wash bag that opens wide, stands by the sink and hangs from a hook.")
        {
            Stock = 44,
            Description = ["The lining is one piece without seams, so what leaks stays in, and rinses out."],
            Highlights = ["Waterproof inside", "Room for full-size bottles"],
            Specifications = [("Material", "Waxed canvas"), ("Size", "24 × 13 × 12 cm")],
            Reviews =
            [
                (5, "A shampoo bottle leaked, and nothing outside knew."),
                (4, "Bigger than I expected, in a good way."),
                (5, "A present for my brother. He uses it, which says a lot.")
            ]
        },
        new("Potted aloe", decor, 28, "A living aloe that asks for light, a little water and nothing else.")
        {
            Stock = 40, IsFeatured = true,
            Description = ["We grow it for a year before it travels, so it arrives strong. If it doesn't arrive well, we send another."],
            Highlights = ["Water it every two weeks", "Arrives potted, 25 cm tall"],
            Specifications = [("Height", "25 cm"), ("Pot", "Ceramic, 12 cm"), ("Light", "Bright, not direct")],
            Reviews =
            [
                (5, "I kill everything. This one has a baby aloe now."),
                (4, "Well packed. Two leaves were bent, and they recovered."),
                (5, "The pot is as nice as the plant.")
            ]
        },
        new("Stone vase", decor, 58, "A full, matte vase that holds a branch as well as it stands alone.")
        {
            Stock = 6, IsFeatured = true,
            Description = ["Sand mixed into the clay gives it the surface of a stone from the sea."],
            Highlights = ["Watertight, so it takes fresh flowers", "Matte finish that hides fingerprints"],
            Specifications = [("Material", "Ceramic"), ("Height", "31 cm"), ("Opening", "9 cm")],
            Reviews =
            [
                (5, "One branch in it and the room is finished."),
                (5, "Heavy, so the cat can't tip it."),
                (4, "The neck is narrow. Think branches, not bouquets.")
            ]
        },
        new("Amber candle", decor, 26, "Soy wax with cedar and orange peel, forty hours in a glass you keep.")
        {
            Stock = 55,
            Description = ["Let it burn until the whole top is liquid the first time, and it will burn evenly to the end. Then the glass is yours."],
            Highlights = ["Burns for forty hours", "Cedar, orange peel and a little smoke"],
            Specifications = [("Wax", "Soy"), ("Burning time", "40 hours"), ("Weight", "220 g")],
            Reviews =
            [
                (5, "Smells like a cabin, not like a perfume shop."),
                (4, "Subtle. If you like strong candles, take two."),
                (5, "I drink water from the old ones.")
            ]
        },
        new("Cactus in terracotta", decor, 19, "Small, blue and hard to kill.")
        {
            Stock = 34,
            Description = ["The plant for people who travel. Forget it for six weeks and it won't hold it against you."],
            Highlights = ["Water it once a month", "Happy in full sun"],
            Specifications = [("Height", "14 cm"), ("Pot", "Terracotta, 8 cm")],
            Reviews =
            [
                (5, "Flowered in June. I nearly cried."),
                (4, "Tiny! Read the size."),
                (5, "Three on the windowsill, and no complaints from any of them.")
            ]
        },
        new("Walnut bud vases", decor, 44, "Two turned walnut vases with a glass tube inside for water.")
        {
            Stock = 12,
            Description = ["They begin as the ends of table legs. A single flower from the roadside is enough."],
            Highlights = ["Takes fresh flowers, thanks to the glass inside", "Turned from offcuts of a furniture maker"],
            Specifications = [("Material", "Walnut, glass"), ("Pieces", "2"), ("Height", "14 and 19 cm")],
            Reviews =
            [
                (5, "One daisy each, and the table is set."),
                (5, "The wood feels like silk."),
                (4, "Slim, so mind your elbows.")
            ]
        },
        new("Wool throw", decor, 89, "A heavy, soft throw for the sofa and for whoever gets there first.")
        {
            PreviousPrice = 110, Stock = 21, IsFeatured = true,
            Description = ["Woven in a mill that has made blankets since 1890 and still washes them in soft river water."],
            Highlights = ["Pure new wool", "Airs clean, so it rarely needs a wash"],
            Specifications = [("Material", "100% wool"), ("Size", "130 × 180 cm"), ("Weight", "1.1 kg"), ("Made in", "Ireland")],
            Reviews =
            [
                (5, "We own one sofa and now need two throws."),
                (5, "Warm without being heavy on you."),
                (4, "A little scratchy on bare arms in the first week.")
            ]
        },
        new("Linen cushion", decor, 36, "Washed linen over a feather cushion that keeps its shape.")
        {
            Stock = 52,
            Description = ["One slap in the middle and it looks like the picture again."],
            Highlights = ["The cover comes off and goes in the wash", "Filled with feathers, not foam"],
            Specifications = [("Material", "Linen, feathers"), ("Size", "50 × 50 cm")],
            Reviews =
            [
                (5, "The color brings our gray sofa to life."),
                (4, "Plump! One is enough on a chair."),
                (5, "Washed it twice, and it still looks new.")
            ]
        },
        new("Round oak mirror", decor, 125, "Sixty centimetres of clear glass in a slim oak ring.")
        {
            PreviousPrice = 155, Stock = 8,
            Description = ["The frame is steamed and bent from a single strip of oak, so it has only one joint. Try to find it."],
            Highlights = ["Hangs on one screw", "The oak is oiled, not varnished"],
            Specifications = [("Material", "Oak, glass"), ("Diameter", "60 cm"), ("Weight", "4.2 kg")],
            Reviews =
            [
                (5, "It makes our hall twice as big."),
                (5, "One screw, one minute, straight."),
                (4, "The box is enormous. The mirror is fine.")
            ]
        },
        new("Woven basket", decor, 45, "Blankets, toys or firewood: it swallows them all and looks tidy.")
        {
            Stock = 26,
            Description = ["Seagrass is tougher than straw and smells faintly of hay for the first days."],
            Highlights = ["Holds its shape when it's empty", "Woven by hand"],
            Specifications = [("Material", "Seagrass"), ("Size", "40 × 38 cm"), ("Carries", "20 kg")],
            Reviews =
            [
                (5, "All the toys disappear in ten seconds."),
                (4, "Smells of hay for a week, which I liked."),
                (5, "Strong handles. I carry firewood in it.")
            ]
        },
        new("Oak wall clock", desk, 52, "A silent movement behind an oak face, readable from across the room.")
        {
            Stock = 22,
            Description = ["The hands glide instead of jumping, so the only thing you hear is the room."],
            Highlights = ["No ticking", "Runs a year on one battery"],
            Specifications = [("Material", "Oak veneer"), ("Diameter", "30 cm"), ("Battery", "1 × AA")],
            Reviews =
            [
                (5, "Silent. Really silent."),
                (4, "I'd like one more size, a bigger one."),
                (5, "It hangs in the nursery, where it matters.")
            ]
        },
        new("Station wall clock", desk, 46, "Big numbers, a black rim and a thin red second hand.")
        {
            Stock = 19,
            Description = ["The clock from the platform, without the train you missed."],
            Highlights = ["Readable from ten metres", "Glass front, steel rim"],
            Specifications = [("Material", "Steel, glass"), ("Diameter", "32 cm"), ("Battery", "1 × AA")],
            Reviews =
            [
                (5, "Nobody in this house can say they didn't see the time."),
                (4, "You hear it a little at night."),
                (5, "The red hand makes it.")
            ]
        },
        new("Twin-bell alarm clock", desk, 38, "Loud enough for the heaviest sleeper, and handsome the rest of the day.")
        {
            Stock = 24,
            Description = ["Put it across the room. By the time you have turned it off, you are up."],
            Highlights = ["No phone in the bedroom", "A light at the back for the night"],
            Specifications = [("Material", "Steel"), ("Height", "17 cm"), ("Battery", "1 × AA")],
            Reviews =
            [
                (4, "My teenager gets up. Enough said."),
                (3, "Handsome, but it ticks. Not for light sleepers."),
                (5, "The phone sleeps in the kitchen now, and so I sleep.")
            ]
        },
        new("Insulated bottle", desk, 36, "Cold for a day, hot for twelve hours, and it never sweats on the desk.")
        {
            Stock = 64,
            Description = ["Two walls of steel with nothing between them. Ice from the morning is still ice in the evening."],
            Highlights = ["Cold for 24 hours, hot for 12", "Fits a car's cup holder", "No plastic touches the water"],
            Specifications = [("Material", "Stainless steel"), ("Capacity", "500 ml"), ("Weight", "310 g")],
            Reviews =
            [
                (5, "Forgot it in a hot car. The water was still cold."),
                (5, "Dropped it twice. It has a dent and a story."),
                (4, "The cap squeaks a little when it's new.")
            ]
        },
        new("Dotted sketchbook", desk, 16, "A hundred dotted pages that lie flat, bound with a black wire.")
        {
            Stock = 0,
            Description = ["Dots guide a line and disappear in a drawing. The paper takes ink, pencil and a careful watercolor."],
            Highlights = ["Lies flat on both sides", "Ink doesn't show through"],
            Specifications = [("Pages", "100"), ("Size", "A5"), ("Paper", "120 g, recycled")],
            Reviews =
            [
                (5, "My sixth. That's the review."),
                (4, "Great paper. I'd pay more for a pen loop."),
                (5, "Fountain pen, no bleeding at all.")
            ]
        },
        new("Brass pen", desk, 32, "A solid brass pen with a weight that slows your handwriting down.")
        {
            Stock = 41,
            Description = ["It comes shining and turns dark where you hold it. After a year, no other pen looks like yours."],
            Highlights = ["Takes any standard refill", "Hexagonal, so it doesn't roll away"],
            Specifications = [("Material", "Solid brass"), ("Length", "13.5 cm"), ("Weight", "38 g")],
            Reviews =
            [
                (5, "People steal pens. Nobody dares with this one."),
                (5, "The weight is perfect."),
                (4, "Smells of brass on your fingers in the first days.")
            ]
        },
        new("Wool desk mat", desk, 49, "Thick felt that warms your wrists and quiets the keyboard.")
        {
            Stock = 33, IsFeatured = true,
            Description = ["Felt takes the echo out of a desk. Your colleagues on the call will notice before you do."],
            Highlights = ["Cork underneath, so it doesn't slide", "A mouse runs on it without a pad"],
            Specifications = [("Material", "Merino wool felt, cork"), ("Size", "80 × 30 cm"), ("Thickness", "4 mm")],
            Reviews =
            [
                (5, "My desk stopped being cold."),
                (4, "A lint roller helps in the first week."),
                (5, "The keyboard sounds like it costs twice as much.")
            ]
        }
    ];
}
