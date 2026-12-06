using Boilerplate.Server.Api.Features.Chatbot;

namespace Boilerplate.Tests.Internal.Features.Template;

[TestClass, TestCategory(TestCategories.Template)]
public class SeededPromptSeamTests
{
    /// <summary>
    /// The prompts are built by concatenating verbatim literals across template conditional arms. The newline between two
    /// literals in the source is C# whitespace, not string content, so a segment that does not end in one welds
    /// the next segment onto its last line - which turned a security instruction, a canned user-facing sentence
    /// and the heading of the next section into a single markdown line in the DEFAULT configuration.
    /// </summary>
    [TestMethod]
    public void SeededPrompts_Should_NotWeldSectionsOntoThePrecedingLine()
    {
        string[] seededPrompts =
        [
            SystemPromptConfiguration.GetInitialSystemPromptMarkdown(),
            SystemPromptConfiguration.GetAnalyzeProductImageSystemPromptMarkdown()
        ];

        foreach (var prompt in seededPrompts)
        {
            foreach (var line in prompt.Split('\n'))
            {
                var trimmed = line.TrimEnd('\r');

                // A markdown heading or bullet is only legal at the START of a line. Finding one further along
                // means a concatenation seam ate the newline in front of it.
                var body = trimmed.TrimStart();

                Assert.DoesNotMatchRegex(new Regex(@"[^#\s]\s*##+ "), body,
                    $"A section heading appears mid-line, so the segment before a '+' concatenation seam is missing its trailing newline. Line: '{trimmed}'.");

                Assert.DoesNotContain(".- ", body,
                    $"A markdown bullet is welded onto the end of the previous sentence, so a concatenated prompt segment is missing its trailing newline. Line: '{trimmed}'.");
            }
        }
    }
}
