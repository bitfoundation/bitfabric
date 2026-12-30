using Bunit;
using Bit.BlazorUI;
using System.Text.Json;
using System.Buffers.Text;
using Boilerplate.Shared.Features.Identity.Dtos;
using Boilerplate.Tests.Features.Diagnostics;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// The app's client services rendered in memory, with fakes of the api's user and identity controllers and the tokens of a
/// session that has just confirmed it's them.
/// </summary>
internal sealed class SignedInBunitContext : IAsyncDisposable
{
    public const int MaxPrivilegedSessions = 3;

    private readonly BunitContext ctx;

    private SignedInBunitContext()
    {
        ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services => services.AddScoped(_ => UserController).AddScoped(_ => IdentityController));
        ctx.Services.GetRequiredService<PubSubService>().Subscribe(ClientAppMessages.SHOW_SNACK, async snack => Snacks.Add(((ValueTuple<string, string, BitColor>)snack!).Item3));
    }

    public IUserController UserController { get; } = A.Fake<IUserController>();

    public IIdentityController IdentityController { get; } = A.Fake<IIdentityController>();

    public IStorageService Storage => ctx.Services.GetRequiredService<IStorageService>();

    /// <summary>The colors of the passing messages the person was shown.</summary>
    public List<BitColor> Snacks { get; } = [];

    public BunitJSInterop JSInterop => ctx.JSInterop;

    public static async Task<SignedInBunitContext> Create(Guid sessionId, int maxPrivilegedSessions = MaxPrivilegedSessions)
    {
        var signedIn = new SignedInBunitContext();

        var token = Token(sessionId, maxPrivilegedSessions);
        A.CallTo(() => signedIn.IdentityController.Refresh(A<RefreshTokenRequestDto>._, A<CancellationToken>._)).Returns(new TokenResponseDto { AccessToken = token, RefreshToken = token });
        await signedIn.Storage.SetItem("access_token", token);
        await signedIn.Storage.SetItem("refresh_token", token);

        return signedIn;
    }

    public IRenderedComponent<TComponent> Render<TComponent>(Action<ComponentParameterCollectionBuilder<TComponent>> parameters) where TComponent : IComponent => ctx.Render(parameters);

    public ValueTask DisposeAsync() => ctx.DisposeAsync();

    /// <summary>What the client reads of a token, which it does without checking its signature.</summary>
    private static string Token(Guid sessionId, int maxPrivilegedSessions)
    {
        var expiresOn = DateTimeOffset.UtcNow.AddMinutes(5).ToUnixTimeSeconds();

        var payload = JsonSerializer.SerializeToUtf8Bytes(new Dictionary<string, object>
        {
            ["exp"] = expiresOn,
            ["nameid"] = Guid.NewGuid(),
            [AppClaimTypes.SESSION_ID] = sessionId,
            [AppClaimTypes.ELEVATED_SESSION] = expiresOn,
            [AppClaimTypes.MAX_PRIVILEGED_SESSIONS] = maxPrivilegedSessions
        });

        return $"e30.{Base64Url.EncodeToString(payload)}.e30";
    }
}
