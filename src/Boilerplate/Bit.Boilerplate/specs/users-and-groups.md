# Users and user groups

## Purpose

Who may do what in the app, and how much of it they get. Admins find the app's users on the Users page and put them in user groups (roles, in the code) on the User groups page. A group gives its members features, which are what they may do, and quotas, which are how much of something they get. A new permission is a feature, and a new limit that some people get more of is a quota of a user group. Neither is a setting or a table of its own.

## Requirements

- **A feature is something a user may do.** `AppFeatures` declares them in groups (`Management`, `System`, `AdminPanel`, `Todo`), each with a description the User groups page shows as its tooltip. A page or an endpoint that needs one names it as its policy, and a user gets the features of every group they are in.
  - Acceptance: a member of a group with a feature opens its page and calls its endpoints. Once the feature is taken from the group, the same user is refused at the next refresh of their access token, within 5 minutes, without signing out.
- **A quota is how much a user gets.** The Quota tab of a user group holds the numbers its members get, today Max privileged sessions (`sessions.md`). A user gets the highest value among their groups, `-1` is no limit, and a user whose groups set no value gets the app-wide default in the server's settings (`Identity:MaxPrivilegedSessionsCount`, 3).
  - Acceptance: a user in two groups with 2 and 5 has up to 5 privileged sessions, with `-1` in either one every session is privileged, and once both values are cleared they get the default again.
- **Built-in groups**, which can't be renamed or deleted, and whose features and quotas, for the admin groups, can't be changed:
  - `g-admin`, the global admins, holds every feature.
<!--#if (multitenant == true)-->
  - Each tenant's `t-admin` holds every feature but the `System` ones and managing every tenant.
<!--#endif-->
  - `demo` holds the features that are neither `System` nor `Management` ones, and everyone who signs up joins it.
  - Acceptance: renaming or deleting a built-in group, or changing an admin group's features or quota, is refused with a message saying why. Removing the last global admin is refused, whether one member at a time or by emptying the group.
- **Nobody grants more than they have.** Granting a feature to a group, or adding someone to a group, needs the caller to hold every feature it gives. A Max privileged sessions value above the caller's own, or `-1` when theirs is limited, is refused. Only a global admin adds someone to `g-admin`, deletes a global admin or revokes their sessions.
  - Acceptance: someone who manages groups but lacks a feature can neither grant it nor add a member to a group that has it, and a user manager's attempt to revoke a global admin's sessions is refused.
- **The Users page** (`Users_Manage`) lists the users as they scroll, searches them on the server and shows how many are online. A user's profile is read-only there. Their sessions list the device, the IP, the app version and whether each is privileged, and the admin revokes one or all of them, exports the user's data or deletes the user. Revoking and deleting need elevated access (`sessions.md`).
- **The User groups page** (`Roles_Manage`) creates, renames and deletes groups. Its tabs:
  - **Features** grants or revokes each feature, or every feature of one group at once.
  - **Members** adds and removes users, in lists searched and loaded as they scroll.
  - **Quota** sets Max privileged sessions.
<!--#if (notification == true || signalR == true)-->
  - **Notify** sends a message to every member, with an optional page of the app to open (`push-notifications.md`). The page must be one of the app's own addresses, never an outside one.
<!--#endif-->
- Both pages need a privileged session.
<!--#if (multitenant == true)-->
- **Each tenant has its own groups** (`tenants.md`). A tenant admin sees and manages only their tenant's groups, and adds only the tenant's members who accepted their invitation. A global admin sees the selected tenant's groups and `g-admin`. A message from a tenant's group reaches its members only on the sessions signed into that tenant.
<!--#endif-->

## Decisions

- **Features and quotas ride in the access token.** They are read again each time a token is issued, at sign-in and at every refresh, so checking one costs nothing per request. The price is that a change reaches a signed-in user at their next refresh, within the token's 5 minutes, not at once. A feature's value is short, like `1.1`, because every one rides in every token, and each must be unique.
- **A group's claims are an allow-list: features and Max privileged sessions.** They are copied into its members' tokens, so any other claim type a caller could store, like the role `g-admin`, would hand out every feature.
- **Admins' features aren't stored.** They are added when the token is read, so what an admin can do changes with the code and needs no data migration.
- **A limit for some people is a group's quota, not the app-wide setting.** Raising the setting, or setting it to `-1`, lifts the limit for every user, not only the ones meant to get more. A group carries the number, the highest of a user's groups wins, and the setting stays the default for everyone else.
- **Only a global admin acts on a global admin.** `Users_Manage` can be given to any group, and a user manager who could revoke a global admin's sessions could throw them out on every sign-in, before they reach the User groups page to take that feature back.

## Open questions
