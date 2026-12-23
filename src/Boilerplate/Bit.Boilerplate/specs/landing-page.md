# Landing page

## Purpose

The product's public site: the one people find in search results, open from an ad or a shared link, and read before they install the app or sign up. It is a site of its own in `src/LandingPage`, beside the app: a server that prerenders every page and a WebAssembly client. It ships nine sample landing pages, one per kind of business, and a project keeps the one closest to its product as its home page and deletes the rest. A change to the site is a change to its code: it has no content editor and no switches in settings. The `landing-page` skill makes those changes, and the Landing page board (`/boards/landing-page` in the Workbench) explains how it works.

## Requirements

- **Nine samples and a gallery.** Each sample is a `LandingSite` in its own `<Sample>Site.cs`, listed in `LandingSites.All`, with its own path (`/ecommerce`, `/ecommerce/about`), pages, look, texts, chat, legal pages (privacy, terms, cookies, imprint, accessibility) and not-found page. The gallery at `/` shows them all, with a chat that knows every sample and a guided tour of them. Every sample installs as a PWA under its own name, starting at its own page.
  - Acceptance: a missing page answers 404 in the layout of the sample it belongs to, and every sample has a web app manifest of its own.
- **The home page is one sample.** A sample with an empty `Path` and the gallery's routes (`/` and `/{culture:nonfile}`) is the site's home, with its other pages at `/about` and so on. The Notch sample's home page also has a Workbench view without the app shell, `/pages/landing-minimal`.
- **Links to the app.** A sample's `WebAppUrl` is where its Sign in link goes, and its platforms' links are where its store badges and its Open in your browser button go.
- **The launch state follows the platforms.** Each platform (iOS, Android, Windows, macOS, Web) in `<Sample>Site.cs` is `ComingSoon`, `PreOrder` or `Live` with its store link:
  - none `Live`: before launch, with a pre-order badge for a `PreOrder` link;
  - some `Live`: the badges of those;
  - all `Live`: the store badges, the visitor's own device first, a QR code (`/<sample>/download.svg`), one link (`/<sample>/download`) that sends each phone to its own store with the campaign it came from, and the App Store rating of the sample's `AppleAppId`.
  - The waitlist is a form on the page (`WaitlistForm`), offering the platforms still `ComingSoon`. The Notch, Fitness and Restaurant home pages have one; another sample collects a waitlist once its page gets the form, not by a change of status.
  - Acceptance: `/<sample>/download` sends a phone whose platform is `ComingSoon` or has no link to the sample's download section; the rating is looked up only for the samples' own apps, and an app without ratings shows none.
- **The waitlist.** A visitor leaves an email address, confirms it from an email, and leaves with the unsubscribe link every email carries. At launch, the confirmed entries get the launch announcement once (`WaitlistService.SendLaunchAnnouncementAsync`), sent from wherever the list is kept: nothing calls it on its own.
  - Acceptance: a visitor joins, confirms and leaves; joining again resends the confirmation at most every ten minutes; a bot that fills the hidden field or sends the form within two seconds sees a success and gets no email; an invalid address gets a 400, an unknown token a 404, and one visitor gets five tries in ten minutes. `/pages/landing-minimal?data=error` shows a failed join, which works on the next try.
- **The chat answers from the sample's facts.** In one of three looks (a corner bubble, a panel in the page, a side tab), it answers only from the facts in `LandingChatPrompts.cs`, and says it doesn't know the rest, pointing to the page's contact options. It streams its answers, takes a question by voice where the browser can, offers the page's questions not asked yet, and keeps the conversation in the tab across the sample's pages and languages. It uses the app's AI settings (`AI:OpenAI`), and without a key streams a sample answer.
  - Acceptance: a chat from another site's page is refused; a question over 1,000 characters, or past 30 in ten minutes, gets an error the visitor can read; the model is sent only the newest 12 turns.
- **Found by search engines.** Every page has its own title, description, canonical link, language alternates, preview image (`images/og/<sample>.png`, 1200 by 630) and structured data. `sitemap.xml`, `robots.txt` and `llms.txt` are written from the pages' routes, so a new page needs no entry, and a page marked `[NoIndex]` is left out. Search engines may index the site only in Production (`Site:AllowIndexing`).
  - Acceptance: every page in the sitemap is prerendered with its own head, every sample is in it in every language, and outside Production every response carries `X-Robots-Tag: noindex, nofollow`.
