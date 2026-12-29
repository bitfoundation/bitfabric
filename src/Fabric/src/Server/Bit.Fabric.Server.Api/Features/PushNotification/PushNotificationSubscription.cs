namespace Bit.Fabric.Server.Api.Features.PushNotification;

public class PushNotificationSubscription
{
    public int Id { get; set; }

    /// <summary>The device's own credential (See <see cref="PushNotificationService.Subscribe"/>).</summary>
    [Required, AuditSecret]
    public string? DeviceId { get; set; }

    [Required, AllowedValues("apns", "fcmV1", "browser")]
    public string? Platform { get; set; }

    [Required, AuditSecret]
    public string? PushChannel { get; set; }

    [AuditSecret]
    public string? P256dh { get; set; }

    [AuditSecret]
    public string? Auth { get; set; }

    [AuditSecret]
    public string? Endpoint { get; set; }

    public Guid? UserSessionId { get; set; }

    [ForeignKey(nameof(UserSessionId))]
    public UserSession? UserSession { get; set; }

    /// <summary>
    /// The IP of the last subscribe. On the row rather than read through <see cref="UserSession"/>, which an anonymous
    /// visitor has none of.
    /// </summary>
    public string? IP { get; set; }

    /// <summary>Country and city of <see cref="IP"/>, as reported by the CDN.</summary>
    public string? Address { get; set; }

    /// <summary>
    /// The application version of the last subscribe, as a sortable number so a version-targeted push can be filtered
    /// in SQL - see <see cref="AppVersionCodes"/>.
    /// </summary>
    public long? AppVersionCode { get; set; }

    /// <summary><see cref="AppVersionCode"/> for display.</summary>
    [NotMapped]
    public string? AppVersion => AppVersionCodes.Decode(AppVersionCode);

    public string[] Tags { get; set; } = [];

    /// <summary>
    /// Unix Time Seconds
    /// </summary>
    public long ExpirationTime { get; set; }

    /// <summary>
    /// Unix Time Seconds
    /// </summary>
    public long RenewedOn { get; set; }
}
