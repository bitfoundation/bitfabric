//+:cnd:noEmit
using Bunit;
using Bit.BlazorUI;
using AngleSharp.Dom;
using Boilerplate.Client.Core.Components;
using Boilerplate.Shared.Features.Identity;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Tests.Features.Diagnostics;
using Microsoft.AspNetCore.Components.Authorization;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The Users, User groups and not-authorized pages rendered in memory on the app's own client services, with the api clients faked: a test
/// sets what each of them answers and sees what a page sends, with no server and no browser.
/// </summary>
internal sealed class ManagementPagesContext : IAsyncDisposable
{
    private readonly BunitContext ctx;

    public static Guid UserId { get; } = Guid.NewGuid();

    //#if (multitenant == true)
    public static Guid TenantId { get; } = Guid.NewGuid();
    //#endif

    public IUserManagementController Users { get; } = A.Fake<IUserManagementController>();
    public IRoleManagementController Roles { get; } = A.Fake<IRoleManagementController>();
    //#if (multitenant == true)
    public IUserController Account { get; } = A.Fake<IUserController>();
    //#endif

    public List<UserDto> People { get; } =
    [
        new() { Id = UserId, FullName = "Sara", Email = "sara@example.com" },
        new() { Id = Guid.NewGuid(), FullName = "Daan", Email = "daan@example.com" },
        new() { Id = Guid.NewGuid(), FullName = "Sofia", Email = "sofia@example.com" }
    ];

    public List<RoleDto> Groups { get; } =
    [
        new() { Id = Guid.NewGuid(), Name = AppRoles.GlobalAdmin },
        new() { Id = Guid.NewGuid(), Name = "support" },
        new() { Id = Guid.NewGuid(), Name = "editors" }
    ];

    /// <summary>The titles of the snack bars the app showed.</summary>
    public List<string> Snacks { get; } = [];

    public IServiceProvider Services => ctx.Services;

    /// <summary>The OData queries the lists asked with.</summary>
    public List<string> Queries { get; } = [];

    private ManagementPagesContext()
    {
        ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services =>
        {
            services.AddSingleton(Users);
            services.AddSingleton(Roles);
            //#if (multitenant == true)
            services.AddSingleton(Account);
            //#endif
        });
        ctx.RenderTree.Add<AppBitParams>();

        A.CallTo(() => Users.AddQueryStrings(A<Dictionary<string, object?>>._)).Invokes((Dictionary<string, object?> query) => Queries.Add(string.Join("&", query.Select(q => $"{q.Key}={q.Value}"))));
        A.CallTo(() => Users.GetUsers(A<CancellationToken>._)).ReturnsLazily(() => Task.FromResult(Page(People, person => person.Id)));
        A.CallTo(() => Users.GetUserSessions(A<Guid>._, A<CancellationToken>._)).ReturnsLazily(() => Task.FromResult<List<UserSessionDto>>([]));
        A.CallTo(() => Users.GetClaims(A<Guid>._, A<CancellationToken>._)).ReturnsLazily(() => Task.FromResult<UserClaimsDto>(new()));

        A.CallTo(() => Roles.AddQueryStrings(A<Dictionary<string, object?>>._)).Invokes((Dictionary<string, object?> query) => Queries.Add(string.Join("&", query.Select(q => $"{q.Key}={q.Value}"))));
        A.CallTo(() => Roles.GetRoles(A<CancellationToken>._)).ReturnsLazily(() => Task.FromResult(Page(Groups, group => group.Id)));
        A.CallTo(() => Roles.GetMembers(A<Guid>._, A<CancellationToken>._)).ReturnsLazily(() => Task.FromResult(new PagedResponse<UserDto>([.. People.Take(1)], 1)));
        A.CallTo(() => Roles.GetNonMembers(A<Guid>._, A<CancellationToken>._)).ReturnsLazily(() => Task.FromResult(new PagedResponse<UserDto>([.. People.Skip(1)], People.Count - 1)));
        A.CallTo(() => Roles.GetClaims(A<Guid>._, A<CancellationToken>._)).ReturnsLazily(() => Task.FromResult<List<ClaimDto>>([]));
        A.CallTo(() => Roles.GetQuotaDefaults(A<CancellationToken>._)).ReturnsLazily(() => Task.FromResult(QuotaDefaults()));

