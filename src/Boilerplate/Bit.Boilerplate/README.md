## Welcome!

Thank you for creating a new project with bit Fabric! We appreciate your trust in our platform and are excited to see what you'll build.

## On another computer, or a teammate's

Open [bitfabric.co/setup](https://bitfabric.co/setup), paste this repository's address and copy the line it gives for that
computer into a terminal there. It installs what's missing, clones the project, signs in to GitHub in the browser when the
repository is private, gets the project ready and opens it in VS Code.

## Seeded accounts

So that the app is usable and testable the moment it is generated, the database seed
(`src/Server/Boilerplate.Server.Api/Features/Identity/Configurations/UserConfiguration.cs`) creates
pre-confirmed accounts whose password is **`12345678`**:

| E-mail | Password | Role |
|---|---|---|
| `test@bitfabric.co` | `12345678` | `g-admin` - global administrator |
<!--#if (multitenant == true)-->
| `willow-admin@bitfabric.co` | `12345678` | `t-admin` of the seeded `willow` tenant, which every host shows that is no other tenant's |
| `willow-user@bitfabric.co` | `12345678` | member of the seeded `willow` tenant, in its `members` group |
| `summit-admin@bitfabric.co` | `12345678` | `t-admin` of the seeded `summit` tenant |
| `summit-user@bitfabric.co` | `12345678` | member of the seeded `summit` tenant, in its `members` group |
<!--#endif-->

These passwords are for development and are not for Production: the first deployment still creates the accounts, so
change the passwords right after it.


## Monitoring your project

Register your project at [bitfabric.co](https://bitfabric.co) for health checks and monitoring, SLA tracking, accessibility
and performance checks, a status page and more.

## Documentation

To help you get started, we have comprehensive documentation available. You can find detailed guides, samples, and more at:

[bitfabric.co](https://bitfabric.co)

If you have any questions, ask your AI agent: it reads this project's instructions and skills. You can also ask the
assistant at [bitfabric.co](https://bitfabric.co), by chat or by voice.

The **bit platform** team.
