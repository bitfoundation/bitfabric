namespace Bit.Fabric.Shared.Infrastructure.Attributes;

/// <summary>
/// Marks a <see cref="PageUrls"/> url as one search engines should not index: a step of a flow that only makes sense
/// when the app sends you there (confirming an email, resetting a password, approving an OAuth client), a page for
/// troubleshooting, an error page. Such a page in the search results takes a visitor nowhere useful, and every one a
/// crawler spends its time on is time it does not spend on the pages that should rank.
/// <para>
/// On the landing page it adds <c>&lt;meta name="robots" content="noindex"&gt;</c> and leaves the page out of
/// <c>sitemap.xml</c>. In the app it adds the same meta tag through <c>AppPageData</c>, where Server.Web already sends
/// <c>X-Robots-Tag: noindex</c> on every page.
/// </para>
/// </summary>
/// <example>
/// The reset-password form only works with the code the app sends by e-mail, so a search should never land on it:
/// <code>
/// [Description("Set a new password using a reset code.")]
/// [NoIndex]
/// public const string ResetPassword = "/reset-password";
/// </code>
/// <c>/en-US/reset-password</c> then carries <c>&lt;meta name="robots" content="noindex"&gt;</c>.
/// </example>
[AttributeUsage(AttributeTargets.Field)]
public sealed class NoIndexAttribute : Attribute
{
}