        Services.GetRequiredService<PubSubService>().Subscribe(ClientAppMessages.SHOW_SNACK, async args => Snacks.Add((((string, string, BitColor))args!).Item1));
    }

    /// <summary>Someone with these features, whose session needs no other step to change anything.</summary>
    public static async Task<ManagementPagesContext> SignedIn(params string[] features) => await SignedIn([], features);

    /// <summary>Someone of a user group whose name gives them their features, such as <see cref="AppRoles.GlobalAdmin"/>.</summary>
    public static async Task<ManagementPagesContext> SignedInAs(string role) => await SignedIn([role], []);

    /// <summary>Someone who has to confirm that it's them before the pages open.</summary>
    public static async Task<ManagementPagesContext> SignedInUnverified(params string[] features) => await SignedIn([], features, isElevated: false);

    private static async Task<ManagementPagesContext> SignedIn(string[] roles, string[] features, bool isElevated = true)
    {
        ManagementPagesContext pages = new();

        var storage = pages.Services.GetRequiredService<IStorageService>();
        await storage.SetItem("refresh_token", "refresh-token");
        await storage.SetItem("access_token", AccessToken(roles, features, isElevated));

        return pages;
    }

    public static List<ClaimDto> QuotaDefaults() => [.. AppQuotas.All.Select(quota => new ClaimDto { ClaimType = quota.ClaimType, ClaimValue = "3" })];

    public static ClaimDto Feature(string feature) => new() { ClaimType = AppClaimTypes.FEATURES, ClaimValue = feature };

    /// <summary>The rows of a list, or the one row its query names by id.</summary>
    private PagedResponse<T> Page<T>(List<T> rows, Func<T, Guid> idOf)
    {
        T[] items = Queries.LastOrDefault() is { } query && query.Contains("Id eq ", StringComparison.Ordinal)
            ? [.. rows.Where(row => query.Contains(idOf(row).ToString(), StringComparison.Ordinal))]
            : [.. rows];

        // Each answer brings its own copies, as the server's do.
        return new(JsonSerializer.Deserialize<T[]>(JsonSerializer.SerializeToUtf8Bytes(items))!, items.Length);
    }

    /// <summary>The client reads a token's claims without checking its signature, so an unsigned one is enough.</summary>
    private static string AccessToken(string[] roles, string[] features, bool isElevated)
    {
        Dictionary<string, object> claims = new()
        {
            ["nameid"] = UserId,
            ["unique_name"] = "sara@example.com",
            ["email"] = "sara@example.com",
            ["role"] = roles,
            [AppClaimTypes.SESSION_ID] = Guid.NewGuid(),
            [AppClaimTypes.PRIVILEGED_SESSION] = "true",
            [AppClaimTypes.ELEVATED_SESSION] = DateTimeOffset.UtcNow.AddMinutes(isElevated ? 5 : -5).ToUnixTimeSeconds(),
            ["exp"] = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds(),
            //#if (multitenant == true)
            [AppClaimTypes.TENANT_ID] = TenantId,
            //#endif
            [AppClaimTypes.FEATURES] = features
        };

        return $"e30.{Convert.ToBase64String(JsonSerializer.SerializeToUtf8Bytes(claims)).TrimEnd('=').Replace('+', '-').Replace('/', '_')}.";
    }

    public IRenderedComponent<CascadingAuthenticationState> Render<TComponent>(Action<ComponentParameterCollectionBuilder<TComponent>>? parameters = null)
        where TComponent : IComponent
    {
        return ctx.Render<CascadingAuthenticationState>(root => root
            .AddChildContent<BitModalContainer>()
            .AddChildContent<TComponent>(child => parameters?.Invoke(child)));
    }

    public ValueTask DisposeAsync() => ctx.DisposeAsync();
}

internal static class ManagementPagesExtensions
{
    extension(IRenderedComponent<CascadingAuthenticationState> cut)
    {
        /// <summary>The text on the page, as it reads.</summary>
        public string Text => string.Join(' ', cut.Nodes.Select(node => node.TextContent));

        /// <summary>The button on the page, or in <paramref name="within"/>, whose text or label is <paramref name="name"/>, or null.</summary>
        public IElement? Button(string name, string within = "") =>
            cut.FindAll($"{within} button").FirstOrDefault(button => button.TextContent.Trim() == name || button.GetAttribute("aria-label") == name);

        /// <summary>Picks the row that shows <paramref name="name"/>.</summary>
        public async Task Pick(string name)
        {
            await cut.WaitForAssertionAsync(() => Assert.IsNotNull(cut.Row(name)));
            await cut.Row(name)!.ClickAsync(new());
        }

        public IElement? Row(string name) => cut.FindAll("[role=option]").FirstOrDefault(row => row.TextContent.Contains(name, StringComparison.Ordinal));

        public async Task OpenTab(string name) => await cut.FindAll("[role=tab]").Single(tab => tab.TextContent.Trim().StartsWith(name, StringComparison.Ordinal)).ClickAsync(new());

        /// <summary>The checkbox of a feature on the Features tab.</summary>
        public IElement Feature(string name) => cut.FindAll(".feature").Single(feature => feature.QuerySelector(".bit-txt-body1")?.TextContent.Trim() == name).QuerySelector("input")!;

        /// <summary>Types into the open dialog's field.</summary>
        public Task TypeName(string name) => cut.Question!.QuerySelector("input")!.InputAsync(new() { Value = name });

        /// <summary>The open question, or null.</summary>
        public IElement? Question => cut.FindAll("[role=dialog],[role=alertdialog]").SingleOrDefault();

        public Task Answer(string text) => cut.Question!.QuerySelectorAll("button").Single(button => button.TextContent.Trim() == text).ClickAsync(new());
    }
}
