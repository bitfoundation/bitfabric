
# bit Boilerplate

The project template every bit Fabric project starts from. Your AI builds your app on it, on your computer, full featured
on web, Android, iOS, Windows and macOS, and the code, the database and the server are yours. Start at
[bitfabric.co](https://bitfabric.co).

## Features

###  Modern Web Apps
- **Public facing Web Apps** Pre-render enabled, Ultra-fast, SEO-Friendly Websites using Blazor WebAssembly! [Demo](https://sales.bitfabric.co)
- **AdminPanels** Realtime Dashboard, DataGrid etc. [Demo](https://adminpanel.bitfabric.co)
- **Offline-capable PWA** with client-side database and sync feature. [Demo](https://todo-offline.bitfabric.co/offline-todo)
- **Blazor WebAssembly standalone** For Azure Static Pages, GitHub Pages, Cloudflare Pages etc. [Demo](https://adminpanel-standalone.bitfabric.co)

### Cross-Platform Native Apps
Generate production-ready **Android**, **iOS**, **Windows**, and **macOS** applications from a single codebase using .NET MAUI Blazor Hybrid.

[Demos on Google Play, Apple Store & Windows EXE](https://bitfabric.co/features)

### Client-Side Offline Database
Full **Entity Framework Core + SQLite** support on the client side with data synchronization across Web, Android, iOS, Windows, and macOS platforms.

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

## Getting Started
Create a project that's ready to run, on Windows, macOS or Linux, with the [bit CLI](https://www.nuget.org/packages/Bit.Cli):

```bash
dotnet tool install --global Bit.Cli --version 11.0.0-pre-25
bit new MyApp
```

Pick the options on the [create project page](https://bitfabric.co/new), which builds the command. `bit new` installs what the project needs and leaves it built, with git, its first migration and your IDE open.

Learn more at [bitfabric.co](https://bitfabric.co), and in the 30-part documentation in every project's `.docs` folder.
