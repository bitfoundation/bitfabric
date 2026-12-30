namespace Boilerplate.Shared.Features.Identity.Dtos;

public static class UserDtoExtensions
{
    extension(UserDto)
    {
        /// <summary>The OData query of a window of a users list, with only the users whose name, email, phone number or user name contains <paramref name="search"/>.</summary>
        public static string ListQuery(string? search, int skip, int take)
        {
            var query = new ODataQuery
            {
                Skip = skip,
                Top = take,
                OrderBy = $"{nameof(UserDto.FullName)} asc, {nameof(UserDto.Email)} asc, {nameof(UserDto.Id)} asc"
            };

            if (string.IsNullOrWhiteSpace(search) is false)
            {
                query.Filter = $"contains({nameof(UserDto.SearchText)},'{search.Trim().ToSearchText().Replace("'", "''")}')";

                // A phone number is kept as +31684207362, and is typed as 06 8420 7362 or 0031684207362 too.
                if (search.All(letter => char.IsDigit(letter) || " +-()./".Contains(letter))
                    && string.Concat(search.Where(char.IsDigit).Select(digit => (int)char.GetNumericValue(digit))).TrimStart('0') is { Length: > 0 } digits)
                {
                    query.Filter += $" or contains({nameof(UserDto.SearchText)},'{digits}')";
                }
            }

            return query.ToString()!;
        }
    }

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
