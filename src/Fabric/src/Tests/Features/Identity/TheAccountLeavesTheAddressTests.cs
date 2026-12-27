using Bit.Fabric.Client.Core.Components;
using Bit.Fabric.Shared.Features.Identity.Dtos;
using Bit.Fabric.Tests.Features.Diagnostics;
using Bunit;
using Microsoft.AspNetCore.Components.Authorization;

namespace Bit.Fabric.Tests.Features.Identity;

[TestClass]
public class TheAccountLeavesTheAddressTests
{
    public Microsoft.VisualStudio.TestTools.UnitTesting.TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The app takes <c>?account=</c> out of its own address, as it starts and on each navigation. The rest of the address
    /// stays as it was, a path that starts with two slashes included.
    /// </summary>
    [TestMethod, TestCategory("FastTest")]
    [DataRow(true)]
    [DataRow(false)]
    public async Task TakingTheAccountOutOfTheAddress_Should_KeepTheRestOfIt(bool asTheAppStarts)
    {
        await using var ctx = AppFeaturesPanelTests.CreateContext(_ => { }, services =>
        {
            services.AddScoped(_ => A.Fake<IPushNotificationService>());
            services.AddScoped(_ => A.Fake<IUserController>());
        });

        // The one answer of the browser the app doesn't start without.
        ctx.JSInterop.Setup<Bit.Butil.UserAgentProperties>().SetResult(new());

        var navigationManager = ctx.Services.GetRequiredService<NavigationManager>();

        var address = $"http://localhost//docs/start?page=2&{DeviceUserSessionDto.QueryParameter}={Guid.NewGuid()}#top";

        navigationManager.NavigateTo(asTheAppStarts ? address : $"/settings?page=2&{DeviceUserSessionDto.QueryParameter}={Guid.NewGuid()}#top");

        var cut = ctx.Render<AppClientCoordinator>(parameters => parameters.AddCascadingValue(Task.FromResult(new AuthenticationState(IAuthTokenProvider.Anonymous()))));

        await WaitUntilTheAccountIsOut();

        if (asTheAppStarts is false)
        {
            Assert.AreEqual("http://localhost/settings?page=2#top", navigationManager.Uri);

            await cut.InvokeAsync(() => navigationManager.NavigateTo(address));
            await WaitUntilTheAccountIsOut();
        }

        Assert.AreEqual("http://localhost//docs/start?page=2#top", navigationManager.Uri);

        async Task WaitUntilTheAccountIsOut()
        {
            var deadline = DateTimeOffset.UtcNow + TimeSpan.FromSeconds(20);

            while (navigationManager.Uri.Contains($"{DeviceUserSessionDto.QueryParameter}=", StringComparison.Ordinal))
            {
                Assert.IsLessThan(deadline, DateTimeOffset.UtcNow, $"The account is still in {navigationManager.Uri}");
                await Task.Delay(50, TestContext.CancellationToken);
            }
        }
    }
}
