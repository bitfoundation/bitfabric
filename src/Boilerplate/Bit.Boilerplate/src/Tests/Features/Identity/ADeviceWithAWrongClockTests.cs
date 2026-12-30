using Microsoft.AspNetCore.Authorization;
using Microsoft.JSInterop;
using Boilerplate.Shared.Features.Identity.Dtos;

namespace Boilerplate.Tests.Features.Identity;

/// <summary>
/// A device whose clock is wrong, such as one whose owner set the hour instead of the time zone, uses the app like any other:
/// its tokens last as long as the server says, and the accounts it keeps stay.
/// <c>DoNotParallelize</c>: the clock and the platform are the whole process's.
/// </summary>
[TestClass, DoNotParallelize]
public class ADeviceWithAWrongClockTests
{
    private int renewals;

    public TestContext TestContext { get; set; } = default!;

    [TestCleanup]
    public void PutTheClockRight()
    {
        AppPlatform.IsBlazorHybrid = false;
        TimeProviderExtensions.Instance = TimeProvider.System;
        TimeProviderExtensions.ServerTimeDifference = default;
    }

    /// <summary>With a clock ahead, each new five-minute token would look over already.</summary>
    [TestMethod]
    [DataRow(6)]
    [DataRow(61)]
    [DataRow(-61)]
    public async Task TenCalls_Should_RenewTheTokenOnceAtMost(int minutesAhead)
    {
        await using var server = await StartServer();
        await using var device = server.CreateAppClient();
        SetTheClock(TimeSpan.FromMinutes(minutesAhead));

        await TestAccountUtils.CreateAndSignIn(device, TestContext.CancellationToken);
        renewals = 0;

        for (var call = 0; call < 10; call++)
        {
            await device.GetController<IUserController>().GetCurrentUser(TestContext.CancellationToken);
        }

        Assert.IsLessThanOrEqualTo(1, renewals);
    }

    [TestMethod]
    public async Task AVerifiedSession_Should_StayVerified()
    {
        await using var server = await StartServer();
        await using var device = server.CreateAppClient();
        SetTheClock(TimeSpan.FromMinutes(40));

        var (email, _) = await TestAccountUtils.CreateAndSignIn(device, TestContext.CancellationToken);
        await TestAccountUtils.Elevate(device, email, TestContext.CancellationToken);

        var user = (await device.AuthManager.GetAuthenticationStateAsync()).User;
        Assert.IsTrue(await device.Services.GetRequiredService<IAuthorizationService>().IsAuthorized(user, AuthPolicies.ELEVATED_ACCESS), "The app would ask for a code again right after one was accepted.");
    }

    /// <summary>The date is wrong for a moment, such as after an empty battery, and then right again.</summary>
    [TestMethod]
    public async Task ADateThatIsWrongForAMoment_Should_KeepTheOtherAccounts()
    {
        await using var server = await StartServer();
        await using var device = server.CreateAppClient();

        var (_, keptUserId) = await TestAccountUtils.CreateAndSignIn(device, TestContext.CancellationToken);
        await TestAccountUtils.CreateAndAddAccount(device, TestContext.CancellationToken);

        SetTheClock(TimeSpan.FromDays(30));
        Assert.IsEmpty(await device.AuthManager.GetOtherUserSessions());

        SetTheClock(TimeSpan.Zero);
        Assert.AreEqual(keptUserId, (await device.AuthManager.GetOtherUserSessions()).Single().UserId);
    }

    private async Task<AppTestServer> StartServer()
    {
        var server = new AppTestServer();

        await server.Build(configureTestWebAppServices: services =>
        {
            services.Replace(ServiceDescriptor.Scoped(_ => A.Fake<IJSRuntime>()));

            var original = services.Single(service => service.ServiceType == typeof(IIdentityController));
            services.Replace(ServiceDescriptor.Transient(sp =>
            {
                var real = (IIdentityController)ActivatorUtilities.CreateInstance(sp, original.ImplementationType!);
                var identityController = A.Fake<IIdentityController>(options => options.Wrapping(real));

                A.CallTo(() => identityController.Refresh(A<RefreshTokenRequestDto>._, A<CancellationToken>._))
                    .Invokes(() => Interlocked.Increment(ref renewals))
                    .CallsWrappedMethod();

                return identityController;
            }));
        }).Start(TestContext.CancellationToken);

        AppPlatform.IsBlazorHybrid = true;

        return server;
    }

    private static void SetTheClock(TimeSpan ahead) => TimeProviderExtensions.Instance = new WrongClock(ahead);

    private sealed class WrongClock(TimeSpan ahead) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => System.GetUtcNow() + ahead;
    }
}
