# Connected apps

## Purpose

Other apps and AI assistants act on a user's behalf over OAuth 2.1: an MCP client such as Visual Studio or an AI chat app, or bit Fabric reading the deployment's health. The app is their authorization server. A user approves an app on the consent page, finds the apps they approved among their sessions and revokes each one, and admins see every app that holds an approval on the Applications page and cut one off for everyone. What an app may reach is a list of resources, each with its scopes, so a new endpoint for other apps is a row in that list, not a token scheme of its own. The app delegates access only: there is no OpenID Connect, so other apps don't sign users in with it.

## Requirements

- **Resources** (`OAuthResources`): one row per endpoint other apps may reach, with its path, the scopes worth asking for, what the endpoint requires of any caller, and what it asks of the session granting a token. A token names one resource and opens only that one: not another resource, and not the app's own API.
<!--#if (signalR == true)-->
  - `/mcp`, scope `chat`: the AI chat's server-side tools (`ai-chat.md`), for any signed-in user. It can't act on the user's device.
<!--#endif-->
  - `/dev-mcp`, scope `dev-mcp`: read-only inspection of the running deployment, for a user with the `DevTools_Use` feature on a two-factor session.
  - `/bitfabric`, scope `bitfabric`: what bit Fabric reads, which is the detailed health report without the failures' error details, and the settings that say what is on and off, never a secret. The endpoints need `Operations_View`, and granting a token for them a two-factor session, as the token reads them unattended.
  - Acceptance: a `dev-mcp` token opens `/dev-mcp` and is refused by the app's API, which the same user's own token opens. Granting `dev-mcp` takes a global admin signed in with two-factor.
- **A scope gives no more than the user holds.** A scope is a named set of `AppFeatures` (`OAuthScopes`), and a token carries those of its features the user holds, read again at every refresh (`users-and-groups.md`). A scope the user can't grant is left out and the consent page says so; a request left with nothing is refused. A request that names no scope gets the resource's own.
  - Acceptance: an ordinary member asked for `dev-mcp` sees that the request can't be authorized, with no Authorize button.
- **No registration.** A client's id is the https address of a metadata document it hosts, which the server fetches, only from a public address, and which has to name that same id. The clients under `OAuth:Clients` in the server's settings are vouched for, with their redirect addresses; bit Fabric is listed there. A client that can't be identified, or a redirect address it didn't register, gets an error on the consent page and is never sent anywhere. A plain http redirect address is accepted only on the client's own machine.
  - Acceptance: a crafted link with somebody else's redirect address never sends the browser, or a code, there. A metadata address whose name resolves into the server's own network isn't fetched.
- **The consent page** (`/oauth-consent`) answers the request for the signed-in user. Signed out, they sign in any way the app offers and come back to the same request. It shows the app's name and the origin it can't fake, the resource, where it sends the user back, the account, what the app will be able to do, what is left out, and whether the app is vouched for or described itself. Authorize hands the app a code, and Cancel tells it the user refused. What the page shows comes from the server, never from its own address. Where the resource needs two-factor, the page says so and leads to the two-factor settings, which bring the user back to the request. In the installed app, the answer goes to the other app through the system, and the page says to switch to it.
  - Acceptance: switching account in the app's menu while the page is open shows the request again for that account, and Authorize grants the account shown. Without the user's access token, from another site or with only their cookie, nothing can be approved.
<!--#if (multitenant == true)-->
- **An approval is for one tenant** (`tenants.md`): the one the request names, if the user is an accepted member of it, otherwise the one the session is in, which the page names. A refresh keeps it, and stops working once the user is no longer an active member, or is disabled in it.
  - Acceptance: after a tenant switch while the page is open, Authorize grants the tenant the page then names, and a refresh keeps it. A tenant the user never joined is refused.
<!--#endif-->
- **Codes and tokens** follow OAuth 2.1, with PKCE S256 only. A code lives 2 minutes (`OAuth:AuthorizationCodeLifetime`), is used once, and only by the client and redirect address it was issued to. An access token lasts as long as the app's own, 5 minutes. A refresh token lasts 7 days (`OAuth:RefreshTokenExpiration`) and is replaced at each use. A refresh is refused once the user's password or other security details changed, they are disabled, or the approval was revoked, and the error says which. It goes on while the account is locked (`sign-in.md`); only a new approval's code waits until the lock is over.
  - Acceptance: a code with another verifier is refused. A code used twice is refused, and what its first use issued is revoked. A refresh token used after its replacement ends the approval, however soon it comes. Of two uses of one code or refresh token at the same moment, one is answered and the other refused, and nothing is revoked. The app's own refresh token can't be traded for one.
- **The user's authorized applications.** Each approval is a session of the user (`sessions.md`), listed in Settings > Sessions under Authorized applications with the app's name, client id and what it may do, and revoked one at a time with elevated access. It isn't a device: it doesn't count toward privileged sessions, never receives the user's codes, doesn't make the user count as online, and an admin's Revoke all sessions leaves it, though disabling the user ends it (`users-and-groups.md`). It is deleted 7 days after its last refresh, and the personal data export lists it (`profile-and-privacy.md`).
  - Acceptance: `/pages/settings?sw-section=sessions` lists bit Fabric under Authorized applications, apart from the devices, with what it may read.
- **The Applications page** (`/oauth-clients`, `OAuthClients_Manage`, elevated access, `sessions.md`) lists every client that holds an approval, configured or self-described, with its origin, client id, redirect addresses and number of active approvals. Revoke access ends every user's approval of that client, and it can be approved again.
  - Acceptance: a self-described client stored nowhere appears with its origin and count. After Revoke access, its refresh token is refused and its count is 0.

## Decisions

- **Consent is an ordinary page of the app.** It calls the server with the user's own access token, so it takes every way of signing in the app has, with no OAuth code of its own.
- **An approval is a session.** So Settings > Sessions lists it and its revoke button ends it, like a device. It is never trusted with codes: somebody else's application must never be where the user's step-up code, second factor or reset token is sent.
- **No client registry.** A modern client describes itself at its own address, so fetching that document and checking that it names itself is the registration; dynamic client registration (RFC 7591), which MCP deprecates, is deliberately left out. The Applications page is assembled from the configured clients and the approvals, and doesn't fetch a self-described client's name, which would be a request per row to hosts nobody here controls. Only a configured client shows as vouched for, because a person here put it in configuration.
- **A scope is a subset of features, intersected with the user's own.** Adding a feature to a scope is the only way to widen what other apps can do, and nobody delegates what they don't hold. Tokens carry no roles: a role would pass every role check wherever the token reaches, and a global admin's would expand into every feature.
- **Approvals last less than the app's own sessions.** A credential held by somebody else's software need not last as long.
- **`bitfabric` is named for bit Fabric, not for one of its jobs**, so what it reads later comes under the same approval, and the consent page lists what an approval given now covers. The failures' error details stay out of what it reads, as one can carry a server name or a connection string.
- **A request without a scope gets the resource's own.** Clients such as Visual Studio send none, and without a default every one of them is turned away.
<!--#if (multitenant == true)-->
- **Managing applications is a `System` feature**, not a `Management` one: a client is registered against the deployment, not a tenant, so a tenant admin doesn't get it.
<!--#endif-->

## Open questions
