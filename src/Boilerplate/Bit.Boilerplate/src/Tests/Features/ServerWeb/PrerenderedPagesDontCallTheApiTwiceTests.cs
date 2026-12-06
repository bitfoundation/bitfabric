using Microsoft.AspNetCore.Components.Infrastructure;
using Microsoft.Extensions.Logging.Abstractions;
using Boilerplate.Client.Web.Infrastructure.Services;
using Boilerplate.Shared.Features.Identity.Dtos;

namespace Boilerplate.Tests.Features.ServerWeb;

[TestClass]
public class PrerenderedPagesDontCallTheApiTwiceTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// What a page read from the api while it pre-rendered goes down with the page, and the app shows it once it starts
    /// without asking the api again, as the api would have answered it. A page reads through several api clients, each
    /// handed the scope's pre-render state: a second copy of it used to make the whole page's state be thrown away.
    /// </summary>
    [TestMethod]
    public async Task PrerenderedPagesDontCallTheApiTwice()
    {
        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorWebAssembly);
            configuration["WebAppRender:PrerenderEnabled"] = "true";
        }).Start(TestContext.CancellationToken);

        var user = new UserDto
        {
            Id = Guid.NewGuid(),
            UserName = "prerender",
            Email = "prerender@bitfabric.co",
            FullName = "Prerender Test",
            Gender = Gender.Other,
            BirthDate = new DateTimeOffset(1990, 5, 17, 0, 0, 0, TimeSpan.FromHours(3.5)),
            HasProfileImage = true,
            Version = "42"
        };

        var store = new InMemoryStateStore();

        await using (var scope = server.WebApp.Services.CreateAsyncScope())
        {
            // Two api clients of one page, each resolving the pre-render state for itself.
            await scope.ServiceProvider.GetRequiredService<IPrerenderStateService>().GetValue("user", () => Task.FromResult<UserDto?>(user));
            await scope.ServiceProvider.GetRequiredService<IPrerenderStateService>().GetValue("nothing", () => Task.FromResult<UserDto?>(null));

            await using var bunit = new Bunit.BunitContext();
            await scope.ServiceProvider.GetRequiredService<ComponentStatePersistenceManager>().PersistStateAsync(store, bunit.Renderer);
        }

        var clientStateManager = new ComponentStatePersistenceManager(NullLogger<ComponentStatePersistenceManager>.Instance);
        await clientStateManager.RestoreStateAsync(store);

        var jsonSerializerOptions = server.WebApp.Services.GetRequiredService<JsonSerializerOptions>();
        var clientPrerenderState = new WebClientPrerenderStateService(jsonSerializerOptions, A.Fake<IAuthTokenProvider>(), clientStateManager.State);

        var apiCalls = 0;
        Task<UserDto?> CallTheApi()
        {
            apiCalls++;
            return Task.FromResult<UserDto?>(null);
        }

        var restoredUser = await clientPrerenderState.GetValue("user", CallTheApi);
        var restoredNothing = await clientPrerenderState.GetValue("nothing", CallTheApi);

        Assert.AreEqual(0, apiCalls, "The app calls the api again for what the pre-render already read.");
        Assert.IsNull(restoredNothing);

        var typeInfo = jsonSerializerOptions.GetTypeInfo<UserDto>();
        var userFromTheApi = JsonSerializer.Deserialize(JsonSerializer.SerializeToUtf8Bytes(user, typeInfo), typeInfo)!;

        Assert.IsNotNull(restoredUser);
        Assert.AreEqual(userFromTheApi.Id, restoredUser.Id);
        Assert.AreEqual(userFromTheApi.FullName, restoredUser.FullName);
        Assert.IsTrue(userFromTheApi.BirthDate!.Value.EqualsExact(restoredUser.BirthDate!.Value),
            $"The page shows a value other than the api's: {restoredUser.BirthDate:o} instead of {userFromTheApi.BirthDate:o}.");
    }

    private sealed class InMemoryStateStore : IPersistentComponentStateStore
    {
        private IDictionary<string, byte[]> state = new Dictionary<string, byte[]>();

        public Task<IDictionary<string, byte[]>> GetPersistedStateAsync() => Task.FromResult(state);

        public Task PersistStateAsync(IReadOnlyDictionary<string, byte[]> state)
        {
            this.state = state.ToDictionary();
            return Task.CompletedTask;
        }
    }
}
