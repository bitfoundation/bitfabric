using System.Runtime.CompilerServices;

namespace Bit.Fabric.LandingPage.Client.Components;

// [mirror] the lifecycle and the handled event handlers of the app's components - keep in sync with:
// - src/Client/Bit.Fabric.Client.Core/Components/AppComponentBase.cs
public partial class LandingComponentBase : ComponentBase, IAsyncDisposable
{
    [AutoInject] protected NavigationManager NavigationManager = default!;

    [AutoInject] protected IJSRuntime JSRuntime = default!;

    [AutoInject] protected IStringLocalizer<LandingStrings> Localizer = default!;

    [AutoInject] protected IPageCompleteness PageCompleteness = default!;

    [AutoInject] private ILogger<LandingComponentBase> logger = default!;

    protected static CultureInfo CurrentCulture => CultureInfo.CurrentUICulture;

    protected static string LocalUrl(string path) => LandingCultures.Localize(path, CultureInfo.CurrentUICulture);

    protected string AbsoluteUrl(string path) => new Uri(new Uri(NavigationManager.BaseUri), path.TrimStart('/')).ToString();

    private CancellationTokenSource? cts = new();
    protected CancellationToken CurrentCancellationToken
    {
        get
        {
            if (cts == null)
                throw new OperationCanceledException("Component already disposed.");
            cts.Token.ThrowIfCancellationRequested();
            return cts.Token;
        }
    }

    protected bool InPrerenderSession => RendererInfo.IsInteractive is false;

    protected sealed override async Task OnInitializedAsync()
    {
        try
        {
            await base.OnInitializedAsync();
            await OnInitAsync();
        }
        catch (Exception exp)
        {
            HandleException(exp);
        }
    }

    /// <summary>
    /// A safer alternative to <see cref="OnInitializedAsync"/> that handles every exception, so none reaches the error boundary.
    /// </summary>
    protected virtual Task OnInitAsync() => Task.CompletedTask;

    protected sealed override async Task OnParametersSetAsync()
    {
        try
        {
            await base.OnParametersSetAsync();
            await OnParamsSetAsync();
        }
        catch (Exception exp)
        {
            HandleException(exp);
        }
    }

    /// <summary>
    /// A safer alternative to <see cref="OnParametersSetAsync"/> that handles every exception, so none reaches the error boundary.
    /// </summary>
    protected virtual Task OnParamsSetAsync() => Task.CompletedTask;

    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        await base.OnAfterRenderAsync(firstRender);

        if (firstRender)
        {
            try
            {
                await OnAfterFirstRenderAsync();
            }
            catch (Exception exp)
            {
                HandleException(exp);
            }
        }
    }

    /// <summary>Runs once, after the first render, handling every exception, so none reaches the error boundary.</summary>
    protected virtual Task OnAfterFirstRenderAsync() => Task.CompletedTask;

    private bool isSettingParameters;
    private object? renderedParametersKey;

    /// <summary>
    /// Opt-in: what this component renders from its parameters, as a value tuple. A parameter update that leaves it as it
    /// was at the last render doesn't re-render the component. Null, the default, renders on every parameter update.
    /// </summary>
    protected virtual object? GetParametersRenderKey() => null;

    public override Task SetParametersAsync(ParameterView parameters)
    {
        if (renderedParametersKey is null)
        {
            var task = base.SetParametersAsync(parameters);
            renderedParametersKey = GetParametersRenderKey();
            return task;
        }

        isSettingParameters = true;
        try
        {
            return base.SetParametersAsync(parameters);
        }
        finally
        {
            isSettingParameters = false;
        }
    }

    protected override bool ShouldRender()
    {
        var key = GetParametersRenderKey();

        if (isSettingParameters)
        {
            isSettingParameters = false;

            if (key is not null && Equals(key, renderedParametersKey))
                return false;
        }

        renderedParametersKey = key;
        return true;
    }

    /// <summary>Runs the action, handling every exception, so none reaches the error boundary.</summary>
    public virtual Action WrapHandled(Action action, [CallerArgumentExpression(nameof(action))] string? argExpression = null)
    {
        return () =>
        {
            try
            {
                action();
            }
            catch (Exception exp)
            {
                HandleException(exp, argExpression);
            }
        };
    }

    /// <inheritdoc cref="WrapHandled(Action, string?)"/>
    public virtual Action<T> WrapHandled<T>(Action<T> func, [CallerArgumentExpression(nameof(func))] string? argExpression = null)
    {
        return e =>
        {
            try
            {
                func(e);
            }
            catch (Exception exp)
            {
                HandleException(exp, argExpression);
            }
        };
    }

    /// <inheritdoc cref="WrapHandled(Action, string?)"/>
    public virtual Func<Task> WrapHandled(Func<Task> func, [CallerArgumentExpression(nameof(func))] string? argExpression = null)
    {
        return async () =>
        {
            try
            {
                await func();
            }
            catch (Exception exp)
            {
                HandleException(exp, argExpression);
            }
        };
    }

    /// <inheritdoc cref="WrapHandled(Action, string?)"/>
    public virtual Func<Task<T>> WrapHandled<T>(Func<Task<T>> func, [CallerArgumentExpression(nameof(func))] string? argExpression = null)
    {
        return async () =>
        {
            try
            {
                return await func();
            }
            catch (Exception exp)
            {
                HandleException(exp, argExpression);
                return default!;
            }
        };
    }

    /// <inheritdoc cref="WrapHandled(Action, string?)"/>
    public virtual Func<T, Task> WrapHandled<T>(Func<T, Task> func, [CallerArgumentExpression(nameof(func))] string? argExpression = null)
    {
        return async e =>
        {
            try
            {
                await func(e);
            }
            catch (Exception exp)
            {
                HandleException(exp, argExpression);
            }
        };
    }

    /// <summary>Cancels whatever the component is still doing.</summary>
    protected async Task Abort()
    {
        if (cts == null)
            return;

        using var currentCts = cts;
        cts = new();

        await currentCts.CancelAsync();
    }

    private bool disposed;
    public async ValueTask DisposeAsync()
    {
        if (disposed) return;
        disposed = true;

        using var currentCts = cts;
        cts = null;

        if (currentCts is not null)
        {
            await currentCts.CancelAsync();
        }

        await DisposeAsync(true);

        GC.SuppressFinalize(this);
    }

    protected virtual ValueTask DisposeAsync(bool disposing) => ValueTask.CompletedTask;

    protected void HandleException(Exception exp, [CallerArgumentExpression(nameof(exp))] string? argExpression = null)
    {
        // A page left before its work ended is no failure
        if (exp is OperationCanceledException or TaskCanceledException && disposed)
            return;

        // Whatever failed is missing from the page being made
        if (InPrerenderSession)
        {
            PageCompleteness.MarkIncomplete();
        }

        logger.LogError(exp, "{Component} failed in {Expression} (prerendering: {InPrerenderSession}).", GetType().Name, argExpression, InPrerenderSession);
    }
}
