# Navigation

## Purpose

What stands around every page: the menu, the page's title, the phone's bottom bar and the account menu. Everyone who opens the app goes through it, signed in or not. In this file *menu* is the app's list of pages and *account menu* the one behind the person's picture.

## Requirements

- **One list of pages.** `AppMainMenu.razor` declares the menu's entries, each inside an `AuthorizeView` with the feature its page asks for. A group none of whose pages the user may open isn't shown.
  - Acceptance: a page the user can't open for lack of a feature isn't in the menu; one that only wants them to confirm it's them is (`sessions.md`).
- **Back closes what is open over the page**: the menu, the account menu and More never stay over another page.
<!--#if (module == "Sales")-->
  - The phone's sheet goes back one level at a time: from a section's pages to the cards, then out of the menu.
<!--#endif-->
- **A page's back button** goes back in the app, or to Home when the page is the first one opened, such as from a link.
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
