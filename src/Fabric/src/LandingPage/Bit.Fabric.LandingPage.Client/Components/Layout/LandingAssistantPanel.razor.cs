// [mirror] the AI chat's button and panel - keep in sync with:
// - src/Client/Bit.Fabric.Client.Core/Components/Layout/AppAiChatPanel.razor.cs
using System.Runtime.CompilerServices;
using Bit.Fabric.LandingPage.Client.Components.Layout.Assistant;
using Microsoft.AspNetCore.Components.WebAssembly.Services;

namespace Bit.Fabric.LandingPage.Client.Components.Layout;

/// <summary>
/// bit Fabric's assistant on every page of the site: its floating button and panel. The chat itself
/// (<see cref="LandingAssistantChat"/>) is built on Bit.BlazorUI.AI and SignalR, whose assemblies the browser downloads only
/// when the chat is first reached for, so this shell holds nothing of them, and the chat only through
/// <see cref="ILandingAssistantChat"/>.
/// </summary>
public partial class LandingAssistantPanel
{
    /// <summary>The BlazorWebAssemblyLazyLoad items of the landing page the chat needs.</summary>
    private static readonly string[] lazyAssemblies =
    [
        "Bit.BlazorUI.AI.wasm",
        "Bit.BlazorUI.AI.Core.wasm",
        "Bit.BlazorUI.AI.SignalR.wasm",
        "Microsoft.AspNetCore.SignalR.Client.wasm",
        "Microsoft.AspNetCore.SignalR.Common.wasm",
        "Microsoft.AspNetCore.SignalR.Protocols.Json.wasm",
        "Microsoft.AspNetCore.Http.Connections.Client.wasm",
        "Microsoft.AspNetCore.Http.Connections.Common.wasm",
        "Microsoft.AspNetCore.Connections.Abstractions.wasm",
        "Microsoft.Extensions.Features.wasm",
        "System.Net.WebSockets.Client.wasm",
        "System.Net.WebSockets.wasm",
        "System.Net.ServerSentEvents.wasm"
    ];

    [AutoInject] private LazyAssemblyLoader lazyAssemblyLoader = default!;
    [AutoInject] private LandingAssistant landingAssistant = default!;
    [AutoInject] private ILogger<LandingAssistantPanel> logger = default!;

    private bool isOpen;

    /// <summary>
    /// The panel is first built when it first opens, not with the page: until then only its button can be seen, and the
    /// page's start is spent on what can.
    /// </summary>
    private bool isPanelRendered;

    private bool isLoaded;
    private bool isLoading;
    private bool hasFailed;
    private bool isSmallScreen;
    private Task<bool>? loading;
    private DynamicComponent? chatComponent;
    private string? initialPrompt;
    private bool initialEvaluation;
    private LandingAssistantStatus status = new();

    /// <summary>
    /// The panel is widened to the whole viewport, for a long answer or a wide code block. It outlives a close and a
    /// reopen, the way a maximized window does.
    /// </summary>
    private bool isMaximized;

    private ILandingAssistantChat? Chat => chatComponent?.Instance as ILandingAssistantChat;

    protected override Task OnInitAsync()
    {
        NavigationManager.LocationChanged += NavigationManager_LocationChanged;

        // The home page's fact-check band opens the chat on an evaluation of bit Fabric for the visitor's business.
        landingAssistant.Asked += Evaluate;

        return base.OnInitAsync();
    }

    private async Task Open()
    {
        isOpen = isPanelRendered = true;

        await EnsureLoaded();
    }

    private Task Evaluate(string prompt) => OpenAndSend(prompt, evaluation: true);

