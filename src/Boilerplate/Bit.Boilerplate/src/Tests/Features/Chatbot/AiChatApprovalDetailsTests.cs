//+:cnd:noEmit
using System.Text;
using System.Buffers.Text;
using Bunit;
using Boilerplate.Shared.Features.Chatbot;
using Boilerplate.Client.Core.Components.Layout.AiChat;
using Boilerplate.Tests.Features.Diagnostics;

namespace Boilerplate.Tests.Features.Chatbot;

/// <summary>What the user reads before they approve a tool of the assistant whose effect they can't take back.</summary>
[TestClass]
public class AiChatApprovalDetailsTests
{
    [TestMethod, TestCategory("FastTest")]
    public async Task ClearingTheAppsFiles_Should_SayWhatIsLost()
    {
        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { });

        string[] Consequences() => [.. ctx.Render<AiChatApprovalDetails>(parameters => parameters.Add(details => details.ToolName, AiChatProtocol.Tools.ClearAppFiles))
            .WaitForElements("li").Select(item => item.TextContent.Trim())];

        string[] always = [AppStrings.AiChatApprovalClearAppFilesSignOut, AppStrings.AiChatApprovalClearAppFilesDeleteConversation, AppStrings.AiChatApprovalClearAppFilesRestart];

        Assert.AreSequenceEqual(always, Consequences());

        //#if (offlineDb == true)
        var userId = Guid.NewGuid();
        var storage = ctx.Services.GetRequiredService<IStorageService>();
        await storage.SetItem("access_token", $"header.{Base64Url.EncodeToString(Encoding.UTF8.GetBytes($$"""{"nameid":"{{userId}}"}"""))}.signature");
        await storage.SetItem($"offline_changes_{userId}", "true");

        Assert.Contains(AppStrings.AiChatApprovalClearAppFilesLoseChanges, Consequences());
        //#endif
    }
}
