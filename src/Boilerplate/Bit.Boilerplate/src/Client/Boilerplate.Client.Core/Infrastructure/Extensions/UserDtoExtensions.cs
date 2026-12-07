namespace Boilerplate.Shared.Features.Identity.Dtos;

/// <summary>
/// Presence in the lists of users, worked out the way <see cref="UserSessionDtoExtensions"/> does it for one session:
/// a user is online while their newest session is.
/// </summary>
public static class UserDtoExtensions
{
    extension(UserDto user)
    {
        public DateTimeOffset? LastSeenOnDateTimeOffset => user.LastSeenOn is null ? null : DateTimeOffset.FromUnixTimeSeconds(user.LastSeenOn.Value);

        public BitPersonaPresence GetPresence(DateTimeOffset utcNow) => UserPresence.Of(user.LastSeenOnDateTimeOffset, utcNow);

        public string GetLastSeenOn(DateTimeOffset utcNow, IStringLocalizer<AppStrings> localizer, TimeZoneService timeZoneService)
        {
            return user.LastSeenOnDateTimeOffset is not { } lastSeenOn ? localizer[nameof(AppStrings.NoActiveSession)]
                        : utcNow - lastSeenOn < TimeSpan.FromMinutes(5) ? localizer[nameof(AppStrings.Online)]
                        : utcNow - lastSeenOn < TimeSpan.FromMinutes(15) ? localizer[nameof(AppStrings.Recently)]
                        : localizer[nameof(AppStrings.LastSeenAt), timeZoneService.ToLocalTime(lastSeenOn).ToString("g")];
        }
    }
}

public static class UserPresence
{
    public static BitPersonaPresence Of(DateTimeOffset? lastSeenOn, DateTimeOffset utcNow)
    {
        return lastSeenOn is null ? BitPersonaPresence.Offline
                    : utcNow - lastSeenOn < TimeSpan.FromMinutes(5) ? BitPersonaPresence.Online
                    : utcNow - lastSeenOn < TimeSpan.FromMinutes(15) ? BitPersonaPresence.Away
                    : BitPersonaPresence.Offline;
    }
}
