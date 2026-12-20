using Microsoft.Extensions.Hosting;

var builder = DistributedApplication.CreateBuilder(args);

// `aspire publish` turns the application model into the Docker Compose project the CD deploys to the server, the Aspire
// dashboard included; run mode leaves this resource out of the model. See `ConfigureDockerComposePublishing` below.
var compose = builder.AddDockerComposeEnvironment("compose");

// Check out appsettings.Development.json for credentials/passwords settings.

// Redis cache for FusionCache hybrid caching (L2 cache) and SignalR backplane - no persistence needed
var redisCache = builder.AddRedisCache();

// Redis for Hangfire background jobs, and distributed locking - persistent with AOF for durability
var redisPersistent = builder.AddRedisPersistent();

var postgresDatabase = builder.AddPostgreSQL();

var s3Storage = builder.AddS3Storage();

// Development only: a deployed server takes its embeddings from the OpenAI-compatible provider its
// settings name.
var embedding = builder.ExecutionContext.IsRunMode ? builder.AddTextEmbeddingsInference() : null;

// The performance and accessibility scans: Lighthouse and Chrome in a container of bit Fabric's own, which the api calls.
var lighthouse = builder.AddLighthouse();

// AddProject stays, its obsolete warning suppressed: Aspire's watch doesn't hot reload AddDotnetProject's projects yet (See
// bitfabric-internal/specs/workarounds.md).
#pragma warning disable CS0618
var serverWebProject = builder.AddProject("serverweb", "../Bit.Fabric.Server.Web/Bit.Fabric.Server.Web.csproj")
    .WithExternalHttpEndpoints()
    .WithSingleProcessRebuild();
#pragma warning restore CS0618

// Adding health checks endpoints to applications in non-development environments has security implications.
// See https://aka.ms/dotnet/aspire/healthchecks for details before enabling these endpoints in non-development environments.
if (builder.Environment.IsDevelopment())
{
    serverWebProject.WithHttpHealthCheck("/alive");
}

// bitfabric.co: the public pages, the new project page and what AI agents and search engines read (See
// bitfabric-internal/specs/home-page.md). The app, serverweb, is app.bitfabric.co.
#pragma warning disable CS0618
var landingPageProject = builder.AddProject("landingpage", "../../LandingPage/Bit.Fabric.LandingPage.Server/Bit.Fabric.LandingPage.Server.csproj")
    .WithExternalHttpEndpoints()
    .WithSingleProcessRebuild();
#pragma warning restore CS0618

if (builder.ExecutionContext.IsRunMode)
{
    landingPageProject.WithOtlpExporter(OtlpProtocol.HttpProtobuf);
}

if (builder.Environment.IsDevelopment())
{
    landingPageProject.WithHttpHealthCheck("/alive");
}

#pragma warning disable CS0618
var serverApiProject = builder.AddProject("serverapi", "../Bit.Fabric.Server.Api/Bit.Fabric.Server.Api.csproj")
    .WithExternalHttpEndpoints();
#pragma warning restore CS0618

// Adding health checks endpoints to applications in non-development environments has security implications.
// See https://aka.ms/dotnet/aspire/healthchecks for details before enabling these endpoints in non-development environments.
if (builder.Environment.IsDevelopment())
{
    serverApiProject.WithHttpHealthCheck("/alive");
}

if (builder.ExecutionContext.IsRunMode)
{
    // An OAuth client arrives at /oauth/authorize without an origin, so without WebAppUrl the api sends it to a consent
    // page on its own host, which has none (404). A deployment sets it in cd-template.yml.
    serverApiProject.WithEnvironment("WebAppUrl", serverWebProject.GetEndpoint("http"));
    // The pages the AI evaluation reads are the landing page's. A deployment sets it in cd-fabric.yml.
    serverApiProject.WithEnvironment("LandingPageUrl", landingPageProject.GetEndpoint("http"));
    landingPageProject.WithEnvironment("ServerAddress", serverApiProject.GetEndpoint("http"));
}

serverWebProject.WithReference(serverApiProject);
serverApiProject.WithReference(postgresDatabase).WaitFor(postgresDatabase);
serverApiProject.WithReference(s3Storage);
if (embedding is not null)
{
    serverApiProject.WithEnvironment("AI__HuggingFace__EmbeddingEndpoint", embedding.GetEndpoint("http"));
}
serverApiProject.WithEnvironment("Monitoring__LighthouseUrl", lighthouse.GetEndpoint("http"));
serverApiProject.WithReference(redisCache).WaitFor(redisCache);
serverWebProject.WithReference(redisCache).WaitFor(redisCache);
serverWebProject.WithReference(redisPersistent).WaitFor(redisPersistent); // Its Data Protection keys
landingPageProject.WithReference(redisPersistent).WaitFor(redisPersistent); // Its Data Protection keys
serverApiProject.WithReference(redisPersistent).WaitFor(redisPersistent);

// Published, cloudflared connects straight to the projects (no reverse proxy). Running, there is no tunnel: bit share gives
// the app a public link when the user asks for one.
builder.AddCloudflareTunnels(serverWebProject, landingPageProject
    , serverApiProject
    );

// DbGate, the one web UI for the database and Redis. In run mode it starts from the Aspire dashboard.
builder.ConfigureDbGate();

// The Workbench is deployed to Test only, open to everyone like the template's Workbench demo (See the deploy skill). In run
// mode it isn't a resource: it runs with dotnet watch in its own folder (See the workbench skill).
#pragma warning disable CS0618
var deployedWorkbench = builder.ExecutionContext.IsPublishMode && builder.Environment.EnvironmentName is "Test"
    ? builder.AddProject("workbench", "../../Workbench/Bit.Fabric.Workbench.csproj").WithExternalHttpEndpoints()
    : null;
#pragma warning restore CS0618

// Publish mode only: the registry the images go to, the migrations service, health checks, restart policies, the
// dashboards on the server's loopback and the settings the deployed server reads from the deploy job.
builder.ConfigureDockerComposePublishing(compose, serverWebProject, landingPageProject
    , serverApiProject
    , lighthouse
    , deployedWorkbench
    );

if (builder.ExecutionContext.IsRunMode) // The following project is only added for testing purposes.
{
    // Blazor WebAssembly Standalone project. Its dev server listens on its launch profile's address itself, not on a port
    // Aspire gives it, so that endpoint has no proxy in front of it, which would hold the same port.
#pragma warning disable CS0618
    builder.AddProject("clientwebwasm", "../../Client/Bit.Fabric.Client.Web/Bit.Fabric.Client.Web.csproj")
        .WithEndpoint("http", endpoint => endpoint.IsProxied = false)
        .WithExplicitStart()
        .WithSingleProcessRebuild();
#pragma warning restore CS0618

    var mailpit = builder.AddMailPit("smtp") // For testing purposes only, in production, you would use a real SMTP server.
        .WithOtlpExporter()
        .WithDataVolume("mailpit");

    serverApiProject.WithReference(mailpit);

    if (OperatingSystem.IsWindows())
    {
        // Blazor Hybrid Windows project.
#pragma warning disable CS0618
        builder.AddProject("clientwindows", "../../Client/Bit.Fabric.Client.Windows/Bit.Fabric.Client.Windows.csproj")
            .WithExplicitStart();
#pragma warning restore CS0618
    }

    // Without Docker or Podman the projects still run, only the containers are missing.
    builder.RunWithoutContainerRuntime();

    // Keeps the containers alive between runs and stops them once the app host hasn't run for 15 minutes.
    builder.UsePersistentContainers();

    builder.RemoveWildcardEndpoints();
}

await builder
    .Build()
    .RunAsync();
