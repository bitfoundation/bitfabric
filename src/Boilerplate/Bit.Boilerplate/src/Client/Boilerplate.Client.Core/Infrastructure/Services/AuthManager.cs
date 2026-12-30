//+:cnd:noEmit
//#if (signalR == true)
using Boilerplate.Client.Core.Components.Layout.AiChat;
//#endif

namespace Boilerplate.Client.Core.Infrastructure.Services;

public partial class AuthManager : AuthenticationStateProvider, IAsyncDisposable
{
    private Action? unsubscribe;
    private Action? unsubscribeLocalStorageChanged;

    [AutoInject] private PubSubService pubSubService = default!;
    [AutoInject] private IStorageService storageService = default!;
    [AutoInject] private IUserController userController = default!;
    [AutoInject] private ILogger<AuthManager> authLogger = default!;
    [AutoInject] private IAuthTokenProvider tokenProvider = default!;
    [AutoInject] private ClientExceptionHandlerBase exceptionHandler = default!;
    [AutoInject] private IStringLocalizer<AppStrings> localizer = default!;
    [AutoInject] private IIdentityController identityController = default!;
    [AutoInject] private IAuthorizationService authorizationService = default!;
    [AutoInject] private ElevatedAccessService elevatedAccessService = default!;
    [AutoInject] private AccountPinCipher pinCipher = default!;
    //#if (signalR == true)
    [AutoInject] private IndexedDb indexedDb = default!;
    //#endif

    public void OnInit()
    {
        // Example for method call after object instantiation with dependency injection.

        unsubscribeLocalStorageChanged = pubSubService.Subscribe(ClientAppMessages.LOCAL_STORAGE_CHANGED, async payload =>
        {
            if (payload is string key && IAuthTokenProvider.IsTokenStorageKey(key) is false)
                return;

            await NotifyActiveAccountChanged(softRestartOnSwitch: true);
        });

        //#if (signalR == true)
        unsubscribe = pubSubService.Subscribe(SharedAppMessages.SESSION_REVOKED, async payload =>
        {
            var revokedUserSessionId = payload switch
            {
                Guid id => id,
                JsonElement { ValueKind: JsonValueKind.String } json when json.TryGetGuid(out var id) => id,
                _ => (Guid?)null
            };

            if (revokedUserSessionId is null || GetSessionId(await tokenProvider.GetAccessToken()) != revokedUserSessionId)
                return;

            // The server's refusal says why the session ended, and signs out.
            await RefreshToken(requestedBy: SharedAppMessages.SESSION_REVOKED, ignoreTransientException: true);

            if (GetSessionId(await tokenProvider.GetAccessToken()) == revokedUserSessionId)
            {
                await SignOut(default);
            }
        });
        //#endif
    }

    /// <summary>
    /// Sign in and return whether the user requires two-factor authentication.
    /// </summary>
    /// <returns>true if the user requires two-factor authentication; otherwise, false.</returns>
    public async Task<bool> SignIn(SignInRequestDto request, CancellationToken cancellationToken)
    {
        var response = await identityController.SignIn(request, cancellationToken);

        if (response.RequiresTwoFactor) return true;

        await CompleteSignIn(response!, request.RememberMe);

        return false;
    }

    public async Task CompleteSignIn(TokenResponseDto response, bool rememberMe)
    {
        if (string.IsNullOrWhiteSpace(response.AccessToken))
            return;

        var newUserId = GetUserId(response.AccessToken);

        if (newUserId is not null && await TakeUserSession(newUserId.Value) is { } earlierSignIn)
        {
            await RevokeQuietly(earlierSignIn.RefreshToken);
        }

        var currentUser = (await GetAuthenticationStateAsync()).User;

        if (currentUser.IsAuthenticated() && GetUserId(currentUser) == newUserId)
        {
            try
            {
                await SignOut(activateNextAccount: false, default);
            }
            catch (Exception exp)
            {
                authLogger.LogWarning(exp, "Failed to sign out the previous session before signing in.");
            }
        }

        if (GetUserId(await storageService.GetItem("access_token")) is Guid activeUserId && activeUserId != newUserId)
        {
            await KeepActiveUserSession();
        }

        await storageService.RemoveItem("pin_lock");

        await StoreTokens(response, rememberMe);
    }

