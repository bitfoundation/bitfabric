namespace Bit.Fabric.Server.Api.Features.Projects.Models;

public partial class ProjectConfiguration : IEntityTypeConfiguration<Project>
{
    public void Configure(EntityTypeBuilder<Project> builder)
    {
        // One project per bit.json id in a team: what the linking by the app's report and the license page find it by.
        builder.HasIndex(project => new { project.TenantId, project.BitProjectId })
               .IsUnique()
               .HasFilter($"\"{nameof(Project.BitProjectId)}\" IS NOT NULL");

        // What the public MCP server's check and the trial and conversion figures look projects up by, across teams.
        builder.HasIndex(project => project.BitProjectId);
    }
}
