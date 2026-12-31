# Users and user groups

## Purpose

Who may do what in the app, and how much of it they get. Admins find the app's users on the Users page and put them in user groups (roles, in the code) on the User groups page. A group gives its members features, which are what they may do, and quotas, which are how much of something they get. A user can also be given features and quotas of their own, on top of their groups'. A new permission is a feature, and a new limit that some people get more of is a quota. Neither is a setting or a table of its own.

## Requirements

- **A feature is something a user may do.** `AppFeatures` declares them in groups, such as `Management` and `System`, each with a translated name and description that the Features tabs show. A page or an endpoint that needs one names it as its policy, and a user gets the features of every group they are in and their own.
  - Acceptance: a member of a group with a feature opens its page and calls its endpoints. Once the feature is taken from the group, the same user is refused at the next refresh of their access token, within 5 minutes, without signing out.
- **A feature can include another.** Whoever holds the including one passes the included one's policy too, so the two are never granted together:
<!--#if (notification == true || signalR == true)-->
  - `Roles_Manage` includes `Notifications_Send`, which on its own opens the User groups page with only the list and the Notify tab.
<!--#endif-->
  - `Users_Manage` includes `Users_View`, which sees the users, their profiles and their sessions. Disabling or deleting a user and revoking sessions stay `Users_Manage`'s.
<!--#if (multitenant == true)-->
  - `Tenant_Manage` includes `Tenant_Invite`, which invites people into the tenant.
<!--#endif-->
<!--#if (module == "Admin")-->
  - `ProductCatalog_Manage` includes `ProductCatalog_View`, which sees the products and categories without changing them.
  - `Dashboard_Customize` moves, resizes and hides the dashboard's cards. No other feature includes it.
<!--#endif-->
  - `PersonalData_Export` exports a user's personal data. No other feature includes it, and it is a `System` one, since an export holds all the app keeps of the user.
  - Acceptance: a user with `Users_View` lists users and their sessions but is refused deleting one or revoking a session.
<!--#if (module == "Admin")-->
    A user with `ProductCatalog_View` reads the catalog but is refused changing it.
<!--#endif-->
- **A quota is how much a user gets.** Each quota holds one number on a group or on a user. A user gets the highest among their own and their groups', `-1` is no limit where the quota allows it, and a user with none set gets the app-wide default in the server's settings, which the App settings page changes (`app-settings.md`). The quotas:
  - Max privileged sessions (`mx-p-s`, `sessions.md`), default `Identity:MaxPrivilegedSessionsCount`, 3.
<!--#if (signalR == true)-->
  - Voice call minutes (`mx-v-c`), the longest voice call with the AI chatbot before it hangs up, default `AI:OpenAI:RealtimeMaxCallDuration`, 2 minutes. No `-1`, and at most `MaxVoiceCallMinutes` in the shared `appsettings.json`, 60, where the AI provider's realtime session ends. A call never outlasts that ceiling, even when a number stored before it was lowered, or the default, is higher.
<!--#endif-->
<!--#if (multitenant == true)-->
  - Tenants a user can create (`mx-t`, `tenants.md`): creating a tenant is refused once the user is the admin of this many. Default `Identity:MaxTenantsCount`, 5.
  - Invitations a user can send in 24 hours (`mx-i`, `tenants.md`). Default `Identity:MaxInvitationsPerDay`, 50.
  - Only global admins set these, for a user, for a tenant's user group or, as the default, for everyone: each is what the app gives or pays for, not a tenant. A number of a user's own holds in every tenant, and one of a tenant's group while they are signed into that tenant. A higher number for a whole tenant goes on its `members` group, which everyone invited joins; the admin who created the tenant isn't in it and gets a number of their own.
<!--#endif-->
  - Acceptance: a user in two groups with 2 and 5 has up to 5 privileged sessions, with `-1` in either one every session is privileged, and once both values are cleared they get the default again.
- **A user's own features and quotas.** The Users page has Features and Quota tabs, the same as a group's, for whoever holds both `Users_View` and `Roles_Manage`. They show what the user's groups already give, and a feature that only a group gives, or that another feature of theirs includes, can't be revoked there: its box is greyed and a tag says where it comes from. Features the admin lacks aren't listed, but a line names those that are given.
  - Acceptance: a feature given to a user reaches their token at its next refresh; a second number for a quota is refused, and a new one replaces it.
- **Built-in groups**, which can't be renamed or deleted, and whose features and quotas, for the admin groups, can't be changed:
  - `g-admin`, the global admins, holds every feature.
<!--#if (multitenant == true)-->
  - Each tenant's `t-admin` holds every feature but the `System` ones and managing every tenant.
