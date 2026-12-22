namespace Boilerplate.WorkbenchTests.Features.Review;

/// <summary>
/// How an agent's reply is announced: the tone and the vibration, the sound toggle, and the notification the Notify me switch turns
/// on. A test can't hear or see these, so the browser's own calls for them are counted.
/// </summary>
[TestClass, TestCategory("UITest")]
public class ReplyAlertsUITests : ReviewPageTest
{
    private const string AgentName = "Claude Code";

    /// <summary>Counts what the page asks the browser to announce; each test sets what the browser answers to asking for notifications.</summary>
    private const string CountAlerts = """
        (() => {
            const alerts = window.__alerts = { tones: 0, vibrations: 0, notifications: [], asked: 0 };
            const createOscillator = AudioContext.prototype.createOscillator;

            AudioContext.prototype.createOscillator = function () {
                alerts.tones++;
                return createOscillator.call(this);
            };

            navigator.vibrate = () => {
                alerts.vibrations++;
                return true;
            };

            const answer = 'ANSWER';

            window.Notification = class {
                static permission = answer === 'granted' || answer === 'denied' ? answer : 'default';

                static async requestPermission() {
                    alerts.asked++;
                    window.Notification.permission = answer;
                    return answer;
                }

                constructor(title, options) {
                    alerts.notifications.push({ body: options?.body, data: options?.data, silent: options?.silent === true });
                }
            };
        })();
        """;

    private sealed record Alerts(int Tones, int Vibrations, int Asked, Notified[] Notifications);

    private sealed record Notified(string? Body, string? Data, bool Silent);

    private ILocator SoundButton => Page.GetByRole(AriaRole.Button, new() { Name = WorkbenchStrings.MuteReplySound, Exact = true });

    private ILocator NotifySwitch => Tools.GetByRole(AriaRole.Switch, new() { Name = WorkbenchStrings.ReplyNotifications });

    /// <summary>Starts every page with the alerts counted and the browser answering so when it's asked for notifications.</summary>
    private async Task CountAlertsAnswering(string answer)
    {
        await Context.AddInitScriptAsync(CountAlerts.Replace("ANSWER", answer, StringComparison.Ordinal));
    }

    private async Task<Alerts> ReadAlerts() => System.Text.Json.JsonSerializer.Deserialize<Alerts>(await Page.EvaluateAsync<string>("() => JSON.stringify(window.__alerts)"), System.Text.Json.JsonSerializerOptions.Web)!;

    private Task<Alerts> WaitForAlerts(Func<Alerts, bool> condition) => WorkbenchTestReviewer.WaitFor(ReadAlerts, condition);

    /// <summary>Opens a page and waits until it hears the review, with a comment of its own to answer.</summary>
    private async Task<string> OpenACommentOn(string pageKey)
    {
        var text = Unique("Waiting for a reply");
        var id = await SeedComment(pageKey, text);

        await OpenWorkbench(pageKey);
        await OpenReview();

        await Expect(ThreadWith(text)).ToBeVisibleAsync();

        return id;
    }

    [TestMethod]
    public async Task OnlyTheAgentsReply_Should_PlayAToneAndVibrate()
    {
        await CountAlertsAnswering("default");

        var text = Unique("Waiting for a reply");
        var id = await SeedComment("theme", text);

        await OpenWorkbench("theme");
        await OpenReview();
        await OpenThread(text);

        var reply = Unique("From a reviewer");

        await ReplyBox.FillAsync(reply);
        await ReplyBox.PressAsync("Control+Enter");

        await Expect(ThreadWith(text)).ToContainTextAsync(reply);

        var answer = Unique("From the agent");

        await Server.Agent.Reply(AgentName, id, answer, CancellationToken.None);

        await Expect(ThreadWith(text)).ToContainTextAsync(answer);

        var alerts = await WaitForAlerts(a => a.Tones > 0 && a.Vibrations > 0);

        Assert.AreEqual(1, alerts.Tones, "Only the agent's reply played the tone.");
        Assert.AreEqual(1, alerts.Vibrations);
        Assert.IsEmpty(alerts.Notifications, "Notifications are off until they are turned on.");
    }

    [TestMethod]
    public async Task TheSoundToggle_Should_MuteTheToneAndStayAfterAReloadThatAnnouncesNoOlderReply()
    {
        await CountAlertsAnswering("default");

        var id = await OpenACommentOn("theme");

        await Expect(SoundButton).ToHaveAttributeAsync("aria-pressed", "false");

        await Press(SoundButton);

        await Expect(SoundButton).ToHaveAttributeAsync("aria-pressed", "true");

        await Server.Agent.Reply(AgentName, id, Unique("Heard by nobody"), CancellationToken.None);

        var alerts = await WaitForAlerts(a => a.Vibrations > 0);

        Assert.AreEqual(0, alerts.Tones);

        await Page.ReloadAsync();
        await WaitForViews();

        await Expect(SoundButton).ToHaveAttributeAsync("aria-pressed", "true");

        await Press(SoundButton);

        await Expect(SoundButton).ToHaveAttributeAsync("aria-pressed", "false");

        var answer = Unique("Heard after the reload");

        await Server.Agent.Reply(AgentName, id, answer, CancellationToken.None);

        await OpenReview();
        await Expect(Tools.Locator(".message.from-agent").Filter(new() { HasText = answer })).ToBeVisibleAsync();

        alerts = await WaitForAlerts(a => a.Tones > 0 && a.Vibrations > 0);

        Assert.AreEqual(1, alerts.Tones, "Only the reply after the reload was announced.");
        Assert.AreEqual(1, alerts.Vibrations, "Only the reply after the reload was announced.");
    }

