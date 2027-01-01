# Navigation

## Purpose

What stands around every page: the menu, the page's title, the phone's bottom bar and the account menu. Everyone who opens the app goes through it, signed in or not. In this file *menu* is the app's list of pages and *account menu* the one behind the person's picture.

## Requirements

- **One list of pages.** `AppMainMenu.razor` declares the menu's entries, each inside an `AuthorizeView` with the feature its page asks for. A group none of whose pages the user may open isn't shown.
  - Acceptance: a page the user can't open for lack of a feature isn't in the menu; one that only wants them to confirm it's them is (`sessions.md`).
<!--#if (module == "Sales")-->
- **A bar over the page.** The logo and the sections are in a bar that stays as the page scrolls; a section's menu opens under it. Where they don't fit, on a phone or in large text, a button at the bar's start opens them in a sheet from the bottom, a card for each section.
  - Acceptance: at 1280px with the browser's text at 200% the account menu is still inside the window.
- **The title** stands under the bar, with the back button of a page that has one. A page with a large title of its own, such as a product, marks it `app-page-title`, and the bar shows it once it has scrolled away.
<!--#else-->
- **A panel beside the page.** Its groups open and close, and it can be narrowed to its icons. On a phone it is a drawer, opened from the header's start.
- **The title** and the back button of a page that has one are in the header, which stays as the page scrolls. A long title wraps.
<!--#endif-->
- **The page shown is marked** in the menu by more than a shade, and by `aria-current`.
- **The bottom bar** holds the few pages people open most, and only on a phone. It is there at the top of a page, goes down as the page scrolls, and comes back at the top or when the keyboard reaches it. Past five pages it shows four and More.
- **Back closes what is open over the page**: the menu, the account menu and More never stay over another page.
<!--#if (module == "Sales")-->
  - The phone's sheet goes back one level at a time: from a section's pages to the cards, then out of the menu.
<!--#endif-->
- **A page's back button** goes back in the app, or to Home when the page is the first one opened, such as from a link.
<!--#if (multitenant == true)-->
- **The account menu** holds what belongs to the person or the device: the accounts, the settings, the language, the tenant, the time zone, the theme with *Same as device*, and Sign out. Signed out it has Sign in, and Sign up while signing up is allowed.
<!--#else-->
- **The account menu** holds what belongs to the person or the device: the accounts, the settings, the language, the time zone, the theme with *Same as device*, and Sign out. Signed out it has Sign in, and Sign up while signing up is allowed.
<!--#endif-->
- **With a keyboard or a screen reader**, a page that opens has the focus on its heading, past the menu, and every page has exactly one. Another address of the same page, such as another user on Users, leaves the focus where it is.
- **A crashed page** shows what went wrong until the address changes, and then the page of that address.

## Adding a page

1. Its address in `PageUrls`, with a description, and `[NoIndex]` when search engines should leave it out.
2. The page, with two routes, one of them with `{culture?}`, the policies it asks for, and an `AppPageData` with its title.
3. Its entry in `AppMainMenu.razor`, in the place it should show.
4. An option in `NavBar.razor`, only for a page people open daily.
5. Its address in the Android app's links (`apps.md`), and its texts in every language (`languages.md`).
6. Its view in the Workbench.

## Open questions

- None.
