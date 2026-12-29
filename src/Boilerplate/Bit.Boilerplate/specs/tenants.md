# Tenants

## Purpose

Several companies or stores share one app and one database, each seeing only its own data. The app calls each of them a tenant, in its pages and in the code. A user can belong to several tenants, signs into one at a time and switches between them. Anyone signed in creates a tenant and invites people to it; global admins manage every tenant. A new kind of data that belongs to a tenant implements `ITenantAware`, which keeps its rows to the current tenant, and its pages and endpoints require a selected tenant (`AuthPolicies.TENANT_SELECTED`).

## Requirements

- **Creating a tenant** (the Manage my tenants page, `/manage-my-tenants`, with elevated access, `sessions.md`) takes a name, an optional title and an optional custom domain. Its creator becomes its first admin (`t-admin`) and is switched into it. The tenant gets its own `members` group with the demo features (`users-and-groups.md`).
<!--#if (signalR == true)-->
  - It also gets the AI chat's default system prompts (`ai-chat.md`).
<!--#endif-->
  - Acceptance: a new user creates a tenant, is switched into it and sees the invite section only its admin gets.
- **Names and domains.** A name is a sub-domain label: lowercase letters, digits and hyphens, up to 63, unique. A custom domain is a host such as `myapp.com`, stored lowercase; several tenants may claim one, and the first to verify it keeps it. Neither may take a host the app answers on: the names in `ReservedTenantNames.Names`, the first label of those of the app's own hosts and `TrustedOrigins` that are sub-domains, those hosts' zones, or a wildcard origin's zone.
  - Acceptance: every listed name, `app` of a trusted `app.example.com`, and domains equal to or under the app's own zones are refused; `example` of a trusted `example.com` isn't, as no tenant is picked by the first label of a two-label host. An ordinary name with a look-alike domain of another zone is saved.
- **Inviting** (`Tenant_Manage`, elevated access) takes an email or a phone number. An address with no account gets one, a real account its owner signs into with a code or link (`sign-in.md`). The invitee joins the tenant's `members` group and gets an email, written in their language (`languages.md`), or an SMS, whose link opens Manage my tenants. The invitation of an account nobody signed into ends with it, 30 days after it was created. Inviting someone already invited or a member is refused, and one person sends at most 30 a minute.
- **Accepting is switching in.** An invitation stays pending until the invitee switches into the tenant, from the app menu's Tenant panel, from Manage my tenants or from the not-authorized page; signing in accepts nothing. Until then the tenant's Users page and group members don't list the invitee.
  - Acceptance: an invitee signed in for the first time sees Accept on Manage my tenants and is refused the tenant's pages; after accepting they are listed on its Users page and open them.
- **Signing in selects a tenant**: the one the user was in last, else the one they accepted first, among the active ones they aren't disabled in. A user with none, such as anyone who just signed up, has no tenant until they create one or accept an invitation, and a session from before that enters theirs at its next refresh.
  - Acceptance: someone who accepted A, then B, and was in B last signs in to B on a new device, and to A once B disables them.
- **Switching** changes the tenant of this session only; the app rebuilds the screen in place, and every other tab of the same app restarts too.
  - Acceptance: a tab left on tenant A restarts once another tab switches to B; a plain token refresh in another tab leaves it alone.
- **Leaving and declining** (elevated access). Leaving puts the user back to a pending invitation they can accept again, takes their groups and features there except the `members` group, and moves their sessions signed into it to their next accepted tenant or to none; sessions a connected app signed in with are revoked (`connected-apps.md`). Declining a pending invitation deletes it.
  - Acceptance: after leaving, the user is out of the tenant's Users page and sees Decline; once declined, the tenant is gone from their list for good. An admin who leaves and accepts again is an ordinary member.
- **A tenant always keeps an admin**: one who joined it and isn't disabled, there or in the app. The last one can't leave, be taken out of the `t-admin` group, be disabled or be removed until another is appointed, and is told so. A global admin can still do each of these to them, and deleting one's own account isn't refused for it.
  - Acceptance: a tenant's only admin is refused each of these, also while a second admin is disabled or hasn't accepted the invitation. Of two admins who leave at the same moment, one is refused.
- **Disabled in a tenant.** A tenant's admin disables a member there and enables them again (`users-and-groups.md`). Meanwhile the member's sessions in the tenant are over, no sign-in, switch or connected app takes them into it, and their next sign-in picks another of their tenants, or none. The tenant stays in their lists (the app menu, Manage my tenants, the not-authorized page), marked with the reason in place of Switch and Leave. They can't leave it, and inviting them again changes nothing. They stay on the tenant's Users page, where they are enabled, or removed as any member is. A global admin, who enters every tenant without joining, isn't kept out this way.
  - Acceptance: a member disabled in tenant A switches into it and is told to ask one of its admins, still in the session they were in. Someone whose only tenant disabled them signs in with no tenant, and the not-authorized page says why. Leaving tenant A is refused.
