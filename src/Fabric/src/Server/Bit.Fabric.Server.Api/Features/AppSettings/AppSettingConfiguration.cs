namespace Bit.Fabric.Server.Api.Features.AppSettings;

public partial class AppSettingConfiguration : IEntityTypeConfiguration<AppSetting>
{
    public void Configure(EntityTypeBuilder<AppSetting> builder)
    {
        // A key has one value for each tenant, and one for the whole app, where TenantId is null and a unique index
        // wouldn't compare it.
        builder.HasUniqueIndexOnNullable(setting => new { setting.Key, setting.TenantId }, setting => setting.TenantId);

        var wholeAppIndex = builder.HasIndex(setting => setting.Key).IsUnique();
        wholeAppIndex.HasFilter($"\"{nameof(AppSetting.TenantId)}\" IS NULL");
    }
}
