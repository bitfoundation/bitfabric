using System.Net;
using System.Net.Sockets;
using System.Text.Json.Nodes;
using Bit.Cli.Commands;
using Bit.Cli.Infrastructure;
using Bit.Cli.Sharing;
using Bit.Cli.Tests.Infrastructure;
using Bit.Cli.Tools;

namespace Bit.Cli.Tests;

[TestClass]
public class ShareTests
{
    private const string Link = "https://calm-river-forty-two.trycloudflare.com";

    private const string SignInHost = "quiet-harbor-seven-lanes.trycloudflare.com";

    private const string Secret = "c2VjcmV0LW9mLXRoZS10dW5uZWwtZm9yLWJpdC1zaGFyZQ==";

    // What TryCloudflare answers for a quick tunnel whose visitors sign in, as it did on 2026-12-12
    private const string Granted = $$"""{"success":true,"result":{"id":"3b563ff7-dcd6-45f0-a62f-ee68f0b95d7b","name":"qt-G2RD0huMAM6cwloXe2wjV5viherTpUQ1","hostname":"{{SignInHost}}","account_tag":"5ab4e9dfbd435d24068829fda0077963","secret":"{{Secret}}"},"errors":[]}""";

    public TestContext TestContext { get; set; } = null!;

    [TestMethod]
    public async Task Share_Should_PrintTheLinkOnceItOpensAndKeepItUntilCtrlC()
    {
        using var host = new TestHost();
        host.GiveCloudflared();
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
        var share = ShareCommand.RunAsync(host.Services, new ShareCommand.ShareRequest("5000/boards/payments"), ctrlC.Token);

        await UntilAsync(() => host.Out.Output.Contains(Link, StringComparison.Ordinal));
        Assert.IsFalse(share.IsCompleted, "bit share keeps the link open until it's stopped.");

        await ctrlC.CancelAsync();

        Assert.AreEqual(CliApp.ExitOk, await share, host.Output);
        Assert.IsTrue(stopped, "Ctrl+C stops cloudflared too.");
        StringAssert.Contains(host.Out.Output, $"  Link  {Link}/boards/payments{Environment.NewLine}");
        StringAssert.Contains(host.FlatOutput, "It opens http://localhost:5000/boards/payments on any device, for anyone who has it, while this runs.");
        Assert.IsFalse(host.Output.Contains('▀'), "Output that isn't a terminal gets no QR code.");

        var tunnel = host.Runner.Calls.Single();
        Assert.AreEqual(Cloudflared.ExecutablePath(host.Environment), tunnel.FileName);
        Assert.IsTrue(tunnel.EndsWithBit, "The link mustn't outlive bit share when bit is stopped by its process id.");
        CollectionAssert.AreEqual(new[] { "tunnel", "--config", Cloudflared.ConfigPath(host.Environment), "--no-autoupdate", "--url", "http://localhost:5000" }, tunnel.Arguments.ToArray());
    }

