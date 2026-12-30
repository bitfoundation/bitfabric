using FluentEmail.Core;
using FluentEmail.Core.Interfaces;
using Hangfire;
using Hangfire.Common;
using Hangfire.Server;
using Hangfire.Storage;
using Microsoft.Extensions.Logging;
using Boilerplate.Server.Api.Infrastructure.Services;

namespace Boilerplate.Tests.Features.Diagnostics;

[TestClass]
public class AFailedEmailKeepsItsCodeOutOfTheLogTests
{
    public TestContext TestContext { get; set; } = default!;

    /// <summary>
    /// The subject of a sign-in email holds its code. When the mail server refuses the email, the log names the job and who
    /// it was for, never the subject.
    /// </summary>
    [TestMethod]
    public async Task AFailedEmail_Should_KeepItsCodeOutOfTheLog()
    {
        using var log = new KeptLog();
        var mailServer = A.Fake<ISender>();
        A.CallTo(() => mailServer.SendAsync(A<IFluentEmail>._, A<CancellationToken?>._)).Throws(() => new HttpRequestException("The mail server refused the connection."));

        await using var server = new AppTestServer();
        server.Build(configureTestServices: services => services.AddScoped(_ => mailServer));
        server.ApiApp.Services.GetRequiredService<ILoggerFactory>().AddProvider(log);

        await using var scope = server.ApiApp.Services.CreateAsyncScope();
        var runner = ActivatorUtilities.CreateInstance<EmailServiceJobsRunner>(scope.ServiceProvider);
        var job = new BackgroundJob("4021", Job.FromExpression(() => Console.WriteLine()), DateTime.UtcNow);
        var context = new PerformContext(A.Fake<JobStorage>(), A.Fake<IStorageConnection>(), job, A.Fake<IJobCancellationToken>());

        await Assert.ThrowsExactlyAsync<HttpRequestException>(() => runner.SendEmailJob("maya@example.com", "Maya", "482910 is your sign-in code", "<p>482910</p>", context, TestContext.CancellationToken));

        var entry = Assert.ContainsSingle(log.Entries.Where(entry => entry.Contains("maya@example.com", StringComparison.Ordinal)));

        Assert.Contains("4021", entry, "The log doesn't lead to the job.");
        Assert.DoesNotContain("482910", entry, "Whoever reads the log can sign in with the code.");
    }
}
