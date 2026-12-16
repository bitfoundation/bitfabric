using Bit.Fabric.Server.Api.Features.Monitoring.Services;

namespace Bit.Fabric.Server.Api.Features.Monitoring.Models;

/// <summary>Not an <see cref="IAuditable"/>: bit Fabric opens and closes most incidents itself, round after round.</summary>
public partial class ProjectIncident
{
    /// <summary>A row for an update the team posted, or for the incident or announcement it opened. The next SaveChanges saves it.</summary>
    public void AuditPost(AppDbContext dbContext, ProjectIncidentUpdate update, bool opened)
    {
        var culture = CultureInfo.CurrentUICulture.Name;

        dbContext.AuditChanged(opened ? AuditAction.Created : AuditAction.Updated, AuditItemType.Incident, Id, ProjectTexts.In(Title, culture),
            (nameof(Updates), null, $"{update.Phase}: {ProjectTexts.In(update.Text, culture)}"));
    }
}
