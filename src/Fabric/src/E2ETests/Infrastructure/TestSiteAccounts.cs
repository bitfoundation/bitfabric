using OtpNet;

namespace Bit.Fabric.E2ETests.Infrastructure;

/// <summary>An account of the Test site the suite signs in with.</summary>
public sealed record TestSiteAccount(string Email, string Password);

/// <summary>
/// The Test site's accounts: the global admin, from this project's user secrets, signed in once per test run before any
/// test uses it, and a member each run signs up itself. A refused password is never tried again, in this run or a later
/// one (<see cref="RefusedSignIns"/>), as every attempt with it brings the live account closer to its lockout: the first
/// test reports why, and every later one is skipped.
/// </summary>
public static class TestSiteAccounts
{
    private static readonly Lazy<Task<TestSiteAccount>> member = new(SignUpMember, LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Lazy<Task<TestSiteAccount>> globalAdminPassword = new(CheckGlobalAdminPassword, LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Lazy<Task<GlobalAdminSession>> globalAdmin = new(ConnectGlobalAdmin, LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly SemaphoreSlim globalAdminGate = new(1, 1);

    private static int reported;

    /// <summary>
    /// A confirmed account without two-factor sign-in, for a test that needs somebody signed in and doesn't care who:
    /// signed up once per run, with the code the deployment mails, and deleted at its end. Tests sign it in side by side,
    /// so each ends only the session it opened.
    /// </summary>
    public static async Task<TestSiteAccount> Member()
    {
        await GlobalAdmin();

        return await member.Value;
    }

    /// <summary>
    /// The global admin's email and password, for a test that only goes as far as its second factor. The password is
    /// checked with the first step alone, which opens no session.
    /// </summary>
    public static Task<TestSiteAccount> GlobalAdminPassword() => Await(globalAdminPassword);

    /// <summary>
    /// The run-long session of the global admin, signed in with its authenticator's code, and its <c>/dev-mcp</c>,
    /// through which a journey reads the codes the deployment mails. A run can outlast the 30 minutes <c>/dev-mcp</c> takes
    /// a session after its last confirmation, so it is confirmed again on the way. Disposed at the end of the run.
    /// </summary>
    public static async Task<GlobalAdminSession> GlobalAdmin()
    {
        await GlobalAdminPassword();

        try
        {
            var session = await globalAdmin.Value;

            await KeepConfirmed(session);

            return session;
        }
        catch (AssertInconclusiveException)
        {
            throw;
        }
        catch (Exception exp)
        {
            throw Report(exp);
        }
    }

    /// <summary>An account of its own for a journey that makes one, on bit Fabric's own domain.</summary>
    public static TestSiteAccount NewAccount() => new($"e2e-{Guid.NewGuid():N}"[..14] + "@bitfabric.co", $"e2e-{Guid.NewGuid():N}");

    /// <summary>
    /// Deletes an account a journey made, through the api the way its owner would: signed in - confirming it first if the
    /// journey stopped before that - and then with the code the app mails before a deletion. One the site no longer has
    /// is left alone, as signing in with its address would make it again.
    /// </summary>
    public static async Task Delete(TestSiteAccount account)
    {
        if (await Exists(account.Email) is false)
            return;

        var mcp = (await GlobalAdmin()).Mcp;

        await using var client = new TestSiteApiClient();

        try
        {
            await client.SignIn(new() { Email = account.Email, Password = account.Password }, CancellationToken.None);
        }
        catch (TestSiteApiException exp) when (exp.Key is nameof(AppStrings.UserIsNotConfirmed))
        {
            // The sign in mails a new code, or none while the last one still holds (See IdentityController.SendConfirmEmailToken).
            var confirmation = await mcp.NewestHangfireJob(account.Email, CancellationToken.None);
            var code = confirmation?.SixDigitInArguments();
            Assert.IsNotNull(code, $"{account.Email}, an account this test made, was never mailed a confirmation code.");
            await client.ConfirmEmail(account.Email, code, CancellationToken.None);
        }

        var mailedBefore = await mcp.HangfireJobIds(account.Email, CancellationToken.None);
        await client.Post("api/v1/User/SendElevatedAccessToken", null, CancellationToken.None);
        var elevatedAccess = await mcp.WaitForHangfireJob(account.Email, mailedBefore, CancellationToken.None);
        await client.EnterElevatedAccess(elevatedAccess.SixDigitInArguments()!, CancellationToken.None);

        using var response = await client.HttpClient.DeleteAsync("api/v1/User/Delete", CancellationToken.None);
        Assert.IsTrue(response.IsSuccessStatusCode, $"{account.Email}, an account this test made, could not be deleted: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }

    /// <summary>
    /// Whether the site has an account for <paramref name="email"/>, read through the global admin's <c>/dev-mcp</c>: a
    /// sign in can't tell, as one with an address the site doesn't know makes an account for it (See IdentityController.SignIn).
    /// </summary>
    public static async Task<bool> Exists(string email)
    {
        var mcp = (await GlobalAdmin()).Mcp;

        var payload = JsonNode.Parse(await mcp.CallText("QueryEntity", new Dictionary<string, object?>
        {
            ["entity"] = "User",
            ["select"] = new[] { "Id" },
            ["filter"] = $"Email == \"{email}\"",
            ["take"] = 1
        }, CancellationToken.None));

        Assert.IsNull(payload?["error"], $"QueryEntity refused to look {email} up: {payload}");

        return payload!["count"]!.GetValue<int>() > 0;
    }

    /// <summary>The run's member goes first: deleting it takes the codes read through the global admin's <c>/dev-mcp</c>.</summary>
    public static async Task DisposeAsync()
    {
        try
        {
            if (member.IsValueCreated && member.Value.IsCompletedSuccessfully)
            {
                await Delete(member.Value.Result);
            }
        }
        finally
        {
            if (globalAdmin.IsValueCreated && globalAdmin.Value.IsCompletedSuccessfully)
            {
                await globalAdmin.Value.Result.DisposeAsync();
            }
        }
    }

    private static async Task<TestSiteAccount> Await(Lazy<Task<TestSiteAccount>> account)
    {
        try
        {
            return await account.Value;
        }
        catch (AssertInconclusiveException)
        {
            throw;
        }
        catch (Exception exp)
        {
            throw Report(exp);
        }
    }

    /// <summary>The first test to meet the failed check fails with its reason; the rest are skipped with it.</summary>
    private static Exception Report(Exception exp)
    {
        var message = $"The Test site refused an account of this project's user secrets, so nothing signs in with it again this run: {exp.Message}";

        return Interlocked.Exchange(ref reported, 1) is 0
            ? new AssertFailedException(message, exp)
            : new AssertInconclusiveException(message, exp);
    }

    /// <summary>
    /// As the sign up page makes one: an address and a password, then the code the site mails, read through the global
    /// admin's <c>/dev-mcp</c>. Not through the sign in page, whose account for a new address keeps no password (See
    /// IdentityController.SetUnconfirmedAccountPassword). Signed in with the password alone at the end, which is what
    /// tests do.
    /// </summary>
    private static async Task<TestSiteAccount> SignUpMember()
    {
        var mcp = (await GlobalAdmin()).Mcp;
        var account = NewAccount();

        try
        {
            await using (var signUp = new TestSiteApiClient())
            {
                var mailedBefore = await mcp.HangfireJobIds(account.Email, CancellationToken.None);

                await signUp.Post("api/v1/Identity/SignUp", new SignUpRequestDto
                {
                    UserName = Guid.NewGuid().ToString(),
                    Email = account.Email,
                    Password = account.Password
                }, CancellationToken.None);

                var confirmation = await mcp.WaitForHangfireJob(account.Email, mailedBefore, CancellationToken.None);
                await signUp.ConfirmEmail(account.Email, confirmation.SixDigitInArguments()!, CancellationToken.None);
            }

            await using var client = new TestSiteApiClient();

            var response = await client.SignIn(new() { Email = account.Email, Password = account.Password }, CancellationToken.None);

            Assert.IsFalse(response.RequiresTwoFactor, $"{account.Email}, just signed up, was asked for a second factor.");

            return account;
        }
        catch
        {
            // Nothing else deletes a member the run never got: DisposeAsync deletes only the one it handed out.
            await Delete(account);
            throw;
        }
    }

    private static async Task<TestSiteAccount> CheckGlobalAdminPassword()
    {
        var email = TestSite.Configuration["TestSite:GlobalAdminEmail"] is { Length: > 0 } configured ? configured
            : throw new InvalidOperationException("'TestSite:GlobalAdminEmail' is not configured (See appsettings.json).");

        var account = new TestSiteAccount(email, Secret($"TestSite:SeededAccounts:{email}"));

        await using var client = new TestSiteApiClient();

        var response = await SignInOnce(client, new() { Email = account.Email, Password = account.Password }, account.Password);

        if (response.RequiresTwoFactor is false)
            throw new InvalidOperationException($"{account.Email} signed in without a second factor, and /dev-mcp answers only a two-factor session of the global admin.");

        return account;
    }

    private static async Task<GlobalAdminSession> ConnectGlobalAdmin()
    {
        var account = await globalAdminPassword.Value;
        var authenticatorKey = Secret("TestSite:GlobalAdminAuthenticatorKey");

        var client = new TestSiteApiClient();
        try
        {
            // A wrong code counts towards the lockout as a wrong password does, so the key is remembered with the password.
            await SignInOnce(client, new()
            {
                Email = account.Email,
                Password = account.Password,
                TwoFactorCode = TwoFactorCode(authenticatorKey)
            }, $"{account.Password}\n{authenticatorKey}");

            var transport = new HttpClientTransport(new HttpClientTransportOptions
            {
                Endpoint = new Uri(TestSite.Api, "dev-mcp"),
                TransportMode = HttpTransportMode.StreamableHttp
            }, client.HttpClient, ownsHttpClient: false);

            var mcp = await McpClient.CreateAsync(transport);

            return new GlobalAdminSession(account, client, mcp);
        }
        catch
        {
            await client.DisposeAsync();
            throw;
        }
    }

    private static async Task KeepConfirmed(GlobalAdminSession session)
    {
        if (IsConfirmed())
            return;

        await globalAdminGate.WaitAsync();
        try
        {
            if (IsConfirmed() is false)
            {
                await session.Client.EnterElevatedAccess(TwoFactorCode(Secret("TestSite:GlobalAdminAuthenticatorKey")), CancellationToken.None);
            }
        }
        finally
        {
            globalAdminGate.Release();
        }

        // Long enough for whatever one test does with /dev-mcp.
        bool IsConfirmed() => IAuthTokenProvider.ParseAccessToken(session.Client.AccessToken, validateExpiry: false).GetElevatedSessionExpiresOn() > DateTimeOffset.UtcNow.AddMinutes(15);
    }

    /// <summary>
    /// Signs in unless the Test site already refused this <paramref name="secret"/> of the account, and remembers it when
    /// it does. A refusal is the api's answer to the credentials, not a network error, an outage or a rate limit, nor a
    /// lockout, which the right password gets too until it ends.
    /// </summary>
    private static async Task<SignInResponseDto> SignInOnce(TestSiteApiClient client, SignInRequestDto request, string secret)
    {
        if (RefusedSignIns.OnThisMachine.Find(TestSite.Api, request.Email!, secret) is { } refusal)
            throw new AssertInconclusiveException(refusal);

        try
        {
            return await client.SignIn(request, CancellationToken.None);
        }
        catch (TestSiteApiException exp) when (exp.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden
                                               && exp.Key is not nameof(AppStrings.UserLockedOut))
        {
            RefusedSignIns.OnThisMachine.Remember(TestSite.Api, request.Email!, secret, $"{(int)exp.StatusCode} {exp.Key}");
            throw;
        }
    }

    /// <summary>
    /// The code the global admin's authenticator shows now. The key is taken the way the app's two-factor settings
    /// show it - in space separated groups - since that is where it gets copied from.
    /// </summary>
    public static string TwoFactorCode(string authenticatorKey)
        => new Totp(Base32Encoding.ToBytes(string.Concat(authenticatorKey.Where(character => char.IsWhiteSpace(character) is false)))).ComputeTotp();

    private static string Secret(string key)
    {
        if (TestSite.Configuration[key] is { Length: > 0 } value)
            return value;

        throw new AssertInconclusiveException($"'{key}' is not in this project's user secrets (bit-fabric-test-site), and this test needs it.");
    }
}

/// <summary>The global admin's session and the <c>/dev-mcp</c> it opened.</summary>
public sealed class GlobalAdminSession(TestSiteAccount account, TestSiteApiClient client, McpClient mcp) : IAsyncDisposable
{
    public TestSiteAccount Account { get; } = account;

    public TestSiteApiClient Client { get; } = client;

    public McpClient Mcp { get; } = mcp;

    /// <summary>MCP first: closing its session is a request that still needs the admin's.</summary>
    public async ValueTask DisposeAsync()
    {
        await Mcp.DisposeAsync();
        await Client.DisposeAsync();
    }
}
