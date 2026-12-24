//+:cnd:noEmit
using Microsoft.JSInterop;
using Microsoft.Extensions.Logging.Abstractions;
using Boilerplate.Client.Core.Infrastructure.Services;
using Microsoft.Extensions.Time.Testing;
//#if (signalR == true)
using Bunit;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Components.Authorization;
using Boilerplate.Client.Web;
using Boilerplate.Client.Web.Infrastructure.Services;
using Boilerplate.Client.Core.Components.Pages.Settings;
//#endif
//#if (signalR == true && multitenant == true)
using Boilerplate.Shared.Features.Tenants.Dtos;
//#endif

namespace Boilerplate.Tests.Features.Ads;

[TestClass]
public class AdsTests
{
    /// <summary>
    /// The Upgrade section waits on the ad network's callbacks, and every way that goes wrong is silent: the section spins
    /// until <c>Init</c> returns, and a cancellation out of it is dropped. So with no ad to show, an ad slot that never
    /// renders, an ad script that never loads, an ad blocker, or a watched ad whose slot is gone, the section ends in a
    /// usable state, retries what failed, and grants a reward once. And the ad script, which sets identifiers the moment it
    /// loads, is never requested before the user agrees to advertising, and is on the very next visit once she does.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task Ads()
    {
        var (noFill, noFillJs, _) = CreateSut();
        noFillJs.OnInit = service => service.AdNotAvailable();
        Assert.AreEqual(AdInitResult.NotAvailable, await noFill.Init("/ad-unit-path"), "With no ad to show, the section spins forever.");

        // A slot that never renders, and an ad script whose request never settles, raise nothing: Init has a deadline of its own.
        foreach (var neverSettles in new[] { false, true })
        {
            var (silent, silentJs, timeProvider) = CreateSut();
            silentJs.OnInit = _ => { };
            silentJs.InitNeverCompletes = neverSettles;

            var initTask = silent.Init("/ad-unit-path");
            Assert.IsFalse(initTask.IsCompleted, "Init gives up before its deadline.");

            timeProvider.Advance(TimeSpan.FromSeconds(15));
            Assert.AreEqual(AdInitResult.NotAvailable, await initTask, neverSettles ? "An ad script that never loads leaves the section spinning forever." : "An ad slot that never renders leaves the section spinning forever.");
        }

        // An ad blocker fails the first visit; the next must try again rather than offer an Upgrade button no slot backs.
        var (blocked, blockedJs, _) = CreateSut();
        blockedJs.OnInit = service => service.ScriptFailed();
        Assert.AreEqual(AdInitResult.ScriptFailed, await blocked.Init("/ad-unit-path"));

        blockedJs.OnInit = service => service.AdReady();
        Assert.AreEqual(AdInitResult.Ready, await blocked.Init("/ad-unit-path"), "A failed init is remembered, so the Upgrade button waits for a reward no slot can grant.");

        var (ready, readyJs, _) = CreateSut();
        readyJs.OnInit = service => service.AdReady();
        // Both granted and closed are raised for a completed reward.
        readyJs.OnWatch = service =>
        {
            service.AdRewardGranted(1, "coin");
            service.AdClosed(1, "coin");
        };

        await ready.Init("/ad-unit-path");
        await ready.Init("/ad-unit-path");
        Assert.AreEqual(1, readyJs.InitCalls, "A re-render defines the ad slot again.");

        Assert.AreEqual(AdWatchResult.Rewarded, await ready.Watch(), "A completed ad grants no reward, or throws where nothing catches it.");

        // Watching destroys the slot, so the next visit builds a new one.
        await ready.Init("/ad-unit-path");
        Assert.AreEqual(2, readyJs.InitCalls, "The next visit's Upgrade button is backed by a destroyed slot.");

        var (noSlot, noSlotJs, _) = CreateSut();
        noSlotJs.OnInit = service => service.AdReady();
        noSlotJs.WatchReturnsTrue = false;
        await noSlot.Init("/ad-unit-path");
        Assert.AreEqual(AdWatchResult.Failed, await noSlot.Watch(), "With no live slot to watch, the Upgrade button spins forever.");

        var (withoutConsent, withoutConsentJs, _) = CreateSut(advertisingConsent: false);
        withoutConsentJs.OnInit = service => service.AdReady();

        Assert.AreEqual(AdInitResult.ConsentRequired, await withoutConsent.Init("/ad-unit-path"));
        Assert.AreEqual(0, withoutConsentJs.InitCalls, "The ad script is requested before the user agreed to advertising.");

        await withoutConsentJs.ConsentService.Set(ConsentCategory.Advertising, granted: true);

        Assert.AreEqual(AdInitResult.Ready, await withoutConsent.Init("/ad-unit-path"), "Once the user agrees, the ad still doesn't show without a restart.");
    }

    //#if (signalR == true)
    /// <summary>
    /// An ad that fails to load offers "Having trouble watching ad?", which takes the user to the AI chat with that
    /// problem, also when the ad loads only once the user agreed to advertising in the Upgrade section itself.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    public async Task UpgradeSectionOffersHelpWhenTheAdFails()
    {
        await using var ctx = CreateUpgradeSectionContext(out var adsService);
        A.CallTo(() => adsService.Init(A<string>._)).ReturnsNextFromSequence(AdInitResult.ConsentRequired, AdInitResult.ScriptFailed);

        var section = ctx.Render<UpgradeAccountSection>();

        var agree = section.WaitForElement("button");
        Assert.AreEqual(AppStrings.AdsConsentAgree, agree.TextContent.Trim());
        Assert.IsFalse(HasTroubleButton(), "An unanswered consent question is offered as trouble with the ad.");

        agree.Click();

        section.WaitForAssertion(() => Assert.IsTrue(HasTroubleButton(), "An ad that fails once the user agreed offers no help."));

        bool HasTroubleButton() => section.FindAll("button").Any(b => b.TextContent.Contains(AppStrings.UpgradeAdHaveTrouble));
    }

