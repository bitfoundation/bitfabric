using System.Globalization;
using Bunit;
using Boilerplate.Client.Core.Components.Layout;
using Boilerplate.Client.Core.Components.Layout.AiChat;
using Boilerplate.Tests.Features.Diagnostics;

namespace Boilerplate.Tests.Features.Chatbot;

/// <summary>The AI chat's floating button draws a voice call's time in dots and an answer's state in a ring, so no text of the page says what it reads.</summary>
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
    [DataRow(true, nameof(AppStrings.AiChatApprovalWaiting))]
    [DataRow(false, nameof(AppStrings.AiChatInProgress))]
    public async Task TheButton_Should_SayInWordsWhatItsLookShows(bool needsAnswer, string state)
    {
        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { });

        var button = ctx.Render<AppAiChatButton>(parameters => parameters
            .Add(b => b.AssistantName, "Ava")
            .Add(b => b.Status, new AppAiChatStatus(IsAnswering: true, NeedsAnswer: needsAnswer)));

        Assert.EndsWith(AppStrings.ResourceManager.GetString(state)!, button.Find("button").GetAttribute("aria-label"));
    }

    private static string LitDots(string path)
    {
        var dots = Regex.Matches(path, @"M(\d+) (\d+)h\.1").Select(dot => (X: int.Parse(dot.Groups[1].Value) / 10, Y: int.Parse(dot.Groups[2].Value) / 10)).ToHashSet();

        var columns = Enumerable.Range(dots.Min(dot => dot.X), dots.Max(dot => dot.X) - dots.Min(dot => dot.X) + 1).ToArray();
        var rows = Enumerable.Range(dots.Min(dot => dot.Y), dots.Max(dot => dot.Y) - dots.Min(dot => dot.Y) + 1);

        return string.Join('\n', rows.Select(y => string.Concat(columns.Select(x => dots.Contains((x, y)) ? '#' : '.'))));
    }
}
