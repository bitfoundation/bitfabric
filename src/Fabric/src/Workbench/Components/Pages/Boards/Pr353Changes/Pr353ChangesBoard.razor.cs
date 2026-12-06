namespace Bit.Fabric.Workbench.Components.Pages.Boards.Pr353Changes;

/// <summary>
/// A report for the founder on bitfoundation/bitfabric#353: what changed in bit Boilerplate outside its .docs and its
/// Workbench, each change in behavior with a scenario, before and after, and links that open the pull request at it
/// (Pr353ChangesFacts). Written in Persian.
/// </summary>
public partial class Pr353ChangesBoard
{
    private static readonly BoardNumber[] Numbers =
    [
        new(Fa(Pr353ChangesFacts.Changes.Length), "تغییرِ رفتاری"),
        new(Fa(Pr353ChangesFacts.Changes.Count(change => change.InFabric)), "در bit Fabric هم"),
        new(Fa(Pr353ChangesFacts.Changes.Sum(change => change.Files.Count(file => file.IsTest))), "تستِ تازه"),
        new(Fa(Pr353ChangesFacts.FixedComments.Length + Pr353ChangesFacts.Pointers.Length), "فایل فقط توضیح")
    ];

    private static string TagText(Pr353Tag tag) => tag switch
    {
        Pr353Tag.Security => "امنیت",
        Pr353Tag.Bug => "باگ",
        Pr353Tag.Api => "API",
        Pr353Tag.Support => "پشتیبانی",
        Pr353Tag.Look => "ظاهر",
        Pr353Tag.Seo => "SEO",
        Pr353Tag.NewProject => "پروژه‌ی تازه",
        _ => "دستورها"
    };

    private static string Fa(int value) => string.Concat(value.ToString(CultureInfo.InvariantCulture).Select(digit => (char)('۰' + (digit - '0'))));
}
