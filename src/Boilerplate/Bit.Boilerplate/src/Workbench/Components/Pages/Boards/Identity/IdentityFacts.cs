//+:cnd:noEmit
namespace Boilerplate.Workbench.Components.Pages.Boards.Identity;

/// <summary>A way to start signing in, and the door it ends at: a password, or a one-time code.</summary>
public sealed record IdentityStart(string IconName, string Label, string Door, bool IsAutomatic);

/// <summary>A line of a token's card: what it says about the token, and its value.</summary>
public sealed record IdentityTokenRow(string Label, string Access, string Refresh);

/// <summary>A signed-in device in the privileged sessions visual: its name, its icon and whether it got a privileged slot.</summary>
public sealed record IdentityDevice(string IconName, string Name, bool IsPrivileged);

/// <summary>A moment of a one-time code's life: when, what happened, and what it does to the code.</summary>
public sealed record IdentityMoment(string Time, string What, string Effect, bool IsDead);

/// <summary>A step of how a request finds its tenant, in order: where it looks, and what the example request finds there.</summary>
public sealed record IdentityTenantStep(string Source, string AppliesTo, string? Answer);

/// <summary>
/// What the ASP.NET Core Identity board shows, read from the code it points at. Each part sits in the template's conditions
/// of what it describes: multi-tenancy, SignalR, push notifications, captcha, .NET Aspire and the modules. The excerpts are
/// the project's code, trimmed to the lines a block is about.
/// </summary>
public static class IdentityFacts
{
    public const string IdentityControllerFile = "src/Server/Boilerplate.Server.Api/Features/Identity/IdentityController.cs";
    public const string WebAuthnFile = "src/Server/Boilerplate.Server.Api/Features/Identity/IdentityController.WebAuthn.cs";
    public const string ExternalSignInFile = "src/Server/Boilerplate.Server.Api/Features/Identity/IdentityController.ExternalSignIn.cs";
    public const string ResetPasswordFile = "src/Server/Boilerplate.Server.Api/Features/Identity/IdentityController.ResetPassword.cs";
    public const string SignInManagerExtensionsFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Extensions/SignInManagerExtensions.cs";
    public const string UserControllerFile = "src/Server/Boilerplate.Server.Api/Features/Identity/UserController.cs";
    public const string BearerConfiguratorFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Services/AppBearerTokenOptionsConfigurator.cs";
    public const string JwtFormatFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Services/AppJwtSecureDataFormat.cs";
    public const string UserManagerFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Services/AppUserManager.cs";
    public const string UserClaimsServiceFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Services/UserClaimsService.cs";
    public const string ClaimsPrincipalFactoryFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Services/AppUserClaimsPrincipalFactory.cs";
    public const string UserSessionFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Models/UserSession.cs";
    public const string UserFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Models/User.cs";
    public const string RoleClaimConfigurationFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Configurations/RoleClaimConfiguration.cs";
    public const string OAuthResourcesFile = "src/Server/Boilerplate.Server.Api/Features/Identity/OAuth/Services/OAuthResources.cs";
    public const string CertificateServiceFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Services/AppCertificateService.cs";
    public const string CertificateDocFile = "src/Server/Boilerplate.Server.Api/AppCertificate.md";
    public const string HttpRequestExtensionsFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Extensions/HttpRequestExtensions.cs";
    public const string ProgramServicesFile = "src/Server/Boilerplate.Server.Api/Program.Services.cs";
    public const string AppSettingsFile = "src/Server/Boilerplate.Server.Api/appsettings.json";
    public const string AuthPoliciesFile = "src/Shared/Infrastructure/Services/AuthPolicies.cs";
    public const string SharedServicesFile = "src/Shared/Infrastructure/Extensions/ISharedServiceCollectionExtensions.cs";
    public const string AppFeaturesFile = "src/Shared/Infrastructure/Services/AppFeatures.cs";
    public const string AppClaimTypesFile = "src/Shared/Infrastructure/Services/AppClaimTypes.cs";
    public const string AppRolesFile = "src/Shared/Infrastructure/Services/AppRoles.cs";
    public const string AuthManagerFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/AuthManager.cs";
    public const string MultiAccountFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/AuthManager.MultiAccount.cs";
    public const string PinCipherFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/AccountPinCipher.cs";
    public const string AccountSwitchFile = "src/Client/Boilerplate.Client.Core/Infrastructure/Services/AccountSwitchService.cs";
    public const string ElevatedAccessModalFile = "src/Client/Boilerplate.Client.Core/Components/Common/ElevatedAccessModal.razor";
    public const string DeleteAccountFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Settings/Account/DeleteAccountTab.razor.cs";
    public const string UsersPageFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Management/UsersPage.razor";
    public const string SignUpPageFile = "src/Client/Boilerplate.Client.Core/Components/Pages/Identity/SignUp/SignUpPage.razor";
    public const string AndroidWebOtpFile = "src/Client/Boilerplate.Client.Maui/Platforms/Android/Services/AndroidAppWebOtpService.cs";
    public const string WebAuthnBoard = "/boards/webauthn";
    //#if (signalR == true)
    public const string HubFilterFile = "src/Server/Boilerplate.Server.Api/Infrastructure/SignalR/UserSessionHubFilter.cs";
    //#endif
    //#if (multitenant == true)
    public const string TenantFile = "src/Server/Boilerplate.Server.Api/Features/Tenants/Tenant.cs";
    public const string TenantMembershipFile = "src/Server/Boilerplate.Server.Api/Features/Tenants/TenantMembership.cs";
    public const string TenantAwareFile = "src/Server/Boilerplate.Server.Api/Features/Tenants/ITenantAware.cs";
    public const string TenantControllerFile = "src/Server/Boilerplate.Server.Api/Features/Tenants/TenantController.cs";
    public const string TenantProviderFile = "src/Server/Boilerplate.Server.Api/Features/Identity/Services/TenantProvider.cs";
    public const string DbContextFile = "src/Server/Boilerplate.Server.Api/Infrastructure/Data/AppDbContext.cs";
    public const string ServerSharedSettingsFile = "src/Server/Boilerplate.Server.Shared/ServerSharedSettings.cs";
    //#endif
    //#if (aspire == true)
    public const string KeycloakAppHostFile = "src/Server/Boilerplate.Server.AppHost/Infrastructure/Extensions/IDistributedApplicationBuilderExtensions.cs";
    public const string DevRealmFile = "src/Server/Boilerplate.Server.AppHost/Infrastructure/Realms/dev-realm.json";
    public const string RealmReadmeFile = "src/Server/Boilerplate.Server.AppHost/Infrastructure/Realms/README.md";
    //#endif

