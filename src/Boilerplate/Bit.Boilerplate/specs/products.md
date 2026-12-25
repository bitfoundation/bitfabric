# Products

## Purpose

The product catalog: categories and the products in them. A project has one of two modules on it. With the Admin module, the people who run the business manage the catalog on the Categories and Products pages and follow it on the Dashboard. With the Sales module, shoppers browse it on the store's home page and each product's page, signed in or not. The catalog is a sample of cars, with car makers as the categories and their models as the products. A project reshapes it, its pages and this spec to its own business.

## Requirements

- **A product** has a name, up to 64 characters and unique, a category, a price, a description in rich text up to 4096 characters, and one picture with its alt text. It also has a short number (`ShortId`). A category has a name, unique too, and a color the charts use.
- **A price stays in its own currency.** Each product keeps its currency's ISO code and symbol, USD and $ when empty. The viewer's language decides the digits, the separators and where the symbol goes, never the currency.
  - Acceptance: 12,345 USD reads `12.345,00` with `$` and no `€` in German, a product with only `CHF` shows CHF, and 19.99 keeps its cents in Arabic.
- **A sample catalog to start from**: Ford, Nissan, Benz, BMW and Tesla, with 50 car models numbered from 10000.
<!--#if (multitenant == true)-->
- **Each tenant has its own catalog** (`tenants.md`), and names are unique within the tenant. The sample catalog belongs to the default tenant, `store`; a new tenant starts with an empty one.
<!--#endif-->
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
- **The product form** adds or edits a product. The server strips unsafe markup from the description before saving it.
  - Acceptance: an over-long name or description shows a message naming the limit, rather than Save doing nothing. A product that fails to load shows "This product could not be loaded." with Try again, never a form whose every save fails. A save from a form opened before the product changed is refused.
- **The picture** is an image of at least 512×512 pixels and up to 10 MB, which the admin can crop first. It is stored as WebP without its camera data. On a new product it is uploaded before the product is saved, and ends up on it.
  - Acceptance: a replaced or removed picture is purged from the caches that serve it, and deleting a product deletes its picture.
<!--#if (signalR == true)-->
  - With a chat model configured (`AI:OpenAI:ChatApiKey`), an AI checks each picture: one that doesn't show a car is refused, and the AI writes the alt text of one that does. Its instructions are a system prompt (`ai-chat.md`).
<!--#endif-->
- **The Dashboard** shows KPIs, each with its icon on a neutral tile in the primary color as Home's features have it, revenue by month, products per category, top models and recent orders. Products per category comes from the database; the other figures are sample data, and the page says so. In edit mode the user reorders, resizes and hides widgets, and the layout is kept on the device.
<!--#if (signalR == true)-->
  - Products per category updates live as anyone adds, changes or deletes a product or a category.
<!--#endif-->
  - Acceptance: with no products it says "No products yet" and asks for a category and its products (`/pages/dashboard?data=empty`); while loading it shows the chart's placeholder (`/pages/dashboard?data=loading`).
<!--#endif-->
<!--#if (module == "Sales")-->
- **The store's home page** puts the products first: a search box and Shop now beside a spotlight of the six newest products, those with a picture first, then the store's promises (delivery, returns and support), the categories that hold products, and every product as a card, twelve more as the shopper scrolls. A card shows the product's picture, name, category and price, and opens its page.
  - Acceptance: the spotlight's arrows sit below its pictures, never on them, on a phone and a desktop. A category shows only its products and how many it holds. A search shows the products whose name or category holds the words, in every category, and Clear search brings back the rest. When the products fail to load, the page says so and offers Try again; an empty catalog says "No products to show right now." instead, and a search that finds nothing says so.
  - The category and the search are in the address, `/?category=<category id>&q=<text>`, so a link opens the store at them, prerendered and scrolled to the products; a product's page links to its category this way. Picking a category or searching replaces the address rather than adding a step to Back, and the cache keeps a page for each address.
<!--#if (signalR == true)-->
  - Ask our AI assistant, beside the search box and under a search that finds nothing, opens the AI chat with what the box holds, or a sample question when it's empty (`ai-chat.md`).
<!--#endif-->
- **A product's page** (`/product/<short number>`) reads like a store's: a breadcrumb through its category, its picture, name, rating, price, stock, description, then a quantity and Buy, with what happens after buying and the delivery, returns and payment terms. Specifications, reviews with their rating breakdown, up to ten more from its category and up to ten similar products follow. An unknown number shows the not-found page.
  - The breadcrumb, on wider screens only, leads home and to the home page showing only the product's category.
  - The name shows once at a time: the bar at the top has no title while the name heads the page, and shows it once the name scrolls under the bar, beside the logo on a phone and between the logo and the sections on a wider screen. The title under the bar, which scrolls away with the page, stays hidden meanwhile.
  - It moves as it scrolls: on a phone the picture shrinks and fades under a sheet holding the details; on a wider screen the picture stays beside the details, specifications and reviews, and steps back a little once Buy has scrolled past. The cards of the two lists rise in as they come into view. With reduced motion, or in a browser without scroll-driven animations, nothing moves.
  - On a phone, the quantity and Buy run edge to edge along the bottom of the screen, above the tab bar and down with it as it slides away, wherever the page is scrolled; the AI chat's button sits above them.
  - The name, picture, category, price, description and the two lists come from the server. What the server has no data for (the rating and reviews, stock and delivery times, the specifications beyond category and item number, the terms) is sample content written as a real store would, in every language, all in `ProductPage.SampleContent.cs`, the one file a project replaces with its own data.
  - Acceptance: the page shows the server's name, price, category and picture; Buy is in view and pressable on a phone after scrolling to the reviews and the similar products; on a phone and a desktop the bar at the top shows no product name until the name has scrolled away, then shows it; a similar product opens its own page; an unknown number shows the not-found page without Buy.
