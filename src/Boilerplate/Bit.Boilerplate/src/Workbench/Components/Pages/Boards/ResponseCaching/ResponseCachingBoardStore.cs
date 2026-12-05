namespace Boilerplate.Workbench.Components.Pages.Boards.ResponseCaching;

/// <summary>
/// What the reader sets in the response caching board's calculator: the endpoint, whether the caller is signed in, the
/// environment and the two ResponseCaching flags, kept as "off" so a first visit starts with both on. It is saved, so a
/// reload shows the calculator as it was left.
/// </summary>
[BlexStore(Name = "response-caching-board", Persist = true)]
public partial class ResponseCachingBoardStore
{
    [BlexState] private string? _endpoint;
    [BlexState] private bool _signedIn;
    [BlexState] private bool _development;
    [BlexState] private bool _outputCachingOff;
    [BlexState] private bool _edgeCachingOff;

    [BlexAction] private void OnPickEndpoint(string endpoint) => Endpoint = endpoint;

    [BlexAction] private void OnSetSignedIn(bool signedIn) => SignedIn = signedIn;

    [BlexAction] private void OnSetDevelopment(bool development) => Development = development;

    [BlexAction] private void OnSetOutputCaching(bool on) => OutputCachingOff = on is false;

    [BlexAction] private void OnSetEdgeCaching(bool on) => EdgeCachingOff = on is false;
}