    // ---- Two ways in

    /// <summary>Every way to start signing in, and the door it ends at.</summary>
    public static readonly IdentityStart[] Starts =
    [
        new(BitIconName.Lock, "Email or phone, and a password", "Password", false),
        new(BitIconName.Mail, "A code by email, or its link", "One-time code", false),
        new(BitIconName.Message, "A code by SMS", "One-time code", false),
        //#if (signalR == true || notification == true)
        new(BitIconName.CellPhone, "A code on another of your devices", "One-time code", false),
        //#endif
        new(BitIconName.Link, "Google, GitHub, Apple and the rest", "One-time code", true),
        new(BitIconName.Fingerprint, "A passkey", "One-time code", true)
    ];

    public static readonly GuideExcerpt PasskeyEnd = new(WebAuthnFile, """
        var user = await userManager.FindByIdAsync(credential.UserId.ToString());

        var (otp, _) = await GenerateAutomaticSignInLink(user, null, "WebAuthn");

        // ...

        await SignIn(new() { Otp = otp, TwoFactorCode = request.TfaCode }, user, cancellationToken);
        """, [3, 7]);

    // ---- Tokens

    public static readonly IdentityTokenRow[] TokenRows =
    [
        new("Lives", "5 minutes", "14 days"),
        new("Setting", "`BearerTokenExpiration`", "`RefreshTokenExpiration`"),
        new("Audience", "`Boilerplate`", "`Boilerplate:RefreshToken`"),
        new("Goes to", "every api call", "`IdentityController.Refresh` only"),
        new("When used", "checked, no database read", "swapped for a new pair; a second use ends the session")
    ];

