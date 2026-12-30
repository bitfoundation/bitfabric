# Products

## Purpose

The product catalog: categories and the products in them. A project has one of two modules on it. With the Admin module, the people who run the business manage the catalog on the Categories and Products pages and follow it on the Dashboard. With the Sales module, shoppers browse it on the store's home page and each product's page, signed in or not, and say what they think of it. The catalog is a sample shop of things for the home. A project reshapes it, its pages and this spec to its own business.

## Requirements

- **A product** has a name, up to 64 characters and unique, a category and a price. It may also have a price it had before, a summary of up to 160 characters, a description in rich text up to 4096 characters, several pictures with an alt text each, highlights, specifications (a name and a value each), how many are in stock, the days its delivery takes, the days to return it and the months of its warranty. It is published or not, and featured or not. It also has a short number (`ShortId`). A category has a name, unique too, and a color the charts use.
- **A price stays in its own currency.** Each product keeps its currency's ISO code and symbol, USD and $ when empty. The viewer's language decides the digits, the separators and where the symbol goes, never the currency.
  - Acceptance: 12,345 USD reads `12.345,00` with `$` and no `€` in German, a product with only `CHF` shows CHF, and 19.99 keeps its cents in Arabic and in Persian.
- **A sample catalog to start from**: 40 things for the home in 5 categories, numbered from 10001, each with highlights, specifications, stock, ratings and reviews. A few reviews wait for an admin. The products have no picture until someone uploads one.
<!--#if (multitenant == true)-->
- **Each tenant has its own catalog** (`tenants.md`), and names are unique within the tenant. Willow Home, the default tenant, has the catalog above, and Summit Outdoor has one of its own: 20 things for the outdoors in 4 categories, numbered from 10041. A new tenant starts with an empty one.
  - Acceptance: Summit's people see Summit's products and none of Willow's, and the other way round.
<!--#endif-->
- **Ratings and reviews.** A rating is 1 to 5 stars, one for each shopper and product. A review is a rating with up to 1000 characters under its author's name, one for each user and product, and shows in the store only once an admin approved it. A product's average and counts are of all its ratings, with a review or without.
  - Both are in their author's data export and are deleted with the account (`profile-and-privacy.md`).
<!--#if (module == "Admin")-->
- **The Admin panel** group of the menu holds the Dashboard (`Dashboard_View`) and the Categories and Products pages (`ProductCatalog_Manage`), each shown to whoever has its feature. Both features are in the `members` group everyone who signs up joins (`users-and-groups.md`), and the pages need a privileged session (`sessions.md`).
<!--#if (multitenant == true)-->
  - They also need a tenant selected.
<!--#endif-->
- **The Categories page** lists the categories with their color and how many products each has, adds and edits them in a dialog, with a preset color or any other, and deletes them after confirmation.
  - Acceptance: deleting a category that still has products is refused with a message saying why, and the database refuses it too, so its products never go with it. A name typed in the dialog stays when the admin clicks outside it or presses back. After an edit the list shows the real product count.
- **The Products page** lists the products by name with their category and price, sorts and filters by column, and deletes a product after confirmation.
<!--#if (database == "PostgreSQL" || database == "SqlServer")-->
  - Its search box finds products by meaning (`search.md`).
<!--#else-->
  - Its search box finds products whose name holds the words.
<!--#endif-->
- **The product form** (`/pages/add-product`) adds or edits everything a product has, in cards: its pictures, basics, price and stock, delivery and returns, highlights, specifications, how it shows in the store, and its description. The server strips unsafe markup from the description before saving it.
  - Published puts it in the store, and one that isn't is only in the admin panel. Featured puts it among the few the store's home page opens with.
  - A saved change reaches the store within 5 minutes. Invalidate cache, on the form of a product that is saved already, sends it there at once.
  - Acceptance: an over-long name or description shows a message naming the limit, rather than Save doing nothing. A product that fails to load shows "This product could not be loaded." with Try again, never a form whose every save fails. A save from a form opened before the product changed is refused.
