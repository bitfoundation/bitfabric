using Microsoft.AspNetCore.Components.Infrastructure;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Microsoft.Extensions.Logging.Abstractions;
using Boilerplate.Client.Web.Infrastructure.Services;
using Boilerplate.Server.Web.Infrastructure.Services;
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

    /// <summary>
    /// A service worker that works offline too keeps a pre-rendered page on the device, with the answers of the day it was
    /// kept. Opened later, the app asks the api again, and keeps to those answers without a connection.
    /// </summary>
    [TestMethod]
    [DataRow(0, true, "from the page")]
    [DataRow(1, true, "from the api")]
    [DataRow(1, false, "from the page")]
    public async Task AKeptPagesAnswers_Should_BeAskedForAgain(int daysKept, bool isOnline, string expected)
    {
        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorWebAssembly);
            configuration["WebAppRender:PrerenderEnabled"] = "true";
            configuration["WebAppRender:ServiceWorkerMode"] = nameof(ServiceWorkerMode.FullOffline);
        }).Start(TestContext.CancellationToken);

        var store = new InMemoryStateStore();

        await using (var scope = server.WebApp.Services.CreateAsyncScope())
        {
            await scope.ServiceProvider.GetRequiredService<IPrerenderStateService>().GetValue("user", () => Task.FromResult<UserDto?>(new() { UserName = "from the page" }));

            await using var bunit = new Bunit.BunitContext();
            await scope.ServiceProvider.GetRequiredService<ComponentStatePersistenceManager>().PersistStateAsync(store, bunit.Renderer);
        }

        var page = await store.GetPersistedStateAsync();
        const string timeKey = WebClientPrerenderStateService.PageTimeKey;
        page[timeKey] = JsonSerializer.SerializeToUtf8Bytes(JsonSerializer.Deserialize<long>(page[timeKey]) - (long)TimeSpan.FromDays(daysKept).TotalSeconds);

        var clientStateManager = new ComponentStatePersistenceManager(NullLogger<ComponentStatePersistenceManager>.Instance);
        await clientStateManager.RestoreStateAsync(store);

        var clientPrerenderState = new WebClientPrerenderStateService(server.WebApp.Services.GetRequiredService<JsonSerializerOptions>(), A.Fake<IAuthTokenProvider>(), clientStateManager.State);
        var user = await clientPrerenderState.GetValue("user", () => isOnline ? Task.FromResult<UserDto?>(new() { UserName = "from the api" }) : throw new TransientException("offline"));

        Assert.IsNotNull(user);
        Assert.AreEqual(expected, user.UserName);
    }

    /// <summary>
    /// A circuit takes what the prerender left and keeps nothing more. It kept every api answer until it ended, and pausing
    /// it persisted them all, so the resumed page read answers saved hours before instead of asking the api.
    /// </summary>
    [TestMethod]
    public async Task CircuitKeepsOnlyWhatThePrerenderLeft()
    {
        await using var server = new AppTestServer();
        await server.Build(configureTestConfiguration: configuration =>
        {
            configuration["WebAppRender:BlazorMode"] = nameof(BlazorWebAppMode.BlazorServer);
            configuration["WebAppRender:PrerenderEnabled"] = "true";
        }).Start(TestContext.CancellationToken);

        var prerendered = new UserDto { Id = Guid.NewGuid(), UserName = "prerendered" };
        var fromTheApi = new UserDto { Id = Guid.NewGuid(), UserName = "api" };

        var prerenderStore = new InMemoryStateStore();

        await using (var prerender = server.WebApp.Services.CreateAsyncScope())
        {
            await prerender.ServiceProvider.GetRequiredService<IPrerenderStateService>().GetValue("left", () => Task.FromResult<UserDto?>(prerendered));

            await using var bunit = new Bunit.BunitContext();
            await prerender.ServiceProvider.GetRequiredService<ComponentStatePersistenceManager>().PersistStateAsync(prerenderStore, bunit.Renderer);
        }

        Assert.IsTrue((await prerenderStore.GetPersistedStateAsync()).ContainsKey("left"), "The prerender persisted its value under the key it was asked for.");

        var pauseStore = new InMemoryStateStore();

        await using (var circuit = server.WebApp.Services.CreateAsyncScope())
        {
            // The handler reads nothing of the circuit itself, which only Blazor can make.
            await circuit.ServiceProvider.GetServices<CircuitHandler>().OfType<WebServerPrerenderStateService.InCircuitHandler>().Single()
                .OnCircuitOpenedAsync(circuit: null!, TestContext.CancellationToken);

            var stateManager = circuit.ServiceProvider.GetRequiredService<ComponentStatePersistenceManager>();
            await stateManager.RestoreStateAsync(prerenderStore);

            var prerenderState = circuit.ServiceProvider.GetRequiredService<IPrerenderStateService>();

            var left = await prerenderState.GetValue("left", () => Task.FromResult<UserDto?>(fromTheApi));
            var asked = await prerenderState.GetValue("asked", () => Task.FromResult<UserDto?>(fromTheApi));

            Assert.IsNotNull(left);
            Assert.AreEqual(prerendered.Id, left.Id, "The circuit takes what the prerender left.");
            Assert.AreSame(fromTheApi, asked);

            await using var bunit = new Bunit.BunitContext();
            await stateManager.PersistStateAsync(pauseStore, bunit.Renderer);
        }

        Assert.IsFalse((await pauseStore.GetPersistedStateAsync()).ContainsKey("asked"),
            "Pausing the circuit persisted an api answer, which its resumed page would read instead of asking the api.");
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