    public static readonly GuideExcerpt BearerConfigurator = new(BearerConfiguratorFile, """
        public void PostConfigure(string? name, BearerTokenOptions options)
        {
            options.BearerTokenProtector =
                ActivatorUtilities.CreateInstance<AppJwtSecureDataFormat>(serviceProvider, "AccessToken");
            options.RefreshTokenProtector =
                ActivatorUtilities.CreateInstance<AppJwtSecureDataFormat>(serviceProvider, "RefreshToken");

            configuration.GetRequiredSection("Identity").Bind(options);
        }
        """, [4, 6]);

    public static readonly GuideExcerpt Audiences = new(JwtFormatFile, """
        // The classes are otherwise indistinguishable - same key, issuer and claim shape - so each validates only its
        // own audience, or a refresh token would authenticate ordinary api calls and an access token replayed at
        // Refresh would mint a session.
        audience = tokenType switch
        {
            "AccessToken" => appSettings.Identity.Audience,
            "RefreshToken" => $"{appSettings.Identity.Audience}:{tokenType}",
            var resource => resource
        };
        """, [6, 7]);

    // ---- Sessions

    /// <summary>The devices of the privileged sessions visual, in the order they signed in.</summary>
    public static readonly IdentityDevice[] Devices =
    [
        new(BitIconName.LaptopSelected, "Laptop", true),
        new(BitIconName.MobileSelected, "Phone", true),
        new(BitIconName.Tablet, "Tablet", true),
        new(BitIconName.Globe, "A fourth browser", false)
    ];

    /// <summary>The pages the project guards with PRIVILEGED_ACCESS.</summary>
    public static readonly string PrivilegedPages = string.Join(", ", new[]
    {
        "users",
        "roles",
        "app settings",
        "activity log",
        "background jobs",
        "OAuth clients",
        //#if (module == "Admin")
        "dashboard",
        "categories",
        "products",
        //#endif
        //#if (sample == true || offlineDb == true)
        "todo",
        //#endif
        //#if (signalR == true)
        "system prompts",
        //#endif
        //#if (multitenant == true)
        "all tenants",
        //#endif
    });

    // ---- Settings

    public static readonly GuideExcerpt IdentitySection = new(AppSettingsFile, """
        "Identity": {
            "Audience": "Boilerplate",
            "BearerTokenExpiration": "0.00:05:00",
            "RefreshTokenExpiration": "14.00:00:00",
            "ElevatedAccessExpiration": "0.00:30:00",
            "UnconfirmedUsersRetention": "2.00:00:00",
            "EmailTokenLifetime": "0.00:02:00",
            "PhoneNumberTokenLifetime": "0.00:02:00",
            "ResetPasswordTokenLifetime": "0.00:02:00",
            "TwoFactorTokenLifetime": "0.00:02:00",
            "OtpTokenLifetime": "0.00:02:00",
            "MaxPrivilegedSessionsCount": 3,
            "Password": { "RequiredLength": "8", "RequireDigit": "false", ... },
            "SignIn": { "RequireConfirmedAccount": true }
        }
        """, [3, 4, 5, 12]);

    // ---- Roles and features

    public static readonly GuideExcerpt Features = new(AppFeaturesFile, """
        public class Management
        {
            [Display(Name = nameof(AppStrings.FeatureRolesManage), Description = nameof(AppStrings.FeatureRolesManageDescription))]
            public const string Roles_Manage = "1.1";

            [Display(Name = nameof(AppStrings.FeatureUsersManage), Description = nameof(AppStrings.FeatureUsersManageDescription))]
            public const string Users_Manage = "1.2";
        }
        """, [4, 7]);

