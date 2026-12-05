//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Identity;

/// <summary>A visual among the Identity guide's text (<see cref="IdentityVisuals"/>), drawn in markup on the theme's tokens.</summary>
public partial class IdentityVisualView
{
    [Parameter, EditorRequired] public string Kind { get; set; } = default!;

    /// <summary>A visual's line with `code` in it shown as code.</summary>
    private static RenderFragment Inline(string text) => builder =>
    {
        var seq = 0;
        var parts = text.Split('`');

        for (var i = 0; i < parts.Length; i++)
        {
            if (parts[i].Length == 0)
                continue;

            if (i % 2 == 1)
            {
                builder.OpenElement(seq++, "code");
                builder.AddContent(seq++, parts[i]);
                builder.CloseElement();
            }
            else
            {
                builder.AddContent(seq++, parts[i]);
            }
        }
    };
}

/// <summary>The visuals the guide's text can hold, each a <see cref="GuideVisual"/>'s kind.</summary>
public static class IdentityVisuals
{
    /// <summary>Every way to start signing in, and the two doors they end at.</summary>
    public const string Doors = "doors";

    /// <summary>The access and the refresh token side by side.</summary>
    public const string Tokens = "tokens";

    /// <summary>Four devices of one user, the first three privileged.</summary>
    public const string Privileged = "privileged";

    /// <summary>A reset code's life, from its timestamp.</summary>
    public const string Moments = "moments";
    //#if (multitenant == true)

    /// <summary>How TenantProvider finds a request's tenant, in order, for an example request.</summary>
    public const string TenantLookup = "tenant-lookup";
    //#endif
}
