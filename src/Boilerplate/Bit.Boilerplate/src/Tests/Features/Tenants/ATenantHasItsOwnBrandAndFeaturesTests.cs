//+:cnd:noEmit
using System.Net.Http.Headers;
using System.Text.Json.Nodes;
using Boilerplate.Shared.Features.Tenants;
using Boilerplate.Shared.Features.Attachments;
//#if (signalR == true)
using Boilerplate.Server.Api.Features.Tenants;
using Boilerplate.Shared.Features.AppSettings;
using Boilerplate.Shared.Features.AppSettings.Dtos;
//#endif

namespace Boilerplate.Tests.Features.Tenants;

/// <summary>
/// What a tenant shows its visitors and users of its own (See TenantProfileDto): in prerendering by the host, for a
/// signed-in user by the tenant they are signed into, on the apps through the api.
/// </summary>
[TestClass]
public class ATenantHasItsOwnBrandAndFeaturesTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A tenant's admin gives it a logo and a color: from then on the pages of its host show them, though the shared caches
    /// keep those pages for days, while the pages of every other host stay as they were, in the cache too. A replaced logo is
    /// deleted, and someone who doesn't manage the tenant changes none of it.
    /// </summary>
    [TestMethod]
    public async Task ATenantsHostShowsItsBrand()
    {
        var cancellationToken = TestContext.CancellationToken;

        var keepsPages = true;
        //#if (api == "Standalone" && redis != true)
        //#if (IsInsideProjectTemplate)
        /*
        //#endif
        keepsPages = false; // Server.Web would keep them in its own memory, where Server.Api can't purge them.
        //#if (IsInsideProjectTemplate)
        */
        //#endif
        //#endif

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            configuration["ResponseCaching:EnableOutputCaching"] = keepsPages.ToString();
            configuration["TrustedOrigins:0"] = $"http://*.shops.localhost:{server.WebAppAddress.Port}";
        }).Start(cancellationToken);

        await using var ownerClient = server.CreateAppClient();
        var tenant = await CreateTenant(ownerClient, cancellationToken);
        var tenants = ownerClient.GetController<ITenantController>();

        var otherHost = $"t{Guid.NewGuid():N}";

        foreach (var host in new[] { tenant.Name!, otherHost })
        {
            Assert.IsFalse((await Visit(host)).FromCache);
            var (html, fromCache) = await Visit(host);
            Assert.AreEqual(keepsPages, fromCache, "The page isn't cached, so this proves nothing about purging it.");
            Assert.DoesNotContain("--bit-clr-pri:", html, "A tenant without a color got one.");
            Assert.DoesNotContain(nameof(AttachmentKind.TenantLogo), html);
        }

        // ---- The logo, which gives the tenant a new version ----
        var firstLogoId = await UploadLogo(ownerClient.HttpClient, 1024);
        var logoId = await UploadLogo(ownerClient.HttpClient, 1024);

        var current = (await tenants.GetCurrentTenant(cancellationToken))!;
        Assert.AreEqual(logoId, current.LogoId);
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => ownerClient.HttpClient.GetByteArrayAsync($"api/v1/Attachment/GetAttachment/{firstLogoId}/{AttachmentKind.TenantLogo}", cancellationToken), "A replaced logo stays.");

        // ---- The color ----
        current.AccentColor = "tomato";
        await Assert.ThrowsExactlyAsync<ResourceValidationException>(() => tenants.Update(current, cancellationToken));
        current.AccentColor = "#AA3366";
        current.Title = "Lagoon";
        current.LogoId = null;
        current = await tenants.Update(current, cancellationToken);
        Assert.AreEqual("#aa3366", current.AccentColor);
        Assert.AreEqual(logoId, current.LogoId, "Saving the form changed the logo, which only an upload does.");

        // ---- Its host's visitors see them at once, and no other page was rendered again ----
        var branded = await Visit(tenant.Name!);
        Assert.IsFalse(branded.FromCache, "The tenant's visitors keep getting the page from before the change.");
        Assert.Contains("--bit-clr-pri:#aa3366", branded.Html.ToLowerInvariant());
        Assert.Contains($"{logoId}/{AttachmentKind.TenantLogo}", branded.Html);
        Assert.Contains("""<meta property="og:site_name" content="Lagoon""", branded.Html);
        Assert.AreEqual(keepsPages, (await Visit(tenant.Name!)).FromCache);

        var other = await Visit(otherHost);
        Assert.AreEqual(keepsPages, other.FromCache, "One tenant's change threw another host's pages out of the cache.");
        Assert.DoesNotContain("--bit-clr-pri:", other.Html);

        // ---- Its users get them wherever they open the app ----
        var profile = await tenants.GetProfile(cancellationToken);
        Assert.AreEqual((tenant.Id, logoId, "#aa3366"), (profile.Id, profile.LogoId!.Value, profile.AccentColor));

        using (var visitor = server.CreateRawHttpClient())
        {
            var logo = TestImageFactory.Identify(await visitor.GetByteArrayAsync(profile.GetLogoUrl(server.ApiAppAddress), cancellationToken));
            Assert.IsLessThan(1024, logo.Width, "The logo of every page is served as large as it was uploaded.");
        }

        // ---- Only who manages the tenant changes them ----
        await using (var strangerClient = server.CreateAppClient())
        {
            await TestAccountUtils.CreateAndSignIn(strangerClient, cancellationToken);
            await Assert.ThrowsExactlyAsync<ForbiddenException>(() => strangerClient.GetController<IAttachmentController>().DeleteTenantLogo(cancellationToken));
            await Assert.ThrowsExactlyAsync<ForbiddenException>(() => UploadLogo(strangerClient.HttpClient, 256));
        }

        await ownerClient.GetController<IAttachmentController>().DeleteTenantLogo(cancellationToken);
        Assert.DoesNotContain(nameof(AttachmentKind.TenantLogo), (await Visit(tenant.Name!)).Html, "A removed logo is still shown.");
        await Assert.ThrowsExactlyAsync<ResourceNotFoundException>(() => ownerClient.HttpClient.GetByteArrayAsync($"api/v1/Attachment/GetAttachment/{logoId}/{AttachmentKind.TenantLogo}", cancellationToken));

        async Task<(string Html, bool FromCache)> Visit(string subDomain)
        {
            using var httpClient = new HttpClient();
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(server.WebAppAddress, $"{(CultureInfoManager.InvariantGlobalization ? "" : "/en-US")}{PageUrls.Terms}"));
            request.Headers.Host = $"{subDomain}.shops.localhost:{server.WebAppAddress.Port}";

            using var response = await httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();

            return (await response.Content.ReadAsStringAsync(cancellationToken), response.Headers.Age is not null);
        }
    }

    /// <summary>
    /// What a search engine and a shared link read of the pages of a tenant's host is the tenant's own logo and title, or its
    /// name while it has no title.
    /// </summary>
    [TestMethod]
    public async Task ATenantsPages_Should_CarryItsNameAndLogo()
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            configuration["TrustedOrigins:0"] = $"http://*.shops.localhost:{server.WebAppAddress.Port}";
        }).Start(cancellationToken);

        await using var ownerClient = server.CreateAppClient();
        var tenant = await CreateTenant(ownerClient, cancellationToken);
        var tenants = ownerClient.GetController<ITenantController>();
        var logoId = await UploadLogo(ownerClient.HttpClient, 256);

        await PagesName(tenant.Name!);

        foreach (var title in new[] { "Lagoon </script> & \"Sons\"", "Lagoon" })
        {
            var current = (await tenants.GetCurrentTenant(cancellationToken))!;
            current.Title = title;
            await tenants.Update(current, cancellationToken);

            await PagesName(title);
        }

        async Task PagesName(string name)
        {
            var terms = await Visit(PageUrls.Terms);
            Assert.AreEqual(name, HeadContent(terms, """<meta property="og:site_name" content="(?<text>[^"]*)"""));
            Assert.Contains(name, HeadContent(terms, """<meta name="description" content="(?<text>[^"]*)"""));
            Assert.Contains(logoId.ToString(), HeadContent(terms, """<meta property="og:image" content="(?<text>[^"]*)"""));

            var home = await Visit(PageUrls.Home);
            Assert.AreEqual(name, HeadContent(home, "<title>(?<text>[^<]*)</title>"));
            Assert.AreEqual(name, HeadContent(home, """<meta property="og:title" content="(?<text>[^"]*)"""));

            var graph = JsonNode.Parse(Regex.Match(home, """<script type="application/ld[^>]*>(?<text>.*?)</script>""", RegexOptions.Singleline).Groups["text"].Value)!["@graph"]!.AsArray();
            Assert.IsTrue(graph.All(node => node!["name"]!.GetValue<string>() == name), graph.ToJsonString());
            Assert.Contains(logoId.ToString(), graph.Single(node => node!["@type"]!.GetValue<string>() is "Organization")!["logo"]!.GetValue<string>());
        }

        static string HeadContent(string html, string pattern) => WebUtility.HtmlDecode(Regex.Match(html, pattern).Groups["text"].Value);

        async Task<string> Visit(string page)
        {
            using var httpClient = new HttpClient();
            using var request = new HttpRequestMessage(HttpMethod.Get, new Uri(server.WebAppAddress, $"{(CultureInfoManager.InvariantGlobalization ? "" : "/en-US")}{page}"));
            request.Headers.UserAgent.ParseAdd("Googlebot/2.1"); // Streamed to a browser, the page starts with the app's own name.
            request.Headers.Host = $"{tenant.Name}.shops.localhost:{server.WebAppAddress.Port}";

            using var response = await httpClient.SendAsync(request, cancellationToken);
            response.EnsureSuccessStatusCode();

            return await response.Content.ReadAsStringAsync(cancellationToken);
        }
    }

    /// <summary>
    /// A page that asks the api for nothing but the tenant's profile, such as Terms, still comes while the api doesn't answer,
    /// in the app's own look. No cache keeps that page, so the next one has the tenant's color.
    /// </summary>
    [TestMethod]
    public async Task ASlowApiNeitherHoldsAPageNorLeavesItWithoutItsBrand()
    {
        var cancellationToken = TestContext.CancellationToken;
        var apiAnswers = false;

        var tenants = A.Fake<ITenantController>();
        A.CallTo(() => tenants.GetProfile(A<CancellationToken>._)).ReturnsLazily(async (CancellationToken requestAborted) =>
        {
            if (apiAnswers is false)
            {
                await Task.Delay(Timeout.Infinite, requestAborted);
            }

            return new() { Id = Guid.NewGuid(), AccentColor = "#aa3366" };
        });

        await using var server = new AppTestServer();
        await server.Build(
            configureTestWebAppServices: services => services.Replace(ServiceDescriptor.Transient(_ => tenants)),
            configureTestConfiguration: configuration =>
            {
                configuration["WebAppRender:PrerenderEnabled"] = "true";
                configuration["ResponseCaching:EnableOutputCaching"] = "true";
            }).Start(cancellationToken);

        using var httpClient = new HttpClient { Timeout = TimeSpan.FromSeconds(60) };

        using (var slow = await httpClient.GetAsync(new Uri(server.WebAppAddress, PageUrls.Terms), cancellationToken))
        {
            var html = await slow.Content.ReadAsStringAsync(cancellationToken);
            Assert.Contains("</html>", html, "The page didn't come whole.");
            Assert.DoesNotContain("--bit-clr-pri:", html);
        }

        apiAnswers = true;

        using var next = await httpClient.GetAsync(new Uri(server.WebAppAddress, PageUrls.Terms), cancellationToken);
        next.EnsureSuccessStatusCode();
        Assert.IsNull(next.Headers.Age, "The page made without the tenant's profile was cached.");
        Assert.Contains("--bit-clr-pri:#aa3366", (await next.Content.ReadAsStringAsync(cancellationToken)).ToLowerInvariant());
    }
    //#if (signalR == true)

    /// <summary>
    /// A tenant's admin turns the AI chat off for the tenant alone: its visitors' and users' apps hide it and the server
    /// refuses it, while every other tenant keeps it. Opening it further than the whole app does changes nothing. The name
    /// they give its assistant is the tenant's alone too.
    /// </summary>
    [TestMethod]
    public async Task ATenantOnlyNarrowsTheAiChatAndNamesItsAssistant()
    {
        const string aiChat = $"{nameof(SharedSettings.FeatureSwitches)}:{nameof(FeatureSwitches.AiChat)}";

        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration[aiChat] = nameof(FeatureAccess.SignedIn);
            configuration[nameof(SharedSettings.AssistantName)] = "Nova";
            configuration["TrustedOrigins:0"] = $"http://*.shops.localhost:{server.WebAppAddress.Port}";
        }).Start(cancellationToken);

        await using var ownerClient = server.CreateAppClient();
        var tenant = await CreateTenant(ownerClient, cancellationToken);
        var appSettings = ownerClient.GetController<IAppSettingsController>();

        var saved = await appSettings.Save(new() { Key = aiChat, Value = nameof(FeatureAccess.Everyone), IsTenantValue = true }, cancellationToken);
        Assert.AreEqual(FeatureAccess.SignedIn, await OwnersChat(), "A tenant opened the chat to visitors, which the whole app doesn't.");
        Assert.AreEqual(FeatureAccess.SignedIn, await VisitorsChat(tenant.Name!));
        await UploadAiChatImage();

        saved = await appSettings.Save(new() { Key = aiChat, Value = nameof(FeatureAccess.Off), IsTenantValue = true, Version = saved.Version }, cancellationToken);
        Assert.AreEqual(FeatureAccess.Off, await OwnersChat());
        Assert.AreEqual(FeatureAccess.Off, await VisitorsChat(tenant.Name!));
        Assert.AreEqual(FeatureAccess.SignedIn, await VisitorsChat($"t{Guid.NewGuid():N}"), "One tenant turned another's chat off.");
        await Assert.ThrowsExactlyAsync<ForbiddenException>(UploadAiChatImage, "The server still answers a chat the tenant turned off.");

        await appSettings.Reset(saved, cancellationToken);
        Assert.AreEqual(FeatureAccess.SignedIn, await OwnersChat());

        // ---- What it calls its assistant is its own too ----
        saved = await appSettings.Save(new() { Key = nameof(SharedSettings.AssistantName), Value = "Sara", IsTenantValue = true }, cancellationToken);
        Assert.AreEqual("Sara", (await ownerClient.GetController<ITenantController>().GetProfile(cancellationToken)).AssistantName);
        Assert.AreEqual("Sara", (await VisitorsProfile(tenant.Name!)).AssistantName);
        Assert.AreEqual("Nova", (await VisitorsProfile($"t{Guid.NewGuid():N}")).AssistantName, "One tenant renamed another's assistant.");

        await appSettings.Reset(saved, cancellationToken);
        Assert.AreEqual("Nova", (await VisitorsProfile(tenant.Name!)).AssistantName);

        async Task<FeatureAccess> OwnersChat() => (await ownerClient.GetController<ITenantController>().GetProfile(cancellationToken)).FeatureSwitches.AiChat;

        async Task<FeatureAccess> VisitorsChat(string subDomain) => (await VisitorsProfile(subDomain)).FeatureSwitches.AiChat;

        async Task<Shared.Features.Tenants.Dtos.TenantProfileDto> VisitorsProfile(string subDomain)
        {
            using var httpClient = server.CreateRawHttpClient();
            httpClient.DefaultRequestHeaders.Add("X-Origin", $"http://{subDomain}.shops.localhost:{server.WebAppAddress.Port}");
            var options = server.WebApp.Services.GetRequiredService<JsonSerializerOptions>();

            return (await httpClient.GetFromJsonAsync("api/v1/Tenant/GetProfile", options.GetTypeInfo<Shared.Features.Tenants.Dtos.TenantProfileDto>(), cancellationToken))!;
        }

        async Task UploadAiChatImage()
        {
            using var form = ImageForm(64);
            using var response = await ownerClient.HttpClient.PostAsync("api/v1/Attachment/UploadAiChatImage", form, cancellationToken);
        }
    }
    //#endif

    private static async Task<Shared.Features.Tenants.Dtos.TenantDto> CreateTenant(AppClient client, CancellationToken cancellationToken)
    {
        var (email, _) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        await TestAccountUtils.Elevate(client, email, cancellationToken);

        var tenant = await client.GetController<ITenantController>().Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await client.AuthManager.SwitchTenant(tenant.Id, cancellationToken));

        return tenant;
    }

    private async Task<Guid> UploadLogo(HttpClient httpClient, int size)
    {
        using var form = ImageForm(size);
        using var response = await httpClient.PostAsync("api/v1/Attachment/UploadTenantLogo", form, TestContext.CancellationToken);

        return Guid.Parse((await response.Content.ReadAsStringAsync(TestContext.CancellationToken)).Trim('"'));
    }

    private static MultipartFormDataContent ImageForm(int size)
    {
        var picture = new ByteArrayContent(TestImageFactory.Solid(TestImageFactory.Red, size, size));
        picture.Headers.ContentType = new MediaTypeHeaderValue("image/png");

        return new() { { picture, "file", "picture.png" } };
    }
}
