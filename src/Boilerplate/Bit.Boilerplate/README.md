## Welcome!

Thank you for creating a new project with bit Fabric! We appreciate your trust in our platform and are excited to see what you'll build.

## On another computer, or a teammate's

Open [bitfabric.co/setup](https://bitfabric.co/setup), paste this repository's address and copy the line it gives for that
computer into a terminal there. It installs what's missing, clones the project, signs in to GitHub in the browser when the
repository is private, gets the project ready and opens it in VS Code.

## Sample accounts

So that the app is usable and testable the moment it is generated, a new database on a developer's computer starts with
these accounts. Their password is in `src/Server/Boilerplate.Server.Api/Infrastructure/Data/FirstAccounts.cs`, which adds them:

| E-mail | Role |
|---|---|
| `test@bitfabric.co` | `g-admin` - global administrator |
<!--#if (multitenant == true)-->
| `willow-admin@bitfabric.co` | `t-admin` of the sample `willow` tenant, which every host shows that is no other tenant's |
| `willow-user@bitfabric.co` | member of the sample `willow` tenant, in its `members` group |
| `summit-admin@bitfabric.co` | `t-admin` of the sample `summit` tenant |
| `summit-user@bitfabric.co` | member of the sample `summit` tenant, in its `members` group |
<!--#endif-->

A deployed app has none of them. It starts with one global administrator, who signs in with a code sent to the email you
set in `Identity:FirstAdminEmail`.

## Monitoring your project

Register your project at [bitfabric.co](https://bitfabric.co) for health checks and monitoring, SLA tracking, accessibility
and performance checks, a status page and more.

## Documentation

To help you get started, we have comprehensive documentation available. You can find detailed guides, samples, and more at:

[bitfabric.co](https://bitfabric.co)

If you have any questions, ask your AI agent: it reads this project's instructions and skills. You can also ask the
assistant at [bitfabric.co](https://bitfabric.co), by chat or by voice.

The **bit platform** team.