    [TestMethod]
    public async Task Share_Should_SayWhyWhenNoLinkCame()
    {
        using var host = new TestHost();
        host.GiveCloudflared();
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
        host.GiveCloudflared();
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
        host.GiveCloudflared();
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

    // The help says what bit share does, not what carries the link today, which may change. Only the options that need
    // the user's own Cloudflare account name it
    [TestMethod]
    public void TheShareCommand_Should_NotNameWhatCarriesTheLink()
    {
        var root = CliApp.BuildRootCommand(() => throw new InvalidOperationException());
        var share = root.Subcommands.Single(c => c.Name is "share");

        foreach (var text in new[] { share.Description }.Concat(share.Arguments.Select(a => a.Description)))
        {
            Assert.IsFalse(text?.Contains("cloudflare", StringComparison.OrdinalIgnoreCase) is true || text?.Contains("tunnel", StringComparison.OrdinalIgnoreCase) is true, text);
        }
    }

    [TestMethod]
    public async Task AHostname_Should_GetTheUsersOwnTunnelUnderThatName()
    {
        using var host = new TestHost();
        host.GiveCloudflared();
        GiveAccountKey(host);
        host.Runner.OnAsync("cloudflared", "tunnel --config", async (spec, token) =>
        {
            spec.OnOutputLine?.Invoke("2026-12-01T09:00:00Z INF Created tunnel bit-share-dev-example-com with id 6ff42ae2-765d-4adf-8112-31c55c1551ef");
            spec.OnOutputLine?.Invoke("2026-12-01T09:00:01Z INF Added CNAME dev.example.com which will route to this tunnel");
            spec.OnOutputLine?.Invoke("2026-12-01T09:00:02Z INF Registered tunnel connection connIndex=0 location=ams15 protocol=quic");
            await Task.Delay(Timeout.Infinite, token);
            return new ProcessResult { ExitCode = 0 };
        });

        using var ctrlC = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        var share = ShareCommand.RunAsync(host.Services, new ShareCommand.ShareRequest("5030", Hostname: "Dev.Example.com"), ctrlC.Token);

        await UntilAsync(() => host.Out.Output.Contains("Link  https://dev.example.com", StringComparison.Ordinal));
        await ctrlC.CancelAsync();

        Assert.AreEqual(CliApp.ExitOk, await share, host.Output);
        CollectionAssert.AreEqual(new[] { "tunnel", "--config", Cloudflared.ConfigPath(host.Environment), "--no-autoupdate", "--url", "http://localhost:5030", "--origincert", Cloudflared.AccountKeyPath(host.Environment), "--name", "bit-share-dev-example-com", "--hostname", "dev.example.com" }, host.Runner.Calls.Single().Arguments.ToArray());
        StringAssert.Contains(host.FlatOutput, "bit share with --hostname dev.example.com brings the same link back");
    }

    [TestMethod]
    public async Task AHostname_Should_SignInThroughCloudflaredsOwnBrowserLoginTheFirstTime()
    {
        using var host = new TestHost();
        host.GiveCloudflared();
        host.Runner.On("cloudflared", "tunnel login", spec =>
        {
            spec.OnOutputLine?.Invoke("Please open the following URL and log in with your Cloudflare account:");
            spec.OnOutputLine?.Invoke("https://dash.cloudflare.com/argotunnel?aud=&callback=https%3A%2F%2Flogin.cloudflareaccess.org%2Fabc");
            GiveAccountKey(host);
            return new ProcessResult { ExitCode = 0 };
        });
        host.Runner.On("cloudflared", "tunnel --config", 1);

        await host.RunAsync("share", "5030", "--hostname", "dev.example.com");

        CollectionAssert.AreEqual(new[] { "tunnel login", "tunnel --config" }, host.Runner.Calls.Select(c => string.Join(' ', c.Arguments.Take(2))).ToArray());
        StringAssert.Contains(host.FlatOutput, "Signed in to Cloudflare");
        StringAssert.Contains(host.Output, "https://dash.cloudflare.com/argotunnel?aud=");
    }

    [TestMethod]
    public async Task AHostnameWithARecordOfItsOwn_Should_BeRefusedWithWhy()
    {
        using var host = new TestHost();
        host.GiveCloudflared();
        GiveAccountKey(host);
        host.Runner.OnAsync("cloudflared", "tunnel --config", async (spec, token) =>
        {
            spec.OnOutputLine?.Invoke("2026-12-01T09:00:01Z ERR failed to provision routing, please create it manually via Cloudflare dashboard or UI; most likely you already have a conflicting record there. error=\"Failed to add route: code: 1003, reason: An A, AAAA, or CNAME record with that host already exists.\"");
            await Task.Delay(Timeout.Infinite, token);
            return new ProcessResult { ExitCode = 0 };
        });

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("share", "5030", "--hostname", "www.example.com"), host.Output);

        StringAssert.Contains(host.FlatOutput, "Couldn't point www.example.com at the link");
        StringAssert.Contains(host.FlatOutput, "An A, AAAA, or CNAME record with that host already exists");
    }