<!--#endif-->
  - `members` holds the features that are neither `System` nor `Management` ones, and everyone who signs up joins it.
<!--#if (multitenant == true)-->
    A tenant copies them into its own `members` group when it is created, where its admin can take one away. The migration that adds a new one also inserts it for the `members` group of every tenant that exists.
<!--#endif-->
  - The admin groups also hold every quota at its highest, implied by their name like their features: `-1` where the quota allows it, else the most it takes. A quota only a feature's holders set goes only to an admin group that holds that feature.
<!--#if (multitenant == true)-->
    So a tenant's admin gets the app's default of each quota above, like anyone else.
<!--#endif-->
  - Acceptance: renaming or deleting a built-in group, or changing an admin group's features or quota, is refused with a message saying why. Removing the last enabled global admin is refused, whether one member at a time, by emptying the group or by deleting their own account, with a message that says to add another one first. A global admin's own quotas are the highest.
<!--#if (multitenant == true)-->
    The admin of a tenant just created is refused any number of a quota above, for a user, for a group or for themselves.
<!--#endif-->
- **Sample groups**, which an admin renames, changes or deletes like any other, show that a group is more than a level of access:
  - `premium` gets more of each quota, such as 5 privileged sessions.
  - `early-adopters` gets a new feature before everyone else.
<!--#if (module == "Admin")-->
    Its sample is `Dashboard_Customize`, which `members` also has until the feature is meant for some people only.
<!--#endif-->
- **Nobody grants more than they have.** Granting a feature to a group or a user, or adding someone to a group, needs the caller to hold every feature it gives. A quota above the caller's own, or `-1` when theirs is limited, is refused, except a quota that only a feature's holders set: they set it in any amount, and nobody else sets or removes it. Removing a feature or a quota needs the same: the feature itself, and for a quota, since its holder gets the default back, a number of the caller's own at least as high as the default. Taking someone out of a group, emptying it or deleting it needs every feature and quota it gives, as adding someone does. A feature a group still holds though the app no longer has it gives nothing and stops nobody, and a stored number above what the settings allow now counts as the most they allow. A refusal names the feature the caller lacks, or their own limit. Only a global admin adds someone to `g-admin` or takes them out, disables or deletes a global admin or revokes their sessions.
<!--#if (multitenant == true)-->
  In a tenant, only another of its admins, or a holder of `Users_Manage_Global`, disables, removes or signs out one of its admins.
<!--#endif-->
  - Acceptance: someone who manages groups but lacks a feature can neither grant it, to a group or a user, nor add a member to a group that has it, take one out of it or delete it, and a user manager's attempt to revoke a global admin's sessions is refused. A group manager limited below the default can't remove that limit, from themselves or anyone.
- **The Users page** (`Users_View`) lists the users as they scroll, searches them on the server and shows how many are online. A user's profile is read-only there. Their sessions list the device, the IP, the app version and whether each is privileged. With `Users_Manage` the admin revokes one or all of them, disables, enables or deletes the user, and with `PersonalData_Export` exports the user's data. Nobody disables or deletes themselves, so their own page offers neither. The page and everything on it take elevated access (`sessions.md`).
- **Disabling a user** keeps them out until an admin enables them again. It ends every session of theirs, the ones the apps they connected hold included (`connected-apps.md`), and no way to sign in works: once they prove the account is theirs, each says it is disabled and to contact support (`sign-in.md`). The list and the user's page mark who is disabled, disabling asks first, and the activity log has both (`audit-log.md`). Nobody disables themselves.
<!--#if (multitenant == true)-->
  That is what `Users_Manage_Global` does, whichever tenant the user is in. With `Users_Manage` alone it reaches only the tenant the admin is signed into: the user's sessions in it end, and they can't enter it, while they still sign in and use their other tenants (`tenants.md`). The user's page tells the two apart, "Account disabled" and "Disabled in this tenant", and enabling undoes one at a time: the account first, for whoever may, and what a tenant disabled stays as that tenant left it.
<!--#endif-->
  - Acceptance: a disabled user's device is told so at its next refresh. Their password, mailed or texted code, Google sign-in, passkey, password reset and connected app are each refused, and all of them work again once they are enabled. Someone typing a wrong password gets the answer any account gives.
<!--#if (multitenant == true)-->
  - Acceptance: a tenant's admin disables a member, who is then refused that tenant alone; disabling someone outside the tenant is not found. A global admin then disables the account, which every tenant of the user shows, and no tenant's admin can enable it.
