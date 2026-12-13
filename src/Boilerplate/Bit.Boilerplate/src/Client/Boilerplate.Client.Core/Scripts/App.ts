//+:cnd:noEmit

import { AndroidAppWebOtp } from './AndroidAppWebOtp';

export class App {
    // For additional details, see the JsBridge.cs file.
    private static jsBridgeObj: DotNetObject;

    public static registerJsBridge(dotnetObj: DotNetObject, hasAndroidAppWebOtp: boolean) {
        App.jsBridgeObj = dotnetObj;

        if (hasAndroidAppWebOtp) {
            AndroidAppWebOtp.provide(dotnetObj);
        }
    }

    /** Opens BevTools on the app's own panel, or on `panel`: a panel's id, optionally followed by a filter ('logs level:error'). */
    public static showDevTools(panel?: string) {
        return App.jsBridgeObj?.invokeMethodAsync('ShowDevTools', panel ?? null);
    }

    public static publishMessage(message: string, payload: unknown) {
        return App.jsBridgeObj?.invokeMethodAsync('PublishMessage', message, payload);
    }

    /** Reads the key from localStorage, or else from sessionStorage, in one go. */
    public static getStorageItem(key: string) {
        return localStorage.getItem(key) ?? sessionStorage.getItem(key);
    }

    /**
     * Called by Client.Web's `Program.cs` as a page starts on WebAssembly, which has no circuit: Blazor WebAssembly shows the
     * circuit's error card (See `AppReconnectIndicator.razor`) for every critical log, even of an exception the app caught.
     */
    public static removeCircuitCards() {
        document.getElementById('components-reconnect-modal')?.remove();
        document.getElementById('blazor-error-ui')?.remove();
    }

    /* Checks for and applies updates if available.
       Called by `WebAppUpdateService.cs` when the user clicks the app version in `AppShell.razor`
       or when `ForceUpdateSnackbar.razor` appears after a forced update. */
    public static async tryUpdatePwa(autoReload: boolean) {
        const bswup = window.BitBswup; // https://bitplatform.dev/bswup
        if (!bswup) return;

        if (autoReload) {
            if (await bswup.skipWaiting()) return; // Use new service worker if available and reload the page.
        }

        const bswupProgress = window.BitBswupProgress;
        if (!bswupProgress) return;

        bswupProgress.config({ autoReload });

        bswup.checkForUpdate();
    }
}