    //#if (multitenant == true)
    public const string Roles = "`g-admin` (every feature, everywhere), `t-admin` (a tenant's admin; each tenant has its own) and `members`, which every new account gets";

    public static readonly GuideExcerpt UsersPage = new(UsersPageFile, """
        @attribute [Route(PageUrls.Users)]
        @attribute [Route("{culture?}" + PageUrls.Users)]
        @attribute [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS)]
        @attribute [Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
        @attribute [Authorize(Policy = AuthPolicies.TENANT_SELECTED)]
        @attribute [Authorize(Policy = AppFeatures.Management.Users_View)]
        @inherits AppPageBase
        """, [3, 4, 5, 6]);

    public const string ImpliedFeatures = "`g-admin` gets every feature, and `t-admin` every one but the `_Global` ones and the `System` group, which aren't scoped to a tenant.";
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public const string Roles = "`g-admin` (every feature) and `members`, which every new account gets";

    public static readonly GuideExcerpt UsersPage = new(UsersPageFile, """
        @attribute [Route(PageUrls.Users)]
        @attribute [Route("{culture?}" + PageUrls.Users)]
        @attribute [Authorize(Policy = AuthPolicies.PRIVILEGED_ACCESS)]
        @attribute [Authorize(Policy = AuthPolicies.ELEVATED_ACCESS)]
        @attribute [Authorize(Policy = AppFeatures.Management.Users_View)]
        @inherits AppPageBase
        """, [3, 4, 5]);

    public const string ImpliedFeatures = "`g-admin` gets every feature.";
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    public static readonly GuideExcerpt ClaimTypes = new(AppClaimTypesFile, """
        public const string SESSION_ID = "s-id";
        public const string AMR = "amr";
        public const string PRIVILEGED_SESSION = "p-s";
        public const string MAX_PRIVILEGED_SESSIONS = "mx-p-s";
        public const int UNLIMITED_PRIVILEGED_SESSIONS = -1;
        public const string ELEVATED_SESSION = "e-s";
        public const string FEATURES = "features";
        public const string OAUTH_CLIENT_ID = "client_id";
        public const string METHOD = "method";
        """, [1, 3, 6]);

    // ---- Policies

    public static readonly GuideExcerpt Policies = new(SharedServicesFile, """
        options.AddPolicy(AuthPolicies.PRIVILEGED_ACCESS,
            x => x.RequireClaim(AppClaimTypes.PRIVILEGED_SESSION, "true"));
        options.AddPolicy(AuthPolicies.ELEVATED_ACCESS,
            x => x.RequireAssertion(ctx => ctx.User.GetElevatedSessionExpiresOn() > TimeProvider.GetUtcNow()));
        options.AddPolicy(AuthPolicies.TFA_ENABLED,
            x => x.RequireClaim(AppClaimTypes.AMR, "mfa"));

        foreach (var feat in AppFeatures.GetGlobalAdminFeatures())
        {
            options.AddPolicy(feat.Value, policy => policy.AddRequirements(
                new AppFeatureRequirement(FeatureName: $"{feat.Group.Name}.{feat.Name}", FeatureValue: feat.Value)));
        }
        """, [4, 8, 10]);

    //#if (offlineDb == true)
    public static readonly GuideExcerpt DeleteAccount = new(DeleteAccountFile, """
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken))
        {
            await userController.Delete(CurrentCancellationToken);

            await offlineDb.DeleteAccount(userId);

            await AuthManager.SignOut(CurrentCancellationToken);
        }
        """, [1, 3]);
    //#else
    //#if (IsInsideProjectTemplate == true)
    /*
    //#endif
    public static readonly GuideExcerpt DeleteAccount = new(DeleteAccountFile, """
        if (await AuthManager.TryEnterElevatedAccessMode(CurrentCancellationToken))
        {
            await userController.Delete(CurrentCancellationToken);

            await AuthManager.SignOut(CurrentCancellationToken);
        }
        """, [1, 3]);
    //#if (IsInsideProjectTemplate == true)
    */
    //#endif
    //#endif

