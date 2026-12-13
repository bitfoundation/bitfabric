using OtpNet;

namespace Bit.Fabric.E2ETests.Infrastructure;

/// <summary>An account of the Test site the suite signs in with.</summary>
public sealed record TestSiteAccount(string Email, string Password);

/// <summary>
/// The Test site's accounts, from this project's user secrets, each signed in once per test run before any test uses
/// it. A refused password is never tried again, in this run or a later one (<see cref="RefusedSignIns"/>), as every
/// attempt with it brings the live account closer to its lockout: the first test reports why, and every later one is
/// skipped.
/// </summary>
public static class TestSiteAccounts
{
    private static readonly Lazy<Task<TestSiteAccount>> member = new(CheckMember, LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Lazy<Task<TestSiteAccount>> globalAdminPassword = new(CheckGlobalAdminPassword, LazyThreadSafetyMode.ExecutionAndPublication);
    private static readonly Lazy<Task<GlobalAdminSession>> globalAdmin = new(ConnectGlobalAdmin, LazyThreadSafetyMode.ExecutionAndPublication);

    private static int reported;

    /// <summary>
    /// A confirmed account without two-factor sign-in (user secrets <c>TestSite:Email</c> and <c>TestSite:Password</c>),
    /// for a test that needs somebody signed in and doesn't care who. Tests sign it in side by side, so each ends only
    /// the session it opened.
    /// </summary>
    public static Task<TestSiteAccount> Member() => Await(member);

    /// <summary>
    /// The global admin's email and password, for a test that only goes as far as its second factor. The password is
    /// checked with the first step alone, which opens no session.
    /// </summary>
    public static Task<TestSiteAccount> GlobalAdminPassword() => Await(globalAdminPassword);

    /// <summary>
    /// The run-long session of the global admin, signed in with its authenticator's code, and its <c>/dev-mcp</c>,
    /// through which a journey reads the codes the deployment mails. Disposed at the end of the run.
    /// </summary>
    public static async Task<GlobalAdminSession> GlobalAdmin()
    {
        await GlobalAdminPassword();

        try
        {
            return await globalAdmin.Value;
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
    /// journey stopped before that - and then with the code the app mails before a deletion. One already deleted is left.
    /// </summary>
    public static async Task Delete(TestSiteAccount account)
    {
        var mcp = (await GlobalAdmin()).Mcp;

        await using var client = new TestSiteApiClient();

        var mailedBefore = await mcp.HangfireJobIds(account.Email, CancellationToken.None);

        try
        {
            await client.SignIn(new() { Email = account.Email, Password = account.Password }, CancellationToken.None);
        }
        catch (TestSiteApiException exp) when (exp.Key is nameof(AppStrings.UserIsNotConfirmed))
        {
            var confirmation = await mcp.WaitForHangfireJob(account.Email, mailedBefore, CancellationToken.None);
            await client.ConfirmEmail(account.Email, confirmation.SixDigitInArguments()!, CancellationToken.None);
        }
        catch (TestSiteApiException)
        {
            return;
        }

        mailedBefore = await mcp.HangfireJobIds(account.Email, CancellationToken.None);
        await client.Post("api/v1/User/SendElevatedAccessToken", null, CancellationToken.None);
        var elevatedAccess = await mcp.WaitForHangfireJob(account.Email, mailedBefore, CancellationToken.None);
        await client.EnterElevatedAccess(elevatedAccess.SixDigitInArguments()!, CancellationToken.None);

        using var response = await client.HttpClient.DeleteAsync("api/v1/User/Delete", CancellationToken.None);
        Assert.IsTrue(response.IsSuccessStatusCode, $"{account.Email}, an account this test made, could not be deleted: {(int)response.StatusCode} {await response.Content.ReadAsStringAsync()}");
    }

    public static async Task DisposeAsync()
    {
        if (globalAdmin.IsValueCreated && globalAdmin.Value.IsCompletedSuccessfully)
        {
            await globalAdmin.Value.Result.DisposeAsync();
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

    private static async Task<TestSiteAccount> CheckMember()
    {
        var account = new TestSiteAccount(Secret("TestSite:Email"), Secret("TestSite:Password"));

        await using var client = new TestSiteApiClient();

        var response = await SignInOnce(client, new() { Email = account.Email, Password = account.Password }, account.Password);

        if (response.RequiresTwoFactor)
            throw new InvalidOperationException($"{account.Email} has two-factor sign-in on, and the member must sign in with its password alone.");

        return account;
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

    /// <summary>
    /// Signs in unless the Test site already refused this <paramref name="secret"/> of the account, and remembers it when
    /// it does. A refusal is the api's answer to the credentials, not a network error, an outage or a rate limit.
    /// </summary>
    private static async Task<SignInResponseDto> SignInOnce(TestSiteApiClient client, SignInRequestDto request, string secret)
    {
        if (RefusedSignIns.OnThisMachine.Find(TestSite.Api, request.Email!, secret) is { } refusal)
            throw new AssertInconclusiveException(refusal);

        try
        {
            return await client.SignIn(request, CancellationToken.None);
        }
        catch (TestSiteApiException exp) when (exp.StatusCode is HttpStatusCode.BadRequest or HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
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
