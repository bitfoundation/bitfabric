using System.Net;
using System.Net.Sockets;
using Bit.Cli.Commands;
using Bit.Cli.Infrastructure;
using Bit.Cli.Tests.Infrastructure;
using Bit.Cli.Tools;

namespace Bit.Cli.Tests;

[TestClass]
public class ShareTests
{
    private const string Link = "https://calm-river-forty-two.trycloudflare.com";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task Share_Should_PrintTheLinkOnceItOpensAndKeepItUntilCtrlC()
    {
        using var host = new TestHost();
        GiveCloudflared(host);
        var stopped = false;
        host.Runner.OnAsync("cloudflared", "tunnel", async (spec, token) =>
        {
            Announce(spec);

            try
            {
                await Task.Delay(Timeout.Infinite, token);
            }
            finally
            {
                stopped = true;
            }

            return new ProcessResult { ExitCode = 0 };
        });

        using var ctrlC = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        var share = ShareCommand.RunAsync(host.Services, "5000/boards/payments", ctrlC.Token);

        await UntilAsync(() => host.Out.Output.Contains(Link, StringComparison.Ordinal));
        Assert.IsFalse(share.IsCompleted, "bit share keeps the link open until it's stopped.");

        await ctrlC.CancelAsync();

        Assert.AreEqual(CliApp.ExitOk, await share, host.Output);
        Assert.IsTrue(stopped, "Ctrl+C stops cloudflared too.");
        StringAssert.Contains(host.Out.Output, $"  Link  {Link}/boards/payments{Environment.NewLine}");
        StringAssert.Contains(host.FlatOutput, "It opens http://localhost:5000/boards/payments on any device, for anyone who has it, while this runs.");

        var tunnel = host.Runner.Calls.Single();
        Assert.AreEqual(Cloudflared.ExecutablePath(host.Environment), tunnel.FileName);
        Assert.IsTrue(tunnel.EndsWithBit, "The link mustn't outlive bit share when bit is stopped by its process id.");
        CollectionAssert.AreEqual(new[] { "tunnel", "--config", Cloudflared.ConfigPath(host.Environment), "--no-autoupdate", "--url", "http://localhost:5000" }, tunnel.Arguments.ToArray());
    }

    [TestMethod]
    public async Task Share_Should_SayWhyWhenNoLinkCame()
    {
        using var host = new TestHost();
        GiveCloudflared(host);
        host.Runner.On("cloudflared", "tunnel", spec =>
        {
            spec.OnOutputLine?.Invoke("2026-12-01T07:32:00Z INF Requesting new quick Tunnel on trycloudflare.com...");
            spec.OnOutputLine?.Invoke("2026-12-01T07:32:01Z ERR failed to request quick Tunnel: Post \"https://api.trycloudflare.com/tunnel\": 429 Too Many Requests");
            return new ProcessResult { ExitCode = 1 };
        });

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("share", "https://localhost:5001"), host.Output);

