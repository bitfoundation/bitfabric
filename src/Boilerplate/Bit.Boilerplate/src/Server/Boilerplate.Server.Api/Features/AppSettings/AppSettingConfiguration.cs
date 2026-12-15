//+:cnd:noEmit
namespace Boilerplate.Server.Api.Features.AppSettings;

public partial class AppSettingConfiguration : IEntityTypeConfiguration<AppSetting>
{
    public void Configure(EntityTypeBuilder<AppSetting> builder)
    {
        //#if (multitenant == true)
        // A key has one value for each tenant, and one for the whole app, where TenantId is null and a unique index
        // wouldn't compare it.
        builder.HasUniqueIndexOnNullable(setting => new { setting.Key, setting.TenantId }, setting => setting.TenantId);

        //#if (database != "MySql")
        var wholeAppIndex = builder.HasIndex(setting => setting.Key).IsUnique();
        //#if (database == "PostgreSQL")
        wholeAppIndex.HasFilter($"\"{nameof(AppSetting.TenantId)}\" IS NULL");
        //#elseif (database != "PostgreSQL")
        wholeAppIndex.HasFilter($"[{nameof(AppSetting.TenantId)}] IS NULL");
        //#endif
        //#else
        // MySQL has no filtered index, so AppSettingsController keeps the whole app's value of a key single.
        //#endif
        //#endif
        //#if (IsInsideProjectTemplate == true)
        /*
        //#endif
        //#if (multitenant != true)
        builder.HasIndex(setting => setting.Key).IsUnique();
        //#endif
        //#if (IsInsideProjectTemplate == true)
        */
        //#endif
    }
}
