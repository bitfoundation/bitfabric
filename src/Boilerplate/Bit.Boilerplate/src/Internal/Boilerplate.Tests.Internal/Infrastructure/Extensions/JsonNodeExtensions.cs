namespace System.Text.Json.Nodes;

/// <summary>
/// Reading one Hangfire job of what <c>ListHangfireJobs</c>, its id, or <c>GetHangfireJob</c>, its arguments, returned.
/// </summary>
public static class JsonNodeExtensions
{
    private static readonly Regex SixDigit = new(@"\b(\d{6})\b", RegexOptions.Compiled);

    extension(JsonNode? job)
    {
        /// <summary>The job's id, or empty for a node that has none.</summary>
        public string JobId() => job?["id"]?.GetValue<string>() ?? "";

        public string? Argument(int index) => job?["arguments"]?.AsArray().ElementAtOrDefault(index)?.GetValue<string>();

        /// <summary>Every argument joined and html-decoded - a mail job's recipient, subject and rendered body.</summary>
        public string DecodedArguments()
        {
            var joined = string.Join(" ", job?["arguments"]?.AsArray().Select(item => item?.ToString()) ?? []);
            return WebUtility.HtmlDecode(joined);
        }

        /// <summary>The first six-digit code in the arguments, which is where an OTP mail carries it.</summary>
        public string? SixDigitInArguments()
        {
            var match = SixDigit.Match(job.DecodedArguments());
            return match.Success ? match.Groups[1].Value : null;
        }

        /// <summary>Where the link that reads <paramref name="text"/> leads, such as a mail's button.</summary>
        public string? LinkOf(string text)
        {
            var match = Regex.Match(job.DecodedArguments(), $@"<a\s[^>]*href\s*=\s*[""']([^""']+)[""'][^>]*>\s*{Regex.Escape(text)}\s*</a>", RegexOptions.IgnoreCase);
            return match.Success ? match.Groups[1].Value : null;
        }
    }
}
