using System.Reflection;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Boilerplate.Server.Api.Infrastructure.RequestPipeline;

/// <summary>
/// Refuses the action to whom a switch of <see cref="FeatureSwitches"/> leaves out, whatever their app still shows, such as
/// <c>[FeatureSwitch(nameof(FeatureSwitches.AiChat))]</c>.
/// </summary>
public class FeatureSwitchAttribute(string switchName) : ActionFilterAttribute
{
    private readonly PropertyInfo @switch = typeof(FeatureSwitches).GetProperty(switchName) is { } property && property.PropertyType == typeof(FeatureAccess)
        ? property
        : throw new ArgumentException($"{nameof(FeatureSwitches)} has no {nameof(FeatureAccess)} switch named {switchName}.", nameof(switchName));

    public override void OnActionExecuting(ActionExecutingContext context)
    {
        var services = context.HttpContext.RequestServices;
        var access = (FeatureAccess)@switch.GetValue(services.GetRequiredService<ServerApiSettings>().FeatureSwitches)!;

        if (Refusal(access, context.HttpContext.User, services.GetRequiredService<IStringLocalizer<AppStrings>>()) is { } refusal)
            throw refusal;
    }

    /// <summary>"This feature is turned off" while it is off, and a sign-in while it is for signed-in users only.</summary>
    public static KnownException? Refusal(FeatureAccess access, ClaimsPrincipal user, IStringLocalizer<AppStrings> localizer)
    {
        if (access.Allows(user))
            return null;

        return access is FeatureAccess.Off ? new ForbiddenException(localizer[nameof(AppStrings.FeatureTurnedOff)]) : new UnauthorizedException();
    }
}
