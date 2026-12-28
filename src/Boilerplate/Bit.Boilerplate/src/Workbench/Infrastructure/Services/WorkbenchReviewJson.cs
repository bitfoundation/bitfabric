namespace Boilerplate.Workbench.Infrastructure.Services;

/// <summary>Shapes the review into the JSON the agent reads.</summary>
public static class WorkbenchReviewJson
{
    /// <summary>A cursor as text: it has more digits than JavaScript keeps of a number, and a rounded one brings the same news again and again.</summary>
    public static string Cursor(long cursor) => cursor.ToString(CultureInfo.InvariantCulture);

    public static object Describe(IEnumerable<WorkbenchReviewThread> threads, Dictionary<string, WorkbenchPageReview>? pages, long cursor, WorkbenchShareLink? share)
    {
        return new
        {
            Cursor = Cursor(cursor),
            Comments = threads.Select(Describe).ToArray(),
            Pages = pages?.Values.Select(page => new { Page = page.PageKey, Status = page.Status.ToString().ToLowerInvariant(), page.By, page.At }).ToArray(),
            Share = DescribeShare(share)
        };
    }

    /// <summary>
    /// A request about the Workbench's public link that waits for an agent: start bit share on the address the user's browser
    /// has the Workbench at, open only to the allowed email addresses, or stop the one started for this id, by the agent named.
    /// </summary>
    public static object? DescribeShare(WorkbenchShareLink? share)
    {
        return share is null ? null : new
        {
            share.Id,
            Request = share.Status is WorkbenchShareStatus.Stopping ? "stop" : "start",
            share.Address,
            share.AllowedMail,
            share.Agent,
            share.By,
            share.At
        };
    }

    /// <summary>A comment with its element, its view, links to it, its messages and its tasks.</summary>
    private static object Describe(WorkbenchReviewThread thread)
    {
        var scenario = thread.Scenario;
        var device = scenario.DevicePreset;
        var (width, height) = device.GetViewport(scenario.Rotated);

        return new
        {
            thread.Id,
            Page = thread.PageKey,
            thread.Number,
            Status = thread.Status.ToString().ToLowerInvariant(),
            Element = new { thread.Anchor.Component, thread.Anchor.Text, thread.Anchor.Selector, thread.Anchor.X, thread.Anchor.Y },
            View = new
            {
                Device = device.Key == DevicePresets.CustomKey ? "custom" : device.Name,
                Width = width,
                Height = height,
                Theme = scenario.Theme.ToString().ToLowerInvariant(),
                Culture = scenario.Culture ?? CultureInfoManager.DefaultCulture.Name,
                Data = scenario.Data.ToString().ToLowerInvariant(),
                SignIn = scenario.Auth.ToString().ToLowerInvariant(),
                User = scenario.Auth is WorkbenchAuthState.SignedOut ? null : WorkbenchDemoUsers.Find(scenario.User).Email,
                scenario.Variant,
                Query = thread.Query
            },
            Links = new
            {
                Workbench = $"{WorkbenchUrls.Page(thread.PageKey)}{thread.Query}",
                Screenshot = $"/api/review/{thread.Id}/screenshot"
            },
            Messages = thread.Messages.Select(message => new { From = message.FromAgent ? "agent" : "reviewer", Guest = message.IsGuest, message.Author, message.Text, message.At }).ToArray(),
            Tasks = thread.Tasks.Select(task => new { task.Text, task.Done }).ToArray()
        };
    }
}
