using Bit.Fabric.Shared.Features.Identity.Dtos;
using Microsoft.AspNetCore.Identity;

namespace Bit.Fabric.Tests.Infrastructure;

/// <summary>
/// A brand-new, confirmed account with a password of its own, for a test that signs a regular user in through the
/// browser in any configuration: the seeded store accounts exist only with multitenant, and the seeded test account is
/// the global admin. A new one per test, so whatever the test leaves on it - a throttle, a lockout - stays with it.
/// </summary>
public sealed record TestUser(Guid Id, string Email, string Password)
{
    /// <summary>
    /// Creates the account the way a visitor's first sign-in does - a code requested for an unknown address, then
    /// confirmed with the code from the captured e-mail - over the api, and gives it <see cref="Password"/>.
    /// </summary>
    public static async Task<TestUser> Create(AppTestServer server, CancellationToken cancellationToken)
    {
        var email = $"{Guid.NewGuid():N}@bitfabric.co";
        var password = $"Pw-{Guid.NewGuid():N}";

        var jsonOptions = server.WebApp.Services.GetRequiredService<JsonSerializerOptions>();

        using var httpClient = server.CreateRawHttpClient();
        httpClient.DefaultRequestHeaders.Add("X-Origin", server.WebAppAddress.ToString());

        // The answer to an unknown address is that its account isn't confirmed yet; the account and its code are what count.
        using (var sendOtp = await httpClient.PostAsJsonAsync("api/v1/Identity/SendOtp",
            new IdentityRequestDto { Email = email }, jsonOptions.GetTypeInfo<IdentityRequestDto>(), cancellationToken))
        {
            if ((int)sendOtp.StatusCode >= 500)
                throw new InvalidOperationException($"Requesting a code for {email} answered {sendOtp.StatusCode}: {await sendOtp.Content.ReadAsStringAsync(cancellationToken)}");
        }

        var confirmation = await server.WaitForCapturedEmail(email, captured => captured.Kind is CapturedEmailKind.EmailToken, cancellationToken);

        using (var confirmEmail = await httpClient.PostAsJsonAsync("api/v1/Identity/ConfirmEmail",
            new ConfirmEmailRequestDto { Email = email, Token = confirmation.Token }, jsonOptions.GetTypeInfo<ConfirmEmailRequestDto>(), cancellationToken))
        {
            if (confirmEmail.IsSuccessStatusCode is false)
                throw new InvalidOperationException($"Confirming {email} answered {confirmEmail.StatusCode}: {await confirmEmail.Content.ReadAsStringAsync(cancellationToken)}");
        }

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<User>>();

        var user = await userManager.FindByEmailAsync(email)
            ?? throw new InvalidOperationException($"{email} was confirmed, yet there is no such user.");

        // The account was created with a random password, as every account a sign-in creates is.
        var result = await userManager.RemovePasswordAsync(user);

        if (result.Succeeded)
        {
            result = await userManager.AddPasswordAsync(user, password);
        }

        if (result.Succeeded is false)
            throw new InvalidOperationException($"Setting {email}'s password failed: {string.Join(", ", result.Errors.Select(error => error.Description))}");

        return new(user.Id, email, password);
    }

    /// <summary>
    /// Signs in on the sign in page's form with <see cref="Email"/> and <see cref="Password"/>, and waits until the app's
    /// home has taken her on to her projects.
    /// </summary>
    public async Task SignIn(IPage page, AppTestServer server)
    {
        await page.GotoAsync(new Uri(server.WebAppAddress, PageUrls.SignIn).ToString(), new() { WaitUntil = WaitUntilState.NetworkIdle });

        // With pre-rendering on, the form is on screen before the app listens to it, and a value typed into it then is lost.
        await page.WaitForBlazorInteractive();

        // The panel enables its send button once its model holds the address, so that button says the app, not just the DOM, has it.
        var emailAccepted = page.GetByRole(AriaRole.Button, new() { Name = AppStrings.SendMagicLinkButtonText });

        await page.GetByPlaceholder(AppStrings.EmailPlaceholder).FillEnsuringStable(Email, until: () => emailAccepted.IsEnabledAsync());
        await page.GetByPlaceholder(AppStrings.PasswordPlaceholder).FillEnsuringStable(Password);

        await page.GetByRole(AriaRole.Button, new() { Name = AppStrings.Continue, Exact = true }).ClickAsync();

        await Assertions.Expect(page).ToHaveURLAsync(new Regex($"^{Regex.Escape(server.WebAppAddress.ToString())}.*{PageUrls.Projects}$"));
    }

    /// <summary><see cref="Create"/>, then <see cref="SignIn"/>.</summary>
    public static async Task<TestUser> CreateAndSignIn(IPage page, AppTestServer server, CancellationToken cancellationToken)
    {
        var user = await Create(server, cancellationToken);

        await user.SignIn(page, server);

        return user;
    }
}
