using System.Text.RegularExpressions;
using Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;
using Microsoft.AspNetCore.Components.WebAssembly.Services;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home;

/// <summary>
/// What bitfabric.co's public pages share: the home page, <c>/features</c> and <c>/contents</c> open on the
/// same title, play a feature's film in a dialog, carry the films' text for search engines while prerendering, and keep
/// "Get started" at hand on the screen's edge once the page's own button has scrolled away. The films are a library of their
/// own, Bit.Fabric.LandingPage.Films, which the browser downloads the first time one opens: nothing here names one of its types
/// before then.
/// </summary>
public abstract partial class AppHomePageBase : LandingPageBase
{
    /// <summary>
    /// The hero's title, a sentence a line: it is two short sentences in every language, and a width that puts one
    /// language's on two lines breaks another's in the middle of one, as 18ch left the Persian «صاحب» on a line alone.
    /// </summary>
    protected string[] HeroTitleSentences => field ??= [.. SentenceEnd().Split(Localizer[nameof(LandingStrings.AppHomeBuildWithAIOwnEverything)]).Where(sentence => sentence.Length > 0)];

    /// <summary>The space after a sentence's full stop, in the scripts the app's languages use.</summary>
    [GeneratedRegex(@"(?<=[.!?。！？।])\s*")]
    private static partial Regex SentenceEnd();

    protected const string FilmsAssembly = "Bit.Fabric.LandingPage.Films.wasm";
    protected const string FilmTypeName = "Bit.Fabric.LandingPage.Films.Components.AppHomeFilm, Bit.Fabric.LandingPage.Films";

    [AutoInject] protected LazyAssemblyLoader lazyAssemblyLoader = default!;

    /// <summary>Where "Get started" leads: the wizard, which needs no account, in the page's language.</summary>
    protected static string GetStartedUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.NewProject);

    /// <summary>The page every project's features are on, in the page's language.</summary>
    protected static string FeaturesUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.Features);

    /// <summary>What bit Fabric costs and what the visitor pays others, in the page's language.</summary>
    protected static string PricingUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.Pricing);

    /// <summary>The AI agents a project is ready for, in the page's language.</summary>
    protected static string ForUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.For);

    /// <summary>Who makes bit Fabric and what it can see, in the page's language.</summary>
    protected static string TrustUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.Trust);

    /// <summary>bit Fabric next to the other ways, one by one, in the page's language.</summary>
    protected static string CompareUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.Compare);

    /// <summary>Why a real app costs less, in the page's language.</summary>
    protected static string CostUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.Cost);

    /// <summary>bit CLI, the tool the one line installs, in the page's language.</summary>
    protected static string CliUrl => LandingCultures.GetCurrentCultureUrl(LandingRoutes.Cli);

    /// <summary>The feature whose film is playing in the dialog, if any.</summary>
    protected AppHomeFeature? playing;

    /// <summary>The film player's component, once the films' library is loaded.</summary>
    protected Type? filmType;

    /// <summary>
    /// The status notice's card on the home page and /features: a few lines rather than a film, since the notice shows only
    /// while something is wrong (bitfabric-internal/specs/monitoring.md, "The app shows it while something is wrong").
    /// </summary>
    protected AppHomeFeature StatusNoticeFeature => field ??= new("status-notice", BitIconName.Health,
        Localizer[nameof(LandingStrings.AppHomeDayOneStatusNotice)], Localizer[nameof(LandingStrings.AppHomeDayOneStatusNoticeText)],
        Note: new(Localizer[nameof(LandingStrings.AppHomeStatusNoticeLead)],
        [
            (Localizer[nameof(LandingStrings.AppHomeStatusNoticeWhenTerm)], Localizer[nameof(LandingStrings.AppHomeStatusNoticeWhen)]),
            (Localizer[nameof(LandingStrings.AppHomeStatusNoticeShowsTerm)], Localizer[nameof(LandingStrings.AppHomeStatusNoticeShows)]),
            (Localizer[nameof(LandingStrings.AppHomeStatusNoticeWhereTerm)], Localizer[nameof(LandingStrings.AppHomeStatusNoticeWhere)])
        ],
        Localizer[nameof(LandingStrings.AppHomeStatusNoticeAfter)]));

    protected async Task Explain(AppHomeFeature feature)
    {
        if (feature.Note is null && filmType is null)
        {
            // An AOT build has every assembly in it already
            if (LandingPlatform.IsAot is false)
            {
                await lazyAssemblyLoader.LoadAssembliesAsync([FilmsAssembly]);
            }

            filmType = Type.GetType(FilmTypeName, throwOnError: true);
        }

        playing = feature;
    }

    protected void CloseFilm()
    {
        playing = null;
    }

    /// <summary>
    /// What a feature's info button would show, as text for the prerendered page, so search engines read every film:
    /// a note's lines, or the film's captions (See AppHomeFilms.CaptionsOf). The interactive page
    /// renders none of it: a film is built only once it's opened.
    /// </summary>
    protected string TextOf(AppHomeFeature feature)
    {
        if (feature.Note is { } note)
            return string.Join(" ", [note.Lead, .. (note.Stores ?? []).Select(s => $"{s.Name}: {s.Url}."), .. note.Facts.Select(f => $"{f.Term}: {f.Detail}."), note.After]);

        return new Bit.Fabric.LandingPage.Films.Components.AppHomeFilms(Localizer).CaptionsOf(feature.Id);
    }

    // "Get started" stays at hand down the page as a tab on the screen's edge: it shows once the
    // page's own button has scrolled away, and hides again at the closing call to action, which has its own.
    // The tab is told, not the page rendered (See AppHomeDock).
    protected ElementReference heroActions;
    protected ElementReference finalBand;
    protected AppHomeDock? dock;
    private ButilSubscription? heroWatch;
    private ButilSubscription? finalWatch;
    private bool isHeroInView = true;
    private bool isFinalInView;
    private bool isDisposed;

    private bool IsCtaShown => isHeroInView is false && isFinalInView is false;

    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        var hero = await heroActions.ObserveIntersection(JSRuntime, entries => Track(entries, inView => isHeroInView = inView));
        if (isDisposed)
        {
            // The page went while the watch was starting, so nothing else would stop it
            await hero.DisposeAsync();
            return;
        }
        heroWatch = hero;

        var final = await finalBand.ObserveIntersection(JSRuntime, entries => Track(entries, inView => isFinalInView = inView));
        if (isDisposed)
        {
            await final.DisposeAsync();
            return;
        }
        finalWatch = final;
    }

    private void Track(IntersectionObserverEntry[] entries, Action<bool> setInView)
    {
        if (entries.Length is 0)
            return;

        setInView(entries[^1].IsIntersecting);

        if (dock is not null)
        {
            // Not awaited, so the wrapper logs what fails (e.g. a render as a Blazor Server circuit goes) instead of losing it
            var shown = IsCtaShown;
            _ = WrapHandled(() => dock.SetShown(shown))();
        }
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        isDisposed = true;

        if (heroWatch is not null)
            await heroWatch.DisposeAsync();

        if (finalWatch is not null)
            await finalWatch.DisposeAsync();

        await base.DisposeAsync(disposing);
    }
}
