using System.Net;
using System.Net.Sockets;
using Boilerplate.Server.Api.Features.Identity.OAuth.Services;

namespace Boilerplate.Tests.Features.Identity.OAuth;

/// <summary>
/// An OAuth client's id may be the url of a document the server fetches, and the fetch connects only to a public
/// address, whatever the name resolves to. A plain unit test of the metadata client: localhost resolves to loopback
/// without a DNS server.
/// </summary>
[TestClass, TestCategory("FastTest")]
public class OAuthClientMetadataStaysOffTheServersNetworkTests
{
    public TestContext TestContext { get; set; } = default!;

    [TestMethod]
    public async Task AName_Should_NotBeConnectedTo_WhenItResolvesIntoTheServersNetwork()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var services = new ServiceCollection();
        services.AddOAuth();
        await using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(OAuthClientResolver.HttpClientName);

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync($"https://localhost:{port}/client", TestContext.CancellationToken));

        Assert.IsFalse(listener.Pending(), "The metadata client connected to an address of the server's own network.");
    }

    /// <summary>Through a proxy, the check would see the proxy's address instead of the metadata host's.</summary>
    [TestMethod]
    public async Task TheMetadataClient_Should_ConnectWithoutAProxy()
    {
        var services = new ServiceCollection();
        services.AddOAuth();
        await using var provider = services.BuildServiceProvider();

        var handler = provider.GetRequiredService<IHttpMessageHandlerFactory>().CreateHandler(OAuthClientResolver.HttpClientName);
        while (handler is DelegatingHandler delegating)
        {
            handler = delegating.InnerHandler!;
        }

        Assert.IsFalse(((SocketsHttpHandler)handler).UseProxy);
    }
}