    [TestMethod]
    public async Task AllowedMail_Should_OpenTheLinkOnlyToThoseAddressesAfterCloudflaresSignIn()
    {
        using var host = new TestHost();
        host.GiveCloudflared();
        using var tryCloudflare = new TryCloudflare(HttpStatusCode.OK, Granted);
        host.Services.Http = tryCloudflare;
        host.Runner.OnAsync("cloudflared", "tunnel --config", async (spec, token) =>
        {
            spec.OnOutputLine?.Invoke("2026-12-12T16:14:11Z INF Registered tunnel connection connIndex=0 connection=daa080a5-608f-40d7-9c13-9e35de53dd73 event=0 ip=2606:4700:a8::3 location=ams20 protocol=quic");
            await Task.Delay(Timeout.Infinite, token);
            return new ProcessResult { ExitCode = 0 };
        });

        using var ctrlC = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        var share = ShareCommand.RunAsync(host.Services, new ShareCommand.ShareRequest("5000/boards", AllowedMail: ["alice@example.com,*@contoso.com", "bob@example.org"]), ctrlC.Token);

        await UntilAsync(() => host.Out.Output.Contains("Link  ", StringComparison.Ordinal));

        Assert.AreEqual("""{"auth_mode":"otp"}""", tryCloudflare.Body, "The link is one whose visitors sign in with a code Cloudflare emails them.");

        var tunnel = host.Runner.Calls.Single();
        var gate = new Uri(tunnel.Arguments[5]);
        Assert.IsTrue(gate.IsLoopback, gate.ToString());
        CollectionAssert.AreEqual(new[] { "tunnel", "--config", Cloudflared.ConfigPath(host.Environment), "--no-autoupdate", "--url", tunnel.Arguments[5], "--ha-connections", "1", "run" }, tunnel.Arguments.ToArray());
        Assert.IsTrue(tunnel.EndsWithBit);

        var token = JsonNode.Parse(Convert.FromBase64String(tunnel.Environment!["TUNNEL_TOKEN"]!))!;
        Assert.AreEqual("5ab4e9dfbd435d24068829fda0077963", token["a"]!.GetValue<string>());
        Assert.AreEqual("3b563ff7-dcd6-45f0-a62f-ee68f0b95d7b", token["t"]!.GetValue<string>());
        Assert.AreEqual(Secret, token["s"]!.GetValue<string>());

        using var client = new HttpClient(new SocketsHttpHandler { AllowAutoRedirect = false, UseProxy = false });
        using var visit = new HttpRequestMessage(HttpMethod.Get, new Uri(gate, "/boards"));
        visit.Headers.Host = SignInHost;
        using var visited = await client.SendAsync(visit, TestContext.CancellationToken);

        Assert.AreEqual(HttpStatusCode.Found, visited.StatusCode);
        StringAssert.StartsWith(visited.Headers.Location?.ToString(), $"{CloudflareSignIn.AuthorizeAddress}?hostname={SignInHost}&state=");

        await ctrlC.CancelAsync();

        Assert.AreEqual(CliApp.ExitOk, await share, host.Output);
        StringAssert.Contains(host.Out.Output, $"  Link  https://{SignInHost}/boards{Environment.NewLine}");
        StringAssert.Contains(host.FlatOutput, "for alice@example.com, *@contoso.com, bob@example.org, each after a code Cloudflare emails them,");
        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => client.GetAsync(gate, TestContext.CancellationToken), "Nothing answers for the link once bit share stops.");
    }

    [TestMethod]
    public async Task AllowedMail_Should_SayWhyWhenNoLinkCame()
    {
        using var host = new TestHost();
        host.GiveCloudflared();
        host.Services.Http = new TryCloudflare(HttpStatusCode.TooManyRequests, """{"success":false,"result":null,"errors":[{"code":1015,"message":"You are being rate limited"}]}""");

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("share", "5000", "--allowed-mail", "alice@example.com"), host.Output);

        StringAssert.Contains(host.FlatOutput, "Couldn't get a link");
        StringAssert.Contains(host.FlatOutput, "TryCloudflare answered 429: [1015] You are being rate limited");
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public async Task ALinkWhoseVisitorsSignIn_Should_KeepItsTokenOutOfWhatBitShows()
    {
        using var host = new TestHost();
        host.GiveCloudflared();
        host.Services.Http = new TryCloudflare(HttpStatusCode.OK, Granted);
        host.Runner.On("cloudflared", "tunnel --config", spec =>
        {
            spec.OnOutputLine?.Invoke("2026-12-12T16:14:11Z ERR Couldn't start tunnel error=\"Unauthorized: Invalid tunnel secret\"");
            return new ProcessResult { ExitCode = 1 };
        });

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("share", "5000", "--allowed-mail", "alice@example.com"), host.Output);

        StringAssert.Contains(host.FlatOutput, "cloudflared exited with 1");
        StringAssert.Contains(host.FlatOutput, "bit ran this:");
        Assert.IsFalse(host.Output.Contains("TUNNEL_TOKEN", StringComparison.Ordinal) || host.Output.Contains(host.Runner.Calls.Single().Environment!["TUNNEL_TOKEN"]!, StringComparison.Ordinal), host.Output);
    }

    [TestMethod]
    [DataRow("--allowed-mail", "alice", "is neither an email address nor a domain's addresses")]
    [DataRow("--allowed-mail", "*@", "is neither an email address nor a domain's addresses")]
    [DataRow("--hostname", "localhost", "isn't a name on a domain")]
    [DataRow("--hostname", "https://dev.example.com", "isn't a name on a domain")]
    public async Task Share_Should_RefuseAWrongHostnameOrAllowedMail(string option, string value, string message)
    {
        using var host = new TestHost();

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("share", "5000", option, value), host.Output);

        StringAssert.Contains(host.FlatOutput, message);
        Assert.IsEmpty(host.Runner.Calls);
    }

    // A quick tunnel checks the addresses with no account of the user's; a link on their own domain would need Cloudflare
    // Access in their account, which bit share doesn't set up, so the two together are refused rather than left open
    [TestMethod]
    public async Task AllowedMailWithAHostname_Should_BeRefused()
    {
        using var host = new TestHost();

        Assert.AreEqual(CliApp.ExitUsage, await host.RunAsync("share", "5000", "--hostname", "dev.example.com", "--allowed-mail", "alice@example.com"), host.Output);

        StringAssert.Contains(host.FlatOutput, "Cloudflare Access, in your Cloudflare account");
        Assert.IsEmpty(host.Runner.Calls);
    }

    [TestMethod]
    public void TheQrCode_Should_DrawEveryModuleBlackOnWhiteTwoRowsToACharacter()
    {
        var modules = TerminalQrCode.Modules(Link + "/boards/payments");
        var lines = TerminalQrCode.Markup(Link + "/boards/payments");
        var size = modules.GetLength(0);

        Assert.HasCount((size + 1) / 2, lines);

        for (var row = 0; row < lines.Count; row++)
        {
            var cells = System.Text.RegularExpressions.Regex.Matches(lines[row], @"\[(black|white) on (black|white)\]▀\[/\]");
            Assert.HasCount(size, cells, $"row {row}");

            for (var x = 0; x < size; x++)
            {
                Assert.AreEqual(modules[2 * row, x], cells[x].Groups[1].Value is "black", $"top of {row}, {x}");
                Assert.AreEqual(2 * row + 1 < size && modules[2 * row + 1, x], cells[x].Groups[2].Value is "black", $"bottom of {row}, {x}");
            }
        }

        for (var i = 0; i < size; i++)
        {
            Assert.IsFalse(modules[0, i] || modules[i, 0] || modules[size - 1, i] || modules[i, size - 1], "The quiet zone around the code is light.");
        }
    }

    [TestMethod]
    public async Task Share_Should_PrintTheLinkOnlyOnceItsNameResolves()
    {
        using var host = new TestHost();
        host.GiveCloudflared();
        var lookups = 0;
        var printedEarly = false;
        host.Services.ResolvesHost = (name, _) =>
        {
            Assert.AreEqual(new Uri(Link).Host, name);
            printedEarly |= host.Out.Output.Contains(Link, StringComparison.Ordinal);
            return Task.FromResult(++lookups > 1);
        };
        host.Runner.OnAsync("cloudflared", "tunnel", async (spec, token) =>
        {
            Announce(spec);
            await Task.Delay(Timeout.Infinite, token);
            return new ProcessResult { ExitCode = 0 };
        });

        using var ctrlC = CancellationTokenSource.CreateLinkedTokenSource(TestContext.CancellationToken);
        var share = ShareCommand.RunAsync(host.Services, new ShareCommand.ShareRequest("5000"), ctrlC.Token);

        await UntilAsync(() => host.Out.Output.Contains(Link, StringComparison.Ordinal));
        await ctrlC.CancelAsync();

        Assert.AreEqual(CliApp.ExitOk, await share, host.Output);
        Assert.AreEqual(2, lookups, "It asks again until the name resolves.");
        Assert.IsFalse(printedEarly, "Whoever opens the link first mustn't get an error for a name DNS doesn't have yet.");
    }

    [TestMethod]
    public async Task Share_Should_ShowTheDownloadOfCloudflaredAndHowFarItGot()
    {
        using var host = new TestHost(os: HostOs.Linux);
        using var handler = new FileHandler(new byte[4 * 1024 * 1024]);
        host.Services.Http = handler;

        Assert.AreEqual(CliApp.ExitFailed, await host.RunAsync("share", "5000"), host.Output);

        Assert.AreEqual(Cloudflared.ReleaseFileUrl("cloudflared-linux-amd64"), handler.RequestedUrl);
        StringAssert.Contains(host.Out.Output, $"Downloading cloudflared {Cloudflared.Version}, which makes the link, this one time: 4 MB");

        foreach (var received in new[] { "1 of 4 MB", "2 of 4 MB", "3 of 4 MB", "4 of 4 MB" })
        {
            StringAssert.Contains(host.Out.Output, received, "Output that isn't a terminal shows no spinner, so each quarter gets a line of its own.");
        }

        Assert.IsFalse(Cloudflared.IsInstalled(host.Environment));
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

    private static void GiveAccountKey(TestHost host)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(Cloudflared.AccountKeyPath(host.Environment))!);
        File.WriteAllText(Cloudflared.AccountKeyPath(host.Environment), "");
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

    private sealed class TryCloudflare(HttpStatusCode status, string answer) : HttpMessageHandler
    {
        public string? Body { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            Assert.AreEqual(HttpMethod.Post, request.Method);
            Assert.AreEqual(Cloudflared.QuickTunnelService, request.RequestUri?.ToString());
            Assert.AreEqual("application/json", request.Content?.Headers.ContentType?.ToString());
            Body = await request.Content!.ReadAsStringAsync(cancellationToken);
            return new HttpResponseMessage(status) { Content = new StringContent(answer) };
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
