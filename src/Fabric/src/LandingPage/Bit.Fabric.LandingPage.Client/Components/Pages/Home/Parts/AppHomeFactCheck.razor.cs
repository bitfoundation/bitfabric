using System.Text.RegularExpressions;

namespace Bit.Fabric.LandingPage.Client.Components.Pages.Home.Parts;

/// <summary>
/// The home page's fact-check band (bitfabric-internal/specs/home-page.md, "The AI evaluation"): a prompt the visitor copies
/// into their own AI, which first calls EvaluateBitFabric on bit Fabric's public MCP server and goes back and forth with
/// AskBitFabric, and only when it can't, reads the whole site in llms-full.txt, or the same as a web page at /llms-full when
/// it can't read the file, whose address in the prompt opens that page for a curious visitor, in a new tab; and a button
/// that opens bit Fabric's own assistant on the same evaluation. A common kind of business, picked as an example, fills in both, always as a real project to customize and
/// keep building on.
/// </summary>
public partial class AppHomeFactCheck
{
    [AutoInject] private Clipboard clipboard = default!;

    [AutoInject] private LandingAssistant landingAssistant = default!;

    [AutoInject] private LandingAddresses addresses = default!;

    private bool isOpen;
    private bool isCopied;
    private FactCheckExample? example;

    /// <summary>The kinds of business a visitor most often builds for, each a project meant to last rather than a prototype.</summary>
    private FactCheckExample[] Examples =>
    [
        Example(BitIconName.ShoppingCart, nameof(LandingStrings.AppHomeFactCheckStore), nameof(LandingStrings.AppHomeFactCheckStoreBusiness), nameof(LandingStrings.AppHomeFactCheckStoreNeeds)),
        Example(BitIconName.ContactCard, nameof(LandingStrings.AppHomeFactCheckCrm), nameof(LandingStrings.AppHomeFactCheckCrmBusiness), nameof(LandingStrings.AppHomeFactCheckCrmNeeds)),
        Example(BitIconName.PaymentCard, nameof(LandingStrings.AppHomeFactCheckPos), nameof(LandingStrings.AppHomeFactCheckPosBusiness), nameof(LandingStrings.AppHomeFactCheckPosNeeds)),
        Example(BitIconName.Calendar, nameof(LandingStrings.AppHomeFactCheckBookings), nameof(LandingStrings.AppHomeFactCheckBookingsBusiness), nameof(LandingStrings.AppHomeFactCheckBookingsNeeds)),
        Example(BitIconName.Repair, nameof(LandingStrings.AppHomeFactCheckFieldService), nameof(LandingStrings.AppHomeFactCheckFieldServiceBusiness), nameof(LandingStrings.AppHomeFactCheckFieldServiceNeeds))
    ];

    private FactCheckExample Example(string icon, string name, string business, string needs)
        => new(icon, Localizer[name], Localizer[business], Localizer[needs]);

    /// <summary>
    /// What the visitor pastes into their own AI, with this site's own addresses and its api's public MCP server, which the AI
    /// calls first, and the picked example's business.
    /// </summary>
    private string Prompt
    {
        get
        {
            var site = new Uri(NavigationManager.BaseUri).GetLeftPart(UriPartial.Authority);

            string prompt = Localizer[nameof(LandingStrings.AppHomeFactCheckPrompt), site, PublicMcp.Address(addresses.Api)];

            if (example is null)
                return prompt;

            // The prompt's two blanks, in brackets in every language: the business, then what its app must do.
            var blank = 0;
            return Blank().Replace(prompt, match => blank++ switch { 0 => example.Business, 1 => example.Needs, _ => match.Value });
        }
    }

    /// <summary>The prompt around its llms-full.txt address, which the band shows as a link; null when the prompt has none.</summary>
    private (string Before, string File, string After)? FileAt(string prompt)
    {
        var file = $"{new Uri(NavigationManager.BaseUri).GetLeftPart(UriPartial.Authority)}/llms-full.txt";
        var at = prompt.IndexOf(file, StringComparison.Ordinal);

        return at < 0 ? null : (prompt[..at], file, prompt[(at + file.Length)..]);
    }

    private void Toggle() => isOpen = isOpen is false;

    /// <summary>Picks an example, or drops it when it is picked again, back to the blanks the visitor fills in.</summary>
    private void Pick(FactCheckExample picked)
    {
        example = example?.Name == picked.Name ? null : picked;
        isCopied = false;
    }

    private async Task Copy()
    {
        await clipboard.WriteText(Prompt);
        isCopied = true;
    }

    /// <summary>Opens the assistant on the evaluation, as the visitor's first message (See AppAiChatPanel).</summary>
    private async Task AskTheAssistant()
    {
        var question = example is null
            ? Localizer[nameof(LandingStrings.AppHomeFactCheckChatPrompt)].Value
            : Localizer[nameof(LandingStrings.AppHomeFactCheckExampleChatPrompt), example.Business, example.Needs].Value;

        await landingAssistant.Ask(question);
    }

    [GeneratedRegex(@"\[[^\]\n]+\]")]
    private static partial Regex Blank();
}

/// <summary>A kind of business the fact-check can start from: its chip, and the two lines it fills in.</summary>
public record FactCheckExample(string Icon, string Name, string Business, string Needs);