    /// <summary>Opens the chat on a question of the site's own, as the visitor's next message, and as an evaluation when <paramref name="evaluation"/> says so.</summary>
    private async Task OpenAndSend(string prompt, bool evaluation = false)
    {
        var sendNow = false;

        await InvokeAsync(async () =>
        {
            // A chat already there sends it now; one about to be created sends it as it starts
            sendNow = Chat is not null;
            initialPrompt = sendNow ? null : prompt;
            initialEvaluation = evaluation;

            await Open();

            StateHasChanged();
        });

        if (sendNow)
        {
            await (evaluation ? Chat!.Evaluate(prompt) : Chat!.SendPrompt(prompt));
        }
    }

    /// <summary>Starts the download as the visitor reaches for the chat, so opening it rarely waits; a visitor who never does downloads none of it.</summary>
    private void Prepare()
    {
        if (isLoaded is false)
        {
            _ = Load();
        }
    }

    private async Task EnsureLoaded()
    {
        if (isLoaded) return;

        isLoading = true;
        hasFailed = false;
        StateHasChanged();

        try
        {
            isLoaded = await Load();
            hasFailed = isLoaded is false;
        }
        finally
        {
            isLoading = false;
        }
    }

    // One download however many times it's asked for, and one that failed or broke off is tried again the next time
    private Task<bool> Load()
    {
        if (loading is null || (loading.IsCompleted && loading is not { IsCompletedSuccessfully: true, Result: true }))
        {
            loading = LoadAssemblies();
        }

        return loading;
    }

    private async Task<bool> LoadAssemblies()
    {
        // Only a non-AOT WebAssembly build marks them lazy; anywhere else they're loaded already
        if (OperatingSystem.IsBrowser() is false || LandingPlatform.IsAot) return true;

        try
        {
            await lazyAssemblyLoader.LoadAssembliesAsync(lazyAssemblies);

            return true;
        }
        catch (Exception exp) when (exp is JSException or TaskCanceledException or HttpRequestException or InvalidOperationException)
        {
            // Offline, or a deployment the page outlived: the panel says it couldn't open, and the retry tries again
            logger.LogWarning(exp, "The assistant's assemblies could not be loaded.");
            return false;
        }
    }

    /// <summary>
    /// The chat's component, named only here, which runs once EnsureLoaded has loaded its assemblies: the WebAssembly
    /// interpreter resolves a type, its fields' types with it, as it compiles code that uses it, and a type that failed to
    /// resolve before the download stays failed for the rest of the visit. Never inlined, so the render code that calls it
    /// names nothing of the chat.
    /// </summary>
    [MethodImpl(MethodImplOptions.NoInlining)]
    private static Type ChatType() => typeof(LandingAssistantChat);

    private Dictionary<string, object?> ChatParameters() => new()
    {
        [nameof(LandingAssistantChat.InitialPrompt)] = initialPrompt,
        [nameof(LandingAssistantChat.InitialEvaluation)] = initialEvaluation,
        [nameof(LandingAssistantChat.OnStatusChanged)] = EventCallback.Factory.Create<LandingAssistantStatus>(this, HandleOnStatusChanged)
    };

    private async Task ClearChat()
    {
        if (Chat is { } chat)
        {
            await chat.Clear();
        }
    }

    private void HandleOnStatusChanged(LandingAssistantStatus status)
    {
        this.status = status;
    }

    /// <summary>Stops only what's read aloud: a voice call and a streaming answer go on with the panel closed.</summary>
    private async Task HandleOnDismissPanel()
    {
        if (Chat is { } chat)
        {
            await chat.OnPanelClosed();
        }
    }

    /// <summary>A page opened from the chat would be hidden behind a panel that covers the screen, so that panel closes.</summary>
    private void NavigationManager_LocationChanged(object? sender, LocationChangedEventArgs e)
    {
        if (isOpen is false || (isSmallScreen is false && isMaximized is false)) return;

        _ = InvokeAsync(() =>
        {
            isOpen = false;
            StateHasChanged();
        });
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        NavigationManager.LocationChanged -= NavigationManager_LocationChanged;
        landingAssistant.Asked -= Evaluate;

        await base.DisposeAsync(disposing);
    }
}