    // ---- One-time codes

    public static readonly IdentityMoment[] Moments =
    [
        new("10:00", "A reset is asked for", "`ResetPasswordTokenRequestedOn` = 10:00, and the code is made for the purpose `ResetPassword,10:00`.", false),
        new("10:01", "Asked for again", "Refused: a new code only once this one has expired, at 10:02.", false),
        new("10:01:30", "The code is used", "`ResetPasswordTokenRequestedOn` = null, so the purpose it was made for no longer exists and the same code fails.", true),
        new("10:02", "Or it was never used", "Expired: 10:02 minus 10:00 reaches `ResetPasswordTokenLifetime`, 2 minutes.", true)
    ];

    public static readonly GuideExcerpt Purpose = new(ResetPasswordFile, """
        user.ResetPasswordTokenRequestedOn = TimeProvider.GetUtcNow();

        var result = await userManager.UpdateAsync(user);

        var token = await userManager.GenerateUserTokenAsync(user, TokenOptions.DefaultPhoneProvider,
            FormattableString.Invariant(
                $"ResetPassword,{user.ResetPasswordTokenRequestedOn?.ToUniversalTime()}"));
        """, [1, 7]);

    public static readonly GuideExcerpt SecurityToken = new(UserManagerFile, """
        public override async Task<byte[]> CreateSecurityTokenAsync(User user)
        {
            return HMACSHA256.HashData(AppCertificateService.GetSecurityTokenKey(configuration),
                await base.CreateSecurityTokenAsync(user));
        }
        """, [3, 4]);

    //#if (multitenant == true)
    // ---- Multi-tenancy

    public static readonly GuideExcerpt TenantFilter = new(DbContextFile, """
        private void ConfigureTenantAwareEntity<TEntity>(ModelBuilder modelBuilder)
            where TEntity : class, ITenantAware
        {
            modelBuilder.Entity<TEntity>().HasQueryFilter("Tenant", x => x.TenantId == CurrentTenantId);

            modelBuilder.Entity<TEntity>()
                .HasOne(x => x.Tenant)
                .WithMany()
                .HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.NoAction);
        }
        """, [4, 10]);

    public static readonly GuideExcerpt TenantStamp = new(DbContextFile, """
        private void StampTenantId(EntityEntry entry)
        {
            if (entry is { State: EntityState.Added, Entity: ITenantAware { TenantId: var tenantId } } && tenantId == default)
            {
                entry.Property(nameof(ITenantAware.TenantId)).CurrentValue = CurrentTenantId;
            }
        }
        """, [3, 5]);

    public const string TenantRequest = "An anonymous request to acme.example.com";

    /// <summary>How TenantProvider finds a request's tenant, in order, and what the example request finds at each step.</summary>
    public static readonly IdentityTenantStep[] TenantSteps =
    [
        new("No HttpContext: it throws", "Background jobs, so they fail closed instead of guessing", null),
        new("The signed-in user's tenant claim", "Signed-in requests; the server issued it, so it's trusted", null),
        new("A tenant whose `Domain` is the whole host", "Anonymous requests on a tenant's own domain", null),
        new("A tenant whose `Name` is the host's first label", "Anonymous requests on a sub-domain (a host of three labels or more), like public product pages", "acme"),
        new("The default tenant, `willow`", "Nothing else matched", null)
    ];
    //#endif

    // ---- External sign-in

