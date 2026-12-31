# Push notifications and in-app messages

## Purpose

How the app reaches its users beyond the page they are on.
<!--#if (notification == true)-->
Push notifications reach a device even while the app is closed, and a tap opens the page of the app they name.
<!--#endif-->
<!--#if (signalR == true)-->
In-app messages reach the app while it is open, as a system notification or a snack bar.
<!--#endif-->
Each device's user turns notifications on or off, admins notify a user group from the User groups page (`users-and-groups.md`), and the sign-in flow sends its codes this way too. A new kind of notification picks its recipients and goes through these channels, not a channel or a subscription table of its own.

## Requirements

- **Notifications are off on a device until its user turns them on.** The Notifications switch in the app menu asks for the platform's permission on that click and stores the choice on the device, for every notification the app sends. Signed in, the choice is also kept on the session, and a later sign-in on the device carries it over; Settings' Sessions section and the Users page show each session's choice (`sessions.md`). Turning it on sends a welcome notification that proves the setup works, and turning it off stops them all.
<!--#if (notification == true)-->
  - Turning it on subscribes the device to push, and turning it off deletes the device's subscriptions. Where the platform refuses push, the switch stays on and says push is blocked under it.
  - Acceptance: the switch starts off; in a browser that denies notifications, turning it on records the choice and shows the blocked message; the welcome push reaches the device that just subscribed and no other.
- **Platforms.** Web Push, signed with the VAPID keys, in browsers and the installed PWA (on iPhone and iPad only for the app added to the Home Screen); Firebase Cloud Messaging on Android; APNs on iOS and macOS. The server's settings hold the credentials under `AdsPushVapid`, `AdsPushFirebase` and `AdsPushAPNS`.
- **A device's subscription follows whoever uses it.** Each account signed in on a device has its own subscription there, and the device has at most one more for nobody, so a push about an account reaches the device while another account is active on it. An account locked with a PIN (`sign-in.md`) gets none on that device, sign-in codes included, until it is opened again. Whoever signs in next takes the device over, even if the previous user never signed out, and an account that signs out stops getting pushes there. A subscription lasts a month from its last renewal, each change of user renews it, and a daily job deletes expired ones. It records the device's app version and IP, so a push can be aimed at the devices on a version.
<!--#if (cloudflare == true)-->
  - Behind Cloudflare it records the device's country and city too.
<!--#endif-->
  - Acceptance: another user on the same device takes it over; an account that signs out loses its subscription while the device's other accounts keep theirs; turning notifications off removes the device's subscription, also on a device that never had one.
- **Only a subscription that can be delivered to is stored.** Subscribing is open to signed-out devices and limited to 30 requests a minute per caller, each of at most 16 KB. A browser's subscription must name an `https` address of a known push service (Google's, Mozilla's, Microsoft's or Apple's) with its keys, and a native one its device token, or it is refused and nothing is stored.
  - Acceptance: an address such as localhost or the cloud's metadata service is refused, Chrome's, Firefox's, Edge's and Safari's push services are accepted, and a signed-out burst is throttled.
- **Who gets a push** is a filter of the sender's, given to `PushNotificationService.RequestPush`, which answers how many devices it was queued for. Sessions whose notifications are off are left out, and each device gets a push once, however many accounts it holds. A push about a user's own account (`UserRelatedPush`), such as a sign-in code, skips devices not opened for longer than `Identity:RefreshTokenExpiration` (14 days), and on a device with several accounts it names the account in its title and opens the page it names, if any, as that account. Without a filter, a push goes to 100 devices picked at random.
<!--#if (multitenant == true)-->
  - Without a filter, only the current tenant's devices are picked.
<!--#endif-->
  - Acceptance: a device with several accounts gets a push for the device once, and a push about one of its accounts names it and opens its page with it.
- **A background job sends them**, ten at a time. A push a platform refuses is reported in one error naming a failed subscription for each kind of failure, and isn't sent again.
- **A tap opens the page the push names.** On the web the service worker brings an open window of the app to that page, or opens one; the native apps open it as a link into the app, and the home page for an address outside it.
- **Personal data.** A user's push subscriptions are part of their data export, and deleting the account deletes them (`profile-and-privacy.md`).
<!--#endif-->
<!--#if (signalR == true)-->
- **In-app messages** reach the open tab or app of the sessions the server picks, with an optional page of the app. One shows as a system notification where the device allows it, a click opening its page, and as a snack bar otherwise. They reach every platform, the Windows apps included.
<!--#endif-->
- **Notifying a user group.** The Notify tab of a user group (`users-and-groups.md`) needs elevated access, and sends a message of up to 1,000 characters, with an optional page of the app, to every member on each device and session whose notifications are on. Each one leaves a row in the activity log with who sent it, its text and its page (`audit-log.md`).
<!--#if (notification == true && signalR == true)-->
  - The sender's tab shows the push job's progress.
<!--#endif-->
- **Codes reach the user's other devices.** The sign-in flow's one-time codes (`sign-in.md`) and the elevated access code (`sessions.md`) also go to the user's trusted sessions whose notifications are on.

## Decisions

<!--#if (notification == true)-->
- **The device id is the device's credential**, so whoever presents one gets that device's subscription, with no check that it belongs to the caller. On the web it is made of the subscription's own encryption keys, and on Apple devices it is the vendor's device id: it can't be guessed, leaves the device only to subscribe, and whoever holds a browser's already holds the secret its pushes are encrypted with. An ownership check would lock out the device itself far more often than an attacker, since cleared storage or expired tokens leave a session behind that the device can no longer prove, and a shared device's pushes belong to whoever signs in next.
- **Only push services' addresses are stored**, because the server later sends to every address it stores, so it never takes one of the caller's choosing.
- **A push about an account skips idle devices.** A device not opened for longer than a refresh token lasts has lost its session, and its user is signed out as soon as they open the app, so something like a sign-in code is no use there. It is the same window after which those sessions are deleted (`sessions.md`).
- **Expired subscriptions are deleted.** Every send skips them already, so they would only keep a device id and its push keys on file; a device that comes back subscribes again.
<!--#endif-->
- **The page a notification opens is one of the app's own addresses.** A notification with the app's name and icon that opened another site would be a phishing tool, so the Notify tab refuses any other address.
- **The switch stores the user's choice even where the platform refuses its permission.** The permission decides whether the platform can deliver a notification, not whether the user wants them.
<!--#if (signalR == true)-->
  In-app messages need no permission at all.
<!--#endif-->

## Open questions
<!--#if (notification == true)-->
- The Windows apps get no push: their `WindowsPushNotificationService` isn't implemented, and the device never subscribes.
<!--#endif-->
<!--#if (notification == true && signalR == true)-->
- A device with the app open gets the same message both as an in-app message and as a push: the app reports whether it showed the in-app one, but the server doesn't use that to skip the push yet.
<!--#endif-->
