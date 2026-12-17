//+:cnd:noEmit
using Bit.Bonboarding;
using Bit.Bcrdt;
using Microsoft.Extensions.Localization;
using Boilerplate.Shared.Features.Identity;
using Boilerplate.Shared.Features.Attachments;
using Boilerplate.Shared.Features.Audit;
using Boilerplate.Shared.Features.BackgroundJobs;
using Boilerplate.Workbench.Components.Pages.AppPages.Audit.Data;
using Boilerplate.Workbench.Components.Pages.AppPages.BackgroundJobs.Data;
//#if (module == "Admin")
using Boilerplate.Shared.Features.Dashboard;
using Boilerplate.Shared.Features.Products;
using Boilerplate.Workbench.Components.Pages.AppPages.Dashboard.Data;
using Boilerplate.Workbench.Components.Pages.AppPages.Products.Data;
//#endif

namespace Boilerplate.Workbench.Infrastructure.Extensions;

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
            // What a link of the app's own pages opens in a view (See PreviewPage.StayInThePreview).
            services.AddScoped<WorkbenchAppLinks>();
            services.AddSingleton<WorkbenchScreenshotService>();
            services.AddSingleton(_ => new WorkbenchScreenshotLimiter(configuration));
            services.AddSingleton<WorkbenchSnapshots>();
            services.AddScoped<AssistantService>();
            //#if (IsInsideProjectTemplate == true)
            services.AddScoped<BuildingsService>();
            services.AddScoped<ShiftsService>();
            //#endif

            // The app's own pages, on stand-ins of its server: the settings page on the view's sample account, through the
            // user and attachment controllers and the device's passkeys, the dashboard on a sample product catalog, the
            // activity log and the Products page on the activity log's sample rows, and the Background jobs page on the sample
            // jobs of BackgroundJobsSamples.
            services.AddScoped<SettingsSampleAccount>();
            services.AddScoped<IUserController, WorkbenchUserController>();
            services.AddScoped<IAttachmentController, WorkbenchAttachmentController>();
            services.AddScoped<IWebAuthnService, WorkbenchWebAuthnService>();
            services.AddScoped<WorkbenchScenarioSignOut>();
            //#if (ads == true)
            services.AddScoped<IAdsService, WorkbenchAdsService>();
            //#endif
            services.AddScoped<IAuditController, WorkbenchAuditController>();
            services.AddScoped<IBackgroundJobsController, WorkbenchBackgroundJobsController>();
            //#if (module == "Admin")
            services.AddScoped<IDashboardController, WorkbenchDashboardController>();
            services.AddScoped<IProductController, WorkbenchProductController>();
            //#endif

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

            // The pages' stores, saved per view in IndexedDB, so a reload and a screenshot keep what was done on a page.
            services.AddBitBlexServices(options => options.DevToolsName = "bit Workbench");
            services.AddBitBlexStore<WorkbenchStore>();
            services.AddBitBlexStore<ChromeStore>();
            services.AddBitBlexStore<MinimalLandingStore>();
            services.AddBitBlexStore<AssistantStore>();
            services.AddBitBlexStore<SettingsStore>();
            //#if (IsInsideProjectTemplate == true)
            services.AddBitBlexStore<BuildingsStore>();
            services.AddBitBlexStore<ShiftsStore>();
            services.AddBitBlexStore<PaymentsBoardStore>();
            services.AddBitBlexStore<PaymentsPicksStore>();
            //#endif
            services.AddBitBlexStore<GuideStore>();
            services.AddBitBlexStore<ApiODataBoardStore>();
            services.AddBitBlexStore<ForceUpdateBoardStore>();
            services.AddBitBlexStore<ResponseCachingBoardStore>();
            services.AddBitBlexStore<CiCdBoardStore>();
            services.AddBitBlexStore<BlazorHybridBoardStore>();
            //#if (database == "PostgreSQL" || database == "SqlServer")
            //#if (module == "Admin" || module == "Sales")
            services.AddBitBlexStore<SemanticSearchBoardStore>();
            //#endif
            //#endif
            services.AddBitBlexStore<WorkbenchDeviceStore>();
            services.AddScoped<IBlexStorage, WorkbenchStateStorage>();
            services.AddBitBlexPersistence();
            // What the reader picks on a board goes to a file of the board's too, where the agent that built it reads it.
            services.AddSingleton<WorkbenchBoardFiles>();
            services.AddScoped<IBitAccentColorStore, ChromeAccentStore>();
            //#if (IsInsideProjectTemplate == true)
            services.AddAuthorizationCore(options => options.AddPolicy(WorkbenchPolicies.ManageBuildings, policy => policy.RequireRole(WorkbenchPolicies.AdminRoles)));
            //#endif

            // Every localizer records the texts it shows, so Edit text mode can trace a text on the page to its resource entry.
            services.AddSingleton<WorkbenchTextRecorder>();
            services.AddSingleton<WorkbenchTextEdits>();
            services.AddTransient(typeof(IStringLocalizer<>), typeof(WorkbenchRecordingLocalizer<>));

            // Inspect mode: each bit BlazorUI component is recorded as it's created and renders its unique id on its root, so a click in a view finds it, and its tag in the code takes parameter changes.
            BitComponentBase.DefaultAutoId = true;
            services.AddSingleton<WorkbenchComponentInstances>();
            services.AddScoped<IComponentActivator, WorkbenchComponentActivator>();
            services.AddSingleton<WorkbenchComponentEdits>();

            // The review: a Bcrdt document kept in WorkbenchFolders.Reviews, synced to every circuit through the relay and served to the agent over HTTP.
            services.AddSingleton<WorkbenchReviewAgent>();
            services.AddSingleton<WorkbenchProgressAgent>();
            services.AddSingleton<WorkbenchSecrets>();
            services.AddSingleton<WorkbenchReviewAttachments>();
            services.AddSingleton<WorkbenchReviewRelay>();
            services.AddScoped<WorkbenchReviewSession>();
            services.AddBitBcrdtServices(collaboration => collaboration.UseTransport<WorkbenchReviewRelay>().UseInMemoryStore());
            services.AddBitBcrdtDocumentHost(sp => new()
            {
                Store = WorkbenchFolders.Project is null ? new BcrdtInMemoryDocumentStore() : new BcrdtFileSystemDocumentStore(WorkbenchFolders.Reviews),
                ValidateUpdate = context =>
                {
                    // Wakes an agent waiting for comments or for an answer on its task; only the review document is accepted.
                    sp.GetRequiredService<WorkbenchReviewAgent>().Pulse();
                    sp.GetRequiredService<WorkbenchProgressAgent>().Pulse();
                    return ValueTask.FromResult(context.DocumentId == WorkbenchReviewDocument.Id);
                }
            });

            // Lists this Workbench in ~/.bitplatform/workbenches while it runs, where bit CLI finds it.
            services.AddHostedService<WorkbenchRegistration>();
        }
    }
}
