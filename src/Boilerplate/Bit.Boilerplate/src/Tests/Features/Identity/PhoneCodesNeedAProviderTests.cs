//+:cnd:noEmit
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Options;
//#if (multitenant == true)
using Boilerplate.Shared.Features.Tenants;
//#endif
using Boilerplate.Server.Api;
using Boilerplate.Server.Api.Infrastructure.Services;
using Boilerplate.Tests.Infrastructure.Services;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// An app nobody gave an SMS provider, WhatsApp or Telegram says that it can't text a code, rather than wait for one it
/// never sent. An email goes on working, and so does the phone number once one of them is set up.
/// </summary>
[TestClass]
public class PhoneCodesNeedAProviderTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task PhoneCodesNeedAProvider()
    {
        var cancellationToken = TestContext.CancellationToken;

        // Development writes the code to its log, so only a published app has nothing to send it with.
        var published = A.Fake<IHostEnvironment>();
        A.CallTo(() => published.EnvironmentName).Returns(Environments.Production);

        await using var server = new AppTestServer();
        await server.Build(
            configureTestServices: services => services.Replace(ServiceDescriptor.Scoped<PhoneService>(sp => ActivatorUtilities.CreateInstance<TestPhoneService>(sp, published))),
            configureTestConfiguration: configuration =>
            {
                foreach (var key in new[] { "Sms:Providers:Twilio:AccountSid", "WhatsApp:AccessToken", "Telegram:AccessToken" })
                {
                    configuration[key] = ""; // Whatever the machine's own settings hold.
                }
            }).Start(cancellationToken);

        await using var client = server.CreateAppClient();
        var userController = client.GetController<IUserController>();
        var identityController = client.GetController<IIdentityController>();

        var number = $"+1202555{Random.Shared.Next(1000, 10000)}";

        var (email, _) = await TestAccountUtils.CreateAndSignIn(client, cancellationToken);
        await TestAccountUtils.Elevate(client, email, cancellationToken);

        foreach (var ask in new Func<Task>[]
        {
            () => identityController.SignUp(new() { UserName = $"u{Guid.NewGuid():N}", PhoneNumber = number, Password = TestAccountUtils.Password }, cancellationToken),
            () => identityController.SendOtp(new() { PhoneNumber = number }, null, cancellationToken),
            () => identityController.SignIn(new() { PhoneNumber = number, Password = TestAccountUtils.Password }, cancellationToken),
            () => identityController.SendConfirmPhoneToken(new() { PhoneNumber = number }, cancellationToken),
            () => identityController.SendResetPasswordToken(new() { PhoneNumber = number }, cancellationToken),
            () => userController.SendChangePhoneNumberToken(new() { PhoneNumber = number }, cancellationToken)
        })
        {
            var refusal = await Assert.ThrowsExactlyAsync<BadRequestException>(ask);
            Assert.AreEqual(nameof(AppStrings.PhoneCodesNotSetUp), refusal.Key);
        }

        // Telegram alone is enough: the page offers it for the same code.
        server.ApiApp.Services.GetRequiredService<IOptionsMonitor<ServerApiSettings>>().CurrentValue.Telegram = new() { AccessToken = "token" };

        await userController.SendChangePhoneNumberToken(new() { PhoneNumber = number }, cancellationToken);
        await server.WaitForCapturedSms(number, cancellationToken);
        //#if (multitenant == true)

        // An invitation is no code, so it needs the SMS provider.
        var tenantController = client.GetController<ITenantController>();
        var tenant = await tenantController.Create(new() { Name = $"t{Guid.NewGuid():N}" }, cancellationToken);
        Assert.IsTrue(await client.AuthManager.SwitchTenant(tenant.Id, cancellationToken));

        var invitationRefusal = await Assert.ThrowsExactlyAsync<BadRequestException>(() => tenantController.InviteUser(new() { PhoneNumber = $"+1202555{Random.Shared.Next(1000, 10000)}" }, cancellationToken));
        Assert.AreEqual(nameof(AppStrings.PhoneCodesNotSetUp), invitationRefusal.Key);
        //#endif
    }
}