    [TestMethod]
    public async Task NotifyMe_Should_ShowTheAgentsRepliesQuietlyWhenMutedUntilItIsTurnedOff()
    {
        await CountAlertsAnswering("granted");

        var id = await OpenACommentOn("theme");

        await Expect(NotifySwitch).Not.ToBeCheckedAsync();

        await Press(NotifySwitch);

        await Expect(NotifySwitch).ToBeCheckedAsync();

        await WorkbenchTestReviewer.WaitFor(() => Page.EvaluateAsync<bool>("async () => !!(await navigator.serviceWorker.getRegistration())?.active"), isActive => isActive);

        await Page.ReloadAsync();
        await WaitForViews();
        await OpenReview();

        await Expect(NotifySwitch).ToBeCheckedAsync();

        var answer = Unique("An answer");

        await Server.Agent.Reply(AgentName, id, answer, CancellationToken.None);

        var notified = (await WaitForAlerts(a => a.Notifications.Length > 0)).Notifications.Single();

        Assert.AreEqual(answer, notified.Body);
        Assert.AreEqual(WorkbenchUrls.Page("theme"), notified.Data);
        Assert.IsFalse(notified.Silent);

        await Press(SoundButton);
        await Expect(SoundButton).ToHaveAttributeAsync("aria-pressed", "true");

        await Server.Agent.Reply(AgentName, id, Unique("Quietly"), CancellationToken.None);

        var alerts = await WaitForAlerts(a => a.Notifications.Length > 1);

        Assert.IsTrue(alerts.Notifications[1].Silent);
        Assert.AreEqual(1, alerts.Tones);

        await Press(NotifySwitch);
        await Expect(NotifySwitch).Not.ToBeCheckedAsync();

        await Server.Agent.Reply(AgentName, id, Unique("Not shown"), CancellationToken.None);

        alerts = await WaitForAlerts(a => a.Vibrations > 2);

        Assert.HasCount(2, alerts.Notifications);
    }

    [TestMethod]
    public async Task NotifyMe_Should_SaySoWhenTheBrowserRefuses()
    {
        await CountAlertsAnswering("denied");
        await ClearComments("theme");

        await OpenWorkbench("theme");

        // A first comment doesn't ask a browser that already refused.
        await LeaveAComment(View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ThemeHeading, Level = 2 }).First, Unique("My first"));

        await Expect(NotifySwitch).Not.ToBeCheckedAsync();
        await Expect(Tools.GetByText(WorkbenchStrings.NotificationsBlocked)).ToHaveCountAsync(0);

        Assert.AreEqual(0, (await ReadAlerts()).Asked);

        await Press(NotifySwitch);

        await Expect(Tools.GetByText(WorkbenchStrings.NotificationsBlocked)).ToBeVisibleAsync();
        await Expect(NotifySwitch).Not.ToBeCheckedAsync();
    }

    [TestMethod]
    public async Task TheFirstComment_Should_OfferNotificationsOnce()
    {
        await CountAlertsAnswering("granted");
        await ClearComments("theme");

        await OpenWorkbench("theme");

        await LeaveAComment(View().GetByRole(AriaRole.Heading, new() { Name = WorkbenchStrings.ThemeHeading, Level = 2 }).First, Unique("My first"));

        await WaitForAlerts(a => a.Asked == 1);
        await Expect(NotifySwitch).ToBeCheckedAsync();

        await Press(NotifySwitch);
        await Expect(NotifySwitch).Not.ToBeCheckedAsync();

        await LeaveAComment(View().GetByText(WorkbenchStrings.ThemeSubtitle), Unique("My second"));

        await Expect(NotifySwitch).Not.ToBeCheckedAsync();

        Assert.AreEqual(1, (await ReadAlerts()).Asked);
    }

    [TestMethod]
    public async Task TheBoards_Should_AnnounceRepliesAndOfferTheSoundToggleToo()
    {
        await CountAlertsAnswering("default");

        var id = await SeedComment("theme", Unique("Waiting on another page"));

        await Page.GotoAsync(new Uri(Server.Address, WorkbenchUrls.Boards.TrimStart('/')).ToString());

        // The boards show before the page comes alive, and only a reply after that is news.
        await Expect(Page.Locator("a.board-card").First).ToBeVisibleAsync();
        await WaitUntilInteractive();
        await Expect(SoundButton).ToBeVisibleAsync();

        await Server.Agent.Reply(AgentName, id, Unique("An answer"), CancellationToken.None);

        await WaitForAlerts(a => a.Tones == 1 && a.Vibrations == 1);
    }

    [TestMethod, Surfaces(WorkbenchSurface.DesktopWithoutAgent)]
    public async Task WithoutAnAgent_Should_BeNoAlertsNorAWayToSetThem(WorkbenchSurface surface)
    {
        await CountAlertsAnswering("granted");

        var id = await OpenACommentOn("theme");

        await Expect(NotifySwitch).ToHaveCountAsync(0);
        await Expect(SoundButton).ToHaveCountAsync(0);

        var answer = Unique("Read later");

        await Server.Agent.Reply(AgentName, id, answer, CancellationToken.None);

        await Expect(Tools.Locator(".message.from-agent").Filter(new() { HasText = answer })).ToBeVisibleAsync();

        var alerts = await ReadAlerts();

        Assert.AreEqual(0, alerts.Tones);
        Assert.AreEqual(0, alerts.Vibrations);
        Assert.IsEmpty(alerts.Notifications);

        await Page.GotoAsync(new Uri(Server.Address, WorkbenchUrls.Boards.TrimStart('/')).ToString());

        await Expect(Page.Locator("a.board-card").First).ToBeVisibleAsync();
        await Expect(SoundButton).ToHaveCountAsync(0);
    }
}