    /// <summary>A bUnit context with the services the web app's client registers, and a fake of the ads service.</summary>
    private static BunitContext CreateUpgradeSectionContext(out IAdsService adsService)
    {
        var ctx = new BunitContext();

        ctx.JSInterop.Mode = JSRuntimeMode.Loose;

        var configuration = new ConfigurationManager();
        configuration.AddClientConfigurations(clientEntryAssemblyName: "Boilerplate.Client.Web");
        configuration["ServerAddress"] = "http://localhost/";

        ctx.Services.RemoveAll<HttpClient>();
        ctx.Services.RemoveAll<IAuthorizationService>();
        ctx.Services.RemoveAll<AuthenticationStateProvider>();
        ctx.Services.RemoveAll<IAuthorizationPolicyProvider>();

        ctx.Services.AddSingleton<IConfiguration>(configuration);
        ctx.Services.AddLogging();
        ctx.Services.AddClientWebProjectServices(configuration);
        ctx.Services.AddCascadingAuthenticationState();
        //#if (multitenant == true)
        // As the layout does: the tenant's switches say whether the chat shows.
        ctx.Services.AddCascadingValue(_ => new TenantProfileDto { FeatureSwitches = { AiChat = FeatureAccess.Everyone } });
        //#endif
        ctx.Services.AddScoped<ClientExceptionHandlerBase, WebClientExceptionHandler>();
        ctx.Services.AddScoped(_ => new HttpClient { BaseAddress = new Uri("http://localhost/") });
        ctx.Services.AddBrowserlessClientServices();

        adsService = A.Fake<IAdsService>();
        ctx.Services.AddSingleton(adsService);

        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        return ctx;
    }
    //#endif

    private static (AdsService sut, FakeAdsJsRuntime jsRuntime, FakeTimeProvider timeProvider) CreateSut(bool advertisingConsent = true)
    {
        var jsRuntime = new FakeAdsJsRuntime();
        var timeProvider = new FakeTimeProvider();

        // The rest of these tests are about the Google Publisher Tag state machine, so consent is already given.
        var consentService = new ConsentService(new PubSubService(new ServiceCollection().BuildServiceProvider()), new FakeStorageService());
        if (advertisingConsent)
        {
            consentService.Set(ConsentCategory.Advertising, granted: true).GetAwaiter().GetResult();
        }

        var sut = new AdsService(consentService, jsRuntime, NullLogger<AdsService>.Instance, timeProvider);
        jsRuntime.Service = sut;
        jsRuntime.ConsentService = consentService;
        return (sut, jsRuntime, timeProvider);
    }

    /// <summary>An <see cref="IStorageService"/> that keeps the values in a dictionary, which is all a consent decision needs.</summary>
    private sealed class FakeStorageService : IStorageService
    {
        private readonly Dictionary<string, string?> items = [];

        public ValueTask SetItem(string key, string? value, bool persistent = true) { items[key] = value; return ValueTask.CompletedTask; }
        public ValueTask<string?> GetItem(string key) => ValueTask.FromResult(items.GetValueOrDefault(key));
        public ValueTask<bool> IsPersistent(string key) => ValueTask.FromResult(true);
        public ValueTask RemoveItem(string key) { items.Remove(key); return ValueTask.CompletedTask; }
        public ValueTask Clear() { items.Clear(); return ValueTask.CompletedTask; }
    }

    /// <summary>
    /// Stands in for Ads.ts: it records the calls and raises the [JSInvokable] callbacks the real Google Publisher
    /// Tag listeners would raise.
    /// </summary>
    private sealed class FakeAdsJsRuntime : IJSRuntime
    {
        public AdsService Service { get; set; } = default!;
        /// <summary>Handed back to the tests that need to change the answer mid-test.</summary>
        public ConsentService ConsentService { get; set; } = default!;
        public int InitCalls { get; private set; }
        public bool WatchReturnsTrue { get; set; } = true;
        /// <summary>Stands in for an ad script request that neither loads nor errors.</summary>
        public bool InitNeverCompletes { get; set; }
        public Action<AdsService>? OnInit { get; set; }
        public Action<AdsService>? OnWatch { get; set; }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, object?[]? args)
        {
            if (identifier is "Ads.init")
            {
                InitCalls++;

                if (InitNeverCompletes) return new ValueTask<TValue>(new TaskCompletionSource<TValue>().Task);

                OnInit?.Invoke(Service);
                return ValueTask.FromResult(default(TValue)!);
            }

            if (identifier is "Ads.watch")
            {
                if (WatchReturnsTrue)
                {
                    OnWatch?.Invoke(Service);
                }
                return ValueTask.FromResult((TValue)(object)WatchReturnsTrue);
            }

            throw new NotSupportedException(identifier);
        }

        public ValueTask<TValue> InvokeAsync<TValue>(string identifier, CancellationToken cancellationToken, object?[]? args)
            => InvokeAsync<TValue>(identifier, args);
    }
}
