using Boilerplate.Shared.Features.Statistics;

namespace Boilerplate.Tests.Infrastructure;

public static class TestServiceCollectionExtensions
{
    extension(IServiceCollection services)
    {
        /// <summary>Keeps the About page's tests off nuget.org and GitHub.</summary>
        public IServiceCollection FakeExternalStatistics()
        {
            var statisticsController = A.Fake<IStatisticsController>();
            A.CallTo(() => statisticsController.GetNugetStats(A<string>._, A<CancellationToken>._))
                .ReturnsLazily(() => NoNugetStats());

            services.RemoveAll<IStatisticsController>();
            services.AddScoped(_ => statisticsController);

            return services;
        }

        /// <summary>
        /// Lets a test use the app's typed API clients - <see cref="IUserController"/> and the rest - outside a browser, as
        /// integration tests do. Behind those clients <see cref="AuthManager"/> keeps the signed-in user's tokens in
        /// <see cref="IStorageService"/>, and <c>AuthDelegatingHandler</c> attaches them to every request through
        /// <see cref="IAuthTokenProvider"/>. The real implementations need a browser (local storage through JS interop) or the
        /// request's cookies, and a test has neither, so this swaps both for in-memory ones: once <see cref="AuthManager"/>
        /// signs a user in, every client resolved from the same scope calls the api as that user.
        /// <see cref="AppTestServer"/> registers them itself on a server no browser drives.
        /// </summary>
        public IServiceCollection AddBrowserlessClientServices()
        {
            services.AddScoped<IStorageService, TestStorageService>();
            services.AddTransient<IAuthTokenProvider, TestAuthTokenProvider>();
            services.AddScoped<AccountPinCipher>();

            return services;
        }
    }

    /// <summary>Answers after a yield, as the real controller's http call to nuget.org does.</summary>
    private static async Task<NugetStatsDto> NoNugetStats()
    {
        await Task.Yield();
        return null!;
    }
}
