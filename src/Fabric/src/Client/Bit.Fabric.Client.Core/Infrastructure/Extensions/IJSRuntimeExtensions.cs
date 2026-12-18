namespace Microsoft.JSInterop;

public static partial class IJSRuntimeExtensions
{
    extension(IJSRuntime jsRuntime)
    {

        /// <summary>
        /// The return value would be false during pre-rendering
        /// </summary>
        public bool IsInitialized()
        {
            return jsRuntime is not null && jsRuntime.IsRuntimeInvalid() is false;
        }

        /// <summary>
        /// Whether the window is narrower than 960px, where the menu stays closed until it is opened. Only WebAssembly can
        /// ask the browser before a render, so elsewhere it's false.
        /// </summary>
        public bool IsNarrowWindow()
        {
            return jsRuntime is IJSInProcessRuntime inProcessRuntime && inProcessRuntime.Invoke<bool>("App.isNarrowWindow");
        }
    }
}
