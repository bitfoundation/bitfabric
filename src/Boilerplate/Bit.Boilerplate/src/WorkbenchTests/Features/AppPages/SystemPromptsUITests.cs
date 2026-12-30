using Boilerplate.Shared.Features.Chatbot;
using Boilerplate.WorkbenchTests.Features.Chrome;

namespace Boilerplate.WorkbenchTests.Features.AppPages;

/// <summary>The page an admin writes the assistant's instructions on.</summary>
[TestClass, TestCategory("UITest")]
public class SystemPromptsUITests : AppViewPageTest
{
    [TestMethod]
    public async Task SavingAPrompt_Should_SaySo()
    {
        await OpenWorkbench("system-prompts");

        await Press(View().GetByRole(AriaRole.Tab, new() { Name = AppStrings.PromptKindSupport, Exact = true }));

        var prompt = View().GetByRole(AriaRole.Textbox, new() { Name = AppStrings.PromptKindSupport, Exact = true });
        await Expect(prompt).ToBeVisibleAsync();
        await Expect(prompt).ToHaveAttributeAsync("maxlength", $"{SystemPromptDto.MarkdownMaxLength}");

        await Press(View().GetByRole(AriaRole.Button, new() { Name = AppStrings.Save, Exact = true }).First);

        await Expect(Snack(AppStrings.SystemPromptSaved)).ToBeVisibleAsync();
    }
}