- **A custom domain serves only once it is verified.** Saving a domain gives the tenant a random value, and App settings, and Manage all tenants for a global admin, shows the TXT record to add at the domain's DNS: `_app-verification.<domain>` holding that value. Verify looks the record up; once it holds the value, and no other tenant verified the domain first, the domain resolves to the tenant and is trusted as `TrustedOrigins` are, over https on the default port: a link the server builds for a request from it, such as an email's, goes back to it, and CORS lets it call the api. That holds for a request that names no origin too, such as an AI agent connecting to `/mcp` there. Changing the domain starts over with a new value.
  - Acceptance: two tenants claim one domain; neither serves it until one verifies it; the other can then neither verify nor save it, and the verified one answers a CORS preflight from `https://<domain>`.
- **A verified domain's record is looked up again every day** (`TenantDomainsCheckJobRunner`). The day it is found gone, the tenant's admins get an email in their own language, and the place that shows the record says it is gone and until when the domain keeps serving. It serves for 7 more days, then stops, and is verified again as a new one is. Verify, or the next day's look, clears it once the record is back. A DNS error changes nothing.
  - Acceptance: the domain still serves the tenant on the day its record goes, and its admin gets one email; a week later it serves nothing and CORS refuses it. A DNS server that doesn't answer counts as nothing missing.
- **Whoever types a custom domain reads what it takes** (Manage my tenants and App settings, This tenant), before it is checked or sent: limit in your own project who can have one, for example to customers on your paid plan. It is for the project's own developer, who removes it (`TenantFields.razor`) once the project has its limit.
  - Acceptance: the warning shows as a domain is typed in the form of a new tenant, and goes when the field is emptied.
- **A tenant has a brand of its own**: a logo and a color, which its admin sets on App settings, This tenant.
<!--#if (signalR == true)-->
  - The assistant's name is part of it, a setting of its own beside them (`ai-chat.md`).
<!--#endif-->
  - The logo uploads at once and can be removed; the color (`#rrggbb`) is saved on its own, and Reset goes back to the app's own. Everyone who uses the tenant sees them: the logo in place of the app's in the navigation, the top bar and the browser tab, and the color as the app's primary color, in every design system, in light and dark, with text on it that stays readable. The color itself becomes darker in light and lighter in dark until text in it is readable too, so a bright yellow is a dark one on a white page; the saved color stays as it was picked. A user who picked an accent color of their own keeps it.
  - The accent colors of the app's menu start with the tenant's color, and a blue comes next unless that color is blue itself.
  - A change of them, or a switch of tenants, shows without a reload. The prerendered page has them already, so nothing flashes in the app's own colors first, but for a signed-in user in Blazor Server, whose pages are prerendered as a visitor's, and for one who opens a page their browser still keeps from before they signed in, for up to 5 minutes.
  - Acceptance: a tenant's admin uploads a logo and saves a color; the next visitor of its host gets a page with both, though that page was cached before, and the cached pages of other hosts stay cached. A replaced or removed logo is deleted, and someone who doesn't manage the tenant is refused.
- **A tenant is edited on App settings** (`app-settings.md`), This tenant: its brand first, then its name, title and domain, then its settings. Whoever has `Tenant_Manage` there changes the first two, `AppSettings_Manage` the settings, and the page opens to either.
  - Edit, beside Switch on each tenant of Manage my tenants its reader may change, opens them. On a tenant they aren't in, it switches into it first, since a tenant is changed only from inside.
  - Whoever has no tenant, or is creating one, reads on Manage my tenants that a tenant can have a look and a domain of its own, and that Edit is where they are set.
  - Acceptance: an admin of two tenants presses Edit on the one they aren't in, and lands on that tenant's settings, in it; on a tenant they only belong to, there is no Edit.
- **A page about one tenant names it**: Users, User groups, Activity log, App settings and System prompts say the current tenant's name beside what they list or change. Users says "all tenants" to whoever holds `Users_Manage_Global`, whose list has everyone, and names the tenant beside a user's features and quota.
- **A tenant admin** changes the current tenant's name, title and domain on App settings and manages its users and groups (`users-and-groups.md`), never another tenant's. Deleting a user there removes them from the tenant (membership, groups, sessions in it), and disabling one keeps them out of it; only a global admin, or whoever holds `Users_Manage_Global`, deletes or disables an account.
  - Acceptance: a tenant admin deleting, disabling or revoking the sessions of a user outside their tenant gets not found, whether that user is a global admin or not.
