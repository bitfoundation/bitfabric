using System.Globalization;
using Bunit;
using Boilerplate.Client.Core.Components.Layout;
using Boilerplate.Client.Core.Components.Layout.AiChat;
using Boilerplate.Tests.Features.Diagnostics;

namespace Boilerplate.Tests.Features.Chatbot;

/// <summary>The AI chat's floating button says what the chat is doing in dots, which no text of the page repeats but its name.</summary>
[TestClass]
public class AiChatButtonTests
{
    [TestMethod, TestCategory("FastTest")]
    [DataRow("en-US")]
    // Its numbers have a decimal separator of their own, which a path can't be drawn with
    [DataRow("fa-IR")]
    public async Task InAVoiceCall_TheButton_Should_ReadHowLongItHasBeenGoingOn(string culture)
    {
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);

        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { });

        var button = ctx.Render<AppAiChatButton>(parameters => parameters
            .Add(b => b.AssistantName, "Ava")
            .Add(b => b.Status, new AppAiChatStatus(VoiceCallTime: new(0, 12, 5))));

        Assert.AreEqual("""
            .#..###...###.###
            ##....#.#.#.#.#..
            .#..###...#.#.###
            .#..#...#.#.#...#
            ###.###...###.###
            """.ReplaceLineEndings("\n"), LitDots(button.Find("svg path:not(.unlit)").GetAttribute("d")!));
    }

    [TestMethod, TestCategory("FastTest")]
    public async Task ItsName_Should_SayWhatTheChatIsDoing()
    {
        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { });

        string NameOf(AppAiChatStatus status) => ctx.Render<AppAiChatButton>(parameters => parameters
            .Add(b => b.AssistantName, "Ava")
            .Add(b => b.Status, status)).Find("button").GetAttribute("aria-label")!;

        var atRest = string.Format(AppStrings.AskAssistant, "Ava");

        Assert.AreEqual(atRest, NameOf(new()));
        Assert.AreEqual($"{atRest}: {AppStrings.AiChatInProgress}", NameOf(new(IsAnswering: true)));
        Assert.AreEqual($"{atRest}: {AppStrings.AiChatApprovalWaiting}", NameOf(new(IsAnswering: true, NeedsAnswer: true)));
        Assert.AreEqual(AppStrings.AiChatPanelBackToVoiceCall, NameOf(new(VoiceCallTime: TimeSpan.FromSeconds(5))));
    }

    private static string LitDots(string path)
    {
        var dots = Regex.Matches(path, @"M(\d+) (\d+)h\.1").Select(dot => (X: int.Parse(dot.Groups[1].Value) / 10, Y: int.Parse(dot.Groups[2].Value) / 10)).ToHashSet();

        var columns = Enumerable.Range(dots.Min(dot => dot.X), dots.Max(dot => dot.X) - dots.Min(dot => dot.X) + 1).ToArray();
        var rows = Enumerable.Range(dots.Min(dot => dot.Y), dots.Max(dot => dot.Y) - dots.Min(dot => dot.Y) + 1);

        return string.Join('\n', rows.Select(y => string.Concat(columns.Select(x => dots.Contains((x, y)) ? '#' : '.'))));
    }
}