- **Moving between pages is a light fade**, for the site's links and for the browser's Back and Forward. The page being left stays on screen until the next one has its content and the pictures in sight, for 1.2 seconds at most, so a page that reads its content from an API never shows an empty page or picture frame in between. A visitor who asked for less motion gets the same without the fade.
  - Acceptance: a link to another page and Back each fade once, with the next page's heading in place; a link to a section of the same page doesn't.
- **The app's languages, both directions**, but British English: English at `/...` and each other one under its culture, such as `/fa-IR/...`, with a menu to switch and a suggestion when the browser prefers another one (`languages.md`). Light and dark follow the visitor's system until they choose.
  - Acceptance: a culture written in another form redirects permanently to its own.
- **Analytics only with consent.** Page views and interactions are sent only after the visitor agrees in the consent banner, without cookies. The errors and how fast pages load are sent from the first moment.
  - Acceptance: `/pages/landing-minimal?sw-consent=first-visit` shows the banner until the visitor decides, and once they have, no banner shows.
- **Its settings**, in its server's `appsettings.json`: the site's address in `TrustedOrigins`, the sender and `ConnectionStrings:smtp` for its emails, and the chat's AI settings. It needs no database. Without an SMTP server, the emails and their links are written to the log and `/health` answers `Degraded`.
  - Acceptance: from a host not in `TrustedOrigins`, the waitlist, the sitemap and the QR code answer 400 and no email links to it; a missing or invalid setting stops the server as it starts.
<!--#if (aspire == true)-->
- **Deployed with the app**, by the same CD, as a service of its own (`landingpage`) on an address of its own, often the bare domain with the app on a subdomain. The deployment reads it from the `LANDING_PAGE_ADDRESS` variable and stops without it.
<!--#else-->
- **Not deployed by the CD yet.** The CD deploys it as a service of the Docker Compose project .NET Aspire publishes from the app host, which this project doesn't have.
<!--#endif-->

## Decisions

- **A site apart from the app.** It references none of the app's projects, so it builds, runs and deploys on its own, a change to the app never breaks it, and a visitor never downloads the app's code. A part the app already has is built again in the site, not shared through Client.Core or Shared.
- **Prerendered Blazor Auto, the page from the server on every visit.** Being found is what the site is for, so a crawler, a link preview and a visitor on a slow phone see the page at once. A first visit runs on a Blazor Server circuit while the browser downloads the site, and later visits run in the browser, except on a device too slow to start WebAssembly, or in a browser without a WebAssembly feature .NET needs, where they stay on the server. The site never works offline, so it runs on Blazor Auto whatever the app's options. bit Bswup runs it in `AlwaysPrerender` mode: the app's files come from the device's cache, the page never does. Development runs on Blazor Server, so an edit shows without a WebAssembly build.
- **No scripts for crawlers and benchmarks.** Search engines, Lighthouse and PageSpeed Insights get the page without its scripts, so a crawler reads the page as it is and a benchmark isn't charged for code a visitor's device keeps. That response is private, so no CDN hands it to a visitor, and a CDN in front needs a rule that sends crawlers past its cache.
- **Errors and page speed need no consent.** They are sent as a legitimate interest, a GDPR ground that needs none, the way the app sends them; only what follows a visitor across pages and visits waits for their choice.
- **A bot gets a believable success**, not a reason to try again.
- **Links only to a trusted address.** Any client can write the `Host` header, so the emails, the sitemap and the QR code link only to an address in `TrustedOrigins`.
- **Settings are checked at start**, so a missing sender, model or endpoint stops the server with the reason rather than failing on the first email or question.

## Open questions

- **Which sample becomes the home page**, and the real company details, legal texts, reviews and links that replace its fictional ones before launch.
- **Where the waitlist lives.** It is kept in memory and emptied by every restart until the project implements `IWaitlistStore` over its API, its database or its mailing list service.