- **Buy** asks a shopper who isn't signed in to sign in, in a dialog, then confirms the purchase.
  - Acceptance: a signed-out shopper presses Buy, signs in with the code in the dialog, and the purchase goes through. Signing in from the header by the email's link brings them back to the product page (`sign-in.md`).
- **Search engines and shared links**: a product's page carries its name, description and picture, and a schema.org Product with its price and currency, without the sample rating and reviews. `products.xml`, listed in `sitemap_index.xml`, has every product's page in every language.
<!--#if (multitenant == true)-->
- **The store follows the address.** A shopper who isn't signed in sees the store of the address they opened, by its domain or sub domain, or else the default tenant's (`tenants.md`).
<!--#endif-->
<!--#endif-->

## Decisions

- **A price is never converted by language.** Formatting it with the viewer's own currency symbol would re-denominate the price, not translate it. The symbol is stored beside the ISO code, so no table of currency symbols lives in code.
- **A product tells its own story.** It holds everything its page in the store shows: several pictures with one main one, a summary, highlights, specifications, stock, delivery, returns and warranty. The page has no sample content; what a product doesn't say is left out.
- **Anyone can rate a product, and a review needs a signed-in shopper.** A rating takes one press, so signing in would cost most of them; a review carries a name, and shows only once the people who run the store approve it, in a Sales project too.
- **The sample catalog is things for the home, from about $15 to $130, not cars**: a price at which a shopper puts several in one order, once there is a cart.
- **A change reaches the store's cached pages within 5 minutes, in one batch.** A job purges what changed since its last run, every product with a new rating, review or detail, in as few requests to the CDN as it takes, instead of one for each save: ratings come at any rate, and the CDN limits the requests. Invalidate cache on the product shows its change at once.
- **A category with products can't be deleted, by the api and by the database**, so a delete that races a new product still can't take products along.
- **What the store typed keeps its digits.** A product's or category's name and a product's description show the digits they were typed in, in every language, so BMW X3 stays X3 on a Persian page, while prices, counts and dates take the language's own digits. They carry the `app-latin-digits` class wherever they are shown.
<!--#if (module == "Admin")-->
- **The product form uses the whole width of a desktop screen**, with its fields in cards side by side, rather than one narrow column. On a phone the cards follow one another.
- **A new or removed picture moves the product's version**, even when nothing else on it changes, so a form opened before it can't save over it. The open form takes the new version itself and keeps what was typed.
- **The dashboard's other figures are samples until the app has real ones.** Products per category shows how a widget loads its own.
<!--#if (signalR == true && multitenant == true)-->
- **A live dashboard update reaches only the tenant's own sessions**: the group of every signed-in client spans every tenant.
<!--#endif-->
<!--#endif-->
<!--#if (module == "Sales")-->
- **A product's address uses its short number**, a friendlier address than its id.
- **A shared product always has a picture.** Several link previews draw a broken image rather than fall back, so a product without one shares the placeholder.
- **There is no Buy button for now.** A cart, orders and payment are a feature of their own; until then the page is there to show the product well.
- **The page's motion is CSS scroll-driven animations, with no script.** They follow the scroll on the compositor and cost no package; the header's title takes the name the same way (`app-page-title` in `app.scss`), so any page that shows its title large in itself can do the same.
- **Similar products are a random pick from the whole catalog.** OData's stable ordering is off on that list: it would sort it by id ahead of the random order, and show the same products as the category's.
- **The home page shows what the server has**: its products and the categories that hold one. The store's promises are the only fixed content, sample texts a project rewrites for its business.
- **Shoppers get the categories from the products' api**, anonymous and cached like the products: the Categories api is for the people who run the store and asks for their permission.
- **The spotlight never plays by itself**: the shopper steps through it.
- **The home page's products load as the shopper scrolls, never behind a button**: browsing the store takes no click between one product and the next.
- **An address with a category or a search names the whole store as its canonical page**, so search engines index the home page once rather than once per category and search.
- **The store is pre-rendered.** It is found through its product pages, so search engines, link previews and a shopper on a slow phone get each page's HTML at once: `PrerenderEnabled` ships `true`, in Development too.
<!--#if (cloudflare == true)-->
- **Cloudflare's edge keeps the store's pages and its products' api** wherever it is deployed (`EnableCdnEdgeCaching`), so a pre-render costs the server once per page and language rather than once per visit. `appsettings.Development.json` turns it off, as no CDN sits in front of a local run.
<!--#endif-->
<!--#endif-->

## Open questions

- The product form, the product page and the store's home page are redesigned in the Workbench (`/pages/add-product`, `/pages/product`, `/pages/store-home`) and wait for approval. The api, the database, the sample catalog, the search and the AI's instructions, which still speak of cars, follow, and so do the batch and Invalidate cache; the requirements above are rewritten with them.
<!--#if (module == "Sales")-->
- A Sales project has no page or api that adds or edits products, and gets none: its catalog is the sample until the project adds one, and a review there waits until the project adds a way to approve it.
- Similar products are a random pick of the others, until the business says what similar means.
- The rating, reviews, stock, delivery and specifications on the product page are samples, the same for every product, until the project stores its own.
- `products.xml` holds at most 50,000 addresses, one per product and language, and leaves the rest out; a larger catalog needs it split into several files.
<!--#endif-->
<!--#if (module == "Admin" && database != "PostgreSQL" && database != "SqlServer")-->
- Without a database sequence, a new product's short number comes from a clock reading, so two products created close together can get the same one. A sequence is recommended.
<!--#endif-->