<!--#endif-->
- **The User groups page** (`AppFeatures.UserGroupsPage`: `Notifications_Send`, which `Roles_Manage` includes, or `Roles_Manage` in an app without notifications) lists the groups. With `Roles_Manage` it creates, renames and deletes them, and shows its other tabs:
  - **Members** adds and removes users, in lists searched and loaded as they scroll. The lists tell who a user is, not their gender or birth date.
  - **Features** searches the features by name and description, shows how many are granted, and grants or revokes one, or every feature of one of their groups at once.
  - **Quota** sets each quota the caller may set, with the app-wide default shown when the group sets none. Whoever may set none doesn't see the tab, here or on the Users page.
<!--#if (notification == true || signalR == true)-->
  - **Notify** sends a message to every member, with an optional page of the app to open (`push-notifications.md`). The page must be one of the app's own addresses, never an outside one.
<!--#endif-->
- **Saving says what is wanted, not what to flip.** Someone is put in a group or taken out of it, and doing so twice changes nothing. Giving a feature that is there already succeeds, and clearing a quota clears whatever number it has by then. What one click gives or takes away is saved together or not at all.
  - Acceptance: two admins with the page open both take the same member out, who is then out of the group.
- **Deleting says what is lost**: with a user their account and what the app keeps of them, with a group what it gives its members.
- **A refused group name** says why under its field, in the dialog that stays open.
- **A list or a tab that couldn't be read says so** and offers to try again. It never reads as empty.
- **The arrow keys move through a list**, and Enter or a click opens the row. Where the open row takes the list's place, closing it puts the focus on that row again.
- Both pages need a privileged session and elevated access (`sessions.md`).
- **The open user or group is in the page's address** (`?id=`, and `?tab=` opens it on one of its tabs), so a link, a reload and Back find it. Opening one from the list is one step for Back, going from one to the next isn't another. A user's page names their groups, each a link to that group, for whoever holds `Roles_Manage`, and the activity log's rows link to the user or the group they are about.
  - Acceptance: the address of an open group, sent to another admin, opens that group once they confirm it's them. The address of a user who was deleted says the user isn't found, over the list.
<!--#if (multitenant == true)-->
- **The Users page lists the tenant the admin is signed into**: its members who accepted their invitation, their sessions in it, and how many of them are online there. `Users_Manage_Global` lists every tenant's users together, with all their sessions, and includes `Users_Manage`: deleting or disabling a user there reaches the account, where `Users_Manage` alone removes them from the tenant or disables them in it, and exporting a user's data, which spans every tenant of the account, needs it beside `PersonalData_Export`. Global admins hold it, and tenant admins don't. On the page of somebody who isn't in the admin's tenant, the Features tab says to invite them first. Deleting without `Users_Manage_Global` says that they leave this tenant and keep their account.
  - Acceptance: a tenant admin's Users page doesn't list a user outside their tenant until they are given `Users_Manage_Global`, without `Tenant_Manage_Global`, and then it does.
- **Each tenant has its own groups** (`tenants.md`). A tenant admin sees and manages only their tenant's groups, and adds only the tenant's members who accepted their invitation. So does a global admin, since the group gives nothing outside its tenant. A global admin sees the selected tenant's groups and those of no tenant, which are `g-admin` and the sample groups. People of other tenants are shown on them, and added to a group of no tenant, only by a holder of `Users_Manage_Global`. A message from a tenant's group reaches its members only on the sessions signed into that tenant.
- **A user's own features and quotas belong to the tenant they were given in**, and hold only while the user is signed into it. A quota that only a feature's holders set, as every quota above is, limits something beyond one tenant, so it is stored without one and holds in every tenant. A feature is given only to the tenant's members, by a global admin too.
<!--#endif-->

## Decisions

