using Microsoft.AspNetCore.RateLimiting;

namespace Boilerplate.Server.Api.Features.Identity;

public partial class IdentityController
{
    [AutoInject] private PhoneCodeChannelsService phoneCodeChannels = default!;

    [HttpGet]
    public async Task<PhoneCodeChannel[]> GetPhoneCodeChannels(string? phoneNumber = null, CancellationToken cancellationToken = default)
    {
        if (phoneCodeChannels.ConfiguredChannels is []) return [];

        var number = await PhoneNumberForCode(phoneNumber);

        return number is null ? [] : phoneCodeChannels.ChannelsFor(number);
    }

    /// <summary>
    /// Sends the code a step just texted over WhatsApp or Telegram too, once per channel. The page offers it a while after
    /// the SMS, but that wait is the page's alone: a call without it gets nothing more than the same code, once.
    /// </summary>
    [HttpPost, EnableRateLimiting(RateLimitOptionsExtensions.IDENTITY)]
    public async Task SendPhoneCode(SendPhoneCodeRequestDto request, CancellationToken cancellationToken)
    {
        if (Enum.IsDefined(request.Channel) is false || Enum.IsDefined(request.Purpose) is false)
            throw new BadRequestException();

        var phoneNumber = await PhoneNumberForCode(request.PhoneNumber)
            ?? throw new BadRequestException(Localizer[nameof(AppStrings.PhoneAttribute_ValidationError), Localizer[nameof(AppStrings.PhoneNumber)]]);

        await phoneCodeChannels.Send(request.Channel, request.Purpose, phoneNumber, User.IsAuthenticated() ? User.GetUserId() : null, cancellationToken);
    }

    /// <summary>The number asked about, or a signed-in user's own confirmed number when none is.</summary>
    private async Task<string?> PhoneNumberForCode(string? phoneNumber)
    {
        if (string.IsNullOrWhiteSpace(phoneNumber) is false)
            return phoneService.NormalizePhoneNumber(phoneNumber);

        if (User.IsAuthenticated() is false)
            return null;

        var user = await userManager.FindByIdAsync(User.GetUserId().ToString());

        return user is not null && await userManager.IsPhoneNumberConfirmedAsync(user) ? user.PhoneNumber : null;
    }
}
