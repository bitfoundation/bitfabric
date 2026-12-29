using Bit.Butil;
using Bunit;

namespace Boilerplate.WorkbenchTests.Features.Shell;

/// <summary>The microphone beside a field, with the browser's speech recognition played by the test.</summary>
[TestClass, TestCategory("UnitTest")]
public class DictationButtonTests
{
    [TestMethod]
    public async Task ACorrectionWhileDictating_Should_StayInTheText()
    {
        await using var ctx = WorkbenchBunit.Create();
        ctx.JSInterop.Setup<bool>(i => i.Identifier.Contains("speechRecognition", StringComparison.OrdinalIgnoreCase) && i.Identifier.EndsWith("isSupported", StringComparison.Ordinal)).SetResult(true);

        string? text = null;
        var cut = ctx.Render<DictationButton>(p => p.Add(x => x.Value, text).Add(x => x.ValueChanged, (string? value) => text = value));

        void Hear(Guid listener, string transcript, bool isFinal = true)
        {
            ctx.Services.GetRequiredService<SpeechRecognition>().InvokeSpeechRecognitionResult(listener, new() { Transcript = transcript, IsFinal = isFinal });
        }

        // As the field does: what is dictated or typed comes back as its value.
        void Show(string? value) => cut.Render(p => p.Add(x => x.Value, value));

        cut.WaitForElement("button").Click();
        cut.WaitForState(() => ctx.JSInterop.Invocations.SelectMany(i => i.Arguments).OfType<Guid>().Any());

        var listener = ctx.JSInterop.Invocations.SelectMany(i => i.Arguments).OfType<Guid>().Last();

        Hear(listener, "make the button read");
        cut.WaitForAssertion(() => Assert.AreEqual("make the button read", text));
        Show(text);

        Show("make the button red");
        Hear(listener, "and big", isFinal: false);
        cut.WaitForAssertion(() => Assert.AreEqual("make the button red and big", text));
        Show(text);

        Hear(listener, "and bigger");
        cut.WaitForAssertion(() => Assert.AreEqual("make the button red and bigger", text));
        Show(text);

        // Send emptied the field meanwhile.
        Show(null);
        Hear(listener, "next one");
        cut.WaitForAssertion(() => Assert.AreEqual("next one", text));
        Show(text);

        // Sent before the end of a sentence, whose every result brings all of it again: none of it comes back.
        Hear(listener, "and the last", isFinal: false);
        cut.WaitForAssertion(() => Assert.AreEqual("next one and the last", text));
        text = null;
        Show(null);
        Hear(listener, "and the last word", isFinal: false);
        Hear(listener, "and the last word");
        Hear(listener, "a new sentence");
        cut.WaitForAssertion(() => Assert.AreEqual("a new sentence", text));
    }
}
