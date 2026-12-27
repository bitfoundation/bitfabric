using Bit.Bcrdt;
using Bit.Bonboarding;
using Bit.Fabric.Shared.Features.AppSettings;
using Bit.Fabric.Shared.Features.Attachments;
using Bit.Fabric.Shared.Features.Audit;
using Bit.Fabric.Shared.Features.Chatbot;
using Bit.Fabric.Shared.Features.Diagnostic;
using Bit.Fabric.Shared.Features.Identity;
using Bit.Fabric.Shared.Features.Identity.OAuth;
using Bit.Fabric.Shared.Features.Licensing;
using Bit.Fabric.Shared.Features.Monitoring;
using Bit.Fabric.Shared.Features.Tenants;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Audit.Data;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Chatbot.Data;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Diagnostic.Data;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Licensing.Data;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Management.Data;
using Bit.Fabric.Workbench.Components.Pages.AppPages.OAuth.Data;
using Bit.Fabric.Workbench.Components.Pages.AppPages.Tenants.Data;
using Bit.Fabric.Workbench.Infrastructure.Services.StandIns;
using Microsoft.Extensions.Localization;

namespace Bit.Fabric.Workbench.Infrastructure.Extensions;

/// <summary>
/// Registers the Workbench's own services: the scenario, sample data, page stores, screenshots, Edit text mode and the review.
/// </summary>
public static class IWorkbenchServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        public void AddWorkbenchServices(IConfiguration configuration)
        {
            services.AddScoped<WorkbenchScenarioState>();
            services.AddScoped<WorkbenchScenarioReporter>();
            // What a link of the app's own pages opens in a view (See PreviewPage.StayInThePreview).
            services.AddScoped<WorkbenchAppLinks>();
            services.AddSingleton<WorkbenchScreenshotService>();
            services.AddSingleton(_ => new WorkbenchScreenshotLimiter(configuration));
            services.AddSingleton<WorkbenchSnapshots>();
            services.AddScoped<AssistantService>();

            // The app's monitoring pages run on every sample of the sample world, through its stand-ins of bit Fabric's
            // controllers that win over Client.Core's, the view's scenario between them, and on stand-ins of what those pages
            // ask the app's client for: this device's notifications, a team to create, the approval page in the customer's own app.
            services.AddScoped(_ => new MonitoringSampleWorld(MonitoringSamples.Create));
            services.AddScoped<IMonitoringSampleScenario, WorkbenchMonitoringScenario>();
            services.AddScoped<IMonitoringsController, SampleMonitoringsController>();
            services.AddScoped<Bit.Fabric.Shared.Features.Projects.IProjectsController, SampleProjectsController>();
            services.AddScoped<IProjectIncidentsController, SampleProjectIncidentsController>();
            services.AddScoped<IProjectScansController, SampleProjectScansController>();
            services.AddScoped<IProjectSlaController, SampleProjectSlaController>();
            services.AddScoped<IStatusPagesController, SampleStatusPagesController>();
            services.AddScoped<IPublicStatusController, SamplePublicStatusController>();
            services.AddScoped<ITenantController, WorkbenchTenantController>();

            // The app's growth page, on the sample worlds of Components/Pages/Growth/Data.
            services.AddScoped<Bit.Fabric.Shared.Features.Growth.IGrowthController, Components.Pages.Growth.Data.WorkbenchGrowthController>();

            // The landing page's services its pages read: bitfabric.co's release notes, which the home page's and the new project
            // page's stories read, as a sample version, and what the landing page's own client registers.
            services.AddScoped<Bit.Fabric.LandingPage.Client.Infrastructure.Api.IReleaseNotesClient, Components.Pages.Site.WorkbenchReleaseNotesController>();
            services.AddScoped<Bit.Fabric.LandingPage.Client.Infrastructure.Services.IBitCliInstallVersion, Bit.Fabric.LandingPage.Client.Infrastructure.Services.ClientBitCliInstallVersion>();
            services.AddScoped<Bit.Fabric.LandingPage.Client.Infrastructure.Services.ISiteText, Bit.Fabric.LandingPage.Client.Infrastructure.Services.NoSiteText>();
            services.AddScoped<Bit.Fabric.LandingPage.Client.Infrastructure.Services.IPageCompleteness, Bit.Fabric.LandingPage.Client.Infrastructure.Services.NoPageCompleteness>();
            services.AddScoped<Bit.Fabric.LandingPage.Client.Infrastructure.Services.LandingAssistant>();
            services.AddSingleton(sp => new Bit.Fabric.LandingPage.Client.Infrastructure.LandingAddresses(sp.GetRequiredService<IConfiguration>()));

            services.AddScoped<WorkbenchPushNotificationService>();
            services.AddScoped<IPushNotificationService>(sp => sp.GetRequiredService<WorkbenchPushNotificationService>());
            services.AddScoped<IExternalNavigationService, WorkbenchApprovalNavigation>();

            // The app's settings page runs on the view's sample account, through stand-ins of the user and attachment
            // controllers and of the device's passkeys. The add project page's notifications step uses the same user stand-in.
            services.AddScoped<SettingsSampleAccount>();
            services.AddScoped<IUserController, WorkbenchUserController>();
            services.AddScoped<IAttachmentController, WorkbenchAttachmentController>();
            services.AddScoped<IWebAuthnService, WorkbenchWebAuthnService>();
            services.AddScoped<WorkbenchScenarioSignOut>();

            // The settings page's Your activity and the activity log, on the activity log's sample rows.
            services.AddScoped<IAuditController, WorkbenchAuditController>();

            // The Background jobs page, on the sample jobs of BackgroundJobsSamples.
            services.AddScoped<Bit.Fabric.Shared.Features.BackgroundJobs.IBackgroundJobsController, Components.Pages.AppPages.BackgroundJobs.Data.WorkbenchBackgroundJobsController>();

            // The rest of the app's own pages, on stand-ins of their controllers (Components/Pages/AppPages/*/Data).
            services.AddScoped<ITenantManagementController, WorkbenchTenantManagementController>();
            services.AddScoped<IChatbotController, WorkbenchChatbotController>();
            services.AddScoped<IAppSettingsController, WorkbenchAppSettingsController>();
            services.AddScoped<IRoleManagementController, WorkbenchRoleManagementController>();
            services.AddScoped<IUserManagementController, WorkbenchUserManagementController>();
            services.AddScoped<IOAuthClientManagementController, WorkbenchOAuthClientManagementController>();
            services.AddScoped<IOAuthController, WorkbenchOAuthController>();
            services.AddScoped<IDiagnosticController, WorkbenchDiagnosticController>();
            services.AddScoped<ILicenseController, WorkbenchLicenseController>();

            // The app's own pages, on stand-ins of its server: the settings page on the view's sample account, through the
            // user and attachment controllers and the device's passkeys, and the dashboard on a sample product catalog.
            services.AddScoped<SettingsSampleAccount>();
            services.AddScoped<IUserController, WorkbenchUserController>();
            services.AddScoped<IAttachmentController, WorkbenchAttachmentController>();
            services.AddScoped<IWebAuthnService, WorkbenchWebAuthnService>();
            services.AddScoped<WorkbenchScenarioSignOut>();

            // The assistant page's chat runs on the sample replies of AssistantService.
            services.AddBitBlazorUIAIServices(ai =>
            {
                ai.UseTransport(sp => sp.GetRequiredService<AssistantService>());
                ai.ConfigureGenerativeUi(components =>
                {
                    components.Register<AssistantSalesCard>("sales_trend");
                    components.Register<AssistantStockCard>("low_stock");
                    // The Theme page's sample of BitAiGenerativeUiView.
                    components.Register<AiWeatherCard>(AiSamples.WeatherCardName);
                });
            });

            // The guides that point at the shell's own controls, between panels and dropdown lists, so a dropdown they point at
            // still opens above the dimmed page.
            services.AddBitBonboardingServices(options => options.ZIndex = 1250);
            services.AddBitBonboardingLocalizer<WorkbenchTourLocalizer>();
            // A view's tours keep their progress in memory, per view, and the Workbench's own guides in the browser, as Bonboarding
            // does by default (See WorkbenchOnboardingStore).
            services.AddScoped<BonboardingBrowserStore>();
            services.AddScoped<IBonboardingStore, WorkbenchOnboardingStore>();

            // The pages' stores, saved per view in IndexedDB, so a reload and a screenshot keep what was done on a page.
            services.AddBitBlexServices(options => options.DevToolsName = "bit Workbench");
            services.AddBitBlexStore<WorkbenchStore>();
            services.AddBitBlexStore<WorkbenchDraftStore>();
            services.AddBitBlexStore<ChromeStore>();
            services.AddBitBlexStore<AssistantStore>();
            services.AddBitBlexStore<SettingsStore>();
            services.AddBitBlexStore<NewProjectAddressStore>();
            services.AddBitBlexStore<Components.Pages.ProjectTelemetry.ProjectTelemetryStore>();
            services.AddBitBlexStore<WorkbenchDeviceStore>();
            services.AddBitBlexStore<Components.Pages.Boards.Deployments.DeploymentsBoardStore>();
            services.AddScoped<IBlexStorage, WorkbenchStateStorage>();
            services.AddBitBlexPersistence();
            // What the reader picks on a board goes to a file of the board's too, where the agent that built it reads it.
            services.AddSingleton<WorkbenchBoardFiles>();
            services.AddScoped<IBitAccentColorStore, ChromeAccentStore>();

            // Every localizer records the texts it shows, so Edit text mode can trace a text on the page to its resource entry.
            services.AddSingleton<WorkbenchTextRecorder>();
            services.AddSingleton<WorkbenchTextEdits>();
            services.AddTransient(typeof(IStringLocalizer<>), typeof(WorkbenchRecordingLocalizer<>));

            // Inspect mode: each bit BlazorUI component is recorded as it's created and renders its unique id on its root, so a click in a view finds it, and its tag in the code takes parameter changes.
            BitComponentBase.DefaultAutoId = true;
            services.AddSingleton<WorkbenchComponentInstances>();
            services.AddScoped<IComponentActivator, WorkbenchComponentActivator>();
            services.AddSingleton<WorkbenchComponentEdits>();

            // The review: a Bcrdt document kept in WorkbenchFolders.Reviews, or in memory in a published copy, synced to every circuit through the relay and served to the agent over HTTP.
            services.AddSingleton<WorkbenchReviewSignal>();
            services.AddSingleton<WorkbenchReviewPresence>();
            services.AddSingleton<WorkbenchReviewAgent>();
            services.AddSingleton<WorkbenchProgressAgent>();
            services.AddSingleton<WorkbenchSecrets>();
            services.AddSingleton<WorkbenchReviewAttachments>();
            services.AddSingleton<WorkbenchReviewRelay>();
            services.AddScoped<WorkbenchReviewSession>();
            services.AddBitBcrdtServices(collaboration => collaboration.UseTransport<WorkbenchReviewRelay>().UseInMemoryStore());
            services.AddBitBcrdtDocumentHost(sp => new()
            {
                Store = CreateReviewStore(sp.GetRequiredService<ILogger<BcrdtFileSystemDocumentStore>>()),
                ValidateUpdate = context =>
                {
                    // Wakes an agent waiting for comments or for an answer on its task; only the review document is accepted.
                    sp.GetRequiredService<WorkbenchReviewSignal>().Pulse();
                    return ValueTask.FromResult(context.DocumentId == WorkbenchReviewDocument.Id);
                }
            });

            // Lists this Workbench in ~/.bitplatform/workbenches while it runs, where bit CLI finds it.
            services.AddHostedService<WorkbenchRegistration>();
        }
    }

    /// <summary>Where the review is kept. The store repairs a damaged file by itself, so the log is what tells that comments are missing, and where their file is.</summary>
    private static IBcrdtDocumentStore CreateReviewStore(ILogger logger)
    {
        if (WorkbenchFolders.Project is null)
            return new BcrdtInMemoryDocumentStore();

        var store = new BcrdtFileSystemDocumentStore(WorkbenchFolders.Reviews);

        store.CorruptionDetected += damage => logger.LogError("The file of the Workbench's comments and tasks was damaged, and some of them are gone: {BytesDiscarded} bytes couldn't be read. The file as it was is kept at {QuarantinePath}.", damage.BytesDiscarded, damage.QuarantinePath);

        return store;
    }
}
