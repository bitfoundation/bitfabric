
# bit Boilerplate

The project template every bit Fabric project starts from. Your AI builds your app on it, on your computer, full featured
on web, Android, iOS, Windows, macOS and Linux, and the code, the database and the server are yours.

## Start a project

[bitfabric.co/new](https://bitfabric.co/new) asks what your app needs and writes the one line to run on your computer.
With the .NET SDK installed, these two lines do it too:

```bash
dotnet tool install --global Bit.Cli --version 12.0.0-pre-04
bit new MyApp
```

`bit new` asks what your app needs, installs what your computer still lacks, and makes the project with a trial license
and a first commit. `dotnet new bit-bp` gives you the files alone: run `bit license` in a project made that way to
license it.

## License

Every new project starts with a 30-day trial, with no account and no card. After it, each person's or company's first
project has a free license, a few clicks away, as does every open source project and every charity's own. Any other
project needs a [plan](https://bitfabric.co/pricing). Your app runs without a license, in production and in the stores.
Adding a feature, fixing a bug or releasing a new version needs one.

## Features

###  Modern Web Apps
- **Public facing Web Apps** Pre-render enabled, Ultra-fast, SEO-Friendly Websites using Blazor WebAssembly! [Demo](https://sales.bitfabric.co)
- **AdminPanels** Realtime Dashboard, DataGrid etc. [Demo](https://adminpanel.bitfabric.co/dashboard)
- **Offline-capable PWA** that keeps data and files on the device and syncs them. [Demo](https://todo-offline.bitfabric.co/offline-todo)
- **Blazor WebAssembly standalone** For Azure Static Web Apps, GitHub Pages, Cloudflare Pages etc. [Demo](https://adminpanel-standalone.bitfabric.co)

### Cross-Platform Native Apps
Generate production-ready **Android**, **iOS**, **Windows** and **macOS** apps from a single codebase using .NET MAUI Blazor Hybrid, and a **Linux** app from the same code.

[Demos on Google Play, App Store & Windows EXE](https://bitfabric.co/features)

### Offline Data and Files
**Data and files kept on the device** with **bit Bsync** and **bit BlazeDb**, and synced across Web, Android, iOS, Windows, macOS and Linux, with conflicts merged or left to the user.

### Localization & Globalization
Complete **multi-language support** with **RTL** (Right-to-Left) and **LTR** (Left-to-Right) layout capabilities built-in.

### Advanced Caching
Comprehensive **Data and Response caching**:
- In-memory caching
- Redis caching
- Hybrid (memory + Redis) caching
- Output caching
- CDN Edge caching (Cloudflare integration)
- Browser & Client device caching

### Observability & Monitoring
- **OpenTelemetry** for distributed tracing and metrics
- **Sentry** integration for error tracking
- **Azure Application Insights** for comprehensive monitoring

### Identity & Security
- Passwordless authentication
- Two-factor authentication (2FA)
- Single Sign-On (SSO)
- And more...

### GenAI & RAG
- AI Chatbot integration
- Powerful vectorized database search using embeddings

### Modern Stack
- **ASP.NET Core 10 or 11**, **C# 14**, **.NET Aspire**
- **Entity Framework Core** with multiple database support (SQL Server, PostgreSQL, MySQL, SQLite)
- Flexible file storage (Local, S3, Azure Blob Storage)
- CI/CD pipelines for GitHub Actions

### And more...
All features can be **selectively chosen during project creation** to match your specific requirements!

## Demos
Try it out on [Google Play, App Store, Web, and Windows](https://bitfabric.co/features).

Learn more at [bitfabric.co](https://bitfabric.co), and in the guides on every project's Workbench, at `/boards`.