- **Features and quotas ride in the access token.** They are read again each time a token is issued, at sign-in and at every refresh, so checking one costs nothing per request. The price is that a change reaches a signed-in user at their next refresh, within the token's 5 minutes, not at once. Giving somebody a group, a feature or a quota is the exception: that asks the database what the giver has, so whoever was just taken out of the admins can't put themselves back. Only somebody Keycloak signs in is taken at their token's word, since what Keycloak gives is stored nowhere else. A feature's value and a quota's claim type are short, like `1.1` or `mx-p-s`, because every one rides in every token, and each must be unique. A setting earns a quota only once code enforces it: a number nothing checks would mean nothing on a group or a user.
- **Claims are an allow-list: features and the quotas in `AppQuotas`.** They are copied into their holders' tokens, so any other claim type a caller could store, like the role `g-admin`, would hand out every feature. `ClaimGrantRules` holds these rules once, for groups and users alike.
- **Admins' features aren't stored.** They are added when the token is read, so what an admin can do changes with the code and needs no data migration.
- **Admins' quotas aren't stored either.** They are added to the stored ones where those are read, when a token is issued (`UserClaimsService`), so a new quota reaches the admin groups at its highest with no seed row or data migration. Unlike the features, they aren't added when the token is read: a quota's ceiling can come from the settings, which the client's token reader doesn't have.
- **A seeded right's id comes from its group and the right itself**, not from its place in the list (`RoleClaimConfiguration`). So a migration that gives `members` a new feature only adds rows, and what admins changed or took away since stays as they left it.
- **A limit for some people is a quota, not the app-wide setting.** Raising the setting, or setting it to `-1`, lifts the limit for every user, not only the ones meant to get more. A group or a user carries the number, the highest wins, and the setting stays the default for everyone else.
<!--#if (multitenant == true)-->
- **A tenant's admin sets none of the app's limits** (2026-12-28, the founder's call, bitfoundation/bitfabric#1262). How many devices have admin access, how long a voice call lasts and how many tenants someone creates are what a plan of the app may sell or what its owner pays for, so an admin who could raise them for their own tenant would undo them. A quota about a tenant's own things, such as how many projects its members open, leaves out `RequiredFeature` in `AppQuotas`: the tenant's admin then sets it.
<!--#endif-->
- **Booleans are features, numbers are quotas.** A switch that some people get is a feature, so the Quota tab only ever holds numbers. A feature on or off for everyone is a feature switch, a setting of the App settings page (`app-settings.md`).
- **A quota's default is a setting on the App settings page** (`app-settings.md`), and a user group's or a user's quota wins over it.
- **Early access, not A/B testing.** Giving a feature to a group first lets chosen people try it; nothing splits users at random or measures the result, so the texts never call it A/B testing.
- **An including feature, not a second grant.** `Users_Manage` includes `Users_View` in code, instead of both being stored for every group that had `Users_Manage`, so no data changes and a group can't end up with one without the other.
- **Only a global admin acts on a global admin.** `Users_Manage` can be given to any group, and a user manager who could revoke a global admin's sessions could throw them out on every sign-in, before they reach the User groups page to take that feature back.
- **Disabled is a state of its own, not a long lockout** (`User.DisabledOn`). A lockout ends by itself, its message says when, and a password reset or a correct code clears it, none of which may happen to someone an admin shut out. A lockout also locks people out of an account someone else guesses at, so the two have to stay tellable apart.
<!--#if (multitenant == true)-->
- **An admin disables as far as they delete** (2026-12-23, the founder's call): a tenant's admin puts the user out of their own tenant (`TenantMembership.DisabledOn`), and a global admin out of the app, sign-in included. Two states rather than one on every membership: a person in no tenant has none, a tenant they join later would let them in, and enabling the account would forget which tenants had disabled them.
- **A tenant left without another user manager is enabled from above.** Its last admin can't be disabled from inside it (`tenants.md`), but a global admin may have done it: a global admin then switches into the tenant and enables them on its Users page, the same button.
<!--#endif-->
- **No email when someone is disabled.** An admin who wants to tell them does, and the sign-in page says it either way.
- **A feature's name is `Resource_Action_Scope`.** The resource is what the action is done on, such as `Todo` in `Todo_Manage`. What every signed-in user may do gets no feature, so there is no `Todo_View_Self`. `_Self` limits the action to the user's own items: `Todo_Manage_Self` lets a user add, edit and delete their own to-do items.
<!--#if (multitenant == true)-->
  A name without a scope reaches every item of the tenant the user is signed into: `Todo_Manage`, given to a user or a group, would manage that tenant's to-do items. `_Global` is for a page that shows every tenant's items together: the Manage all businesses page of `Tenant_Manage_Global`, and the Users page of `Users_Manage_Global`. Everywhere else even a global admin switches into a tenant to see its items, the way the Products page shows one tenant's products, so a resource gets a `_Global` feature only once it has such a page. `System` features act on the whole deployment, which no tenant owns, so they take no scope. A tenant's `t-admin` gets every feature but the `_Global` and `System` ones. The comment on `AppFeatures` says the same.
<!--#else-->
  A name without a scope reaches every item: `Todo_Manage`, given to a user or a group, would manage every to-do item. The comment on `AppFeatures` says the same.
<!--#endif-->
<!--#if (multitenant == true)-->
- **The Users page has a `_Global` feature of its own.** It shows every tenant's users together, so by the naming rule its reach is `Users_Manage_Global`, not `Tenant_Manage_Global`, which is about tenants. One feature sees and manages them, the way `Tenant_Manage_Global` sees and manages every tenant, and it includes `Users_Manage` so a group given it alone opens the page (2026-12-14, the founder's call).
<!--#endif-->

## Open questions

