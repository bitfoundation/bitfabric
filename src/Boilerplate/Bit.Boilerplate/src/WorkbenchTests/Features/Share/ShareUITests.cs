namespace Boilerplate.WorkbenchTests.Features.Share;

/// <summary>
/// The Share button and its dialog in a browser: the addresses first, then the request with the browser's own address, the
/// link with its QR code once the agent sends it, and Stop sharing. The agent is played through the server's own API, the
/// way <see cref="ShareApiTests"/> uses it over HTTP. Not in parallel: the document holds one link at a time.
/// </summary>
[TestClass, TestCategory("UITest"), DoNotParallelize]
public class ShareUITests : WorkbenchPageTest
{
    private const string AgentName = "Codex";

    private ILocator ShareButton => Page.Locator(".share-button button");

    private ILocator Dialog => Page.Locator(".share-dialog");

    private ILocator DialogButton(string name) => Dialog.GetByRole(AriaRole.Button, new() { Name = name, Exact = true });

    private ILocator Who => Dialog.GetByRole(AriaRole.Textbox, new() { Name = WorkbenchStrings.ShareWho });

    private ILocator LinkField => Dialog.GetByRole(AriaRole.Textbox, new() { Name = WorkbenchStrings.ShareLinkLabel });

    private ILocator Access(string name) => Dialog.GetByText(name, new() { Exact = true });

    [TestInitialize]
    public async Task RemoveALeftoverLink()
    {
        if (await Server.Agent.GetShare(CancellationToken.None) is { } left)
        {
            await Server.Agent.RemoveShare(left.Id, CancellationToken.None);
        }
    }

    private async Task<WorkbenchShareLink> Requested() =>
        (await WorkbenchTestReviewer.WaitFor(() => Server.Agent.GetShare(CancellationToken.None), share => share is { Status: WorkbenchShareStatus.Requested }))!;

    /// <summary>Moves one of the link's times back, as if it had waited that long.</summary>
    private ValueTask Backdate(string time, TimeSpan ago) =>
        Server.ReviewHost.EditAsync(WorkbenchReviewDocument.Id, document =>
            document.GetMap(WorkbenchShareDocument.MapName).Set(time, (DateTimeOffset.UtcNow - ago).ToString("O", CultureInfo.InvariantCulture)));

    [TestMethod, OnADesktopAndAPhone]
    public async Task TheLink_Should_ArriveForTheAddressesTheUserWrote(WorkbenchSurface surface)
    {
        await Server.Agent.Wait(AgentName, long.MaxValue, TimeSpan.Zero, CancellationToken.None);
        await OpenWorkbench("theme");

        await Expect(ShareButton).ToBeEnabledAsync();
        await Press(ShareButton);

        // Whole, over the page: the header it is opened from would clip it.
        await Expect(DialogButton(WorkbenchStrings.ShareMake)).ToBeInViewportAsync(new() { Ratio = 1 });
        await Expect(DialogButton(WorkbenchStrings.ShareMake)).ToBeDisabledAsync();

        await Who.FillAsync("alice");

        await Expect(Dialog).ToContainTextAsync(WorkbenchStrings.ShareWhoInvalid);
        await Expect(DialogButton(WorkbenchStrings.ShareMake)).ToBeDisabledAsync();

        await Who.FillAsync("Alice@Example.com, *@contoso.com");
        await Press(Access(WorkbenchStrings.ShareViewAndComment));
        await Press(DialogButton(WorkbenchStrings.ShareMake));

        await Expect(Dialog).ToContainTextAsync(WorkbenchStrings.ShareAsking);

        var link = await Requested();

        Assert.AreEqual(Server.Address.ToString().TrimEnd('/'), link.Address, "The agent shares the Workbench this browser has open, whichever port it runs on.");
        Assert.AreSequenceEqual(new[] { "alice@example.com", "*@contoso.com" }, link.AllowedMail.ToArray());

        Assert.IsTrue(await Server.Agent.ClaimShare(AgentName, link.Id, CancellationToken.None));
        await Expect(Dialog).ToContainTextAsync(string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.ShareMaking, AgentName));

        // Closed meanwhile, it opens again by itself once the link is there.
        await Press(Dialog.Locator(".share-head button"));
        await Expect(Dialog).ToHaveCountAsync(0);

        Assert.IsTrue(await Server.Agent.CompleteShare(AgentName, link.Id, "https://calm-river.trycloudflare.com", null, CancellationToken.None));

        await Expect(Dialog.Locator("img.share-qr")).ToBeInViewportAsync();
        await Expect(LinkField).ToHaveValueAsync(new Regex($@"^https://calm-river\.trycloudflare\.com/pages/theme\?{WorkbenchReviewers.QueryName}=\S+$"));

