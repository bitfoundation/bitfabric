namespace Boilerplate.Server.Api.Infrastructure.Emails;

/// <summary>Inline styles, as many email clients drop a &lt;style&gt; block.</summary>
public static class EmailStyles
{
    public const string Font = "Inter,-apple-system,BlinkMacSystemFont,'Segoe UI',Roboto,Helvetica,Arial,Tahoma,sans-serif";

    public const string Paragraph = "margin:0 0 16px; font-size:16px; line-height:1.6; color:#3A414B;";

    public const string Small = "margin:0; font-size:13px; line-height:1.6; color:#5F6773;";

    public const string Link = "color:#0065EF; text-decoration:underline;";

    public const string Primary = "#0065EF";

    public static bool IsRightToLeft => CultureInfo.CurrentUICulture.TextInfo.IsRightToLeft;

    /// <summary>Outlook reads no text-align: start.</summary>
    public static string Start => IsRightToLeft ? "right" : "left";

    public static string Direction => IsRightToLeft ? "rtl" : "ltr";
}