    public async Task StoreTokens(TokenResponseDto response, bool? rememberMe = null, bool softRestartOnSwitch = false)
    {
        // Without an access token the sign-in isn't complete: it waits for the second factor.
        if (string.IsNullOrWhiteSpace(response.AccessToken))
            return;

        // A token's times are the server's, and a device's clock can be hours off.
        if (AppPlatform.IsBlazorHybridOrBrowser && GetTime(response.AccessToken, "iat") is DateTimeOffset serverTime)
        {
            var difference = serverTime - TimeProviderExtensions.Instance.GetUtcNow();
            TimeProviderExtensions.ServerTimeDifference = difference.Duration() > TimeSpan.FromMinutes(1) ? difference : default;
        }

        rememberMe ??= await storageService.IsPersistent("refresh_token");

        await WriteActiveTokens(response.AccessToken, response.RefreshToken, rememberMe is true);

        await NotifyActiveAccountChanged(softRestartOnSwitch);
    }

    /// <summary>The sign-in page's choice, kept on the device so the link it emails, which opens a page of its own, follows it too.</summary>
    public async Task<bool> GetRememberMe() => await storageService.GetItem("remember_me") is not "false";

    public async Task SetRememberMe(bool rememberMe) => await storageService.SetItem("remember_me", rememberMe ? null : "false");

    public Task SignOut(CancellationToken cancellationToken) => SignOut(activateNextAccount: true, cancellationToken);

    private async Task SignOut(bool activateNextAccount, CancellationToken cancellationToken)
    {
        var sessionId = GetSessionId(await tokenProvider.GetAccessToken());

        try
        {
            await userController.SignOut(cancellationToken);
        }
        catch (Exception exp) when (exp is TransientException or UnauthorizedException or ResourceNotFoundException or ClientNotSupportedException)
        {
            // If the client's access token is expired, the client would attempt to refresh it,
            // but if the client is offline or outdated, the refresh token request will fail.
            // These exceptions are intentionally ignored in these cases.
        }
        finally
        {
            if (GetSessionId(await tokenProvider.GetAccessToken()) == sessionId)
            {
                await ClearTokens(activateNextAccount);
            }
        }
    }

    /// <summary>
    /// To prevent multiple simultaneous refresh token requests.
    /// </summary>
    private SemaphoreSlim semaphore = new(1, 1);
    private TaskCompletionSource<string?>? accessTokenTsc = null;

    /// <summary>
    /// Gets a new access token from the server, and is the way the app performs <b>anything that changes the user's
    /// claims without signing in again</b> - not only renewing an expired token:
    /// <list type="bullet">
    /// <item>a plain renewal, when the current access token is expired or about to be (See AuthDelegatingHandler).</item>
    /// <item>raising the session to an <b>elevated (privileged)</b> one, by passing the token the user received by
    /// e-mail / sms, or a WebAuthn assertion in its place (See <see cref="TryEnterElevatedAccessMode"/>).</item>
    /// <item><b>switching the active tenant</b>, by passing the id of the tenant to enter (See SwitchTenant).</item>
    /// </list>
    /// They all go through this one method because the server answers all of them from the same endpoint: it validates
    /// the refresh token, applies whatever the request asked for, and returns a new access token carrying the resulting
    /// claims - which is also why the returned token, not the boolean the caller gets back, is the source of truth for
    /// what actually happened. Anything added later that changes the claims of a signed-in user belongs here too.
    /// <para>
    /// Concurrent callers are de-duplicated: while a plain refresh is in flight, another plain refresh joins it instead
    /// of issuing a second request. A call that carries arguments of its own never joins one, because it would
    /// otherwise be handed an answer to somebody else's question - reporting success while its arguments were silently
    /// dropped.
    /// </para>
    /// </summary>
    /// <param name="requestedBy">Free text, for logs and error reports only. It has no effect on the request.</param>
    /// <param name="webAuthnClientResponse">A passkey assertion offered in place of <paramref name="elevatedAccessToken"/>.</param>
    public Task<string?> RefreshToken(string requestedBy, string? elevatedAccessToken = null, bool ignoreTransientException = false
        , JsonElement? webAuthnClientResponse = null
        //#if (multitenant == true)
        , Guid? requestedTenantId = null // The id of the tenant the user is trying to switch into.
                                         //#endif
        )
    {
        // Only an argument-less refresh may be de-duplicated. A caller asking for something SPECIFIC - a tenant to
        // switch into, or an elevated access token - must get its own request, otherwise its arguments are silently
        // dropped and it is handed the result of somebody else's plain refresh (and told it succeeded).
        var hasRequestOfItsOwn = elevatedAccessToken is not null
            || webAuthnClientResponse is not null
            //#if (multitenant == true)
            || requestedTenantId is not null
            //#endif
            ;

        if (hasRequestOfItsOwn is false && accessTokenTsc is not null)
            return accessTokenTsc.Task;

        // RunContinuationsAsynchronously is load bearing: without it SetResult below resumes the awaiting caller
        // synchronously, in the middle of this method, so the `finally` that clears the field has not run yet - and a
        // caller that awaits one refresh and immediately starts another finds a non-null, already-completed field.
        var tsc = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);

