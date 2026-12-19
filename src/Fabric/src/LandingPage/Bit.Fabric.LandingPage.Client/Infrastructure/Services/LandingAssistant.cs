namespace Bit.Fabric.LandingPage.Client.Infrastructure.Services;

/// <summary>Opens bit Fabric's assistant from anywhere on the page, with a question to ask it.</summary>
public sealed class LandingAssistant
{
    /// <summary>Raised with the question; the assistant's panel opens and asks it.</summary>
    public event Func<string, Task>? Asked;

    public Task Ask(string question) => Asked?.Invoke(question) ?? Task.CompletedTask;
}
