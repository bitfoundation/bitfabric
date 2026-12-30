namespace System;

public static class TimeSpanExtensions
{
    extension(TimeSpan wait)
    {
        /// <summary>How long is left to wait, in the user's language and rounded up, so whoever waits that long gets in.</summary>
        public string HumanizeWait()
        {
            return TimeSpan.FromMinutes(Math.Ceiling(wait.TotalMinutes)).Humanize(precision: 2, culture: CultureInfo.CurrentUICulture);
        }
    }
}
