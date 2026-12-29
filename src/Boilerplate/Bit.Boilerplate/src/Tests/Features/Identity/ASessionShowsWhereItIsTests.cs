//+:cnd:noEmit
using System.Net.Http.Headers;
using Boilerplate.Shared.Features.Identity.Dtos;
//#if (notification == true)
using Boilerplate.Shared.Features.PushNotification;
//#endif

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A session's place is what Cloudflare says of it: a country, a city or both. Without either it has none, so the sessions
/// list shows the IP in its place.
/// </summary>
[TestClass]
public class ASessionShowsWhereItIsTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    [DataRow(null, null, null, DisplayName = "neither")]
    [DataRow("NL", null, "NL", DisplayName = "a country")]
    [DataRow(null, "Amsterdam", "Amsterdam", DisplayName = "a city")]
    [DataRow("NL", "Amsterdam", "NL, Amsterdam", DisplayName = "both")]
    public async Task ASession_Should_KeepThePlaceItIsToldOf(string? country, string? city, string? place)
    {
        var cancellationToken = TestContext.CancellationToken;

        await using var server = new AppTestServer();
        await server.Build().Start(cancellationToken);

        var user = await TestUser.Create(server, cancellationToken);
        var jsonOptions = server.WebApp.Services.GetRequiredService<JsonSerializerOptions>();

        using var httpClient = server.CreateRawHttpClient();
        if (country is not null) httpClient.DefaultRequestHeaders.Add("cf-ipcountry", country);
        if (city is not null) httpClient.DefaultRequestHeaders.Add("cf-ipcity", city);

        using var signIn = await httpClient.PostAsJsonAsync("api/v1/Identity/SignIn", new SignInRequestDto { Email = user.Email, Password = user.Password }, jsonOptions.GetTypeInfo<SignInRequestDto>(), cancellationToken);
        signIn.EnsureSuccessStatusCode();
        var tokens = (await signIn.Content.ReadFromJsonAsync(jsonOptions.GetTypeInfo<SignInResponseDto>(), cancellationToken))!;
        var sessionId = IAuthTokenProvider.ParseAccessToken(tokens.AccessToken, validateExpiry: false).GetSessionId();

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var dbContext = scope.ServiceProvider.GetRequiredService<AppDbContext>();
        var session = dbContext.UserSessions.Where(session => session.Id == sessionId);

        Assert.AreEqual(place, await session.Select(s => s.Address).SingleAsync(cancellationToken), "After the sign-in.");

        await session.ExecuteUpdateAsync(s => s.SetProperty(x => x.Address, "somewhere else"), cancellationToken);
        using var refresh = await httpClient.PostAsJsonAsync("api/v1/Identity/Refresh", new RefreshTokenRequestDto { RefreshToken = tokens.RefreshToken }, jsonOptions.GetTypeInfo<RefreshTokenRequestDto>(), cancellationToken);
        refresh.EnsureSuccessStatusCode();

        Assert.AreEqual(place, await session.Select(s => s.Address).SingleAsync(cancellationToken), "After the refresh.");
        //#if (notification == true)

        var deviceId = $"push-{Guid.NewGuid():N}";
        using var subscribe = await httpClient.PostAsJsonAsync("api/v1/PushNotification/Subscribe", new PushNotificationSubscriptionDto { DeviceId = deviceId, Platform = "fcmV1", PushChannel = deviceId }, cancellationToken);
        subscribe.EnsureSuccessStatusCode();

        Assert.AreEqual(place, await dbContext.PushNotificationSubscriptions.Where(s => s.DeviceId == deviceId).Select(s => s.Address).SingleAsync(cancellationToken), "The push subscription's.");
        await dbContext.PushNotificationSubscriptions.Where(s => s.DeviceId == deviceId).ExecuteDeleteAsync(cancellationToken);
        //#endif
    }
}
