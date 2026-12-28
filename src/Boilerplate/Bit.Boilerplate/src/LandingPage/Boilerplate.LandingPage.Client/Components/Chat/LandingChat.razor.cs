using Bit.Butil;
using Microsoft.AspNetCore.Components.WebAssembly.Services;

namespace Boilerplate.LandingPage.Client.Components.Chat;

public partial class LandingChat
{
    // The same files the project file marks with BlazorWebAssemblyLazyLoad
    private static readonly string[] lazyAssemblies = ["Bit.BlazorUI.AI.wasm", "Bit.BlazorUI.AI.Core.wasm", "System.Net.WebSockets.Client.wasm", "System.Net.WebSockets.wasm"];

    [AutoInject] private LazyAssemblyLoader lazyAssemblyLoader = default!;
    [AutoInject] private SessionStorage sessionStorage = default!;

    /// <summary>The sample the chat answers about. Without one it's the gallery's chat, which knows every sample.</summary>
    [Parameter] public LandingSite? Site { get; set; }

    [Parameter] public LandingChatVariant Variant { get; set; }

    [Parameter] public IReadOnlyList<string>? Suggestions { get; set; }

    [Parameter] public string? Title { get; set; }

    [Parameter] public string? Label { get; set; }

    [Parameter] public string? Placeholder { get; set; }

    [Parameter] public string? HandoffUrl { get; set; }

    [Parameter] public RenderFragment? Footer { get; set; }

    [Parameter] public string? Class { get; set; }

    private bool isOpen;
    private bool isLoaded;
    private bool isLoading;
    private bool hasFailed;
    private string? draft;
    private string? question;
    private bool hasConversation;
    private Task<bool>? loading;
    private bool shouldMoveFocus;
    private ElementReference card;
    private BitButton? bubble;

    private string ChatTitle => Title ?? (Site is null
        ? Localizer[nameof(LandingStrings.ChatGalleryTitle)]
        : Localizer[nameof(LandingStrings.ChatTitle), Site.Name]);

    private string ToggleLabel => isOpen ? Localizer[nameof(LandingStrings.ChatClose)] : Label ?? Localizer[nameof(LandingStrings.ChatOpen)];

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        // The chat in the page has nothing to open, so a conversation the tab kept shows at once
        if (firstRender && Variant is LandingChatVariant.Inline && await sessionStorage.GetItem(LandingChatContext.StorageKey(Site)) is { Length: > 0 })
        {
            await EnsureLoaded();
            hasConversation = isLoaded;
            StateHasChanged();
        }

        // The panel of the other look moves the focus itself
        if (shouldMoveFocus)
        {
            shouldMoveFocus = false;
            await (isOpen ? card.FocusAsync() : bubble!.FocusAsync());
        }

        await base.OnAfterRenderAsync(firstRender);
    }

    private async Task Toggle()
    {
        if (isOpen)
        {
            Close();
            return;
        }

        await Open();
    }

    private async Task Open()
    {
        isOpen = true;
        shouldMoveFocus = Variant is LandingChatVariant.Bubble;
        await EnsureLoaded();
    }

    private void Close()
    {
        isOpen = false;
        shouldMoveFocus = true;
    }

    private void OnCardKeyDown(KeyboardEventArgs args)
    {
        if (args.Key is "Escape")
        {
            Close();
        }
    }

    private async Task Ask(string? text)
    {
        if (string.IsNullOrWhiteSpace(text) || isLoading)
            return;

        await EnsureLoaded();

        if (isLoaded)
        {
            question = text.Trim();
        }
    }

    /// <summary>
    /// Starts the download the moment the visitor reaches for the chat - a pointer over its button, the focus in it, a
    /// finger on it - so it's mostly done by the time they click, while a visitor who never chats still downloads none of it.
    /// </summary>
    private void Prepare()
    {
        if (isLoaded is false)
        {
            _ = Load();
        }
    }

    private async Task EnsureLoaded()
    {
        if (isLoaded)
            return;

        isLoading = true;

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

    // Its stylesheet and script are on every page (See App.razor); its assemblies are what's left to download
    private async Task<bool> LoadAssemblies()
    {
        // Only a non-AOT WebAssembly build marks them lazy; anywhere else they're loaded already
        if (OperatingSystem.IsBrowser() is false || (AppContext.TryGetSwitch("Boilerplate.IsAot", out var isAot) && isAot)) return true;

        try
        {
            await lazyAssemblyLoader.LoadAssembliesAsync(lazyAssemblies);

            return true;
        }
        // LazyAssemblyLoader calls JavaScript through the runtime's own interop, whose JSException is another one than Blazor's
        catch (Exception exp) when (exp is JSException or System.Runtime.InteropServices.JavaScript.JSException or TaskCanceledException or HttpRequestException or InvalidOperationException)
        {
            // Offline, or a deployment the page outlived: the chat says it couldn't open, and opening it again tries again
            return false;
        }
    }
}

public enum LandingChatVariant
{
    Bubble,
    Inline,
    Concierge
}
