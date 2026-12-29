//+:cnd:noEmit
using Microsoft.AspNetCore.RateLimiting;
using Boilerplate.Shared.Features.Chatbot;
using Boilerplate.Server.Api.Features.Identity.Services;

namespace Boilerplate.Server.Api.Features.Chatbot;

/// <summary>The requests for a person made in the AI chat, and the team's answers, which the chat gives back by their code (See AppChatbot.GetSupportRequestAnswer).</summary>
public partial class ChatbotController
{
    [AutoInject] private IdentityEmailService emailService = default!;

    /// <summary>
    /// Keeps the request of somebody the AI chat couldn't help (See HumanFollowUpCard) and answers with its code. A signed-in
    /// user's own email and phone number are used rather than any the request names; a visitor gives at least one of them.
    /// </summary>
    [HttpPost]
    [AllowAnonymous]
    [EnableRateLimiting(RateLimitOptionsExtensions.HUMAN_FOLLOW_UP)]
    [FeatureSwitch(nameof(FeatureSwitches.AiChat))]
    public async Task<HumanFollowUpResponseDto> RequestHumanFollowUp(HumanFollowUpRequestDto request, CancellationToken cancellationToken)
    {
        var isSignedIn = User.IsAuthenticated();

        if (isSignedIn is false && string.IsNullOrWhiteSpace(request.Email) && string.IsNullOrWhiteSpace(request.PhoneNumber))
            throw new BadRequestException(Localizer[nameof(AppStrings.EitherProvideEmailOrPhoneNumber)]);

        var code = SupportRequest.NewCode();

        while (await DbContext.SupportRequests.IgnoreQueryFilters().AnyAsync(r => r.Code == code, cancellationToken))
        {
            code = SupportRequest.NewCode();
        }

        await DbContext.SupportRequests.AddAsync(new()
        {
            Code = code,
            UserId = isSignedIn ? User.GetUserId() : null,
            Email = isSignedIn ? null : request.Email?.Trim(),
            PhoneNumber = isSignedIn ? null : request.PhoneNumber?.Trim(),
            Summary = request.ConversationSummary,
            CultureName = CultureInfo.CurrentUICulture.Name,
            WebAppUrl = Request.GetWebAppUrl().ToString(),
            CreatedOn = TimeProvider.GetUtcNow()
        }, cancellationToken);

        await DbContext.SaveChangesAsync(cancellationToken);

        return new() { Code = code };
    }

    [HttpGet]
    //#if (multitenant == true)
    [Authorize(Policy = AuthPolicies.TENANT_SELECTED)]
    //#endif
    [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS)]
    [Authorize(Policy = AppFeatures.Management.SupportRequests_Manage)]
    [Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
    public async Task<PagedResponse<SupportRequestDto>> GetSupportRequests(ODataQueryOptions<SupportRequestDto> odataQuery, CancellationToken cancellationToken)
    {
        return await DbContext.SupportRequests.Project().ToPagedResponse(odataQuery, cancellationToken);
    }

    /// <summary>Saves the answer, over an earlier one too, and emails the person, if there is an email, to come and read it in the chat.</summary>
    [HttpPost]
    //#if (multitenant == true)
    [Authorize(Policy = AuthPolicies.TENANT_SELECTED)]
    //#endif
    [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS)]
    [Authorize(Policy = AppFeatures.Management.SupportRequests_Manage)]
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
            await emailService.SendSupportRequestAnswered(email, request.User?.FullName, request.Code!, request.CultureName, new(request.WebAppUrl!), cancellationToken);
        }

        return request.Map();
    }

    [HttpDelete("{id}/{version}")]
    //#if (multitenant == true)
    [Authorize(Policy = AuthPolicies.TENANT_SELECTED)]
    //#endif
    [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS)]
    [Authorize(Policy = AppFeatures.Management.SupportRequests_Manage)]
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
