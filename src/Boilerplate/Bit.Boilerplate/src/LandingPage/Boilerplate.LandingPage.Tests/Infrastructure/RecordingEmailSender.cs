using System.Collections.Concurrent;
using FluentEmail.Core;
using FluentEmail.Core.Interfaces;
using FluentEmail.Core.Models;

namespace Boilerplate.LandingPage.Tests.Infrastructure;

public sealed class RecordingEmailSender : ISender
{
    public ConcurrentQueue<EmailData> Sent { get; } = new();

    /// <summary>What the mail server does before it takes an email, such as fail.</summary>
    public Func<CancellationToken, Task> Sending { get; set; } = _ => Task.CompletedTask;

    public SendResponse Send(IFluentEmail email, CancellationToken? token = null) => throw new NotSupportedException();

    public async Task<SendResponse> SendAsync(IFluentEmail email, CancellationToken? token = null)
    {
        await Sending(token ?? CancellationToken.None);

        Sent.Enqueue(email.Data);
        return new SendResponse();
    }

    public EmailData[] To(string address) => [.. Sent.Where(email => email.ToAddresses.Any(to => string.Equals(to.EmailAddress, address, StringComparison.OrdinalIgnoreCase)))];
}