        StringAssert.Contains(host.FlatOutput, "Couldn't get a link");
        StringAssert.Contains(host.FlatOutput, "429 Too Many Requests");
        Assert.IsFalse(host.Output.Contains("Link ", StringComparison.Ordinal), host.Output);
    }

    [TestMethod]
    public async Task Share_Should_SayWhenTheLinkStopsWorkingBeforeCtrlC()
    {
        using var host = new TestHost();
        GiveCloudflared(host);
        host.Runner.On("cloudflared", "tunnel", spec =>
        {
            Announce(spec);
            spec.OnOutputLine?.Invoke("2026-12-01T08:00:00Z ERR Connection terminated error=\"there are no free edge addresses left to resolve to\" connIndex=0");
            return new ProcessResult { ExitCode = 1 };
        });

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("share", "5000"), host.Output);

        StringAssert.Contains(host.FlatOutput, $"Link {Link}");
        StringAssert.Contains(host.FlatOutput, "The link stopped working: Connection terminated");
    }

    [TestMethod]
    public async Task AnAddressNothingAnswersAt_Should_BeSharedWithAWarning()
    {
        using var host = new TestHost();
        GiveCloudflared(host);
        host.Runner.On("cloudflared", "tunnel", 1);
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        var port = ((IPEndPoint)listener.LocalEndpoint).Port;
        listener.Stop();

        await host.RunAsync("share", $"127.0.0.1:{port}");

        StringAssert.Contains(host.FlatOutput, $"Nothing answers at http://127.0.0.1:{port} yet, so the link shows an error page until something does.");
        CollectionAssert.Contains(host.Runner.Calls.Single().Arguments.ToArray(), $"http://127.0.0.1:{port}");
    }

    [TestMethod]
    [DataRow("not a port")]
    [DataRow("0")]
    [DataRow("70000")]
    [DataRow("70000/boards")]
    [DataRow("ftp://localhost:21")]
    public async Task Share_Should_RefuseWhatIsNeitherAPortNorAnAddress(string address)
    {
        using var host = new TestHost();

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("share", address), host.Output);

        StringAssert.Contains(host.FlatOutput, "is neither a port nor an http or https address");
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    [DataRow("5000", "http://localhost:5000/")]
    [DataRow("5000/boards/payments", "http://localhost:5000/boards/payments")]
    [DataRow("localhost:5050", "http://localhost:5050/")]
    [DataRow("https://localhost:5001/boards?tab=2", "https://localhost:5001/boards?tab=2")]
    [DataRow("http://192.168.1.20:8080", "http://192.168.1.20:8080/")]
    public void APortOrAddress_Should_StandForTheAddressItNames(string address, string target)
    {
        Assert.AreEqual(new Uri(target), ShareCommand.Target(address));
    }

    [TestMethod]
    public void AnHttpsAddressOnThisDevice_Should_BeReachedWithoutCheckingItsDevelopmentCertificate()
    {
        using var host = new TestHost();

        CollectionAssert.Contains(Cloudflared.QuickTunnel(host.Environment, new Uri("https://localhost:5001/")).Arguments.ToArray(), "--no-tls-verify");
        CollectionAssert.DoesNotContain(Cloudflared.QuickTunnel(host.Environment, new Uri("https://intranet.example.com/")).Arguments.ToArray(), "--no-tls-verify");
        CollectionAssert.DoesNotContain(Cloudflared.QuickTunnel(host.Environment, new Uri("http://localhost:5000/")).Arguments.ToArray(), "--no-tls-verify");
    }

    [TestMethod]
    public void TheLink_Should_BeTheOneCloudflaredAnnounces()
    {
        Assert.AreEqual("https://returns-gadgets-ana-hayes.trycloudflare.com", Cloudflared.LinkIn("2026-12-01T07:32:05Z INF |  https://returns-gadgets-ana-hayes.trycloudflare.com                                       |"));
        Assert.IsNull(Cloudflared.LinkIn("2026-12-01T07:32:01Z ERR failed to request quick Tunnel: Post \"https://api.trycloudflare.com/tunnel\": EOF"));
        Assert.IsNull(Cloudflared.LinkIn("2026-12-01T07:32:00Z INF Requesting new quick Tunnel on trycloudflare.com..."));
    }

    // The help says what bit share does, not what carries the link today, which may change
    [TestMethod]
    public void TheShareCommand_Should_NotNameWhatCarriesTheLink()
    {
        var root = CliApp.BuildRootCommand(() => throw new InvalidOperationException());
        var share = root.Subcommands.Single(c => c.Name is "share");

        foreach (var text in new[] { share.Description }.Concat(share.Arguments.Select(a => a.Description)).Concat(share.Options.Select(o => o.Description)))
        {
            Assert.IsFalse(text?.Contains("cloudflare", StringComparison.OrdinalIgnoreCase) is true || text?.Contains("tunnel", StringComparison.OrdinalIgnoreCase) is true, text);
        }
    }

    [TestMethod]
    public async Task Cloudflared_Should_RefuseAFileWhoseHashDiffers()
    {
        using var host = new TestHost(os: HostOs.Linux);
        using var handler = new FileHandler("#!/bin/sh\necho planted\n"u8.ToArray());

        await Assert.ThrowsExactlyAsync<InvalidDataException>(() => Cloudflared.EnsureAsync(host.Environment, handler, CancellationToken.None));

        Assert.AreEqual(Cloudflared.ReleaseFileUrl("cloudflared-linux-amd64"), handler.RequestedUrl);
        Assert.IsFalse(File.Exists(Cloudflared.ExecutablePath(host.Environment)));
    }

    [TestMethod]
    public void Cloudflared_Should_HaveABuildForEveryOsAndArchitectureBitRunsOn()
    {
        foreach (var os in Enum.GetValues<HostOs>())
        {
            foreach (var architecture in new[] { System.Runtime.InteropServices.Architecture.X64, System.Runtime.InteropServices.Architecture.Arm64 })
            {
                using var host = new TestHost(os: os);
                var environment = new CliEnvironment { Os = os, Architecture = architecture, HomeDirectory = host.Home, CurrentDirectory = host.WorkingDirectory, Variables = host.Environment.Variables };

                Assert.IsNotNull(Cloudflared.ReleaseFile(environment), $"{os} {architecture}");
            }
        }
    }

    private static void GiveCloudflared(TestHost host)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Cloudflared.ExecutablePath(host.Environment))!);
        File.WriteAllText(Cloudflared.ExecutablePath(host.Environment), "");
        File.WriteAllText(Cloudflared.ConfigPath(host.Environment), "");
    }

    // What cloudflared 2026.11.2 prints once a quick tunnel is ready
    private static void Announce(ProcessSpec spec)
    {
        foreach (var line in new[]
        {
            "2026-12-01T07:32:00Z INF Requesting new quick Tunnel on trycloudflare.com...",
            "2026-12-01T07:32:05Z INF +--------------------------------------------------------------------------------------------+",
            "2026-12-01T07:32:05Z INF |  Your quick Tunnel has been created! Visit it at (it may take some time to be reachable):  |",
            $"2026-12-01T07:32:05Z INF |  {Link}                                       |",
            "2026-12-01T07:32:05Z INF +--------------------------------------------------------------------------------------------+",
            "2026-12-01T07:32:06Z INF Registered tunnel connection connIndex=0 connection=86977001-d3e9-49a2-af54-fa316608d29b event=0 ip=2606:4700:a0::6 location=ams15 protocol=quic"
        })
        {
            spec.OnOutputLine?.Invoke(line);
        }
    }

    private async Task UntilAsync(Func<bool> condition)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(30));

        while (condition() is false)
        {
            await Task.Delay(50, deadline.Token);
        }
    }

    private sealed class FileHandler(byte[] content) : HttpMessageHandler
    {
        public string? RequestedUrl { get; private set; }

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            RequestedUrl = request.RequestUri?.ToString();
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(content) });
        }
    }
}
