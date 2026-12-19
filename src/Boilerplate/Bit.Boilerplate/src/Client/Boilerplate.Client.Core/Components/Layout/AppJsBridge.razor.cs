namespace Boilerplate.Client.Core.Components.Layout;

public partial class AppJsBridge
{
    private DotNetObjectReference<AppJsBridge>? dotnetObj;
    private IAndroidAppWebOtpService? androidAppWebOtpService;
    private CancellationTokenSource? androidAppWebOtpCts;
    private IAndroidAppPhoneNumberHintService? androidAppPhoneNumberHintService;

    /// <summary>
    /// Once the page is first painted, registers a <see cref="DotNetObjectReference"/> to this component with the js code (See App.ts),
    /// so it can call .net methods. Routes renders it outside the key a soft restart changes, so the registration lasts as long as the app.
    /// </summary>
    protected override async Task OnAfterFirstRenderAsync()
    {
        await base.OnAfterFirstRenderAsync();

        dotnetObj = DotNetObjectReference.Create(this);

        // Optional: only the Android app registers these, and Scripts/AndroidAppWebOtp.ts and Scripts/AndroidAppPhoneNumberHint.ts
        // start only when they are there and supported.
        androidAppWebOtpService = ScopedServices.GetService<IAndroidAppWebOtpService>();
        androidAppPhoneNumberHintService = ScopedServices.GetService<IAndroidAppPhoneNumberHintService>();

        // This JavaScript call resolves at once, so awaited without a delay it would run in the first render's browser task.
        await Task.Delay(1);

        await JSRuntime.InvokeVoidAsync("App.registerJsBridge", dotnetObj, androidAppWebOtpService?.IsSupported is true, androidAppPhoneNumberHintService?.IsSupported is true);
    }


    /// <summary>
    /// you can add any other method like this to utilize the bridge between js and .net code.
    /// </summary>
    /// <inheritdoc cref="ClientAppMessages.SHOW_DEV_TOOLS"/>
    [JSInvokable(nameof(ShowDevTools))]
    public async Task ShowDevTools(string? panel)
    {
        PubSubService.Publish(ClientAppMessages.SHOW_DEV_TOOLS, panel);
    }

    [JSInvokable(nameof(PublishMessage))]
    public async Task PublishMessage(string message, string? payload)
    {
        PubSubService.Publish(message, payload);
    }

    [JSInvokable(nameof(ReceiveAndroidAppWebOtp))]
    public async Task<string?> ReceiveAndroidAppWebOtp()
    {
        // One wait at a time: a newer BitOtpInput (e.g. the second one on ConfirmPage) replaces the pending request.
        CancelAndroidAppWebOtp();

        using var cts = androidAppWebOtpCts = new CancellationTokenSource();

        try
        {
            return await androidAppWebOtpService!.ReceiveOtp(cts.Token);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception exp)
        {
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
            return null;
        }
        finally
        {
            if (androidAppWebOtpCts == cts)
            {
                androidAppWebOtpCts = null;
            }
        }
    }

    [JSInvokable(nameof(CancelAndroidAppWebOtp))]
    public void CancelAndroidAppWebOtp()
    {
        androidAppWebOtpCts?.Cancel();
    }

    [JSInvokable(nameof(GetAndroidAppPhoneNumberHint))]
    public async Task<string?> GetAndroidAppPhoneNumberHint()
    {
        try
        {
            return await androidAppPhoneNumberHintService!.GetPhoneNumber(CurrentCancellationToken);
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        catch (Exception exp)
        {
            ExceptionHandler.Handle(exp, ExceptionDisplayKind.None);
            return null;
        }
    }

    protected override async ValueTask DisposeAsync(bool disposing)
    {
        dotnetObj?.Dispose();
        CancelAndroidAppWebOtp();

        await base.DisposeAsync(disposing);
    }
}