- **The pictures** are images of at least 512×512 pixels and up to 10 MB each, picked or dropped several at once; one picked alone can be cropped first. Each uploads as it's picked, and becomes the product's when the form is saved. The first is the main one, which the lists show, and the admin puts another first, writes their alt texts and removes them. They are stored as WebP without their location and camera data, in three files: at most 512×512 for the lists, at most 2048×2048 for the home page's featured products and the product's page, and as it was uploaded, which no page shows and which other sizes or formats can be made from later.
  - Acceptance: a picture added, moved or removed and not saved changes nothing in the store. A replaced one never shows under the new one's address. A save naming a picture nobody uploaded, or another product's, is refused.
  - A picture no product has is deleted by an hourly job once a day has passed since its upload: one of a form never saved, one a form removed, and those of a deleted product.
<!--#if (signalR == true)-->
  - With a chat model configured (`AI:OpenAI:ChatApiKey`), an AI checks each picture: a clear photo of something a shop sells is accepted, and the AI writes its alt text; a screenshot, a selfie, a view or a blurred picture is refused, with a message saying what to upload. Its instructions are a system prompt (`ai-chat.md`).
<!--#endif-->
- **The product's reviews** are under its form, by those waiting, approved and rejected, newest first. The admin approves or rejects a waiting one and can change their mind later. The form says how many wait. The decision is in the activity log (`audit-log.md`).
  - Acceptance: an approved review shows in the store within 5 minutes, and a rejected one leaves it.
- **The Dashboard** shows KPIs, each with its icon on a neutral tile in the primary color as Home's features have it, revenue by month, products per category, the most loved products, the reviews, top products and recent orders. Products per category, the most loved products and the reviews come from the database; the other figures are sample data, and the page says so. In edit mode the user reorders, resizes and hides widgets, and the layout is kept on the device.
  - The most loved products are the five best rated, where a few ratings weigh less than many; one opens its form. The reviews card gives the average rating, how many ratings and reviews there are and how many reviews wait, then the latest ones, those that wait first; one opens its product's form.
<!--#if (signalR == true)-->
  - Products per category updates live as anyone adds, changes or deletes a product or a category, and the reviews as an admin approves or rejects one.
<!--#endif-->
  - Acceptance: with no products it says "No products yet" and asks for a category and its products (`/pages/dashboard?data=empty`); while loading it shows the chart's placeholder (`/pages/dashboard?data=loading`).
<!--#endif-->
<!--#if (module == "Sales")-->
- **The store shows published products only**: its lists, a product's page, the categories' counts and `products.xml`.
- **The store's home page** (`/pages/home`) opens with what the store sells: its title, a search box and Shop now beside five products, the featured ones first and the newest in the places left. Then come the store's promises (delivery, returns and support), the categories that hold products, each with a picture of one of them, and every product as a card, twelve more as the shopper scrolls. A card shows the product's picture, name, rating and price, with the price before and the discount when it has one, and opens its page.
  - The products are sorted newest first, by lowest or highest price, or by best rated, with those nobody rated last.
  - Acceptance: a category shows only its products and how many it holds. A search by words shows the products whose name or category holds them, in the whole store, and Clear search brings back the rest. When the products fail to load, the page says so and offers Try again; an empty catalog says "No products to show right now." instead, and a search that finds nothing says so.
  - The category, the search and the order are in the address, `/?category=<category id>&q=<text>&sort=<order>`, so a link opens the store at them, prerendered and scrolled to the products; a product's page links to its category this way. A category and a search are each a step for Back, which leaves the shopper where they were, and an order isn't. An old link to a category the store no longer has shows every product. The cache keeps a page for each address.
<!--#if ((database == "PostgreSQL" || database == "SqlServer") && signalR == true)-->
  - The search box opens the AI chat with what was typed, since the assistant finds products by what they are for. Where the visitor may not use the chat, it searches by words.
<!--#endif-->
  - The categories and Shop now work while the app is still starting.
<!--#if (signalR == true)-->
  - Ask Ava, by the assistant's name (`ai-chat.md`), beside the search box and under a search that finds nothing, opens the AI chat and asks it what the box holds; with nothing in the box it only opens the chat, on its suggestions, and nothing is asked in the shopper's name.