- **A global admin** (`Tenant_Manage_Global`) sees every active tenant and switches into any of them without joining; no invitation is offered to them. The Manage all tenants page (`/manage-all-tenants`, elevated access) lists every tenant, adds one and edits any one's name, title, domain and Active state.
  - Acceptance: a global admin's tenant list offers every tenant to switch into and none to accept.
- **Deactivating a tenant** ends every session signed into it, each out at its next refresh, within 5 minutes (`sessions.md`), stops its sub-domain and domain from serving it, and keeps anyone from signing or switching into it. Manage all tenants asks before it does, naming the tenant. The seeded tenant `willow` can't be deactivated.
<!--#if (signalR == true)-->
  - A session that is online signs out at once.
<!--#endif-->
- **A new database has two tenants**: `willow` (Willow Home), the fallback, and `summit` (Summit Outdoor), with a color of its own. Each has an admin in its `t-admin` group and a member in its `members` group: `willow-admin@bitfabric.co` and `willow-user@bitfabric.co`, and the same two of `summit`.
<!--#if (module == "Admin" || module == "Sales")-->
  - Each has a catalog of its own (`products.md`).
<!--#endif-->
  - On a developer's computer, each opens at its name as a sub-domain of `dev.localhost`.
<!--#if (aspire == true)-->
  - The Aspire dashboard links to both, next to `serverweb`.
<!--#endif-->
  - Acceptance: each tenant's people sign in to it, see its data and none of the other's.
- **Which tenant a request sees**: a signed-in user's is the one in their token. A request without one, anonymous or from a user with no tenant yet, gets the tenant whose verified custom domain is the request's host, else whose name is its sub-domain, else `willow`, the fallback tenant.
  - Acceptance: on another tenant's address, a member sees their own tenant's look and data as soon as they sign in, and on their next visit.
<!--#if (module == "Admin" || module == "Sales")-->
  - Acceptance: a product can't be linked to another tenant's category.
<!--#endif-->
<!--#if (module == "Sales")-->
  - Acceptance: a member of a second tenant is served their own tenant's catalog, also right after an anonymous visitor's answer was cached.
<!--#endif-->
- **Cached answers**: the app names a signed-in member's tenant in the url of every GET it sends (`_tenant`), and the server answers such a url only to that tenant's signed-in members, so the CDN edge and the browser keep the answer for them. A signed-in request that names no tenant gets no edge or browser lifetime, unless its endpoint is `TenantAgnostic`, as attachments are.
  - Acceptance: an anonymous caller, or a member of another tenant, gets a 401 under a url naming a tenant. Once a member's access token expired, the app asks again with a refreshed one, and once her session is over, as an anonymous visitor naming no tenant.
<!--#if (module == "Sales")-->
  - Acceptance: a member's second request for the same catalog url is answered by the edge.
<!--#endif-->
- **A change to a tenant drops its own cached pages, and no other's**: its logo, its color, its name, its domain, a verified domain or one of its settings (`app-settings.md`). The fallback tenant answers on every host that is no other tenant's, so a change to it drops every cached page.
- **Pages that need a tenant** ask a session without one to pick it on the not-authorized page (`sessions.md`), which lists the user's pending invitations to accept and their tenants to switch into, with a search box for many (`/pages/not-authorized?sw-case=no-tenant`), and opens the page in the one they pick. With none to enter it leads to Manage my tenants (`/pages/not-authorized?sw-case=no-tenants`). A page the current tenant doesn't let them open says so by the tenant's name and offers their other tenants (`/pages/not-authorized?sw-case=other-tenant`).
  - The menu is the current tenant's: a global admin without one sees every page, and an invitee sees the tenant's pages once they accept. Without a tenant, the navigation shows Select a tenant in place of its name.
  - Acceptance: an invitee who accepts from this page enters the tenant, and it no longer asks them to pick one. A global admin with no tenant opens Users from the menu, picks one there and goes on to confirm it's them.

## Decisions

