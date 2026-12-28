using System.Net;
using System.Net.Sockets;
using Bit.Fabric.Server.Api;
using Bit.Fabric.Server.Api.Features.Monitoring;
using Bit.Fabric.Server.Api.Features.Monitoring.Services;

namespace Bit.Fabric.Tests.Features.Monitoring;

/// <summary>
/// bit Fabric opens addresses its customers type, every minute; one that resolves to the server's own network would let
/// anyone who adds a project reach it (SSRF). Plain unit tests of the guard and of the client that goes through it.
/// </summary>
[TestClass, TestCategory("FastTest")]
public partial class PublicAddressGuardTests
{
    [TestMethod]
    [DataRow("10.0.0.5"), DataRow("127.0.0.1"), DataRow("0.0.0.0"), DataRow("169.254.169.254"), DataRow("172.16.0.1"),
     DataRow("172.31.255.255"), DataRow("192.168.1.1"), DataRow("100.64.0.1"), DataRow("198.18.0.1"), DataRow("192.0.2.10"),
     DataRow("224.0.0.1"), DataRow("255.255.255.255"), DataRow("::1"), DataRow("fe80::1"), DataRow("fd00::1"),
     DataRow("::ffff:10.0.0.5"), DataRow("64:ff9b::a00:5"), DataRow("2001:db8::1"), DataRow("ff02::1")]
    public void AnInternalAddress_Should_NotBePublic(string address)
    {
        Assert.IsFalse(PublicAddressGuard.IsPublic(IPAddress.Parse(address)), address);
    }

    [TestMethod]
    [DataRow("1.1.1.1"), DataRow("8.8.8.8"), DataRow("172.32.0.1"), DataRow("100.128.0.1"), DataRow("2606:4700:4700::1111"),
     DataRow("::ffff:8.8.8.8"), DataRow("64:ff9b::808:808")]
    public void APublicAddress_Should_BePublic(string address)
    {
        Assert.IsTrue(PublicAddressGuard.IsPublic(IPAddress.Parse(address)), address);
    }

    /// <summary>The other tests answer in the client's place, so only this one shows that its connections are guarded.</summary>
    [TestMethod]
    public async Task TheMonitoringClient_Should_NotConnectIntoTheServersNetwork()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;

        var services = new ServiceCollection();
        services.AddSingleton(Microsoft.Extensions.Options.Options.Create(new ServerApiSettings { Monitoring = new() { RequestTimeout = TimeSpan.FromSeconds(2) } }));
        services.AddMonitoring();
        await using var provider = services.BuildServiceProvider();
        var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient(MonitoringHttp.ClientName);

        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync($"http://127.0.0.1:{port}/", TestContext.CancellationToken));

        Assert.IsFalse(listener.Pending(), "It connected to an address of the server's own network.");
    }

    public TestContext TestContext { get; set; } = default!;
}