    public static readonly GuideExcerpt ExternalMatch = new(ExternalSignInFile, """
        var user = await userManager.FindByLoginAsync(info.LoginProvider, info.ProviderKey);

        if (user is null && (string.IsNullOrWhiteSpace(email) is false || string.IsNullOrWhiteSpace(phoneNumber) is false))
        {
            user = await userManager.FindUser(new() { Email = email, PhoneNumber = phoneNumber });
        }

        // ... a new user when nothing matched

        // Sign in with a magic link, and 2FA will be prompted if already enabled.
        (_, signInPageUri) = await GenerateAutomaticSignInLink(user, returnUrl, originalAuthenticationMethod: "External");
        """, [5, 11]);

    // ---- Keycloak

    public static readonly GuideExcerpt KeycloakRevalidation = new(ClaimsPrincipalFactoryFile, """
        var keycloakBaseUrl = configuration["KEYCLOAK_HTTP"]
            ?? configuration["Authentication:Keycloak:KeycloakUrl"];
        if (string.IsNullOrWhiteSpace(keycloakBaseUrl))
            return; // Keycloak is not configured for this deployment.

        var keycloakRefreshToken = await UserManager.GetAuthenticationTokenAsync(user, "Keycloak", "refresh_token");
        if (string.IsNullOrWhiteSpace(keycloakRefreshToken)) return;
        """, [1, 6]);

    // ---- OAuth

    public static readonly GuideExcerpt OAuthRows = new(OAuthResourcesFile, """
        public sealed record OAuthResource(string Path, string[] Scopes, string[] Policies, string[] GrantPolicies);

        private static readonly OAuthResource[] resources = [
            // ...
            new(DevMcpPath, [OAuthScopes.DevMcp], [AppFeatures.System.DevTools_Use, AuthPolicies.TFA_ENABLED, AuthPolicies.ELEVATED_OR_OAUTH_TOKEN], []),
            new(BitFabricPath, [OAuthScopes.BitFabric], [AppFeatures.System.Operations_View], [AuthPolicies.TFA_ENABLED])
        ];
        """, [1, 5, 6]);

    public static readonly BoardSource[] Sources =
    [
        new(IdentityControllerFile),
        new(SignInManagerExtensionsFile),
        new(WebAuthnFile),
        new(ExternalSignInFile),
        new(ResetPasswordFile),
        new(UserControllerFile),
        new(BearerConfiguratorFile),
        new(JwtFormatFile),
        new(CertificateServiceFile),
        new(CertificateDocFile),
        new(UserSessionFile),
        //#if (signalR == true)
        new(HubFilterFile),
        //#endif
        new(AuthManagerFile),
        new(MultiAccountFile),
        new(PinCipherFile),
        new(AccountSwitchFile),
        new(AppSettingsFile),
        new(AppRolesFile),
        new(AppFeaturesFile),
        new(AppClaimTypesFile),
        new(AuthPoliciesFile),
        new(SharedServicesFile),
        new(UserClaimsServiceFile),
        new(RoleClaimConfigurationFile),
        new(UsersPageFile),
        new(ElevatedAccessModalFile),
        new(DeleteAccountFile),
        new(UserFile),
        new(UserManagerFile),
        new(HttpRequestExtensionsFile),
        //#if (multitenant == true)
        new(TenantFile),
        new(TenantMembershipFile),
        new(TenantAwareFile),
        new(DbContextFile),
        new(TenantProviderFile),
        new(TenantControllerFile),
        new(ServerSharedSettingsFile),
        //#endif
        new(ProgramServicesFile),
        new(ClaimsPrincipalFactoryFile),
        //#if (aspire == true)
        new(KeycloakAppHostFile),
        new(DevRealmFile),
        new(RealmReadmeFile),
        //#endif
        new(OAuthResourcesFile),
        new("Comprehensive Identity System Walkthrough, a 15-minute video", "https://youtu.be/-3viBEtJHLo"),
        new("Apple: Configuring your environment for Sign in with Apple", "https://developer.apple.com/documentation/signinwithapple/configuring-your-environment-for-sign-in-with-apple")
    ];
}
