//+:cnd:noEmit
using System.Security.Cryptography;
using Boilerplate.Shared.Features.Chatbot;
//#if (multitenant == true)
using Boilerplate.Server.Api.Features.Tenants;
//#endif

namespace Boilerplate.Server.Api.Features.Chatbot;

/// <summary>What somebody asked a person of the team for after the AI chat couldn't help, and the team's answer.</summary>
public class SupportRequest
//#if (multitenant == true)
    : ITenantAware
//#endif
{
    // Without the characters that look alike: 0 O 1 I L
    private const string CodeLetters = "ABCDEFGHJKMNPQRSTUVWXYZ";
    private const string CodeCharacters = CodeLetters + "23456789";

    public Guid Id { get; set; }

    /// <summary>What the person reads the answer with, such as AFC-23B.</summary>
    [Required, MaxLength(7)]
    public string? Code { get; set; }

    [ForeignKey(nameof(UserId))]
    public User? User { get; set; }

    /// <summary>Null when they weren't signed in: they left an email or a phone number instead, which a user's account has.</summary>
    public Guid? UserId { get; set; }

    [MaxLength(256)]
    public string? Email { get; set; }

    [MaxLength(32)]
    public string? PhoneNumber { get; set; }

    [Required, MaxLength(2048)]
    public string? Summary { get; set; }

    /// <summary>The language they wrote in, which the email about the answer is in.</summary>
    [MaxLength(16)]
    public string? CultureName { get; set; }

    /// <summary>The address they wrote from, which the email about the answer links to.</summary>
    [Required, MaxLength(256)]
    public string? WebAppUrl { get; set; }

    public DateTimeOffset CreatedOn { get; set; }

    /// <summary>In markdown.</summary>
    [MaxLength(SupportRequestDto.MaxAnswerLength)]
    public string? Answer { get; set; }

    public DateTimeOffset? AnsweredOn { get; set; }

    public long Version { get; set; }

    //#if (multitenant == true)
    [ForeignKey(nameof(TenantId))]
    public Tenant? Tenant { get; set; }

    public Guid TenantId { get; set; }
    //#endif

    /// <summary>It starts with a letter, so it reads the same inside right-to-left text.</summary>
    public static string NewCode() => $"{RandomNumberGenerator.GetString(CodeLetters, 1)}{RandomNumberGenerator.GetString(CodeCharacters, 2)}-{RandomNumberGenerator.GetString(CodeCharacters, 3)}";

    /// <summary>The code as it is stored, however it was typed; null when it can't be one.</summary>
    public static string? ParseCode(string? typed)
    {
        char[] code = [.. (typed ?? string.Empty).Where(char.IsLetterOrDigit).Select(c => char.IsDigit(c) ? (char)('0' + CharUnicodeInfo.GetDecimalDigitValue(c)) : char.ToUpperInvariant(c))];

        return code.Length is 6 ? $"{code.AsSpan(0, 3)}-{code.AsSpan(3)}" : null;
    }
}