        if (hasRequestOfItsOwn is false)
        {
            accessTokenTsc = tsc;
        }

        _ = RefreshTokenImplementation(tsc);

        return tsc.Task;

        async Task RefreshTokenImplementation(TaskCompletionSource<string?> currentTsc)
        {
            try
            {
                await semaphore.WaitAsync();
                authLogger.LogInformation("Refreshing access token requested by {RequestedBy}", requestedBy);
                string? refreshToken = await storageService.GetItem("refresh_token");
                try
                {
                    if (string.IsNullOrWhiteSpace(refreshToken))
                        throw new UnauthorizedException(localizer[nameof(AppStrings.YouNeedToSignIn)]);

                    RefreshTokenRequestDto request = new()
                    {
                        RefreshToken = refreshToken,
                        ElevatedAccessToken = elevatedAccessToken,
                        WebAuthnClientResponse = webAuthnClientResponse,
                        //#if (multitenant == true)
                        RequestedTenantId = requestedTenantId,
                        //#endif
                    };

                    TokenResponseDto refreshTokenResponse;
                    try
                    {
                        refreshTokenResponse = await identityController.Refresh(request, default);
                    }
                    catch (TransientException) when (hasRequestOfItsOwn is false)
                    {
                        // The server may have done it and only its answer got lost: for ten seconds it takes the same token again.
                        await Task.Delay(TimeSpan.FromSeconds(2));
                        refreshTokenResponse = await identityController.Refresh(request, default);
                    }

                    // A sign-out or another sign-in happened meanwhile: storing this answer would bring the old session back.
                    if (await StoreRefreshedTokens(refreshToken, refreshTokenResponse) is false)
                    {
                        currentTsc.TrySetResult(null);
                        return;
                    }

                    currentTsc.TrySetResult(refreshTokenResponse.AccessToken!);
                }
                catch (Exception exp)
                {
                    if (exp is not TransientException || ignoreTransientException is false)
                    {
                        // A wrong code is said under its field (See ElevatedAccessForm).
                        var isWrongCode = elevatedAccessToken is not null && exp is BadRequestException { Key: nameof(AppStrings.InvalidToken) };

                        exceptionHandler.Handle(exp, parameters: new()
                        {
                            { "AdditionalData", "Refreshing access token failed." },
                            { "RefreshTokenRequestedBy", requestedBy }
                        }, displayKind: isWrongCode ? ExceptionDisplayKind.None : ExceptionDisplayKind.NonInterrupting);
                    }

                    if (exp is UnauthorizedException && await storageService.GetItem("refresh_token") == refreshToken) // refresh token is also invalid
                    {
                        // Without a token there was nothing to renew, such as just after a lock, which leaves the other accounts closed.
                        await ClearTokens(activateNextAccount: string.IsNullOrWhiteSpace(refreshToken) is false, endedBy: exp);
                    }
                    else if (exp is UnauthorizedException)
                    {
                        await ForgetUserSession(refreshToken);
                    }

                    currentTsc.TrySetResult(null);
                }
            }
            finally
            {
                // Only if this call is still the one the field points at - a request with arguments of its own never
                // owned the field, and must not clear a plain refresh that started in the meantime.
                if (ReferenceEquals(accessTokenTsc, currentTsc))
                {
                    accessTokenTsc = null;
                }

                currentTsc.TrySetResult(null);

                semaphore.Release();
            }
        }
    }

    /// <summary>
    /// Handles the process of determining the user's authentication state based on the availability of access and refresh tokens.
    ///
    /// - If no access / refresh token exists, an anonymous user object is returned to Blazor.
    /// - If an access token exists, a ClaimsPrincipal is created from it regardless of its expiration status. This ensures:
    ///   - Users can access anonymous-allowed pages without unnecessary delays caused by token refresh attempts **during app startup**.
    ///   - For protected pages, it is typical for these pages to make HTTP requests to secured APIs. In such cases, the `<see cref="AuthDelegatingHandler"/>`
    ///     validates the access token and refreshes it if necessary, keeping Blazor updated with the latest authentication state.
    /// </summary>
    public override async Task<AuthenticationState> GetAuthenticationStateAsync()
    {
        try
        {
            var accessToken = await tokenProvider.GetAccessToken();

            var user = IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false);

            if (isNotifiedUserKnown is false)
            {
                isNotifiedUserKnown = true;
                notifiedUserId = GetUserId(user);
                //#if (multitenant == true)
                notifiedTenantId = user.GetTenantId();
                //#endif
            }

            return new AuthenticationState(user);
        }
        catch (Exception exp)
        {
            exceptionHandler.Handle(exp); // Do not throw exceptions in GetAuthenticationStateAsync. This will fault CascadingAuthenticationState's state unless NotifyAuthenticationStateChanged is called again.
            return new AuthenticationState(IAuthTokenProvider.Anonymous());
        }
    }

    /// <summary>
    /// Makes sure the session satisfies <see cref="AuthPolicies.ELEVATED_ACCESS"/>, collecting the proof through
    /// <see cref="ElevatedAccessService"/> if it doesn't. An already elevated session passes silently.
    /// Call it before every request that needs the policy, a read included: a page stays open after the elevation ends.
    /// </summary>
    public async Task<bool> TryEnterElevatedAccessMode(CancellationToken cancellationToken, bool restoreFocus = true)
    {
        // The elevation outlives the access token that names its deadline, and the request renews an expired token itself.
        var user = IAuthTokenProvider.ParseAccessToken(await tokenProvider.GetAccessToken(), validateExpiry: false);

        if (await authorizationService.IsAuthorized(user, AuthPolicies.ELEVATED_ACCESS))
            return true;

        return await elevatedAccessService.Show(cancellationToken, restoreFocus);
    }

    //#if (multitenant == true)
    /// <summary>
    /// Switches the user into the given tenant by refreshing the access token (See RefreshTokenRequestDto.TenantId).
    /// Passing the id of a tenant that the user doesn't have access to (or is not active) is refused, and the user stays in the current one.
    /// </summary>
    public async Task<bool> SwitchTenant(Guid tenantId, CancellationToken cancellationToken)
    {
        var accessToken = await RefreshToken(requestedBy: "SwitchTenant", requestedTenantId: tenantId);

        return string.IsNullOrWhiteSpace(accessToken) is false;
    }
    //#endif

    /// <param name="minimumLifetime">How much longer the token has to be valid: one that expires sooner is renewed first.</param>
    public async Task<string?> GetFreshAccessToken(string requestedBy, bool ignoreTransientException = false, TimeSpan minimumLifetime = default)
    {
        var accessToken = await tokenProvider.GetAccessToken();

        if (string.IsNullOrWhiteSpace(accessToken))
            return null;

        if (IsValidFor(minimumLifetime)) return accessToken;

        if (await RefreshToken(requestedBy, ignoreTransientException: ignoreTransientException) is { } renewedAccessToken)
            return renewedAccessToken;

        // The renewal failed, such as while offline: the current token still works until it expires.
        return IsValidFor(TimeSpan.Zero) && await IsCurrentSession(accessToken) ? accessToken : null;

        bool IsValidFor(TimeSpan lifetime) => IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: true, lifetime).IsAuthenticated();
    }

    /// <param name="endedBy">The server's refusal when nobody signed out: the account that takes over is then named.</param>
    private async Task ClearTokens(bool activateNextAccount = true, Exception? endedBy = null)
    {
        var nextUserSession = activateNextAccount ? (await GetOtherUserSessions()).FirstOrDefault(userSession => userSession.HasPin is false) : null;

        string? notice = null;
        if (nextUserSession is not null && endedBy is not null)
        {
            notice = localizer[nameof(AppStrings.AnotherAccountTookOver), (await GetActiveAccount())?.DisplayName!, nextUserSession.DisplayName!];

            // Any other reason, such as a disabled account, is worth reading too.
            if (endedBy is not KnownException { Key: nameof(AppStrings.SessionNoLongerValidMessage) })
            {
                notice = $"{endedBy.Message} {notice}";
            }
        }

        await storageService.RemoveItem("pin_lock");

        if (nextUserSession is null)
        {
            await storageService.RemoveItem("refresh_token");
            await storageService.RemoveItem("access_token");
        }
        else
        {
            var (_, persistent) = await FindUserSession(nextUserSession.UserId);

            await RemoveUserSession(nextUserSession.UserId);

            await WriteActiveTokens(nextUserSession.AccessToken, nextUserSession.RefreshToken, persistent);

            activeAccountProfile = nextUserSession;
        }

        //#if (signalR == true)
        await EraseAiChatConversation();
        //#endif

        await NotifyActiveAccountChanged(softRestartOnSwitch: nextUserSession is not null, notice);

        // Until the cookie ends, a reload is pre-rendered for whoever just left (See UserController.UpdateSession).
        if (nextUserSession is null && AppPlatform.IsBrowser && AppPlatform.IsWasmStandalone is false)
        {
            try
            {
                await userController.DeleteAccessTokenCookie(default);
            }
            catch (Exception exp)
            {
                authLogger.LogWarning(exp, "Failed to delete the access token cookie.");
            }
        }
    }

    //#if (signalR == true)
    /// <summary>The conversation the AI chat keeps on this device goes with the account that wrote it, even when the chat isn't open.</summary>
    private async Task EraseAiChatConversation()
    {
        try
        {
            if (await indexedDb.IsSupported())
            {
                await indexedDb.DeleteDatabase(AppAiChat.HistoryDatabase);
            }
        }
        catch (Exception exp)
        {
            exceptionHandler.Handle(exp, displayKind: ExceptionDisplayKind.None); // Signing out goes on
        }
    }
    //#endif

    private async Task<bool> IsCurrentSession(string? accessToken)
    {
        var currentSessionId = GetSessionId(await tokenProvider.GetAccessToken());

        return currentSessionId is not null && currentSessionId == GetSessionId(accessToken);
    }

    private static Guid? GetSessionId(string? accessToken)
    {
        return Guid.TryParse(IAuthTokenProvider.ParseAccessToken(accessToken, validateExpiry: false).FindFirst(AppClaimTypes.SESSION_ID)?.Value, out var sessionId) ? sessionId : null;
    }

    private async Task WriteActiveTokens(string? accessToken, string? refreshToken, bool persistent)
    {
        await storageService.SetItem("refresh_token", refreshToken, persistent);
        await storageService.SetItem("access_token", accessToken, persistent);
    }

    public async ValueTask DisposeAsync()
    {
        semaphore.Dispose();
        unsubscribe?.Invoke();
        unsubscribeLocalStorageChanged?.Invoke();
    }
}
