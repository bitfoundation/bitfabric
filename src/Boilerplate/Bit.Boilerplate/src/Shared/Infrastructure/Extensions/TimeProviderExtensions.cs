namespace System;

public static class TimeProviderExtensions
{
    /// <summary>
    /// By disabling test parallelism, we can use this static property to override the default TimeProvider.System with a custom implementation for testing purposes.
    /// This instance must be used in places where passing a TimeProvider instance is not easy.
    /// </summary>
    public static TimeProvider Instance { get; set; } = TimeProvider.System;

    /// <summary>How far the server's clock is ahead of this device's, learned by AuthManager from each new token.</summary>
    public static TimeSpan ServerTimeDifference { get; set; }

    extension(TimeProvider timeProvider)
    {
        /// <summary>This device's clock corrected to the server's, unlike <c>GetUtcNow()</c> on an injected <see cref="TimeProvider"/>.</summary>
        public static DateTimeOffset GetUtcNow() => Instance.GetUtcNow() + ServerTimeDifference;
    }
}