- **A sign-in goes back to the tenant used last** (2026-12-25, the founder's call, bitfoundation/bitfabric#1147). Someone who works in their second tenant would otherwise start in the first at every sign-in and find pages missing.
- **A signed-in user's tenant comes from their token, not from the address.** The server issues the claim, so it can be trusted; the host picks a tenant only for a request without one. A signed-in user without a tenant falls through to the host's, so tenant data requires `TENANT_SELECTED`.
- **Switching drops the session's privileged status**, to be earned again in the new tenant. A tenant's group may have a higher cap, so carrying the status over would let it lift the cap in every tenant.
- **Leaving keeps the membership; declining deletes it.** A tenant admin can't remove a pending invitation, so without that, anyone who can invite could pin a tenant card with text of their choosing in a stranger's list for good.
- **A disabled member can't leave** (2026-12-23, follows from the founder's call in `users-and-groups.md`). Leaving would take them off the Users page that enables them, and accepting the invitation it leaves behind, or a new one, would let them back in by themselves.
- **The session's tenant is checked for a disabled member at every refresh**, though the sessions in it were ended: one a sign-in or a switch was saving at that moment would otherwise go on for as long as it is used.
- **Names and domains can't take the app's own hosts.** A name is the sub-domain a tenant answers on and creating one is open to everyone, so a tenant named after the app's own host would take every anonymous request to it, and with them the group new sign-ups join.
- **A domain is proved by DNS, and claiming it takes nothing from anyone** (2026-12-15, decided by the agent, bitfoundation/bitfabric#691). Only who controls a domain's DNS can add a TXT record under it, and a record name with a leading underscore stays clear of the domain's own records. Unverified claims resolve nothing and hold no unique index, so a squatter's claim can't block the owner, and the owner's verification ends the squatter's chance to verify.
- **Who may have a custom domain is each project's own decision** (2026-12-27, the founder's call, bitfoundation/bitfabric#1210). A name is a sub-domain of the app's own domain, which the app's owner controls; a custom domain is in the customer's hands, and the emails' links, sign-in included, go to it. DNS proves who controls a domain, not that they mean well, so a real product gives it only to customers it knows, such as those who pay. The template has no plans or payments to tie it to, so it says so instead. Turned down: a second, stricter list of trusted origins for emails and external sign-in, since a domain given to a known customer can be trusted as `TrustedOrigins` are.
- **A missing record ends a domain's trust after a week, not at once** (2026-12-27, decided by the agent). A domain that expired or was sold is somebody else's, who would be trusted with the tenant's links; a record deleted by mistake would otherwise take a live site offline within a day.
- **A url naming a tenant is answered only to its members.** The edge hands what it keeps to anyone who asks for the url without checking a token, so this check is what lets it keep a member's answer; without it, every api call of a signed-in member went to the server. A signed-in request that names no tenant stays off the edge: anyone can create a tenant, sign in to it and ask for the host's catalog url, and the edge would then hand their products to every visitor of the host. `TenantAgnostic` exempts an answer that depends on the url alone.
- **One anonymous answer carries what a tenant shows** (`ITenantController.GetProfile`, `TenantProfileDto`): its logo, its color and the feature switches as they apply in it. `MainLayout` reads it while prerendering, passes it on to the interactive app with the page, and reads it again when the user signs in to another tenant or switches; what depends on it waits for it, so a feature the tenant turned off never shows for a moment. Only the server's caches and the edge keep it, since a browser's copy can't be purged. It holds nothing private. A page being prerendered waits 5 seconds for it at most, then answers with an error, which no cache keeps, rather than with a page without the tenant's brand.
- **A cached response is tagged by how its tenant is found**: the signed-in caller's tenant, else the host the visitor came by and that host's sub-domain. Server.Web doesn't know the tenants when the api stands alone, and the host is all it needs. Turned down: a purge of every cached page for a tenant's change, since anyone can create a tenant and could keep emptying everyone's cache.
- **A tenant is edited in one place.** Its brand, name and domain sit beside its other settings, rather than half of them on Manage my tenants, so an admin looks for everything about their tenant in one place.
- **A management page about one tenant says its name**, so nobody takes one tenant's users, groups, log or settings for the whole app's.
- **A new database has two tenants**, each with an admin, a member and data of its own, so what separates tenants, their brand included, shows from the first run.
- **The logo gets a new id with each upload**, so no browser, CDN or app shows the old one under the new one's address.
- **The fallback tenant can't be deactivated.** Anonymous traffic to the app's own domain or an unknown host lands in it, so keep sensitive data out of it.
- **Outside their tenant, a tenant admin gets not found**, before any other check, so the answer can't tell them whether a user is a global admin.

## Open questions

- Someone with several tenants sees one at a time on every management page. Whether some of these pages, such as Users, should show all of their tenants together isn't decided.
- A deployment behind a proxy that forwards the host keeps the hosts it accepts in its own settings, so a tenant's new domain is also added there before it serves.
- A tenant's logo and color aren't in the installed web app's icon and name (`manifest.json`), in emails, or on a native app's start screen, which shows the app's own until its first answer from the api.
- The app's own domain always serves the fallback tenant. A layout where tenants live on sub-domains and the bare domain is the product's own site, with no tenant, isn't built.