<!--#endif-->
- **A product's page** (`/product/<short number>`, `/pages/product`) shows what the store has of the product: a breadcrumb through its category, its pictures, name, rating, price with its discount, stock, summary, highlights, delivery, returns and warranty, then the description, the specifications with its category and item number, and the reviews. Up to ten more from its category, the nearest by number, and up to ten similar products follow; a row that can't be loaded is left out. An unknown number, or a product that isn't published, shows the not-found page. A product that fails to load says so and offers Try again.
  - The breadcrumb leads home and to the home page showing only the product's category.
  - The pictures show one at a time, changed with a swipe or the thumbnails under them, and a press opens one over the whole screen, where Next, Previous, the arrow keys and a swipe go through the rest.
  - In stock says so, and the last five say how many are left; none left says it's out of stock.
  - The name shows once at a time: the bar at the top has no title while the name heads the page, and shows it once the name scrolls under the bar, beside the logo on a phone and between the logo and the sections on a wider screen. The title under the bar, which scrolls away with the page, stays hidden meanwhile.
<!--#if (signalR == true)-->
  - The same button opens the AI chat with a question about the product.
<!--#endif-->
  - Acceptance: the page shows the server's name, price, category and pictures, and leaves out what the product doesn't say; on a phone and a desktop the bar at the top shows no product name until the name has scrolled away, then shows it; a similar product opens its own page.
- **Rating a product takes one press on its page, signed in or not.** The device keeps a random id, so rating again from it changes the stars instead of counting twice, and what someone rated before signing in becomes theirs once they rate or review that product signed in. The server limits how often one address rates.
  - Acceptance: a shopper who isn't signed in rates a product, and the page's average and counts have it at once; rating it again, in the same visit too, changes the stars and leaves the count as it was. With the arrow keys, the star the shopper stops at counts.
- **Writing a review** asks a shopper who isn't signed in to sign in, in a dialog, then takes their stars and words and says the store looks at it first. Another review of the same product takes the place of theirs and waits again. Its stars count at once, and Cancel keeps the words for the next time the form opens.
  - Acceptance: a signed-out shopper presses Write a review, signs in with the code in the dialog, and sends it; the store doesn't show it. Signing in from the header by the email's link brings them back to the product page (`sign-in.md`).
- **Search engines and shared links**: a product's page carries its name, its summary or else its description, and its picture, and a schema.org Product with its price, currency, stock and, once it has one, its rating. `products.xml`, listed in `sitemap_index.xml`, has every product's page in every language. The home page's title is the store's name, and its description the sentence the store opens with.
<!--#if (multitenant == true)-->
- **The store follows the address.** A shopper who isn't signed in sees the store of the address they opened, by its domain or sub domain, or else the default tenant's (`tenants.md`).
<!--#endif-->
<!--#endif-->

## Decisions

- **A price is never converted by language.** Formatting it with the viewer's own currency symbol would re-denominate the price, not translate it. The symbol is stored beside the ISO code, so no table of currency symbols lives in code.
- **A product tells its own story.** It holds everything its page in the store shows: several pictures with one main one, a summary, highlights, specifications, stock, delivery, returns and warranty. What a product doesn't say is left out of its page, never filled with a sample.
- **Anyone can rate a product, and a review needs a signed-in shopper.** A rating takes one press, so signing in would cost most of them; a review carries a name, and shows only once the people who run the store approve it, in a Sales project too.
- **The sample catalog's prices run from about $12 to $140**: at them a shopper puts several things in one order, once there is a cart.
- **Averages and counts are read with the product, never kept on it.** A database that moves a row's version with every write to it would refuse the save of an admin who has the form open each time someone rates the product.
- **A picture has an id of its own, and the product's rows name the pictures it has.** A form can upload before it is saved, and no browser, CDN or app shows an old picture under a new one's address.
- **Highlights and specifications are JSON in one column each**: they are only ever read with their product, and it works the same on every database.
- **A review sent again is a new one.** An admin who approves the text they read never approves another one sent since.
- **A review without a name says "A shopper"**, never its author's email.
- **A change reaches the store's cached pages within 5 minutes, in one batch.** A job purges what changed since its last run, every product with a new rating, review or detail, in as few requests to the CDN as it takes, instead of one for each save: ratings come at any rate, and the CDN limits the requests. Invalidate cache on the product shows its change at once.
  - What is to be purged is saved with the change itself, so no change is lost between the two, and a request the CDN refuses is sent again by the next run.
  - A category's new name reaches the pages of its products the same way. They don't show its color, so a new one clears only what lists the category.
  - A product's page shows other products too, so any change but a rating or a review clears every product's page. The stars beside other products may be a day old.
