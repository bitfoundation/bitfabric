using System.Net;
using Bit.Fabric.Server.Api.Features.Identity.Services;
using Bit.Fabric.Shared.Features.Chatbot;
using Hangfire;
using Microsoft.AspNetCore.RateLimiting;

namespace Bit.Fabric.Server.Api.Features.Chatbot;

/// <summary>The requests for a person made in the AI chat, and the team's answers, which the chat gives back by their code (See AppChatbot.GetSupportRequestAnswer).</summary>
public partial class ChatbotController
{
    [AutoInject] private IdentityEmailService emailService = default!;
    [AutoInject] private IBackgroundJobClient backgroundJobClient = default!;

    /// <summary>
    /// Keeps the request of somebody the AI chat couldn't help (See HumanFollowUpCard), tells the team of it by email
    /// (Email:HumanFollowUpTo) and answers with its code. A signed-in user's own email and phone number are used rather than
    /// any the request names, and without either the code still reads the answer in the chat; an anonymous person gives at
    /// least one of them.
    /// </summary>
    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitOptionsExtensions.HUMAN_FOLLOW_UP)]
    [FeatureSwitch(nameof(FeatureSwitches.AiChat))]
    public async Task<HumanFollowUpResponseDto> RequestHumanFollowUp(HumanFollowUpRequestDto request, CancellationToken cancellationToken)
    {
        string? name = null, email = request.Email?.Trim(), phoneNumber = request.PhoneNumber?.Trim();
        Guid? userId = null;

        if (User.IsAuthenticated())
        {
            userId = User.GetUserId();

            var user = await DbContext.Users.AsNoTracking().FirstOrDefaultAsync(user => user.Id == userId, cancellationToken)
                ?? throw new UnauthorizedException();

            (name, email, phoneNumber) = (user.DisplayName, user.Email, user.PhoneNumber);
        }
        else if (string.IsNullOrWhiteSpace(email) && string.IsNullOrWhiteSpace(phoneNumber))
        {
            throw new BadRequestException(Localizer[nameof(AppStrings.EitherProvideEmailOrPhoneNumber)]);
        }

        var code = SupportRequest.NewCode();

        while (await DbContext.SupportRequests.AnyAsync(r => r.Code == code, cancellationToken))
        {
            code = SupportRequest.NewCode();
        }

        await DbContext.SupportRequests.AddAsync(new()
        {
            Code = code,
            UserId = userId,
            Email = userId is null ? email : null,
            PhoneNumber = userId is null ? phoneNumber : null,
            Summary = request.ConversationSummary,
            CultureName = CultureInfo.CurrentUICulture.Name,
            CreatedOn = TimeProvider.GetUtcNow()
        }, cancellationToken);

        await DbContext.SaveChangesAsync(cancellationToken);

        // Written for the team, in English, with everything the person or the model wrote encoded.
        static string Row(string label, string? value) => $"<tr><th align=\"left\">{label}</th><td>{WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(value) ? "-" : value)}</td></tr>";

        var body = $"""
            <p>Someone asked for a human in the AI chat, which couldn't help them.</p>
            <table>
            {Row("Code", code)}
            {Row("Name", name)}
            {Row("Email", email)}
            {Row("Phone number", phoneNumber)}
            {Row("User id", userId?.ToString())}
            {Row("Language", CultureInfo.CurrentUICulture.Name)}
            </table>
            <p>{(userId is null ? "They typed the email or phone number, which nobody has checked." : "The email and phone number are their account's.")}</p>
            <p><b>What they asked about, summed up by the chat and theirs to rewrite before sending:</b></p>
            <p style="white-space: pre-wrap">{WebUtility.HtmlEncode(request.ConversationSummary)}</p>
            <p><a href="{new Uri(Request.GetWebAppUrl(), PageUrls.SupportRequests)}">Answer it on the Support requests page</a>, where the chat reads the answer from.</p>
            """;

        backgroundJobClient.Enqueue<EmailServiceJobsRunner>(runner => runner.SendHumanFollowUpJob("A human follow-up from the AI chat", body, email, default));

        return new() { Code = code };
    }

    [HttpGet]
    [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS)]
    [Authorize(Policy = AppFeatures.System.SupportRequests_Manage)]
    [Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task<PagedResponse<SupportRequestDto>> GetSupportRequests(ODataQueryOptions<SupportRequestDto> odataQuery, CancellationToken cancellationToken)
    {
        return await DbContext.SupportRequests.Project().ToPagedResponse(odataQuery, cancellationToken);
    }

    /// <summary>Saves the answer, over an earlier one too, and emails the person, if there is an email, to come and read it in the chat.</summary>
    [HttpPost]
    [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS)]
    [Authorize(Policy = AppFeatures.System.SupportRequests_Manage)]
    [Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task<SupportRequestDto> AnswerSupportRequest(AnswerSupportRequestDto dto, CancellationToken cancellationToken)
    {
        var request = await DbContext.SupportRequests.Include(r => r.User).FirstOrDefaultAsync(r => r.Id == dto.Id, cancellationToken)
            ?? throw new ResourceNotFoundException();

        request.Answer = dto.Answer;
        request.AnsweredOn = TimeProvider.GetUtcNow();
        request.Version = dto.Version;

        await DbContext.SaveChangesAsync(cancellationToken);

        if ((request.User is null ? request.Email : request.User.Email) is { Length: > 0 } email)
        {
            await emailService.SendSupportRequestAnswered(email, request.User?.FullName, request.Code!, request.CultureName, Request.GetWebAppUrl(), cancellationToken);
        }

        return request.Map();
    }

    [HttpDelete("{id}/{version}")]
    [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS)]
    [Authorize(Policy = AppFeatures.System.SupportRequests_Manage)]
    [Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task DeleteSupportRequest(Guid id, long version, CancellationToken cancellationToken)
    {
        var request = await DbContext.SupportRequests.FirstOrDefaultAsync(r => r.Id == id, cancellationToken)
            ?? throw new ResourceNotFoundException();

        request.Version = version;

        DbContext.SupportRequests.Remove(request);

        await DbContext.SaveChangesAsync(cancellationToken);
    }
}
