//+:cnd:noEmit
using FluentEmail.Core;
using Hangfire.Server;

namespace Boilerplate.Server.Api.Infrastructure.Services;

public partial class EmailServiceJobsRunner
{
    [AutoInject] IFluentEmail fluentEmail = default!;
    [AutoInject] private ServerApiSettings appSettings = default!;
    [AutoInject] IStringLocalizer<AppStrings> localizer = default!;
    [AutoInject] ApiServerExceptionHandler serverExceptionHandler = default!;
    [AutoInject] private IStringLocalizer<ApiStrings> emailLocalizer = default!;

    [AutomaticRetry(Attempts = 3, DelaysInSeconds = [30] /*We primarily send tokens via email, which expire after 2 minutes by default. It's not worth retrying more than 3 times, with a 30-second delay between attempts.*/,
                    OnAttemptsExceeded = AttemptsExceededAction.Delete)]
    public async Task SendEmailJob(string toEmailAddress, string toName, string subject, string body,
        PerformContext context = null!,
        CancellationToken cancellationToken = default)
    {
        try
        {
            var defaultFromName = emailLocalizer[nameof(ApiStrings.DefaultFromName)];
            var defaultFromEmail = appSettings.Email!.DefaultFromEmail;

            var emailResult = await fluentEmail
                                           .To(toEmailAddress, toName)
                                           .Subject(subject)
                                           .SetFrom(defaultFromEmail, defaultFromName)
                                           .Body(body, isHtml: true)
                                           .SendAsync(cancellationToken);

            if (emailResult.Successful is false)
                throw new ResourceValidationException(emailResult.ErrorMessages.Select(err => localizer[err]).ToArray());
        }
        catch (Exception exp)
        {
            serverExceptionHandler.Handle(exp, new()
            {
                { "Subject", subject },
                { "ToEmailAddress", toEmailAddress },
                { "JobId", context.BackgroundJob.Id }
            });
            if (cancellationToken.IsCancellationRequested || exp is not KnownException)
                throw; // To retry the job
        }
    }

    //#if (signalR == true)
    /// <summary>
    /// Sends the team a person's request for a human (See <c>ChatbotController.RequestHumanFollowUp</c>), which nothing but
    /// this job keeps: it is retried for hours, Hangfire's default, and then stays among the failed jobs.
    /// </summary>
    public async Task SendHumanFollowUpJob(string subject, string body, string? replyTo, CancellationToken cancellationToken = default)
    {
        var email = fluentEmail
            .To(appSettings.Email!.HumanFollowUpTo)
            .Subject(subject)
            .SetFrom(appSettings.Email.DefaultFromEmail, emailLocalizer[nameof(ApiStrings.DefaultFromName)])
            .Body(body, isHtml: true);

        // An address with a typing mistake can't be answered, but the email still has to go.
        if (System.Net.Mail.MailAddress.TryCreate(replyTo, out var address) && address.Address == replyTo)
        {
            email.ReplyTo(replyTo);
        }

        var emailResult = await email.SendAsync(cancellationToken);

        if (emailResult.Successful is false)
            throw new ResourceValidationException(emailResult.ErrorMessages.Select(err => localizer[err]).ToArray());
    }
    //#endif
}
