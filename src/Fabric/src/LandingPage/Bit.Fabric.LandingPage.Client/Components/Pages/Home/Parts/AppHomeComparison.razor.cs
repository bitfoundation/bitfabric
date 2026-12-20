using Microsoft.Extensions.Localization;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;

/// <summary>
/// The comparison of the home page and of <c>/contents</c>: a hosted builder, an empty project and bit Fabric, row by row, then
/// the promise it leads to. Used as it is by the app and by its design in the Workbench, so it needs nothing of either's base
/// class.
/// </summary>
public partial class AppHomeComparison
{
    [Inject] private IStringLocalizer<LandingStrings> Localizer { get; set; } = default!;

    /// <summary>The id of the band title that names the table.</summary>
    [Parameter] public string LabelledBy { get; set; } = "ah-compare-title";

    /// <summary>The columns, in the order of each row's cells.</summary>
    private string[] Columns =>
    [
        Localizer[nameof(LandingStrings.AppHomeCompareHostedBuilder)],
        Localizer[nameof(LandingStrings.AppHomeCompareEmptyProject)],
        "bit Fabric"
    ];

    /// <summary>
    /// The two edges bit Fabric sits between: an empty project keeps the work private but
    /// spends tokens, days and security on what every app needs, and a hosted builder starts full featured but has the
    /// prompts, the code and the users. Beyond its basic sign-in, a hosted builder's AI writes the security as the visitor
    /// prompts, so it fares there as an empty project does. bit Fabric is full featured and
    /// never has any of it, so it has nothing to promise. Every claim stays within the say/don't-say table of
    /// bitfabric-internal/specs/product.md, and no competitor is named.
    /// </summary>
    private AppHomeComparisonRow[] Rows =>
    [
        new(Localizer[nameof(LandingStrings.AppHomeCompareOnDayOne)],
        [
            (AppHomeMark.Good, Localizer[nameof(LandingStrings.AppHomeCompareHostedOnDayOne)]),
            (AppHomeMark.Bad, Localizer[nameof(LandingStrings.AppHomeCompareEmptyOnDayOne)]),
            (AppHomeMark.Good, Localizer[nameof(LandingStrings.AppHomeCompareFabricOnDayOne)])
        ]),
        new(Localizer[nameof(LandingStrings.AppHomeCompareSecurity)],
        [
            (AppHomeMark.Bad, Localizer[nameof(LandingStrings.AppHomeCompareHostedSecurity)]),
            (AppHomeMark.Bad, Localizer[nameof(LandingStrings.AppHomeCompareEmptySecurity)]),
            (AppHomeMark.Good, Localizer[nameof(LandingStrings.AppHomeCompareFabricSecurity)])
        ]),
        new(Localizer[nameof(LandingStrings.AppHomeCompareYourCode)],
        [
            (AppHomeMark.Partly, Localizer[nameof(LandingStrings.AppHomeCompareHostedCode)]),
            (AppHomeMark.Good, Localizer[nameof(LandingStrings.AppHomeCompareEmptyCode)]),
            (AppHomeMark.Good, Localizer[nameof(LandingStrings.AppHomeCompareFabricCode)])
        ]),
        new(Localizer[nameof(LandingStrings.AppHomeCompareYourPrompts)],
        [
            (AppHomeMark.Bad, Localizer[nameof(LandingStrings.AppHomeCompareHostedPrompts)]),
            (AppHomeMark.Good, Localizer[nameof(LandingStrings.AppHomeCompareOnlyToYourAI)]),
            (AppHomeMark.Good, Localizer[nameof(LandingStrings.AppHomeCompareOnlyToYourAI)])
        ]),
        new(Localizer[nameof(LandingStrings.AppHomeCompareYourUsers)],
        [
            (AppHomeMark.Bad, Localizer[nameof(LandingStrings.AppHomeCompareHostedUsers)]),
            (AppHomeMark.Partly, Localizer[nameof(LandingStrings.AppHomeCompareEmptyUsers)]),
            (AppHomeMark.Good, Localizer[nameof(LandingStrings.AppHomeCompareFabricUsers)])
        ]),
        new(Localizer[nameof(LandingStrings.AppHomeCompareTraining)],
        [
            (AppHomeMark.Partly, Localizer[nameof(LandingStrings.AppHomeCompareHostedTraining)]),
            (AppHomeMark.Good, Localizer[nameof(LandingStrings.AppHomeCompareEmptyTraining)]),
            (AppHomeMark.Good, Localizer[nameof(LandingStrings.AppHomeCompareFabricTraining)])
        ]),
        new(Localizer[nameof(LandingStrings.AppHomeCompareWhatYouPay)],
        [
            (AppHomeMark.Bad, Localizer[nameof(LandingStrings.AppHomeCompareHostedPay)]),
            (AppHomeMark.Partly, Localizer[nameof(LandingStrings.AppHomeCompareEmptyPay)]),
            (AppHomeMark.Good, Localizer[nameof(LandingStrings.AppHomeCompareFabricPay)])
        ])
    ];

    private static string IconOf(AppHomeMark mark) => mark switch
    {
        AppHomeMark.Good => BitIconName.CheckMark,
        AppHomeMark.Partly => BitIconName.Warning,
        _ => BitIconName.Cancel
    };

    private static BitColor ColorOf(AppHomeMark mark) => mark switch
    {
        AppHomeMark.Good => BitColor.Success,
        AppHomeMark.Partly => BitColor.SevereWarning,
        _ => BitColor.Error
    };
}