        await Press(Access(WorkbenchStrings.ShareViewOnly));
        await Expect(LinkField).ToHaveValueAsync("https://calm-river.trycloudflare.com/pages/theme");
        await Expect(Dialog).ToContainTextAsync("alice@example.com");
        await Expect(Dialog).ToContainTextAsync("*@contoso.com");
        await Expect(Page.Locator(".share-button.live")).ToHaveCountAsync(1);

        await Press(DialogButton(WorkbenchStrings.ShareStop));

        await Expect(Dialog).ToContainTextAsync(string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.ShareStopping, AgentName));
        Assert.AreEqual(WorkbenchShareStatus.Stopping, (await Server.Agent.GetShare(CancellationToken.None))!.Status);
        await Expect(Page.Locator(".share-button.live")).ToHaveCountAsync(1);

        Assert.IsTrue(await Server.Agent.RemoveShare(link.Id, CancellationToken.None));

        await Expect(Who).ToHaveValueAsync("alice@example.com, *@contoso.com");
        await Expect(Page.Locator(".share-button.live")).ToHaveCountAsync(0);
    }

    /// <summary>Only an invited browser sees the agents' tasks, so a link without the invite would open on none.</summary>
    [TestMethod]
    public async Task ALinkToProgress_Should_AlwaysCarryTheInvite()
    {
        await Server.Agent.Wait(AgentName, long.MaxValue, TimeSpan.Zero, CancellationToken.None);
        await OpenWorkbench("theme");
        await Press(ShareButton);
        await Who.FillAsync("alice@example.com");
        await Press(Access(WorkbenchStrings.ShareViewOnly));
        await Press(DialogButton(WorkbenchStrings.ShareMake));

        var link = await Requested();

        Assert.IsTrue(await Server.Agent.ClaimShare(AgentName, link.Id, CancellationToken.None));
        Assert.IsTrue(await Server.Agent.CompleteShare(AgentName, link.Id, "https://calm-river.trycloudflare.com", null, CancellationToken.None));
        await Expect(LinkField).ToHaveValueAsync("https://calm-river.trycloudflare.com/pages/theme");

        await Page.GotoAsync(new Uri(Server.Address, "progress").ToString());
        await WaitUntilInteractive();
        await Press(ShareButton);

        await Expect(LinkField).ToHaveValueAsync(new Regex($@"^https://calm-river\.trycloudflare\.com/progress\?{WorkbenchReviewers.QueryName}=\S+$"));
        await Expect(Access(WorkbenchStrings.ShareViewOnly)).ToHaveCountAsync(0);

        Assert.IsTrue(await Server.Agent.RemoveShare(link.Id, CancellationToken.None));

        // Nor does the dialog offer it before the link is made.
        await Expect(Who).ToBeVisibleAsync();
        await Expect(Access(WorkbenchStrings.ShareViewOnly)).ToHaveCountAsync(0);
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithAgent)]
    public async Task AWindowOpenedWhileTheLinkWaits_Should_StillSayWhenItWaitsTooLong(WorkbenchSurface surface)
    {
        await Server.Agent.Wait(AgentName, long.MaxValue, TimeSpan.Zero, CancellationToken.None);
        await OpenWorkbench("theme");
        await Press(ShareButton);
        await Who.FillAsync("alice@example.com");
        await Press(DialogButton(WorkbenchStrings.ShareMake));

        var link = await Requested();

        // Another window, which neither asked nor stopped, opens the dialog a little before the wait counts as long; nothing
        // in the document changes after that.
        await Backdate("requestedAt", TimeSpan.FromSeconds(25));
        await OpenWorkbench("theme");
        await Press(ShareButton);

        await Expect(Dialog).ToContainTextAsync(WorkbenchStrings.ShareAsking);
        await Expect(Dialog).ToContainTextAsync(WorkbenchStrings.ShareNotTaken);

        Assert.IsTrue(await Server.Agent.ClaimShare(AgentName, link.Id, CancellationToken.None));
        Assert.IsTrue(await Server.Agent.CompleteShare(AgentName, link.Id, "https://calm-river.trycloudflare.com", null, CancellationToken.None));
        await Press(DialogButton(WorkbenchStrings.ShareStop));
        await Expect(Dialog).ToContainTextAsync(string.Format(CultureInfo.InvariantCulture, WorkbenchStrings.ShareStopping, AgentName));

        await Backdate("at", TimeSpan.FromSeconds(25));
        await OpenWorkbench("theme");
        await Press(ShareButton);

        await Expect(DialogButton(WorkbenchStrings.ShareForget)).ToBeVisibleAsync();
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task WithoutAnAgent_Should_OpenAndSayWhatIsMissing(WorkbenchSurface surface)
    {
        await OpenWorkbench("theme");
        await Press(ShareButton);
        await Who.FillAsync("alice@example.com");

        await Expect(Dialog).ToContainTextAsync(WorkbenchStrings.ShareNoAgent);
        await Expect(DialogButton(WorkbenchStrings.ShareMake)).ToBeDisabledAsync();
    }
}