- **The newest products, the featured ones and each category's picture have an index each**, by tenant where there are several, so a big catalog opens as fast as a small one. The other orders have none: fewer shoppers pick them, and every save of a product keeps each index up.
- **A public list gives at most 100 products at a time, each with all of its pictures**, in the order the store set.
- **A category with products can't be deleted, by the api and by the database**, so a delete that races a new product still can't take products along.
- **What the store typed keeps its digits.** A product's or category's name and a product's description show the digits they were typed in, in every language, so a Ridge 45 pack stays 45 on a Persian page, while prices, counts and dates take the language's own digits. They carry the `app-latin-digits` class wherever they are shown.
<!--#if (module == "Admin")-->
- **The product form uses the whole width of a desktop screen**, with its fields in cards side by side, rather than one narrow column. On a phone the cards follow one another.
- **Every save of the form moves the product's version**, even when only its pictures changed, so a form opened before it can't save over them.
- **The dashboard's other figures are samples until the app has real ones.** Products per category shows how a widget loads its own.
<!--#if (signalR == true && multitenant == true)-->
- **A live dashboard update reaches only the tenant's own sessions**: the group of every signed-in client spans every tenant.
<!--#endif-->
<!--#endif-->
<!--#if (module == "Sales")-->
- **A product's address uses its short number**, a friendlier address than its id.
- **A shared product always has a picture.** Several link previews draw a broken image rather than fall back, so a product without one shares the placeholder.
- **There is no Buy button for now.** A cart, orders and payment are a feature of their own; until then the page is there to show the product well.
- **The header's title takes the name with a CSS scroll-driven animation, with no script** (`app-page-title` in `app.scss`): it follows the scroll on the compositor and costs no package, and any page that shows its title large in itself can do the same.
- **Similar products are a random pick from the whole catalog.** OData's stable ordering is off on that list: it would sort it by id ahead of the random order, and show the same products as the category's.
- **The home page shows what the server has**: its products and the categories that hold one. The store's promises are the only fixed content, sample texts a project rewrites for its business.
- **Shoppers get the categories from the products' api**, anonymous and cached like the products: the Categories api is for the people who run the store and asks for their permission.
- **Nothing on the home page plays by itself**: the featured products stand still, all five in sight.
- **The home page's products load as the shopper scrolls, never behind a button**: browsing the store takes no click between one product and the next.
- **An address with a category, a search or an order names the whole store as its canonical page**, so search engines index the home page once rather than once for each of them.
- **The store is pre-rendered.** It is found through its product pages, so search engines, link previews and a shopper on a slow phone get each page's HTML at once: `PrerenderEnabled` ships `true`, in Development too.
<!--#if (cloudflare == true)-->
- **Cloudflare's edge keeps the store's pages and its products' api** wherever it is deployed (`EnableCdnEdgeCaching`), so a pre-render costs the server once per page and language rather than once per visit. `appsettings.Development.json` turns it off, as no CDN sits in front of a local run.
<!--#endif-->
<!--#endif-->

<!--#if (module == "Sales")-->
## Open questions

- A Sales project has no page or api that adds or edits products, and gets none: its catalog is the sample until the project adds one, and a review there waits until the project adds a way to approve it.
- Similar products are a random pick of the others, until the business says what similar means.
- `products.xml` holds at most 50,000 addresses, one per product and language, and leaves the rest out; a larger catalog needs it split into several files.
<!--#endif-->
<!--#if (module == "Admin" && database != "PostgreSQL" && database != "SqlServer")-->
- Without a database sequence, a new product's short number is one more than the highest, so of two products added at the same moment the second is refused and has to be saved again. A sequence is recommended.
<!--#endif-->
