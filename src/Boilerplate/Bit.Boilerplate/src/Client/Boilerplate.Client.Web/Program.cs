//+:cnd:noEmit
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Options;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;
using Bit.Butil;

namespace Boilerplate.Client.Web;

public static partial class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebAssemblyHostBuilder.CreateDefault(args);

        var js = (IJSInProcessRuntime)builder.Services.BuildServiceProvider().GetRequiredService<IJSRuntime>();
        PerfMarks.Now = name => js.Invoke<double>("perfNow", name);
        PerfMarks.Mark("dotnet-main");

        // Let automated tests pass configuration (e.g. the ServerAddress) into the Blazor WebAssembly app through a
        // `startupParams` JS function they inject before the app boots, overriding the app's own configuration, so that
        // the Playwright tests run under WebAssembly talk to the test server (See AppTestServer.Start).
        // More info: https://stackoverflow.com/questions/60831359/how-are-string-args-passed-to-program-main-in-a-blazor-webassembly-app
        try
        {
            var startupParams = js.Invoke<string[]>("startupParams");
            var configData = startupParams.Select(p => p.Split('=', 2)).ToDictionary(p => p[0], p => p[1]);
            builder.Configuration.AddInMemoryCollection(configData!);
        }
        catch { }

        AppEnvironment.Set(builder.HostEnvironment.Environment);

        builder.Configuration.AddClientConfigurations(clientEntryAssemblyName: "Boilerplate.Client.Web");

        var savedAppSettings = builder.Configuration.AddSavedAppSettings<ClientWebSettings>();
        SavedAppSettingsService.Load(savedAppSettings, () => js.Invoke<string?>("localStorage.getItem", SavedAppSettingsService.StorageKey));

        if (Environment.GetEnvironmentVariable("__BLAZOR_WEBASSEMBLY_WAIT_FOR_ROOT_COMPONENTS") != "true")
        {
            AppPlatform.IsWasmStandalone = true;

            builder.RootComponents.Add<HeadOutlet>("head::after");
            PerfMarks.Search = js.Invoke<string>("perfSearch");
            if (PerfMarks.Search.Contains("bare")) builder.RootComponents.Add<Boilerplate.Client.Web.Components.PerfRoot>("#app-container");
            else builder.RootComponents.Add<Routes>("#app-container");
        }

        builder.ConfigureServices();

        var host = builder.Build();
        PerfMarks.Mark("host-built");

        //#if (framework == 'net11.0')
        foreach (var startupValidator in host.Services.GetServices<IAsyncStartupValidator>())
        {
            await startupValidator.ValidateAsync();
        }
        //#else
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        host.Services.GetService<IStartupValidator>()?.Validate();
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
        //#endif

        AppDomain.CurrentDomain.UnhandledException += (_, e) => LogException(e.ExceptionObject, reportedBy: nameof(AppDomain.UnhandledException), host);
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            LogException(e.Exception, nameof(TaskScheduler.UnobservedTaskException), host);
            e.SetObserved();
        };

        if (CultureInfoManager.InvariantGlobalization is false)
        {
            var navigationManager = host.Services.GetRequiredService<NavigationManager>();

            var culture = new Uri(navigationManager.Uri).GetCulture() ?? // 1- Culture query string OR Route data request culture
                          CultureService.ExtractUiCulture(await host.Services.GetRequiredService<Cookie>().GetValue(CultureService.CultureCookieName)) ?? // 2- User settings
                          CultureInfo.CurrentUICulture.Name; // 3- OS/Browser settings

            CultureInfoManager.SetCurrentCulture(culture);
        }

        await using var body = await host.Services.GetRequiredService<Dom>().Body();
        await (await body.AsElementReference())!.Value.AddClass("bit-blazor-wasm");

        PerfMarks.Mark("run");
        await host.RunAsync();
    }

    private static void LogException(object? error, string reportedBy, WebAssemblyHost host)
    {
        if (host.Services is IServiceProvider services && error is Exception exp)
        {
            services.GetRequiredService<ClientExceptionHandlerBase>().Handle(exp, parameters: new()
            {
                { nameof(reportedBy), reportedBy }
            }, displayKind: AppEnvironment.IsDevelopment() ? ExceptionDisplayKind.NonInterrupting : ExceptionDisplayKind.None);
        }
        else
        {
            _ = System.Console.Error.WriteLineAsync(error?.ToString() ?? "Unknown error");
        }
    }
}
