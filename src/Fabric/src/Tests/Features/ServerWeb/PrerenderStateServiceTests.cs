using Microsoft.AspNetCore.Components.Infrastructure;
using Microsoft.AspNetCore.Components.Server.Circuits;
using Bit.Fabric.Server.Web.Infrastructure.Services;
using Bit.Fabric.Shared.Features.Identity.Dtos;

namespace Bit.Fabric.Tests.Features.ServerWeb;

[TestClass, TestCategory("IntegrationTest"), TestCategory("PreRendering")]
public partial class PrerenderStateServiceTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// A circuit takes what the prerender left and keeps nothing more. It kept every api answer until it ended, and pausing
    /// it persisted them all, so the resumed page read answers saved hours before instead of asking the api.
    /// </summary>
    [TestMethod]
    public async Task InACircuit_PrerenderState_Should_TakeWhatThePrerenderLeft_AndKeepNothingMore()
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
