
import { AndroidAppWebOtp } from './AndroidAppWebOtp';
import { AndroidAppPhoneNumberHint } from './AndroidAppPhoneNumberHint';

export class App {
    // For additional details, see the JsBridge.cs file.
    private static jsBridgeObj: DotNetObject;

    public static registerJsBridge(dotnetObj: DotNetObject, hasAndroidAppWebOtp: boolean, hasAndroidAppPhoneNumberHint: boolean) {
        App.jsBridgeObj = dotnetObj;

        if (hasAndroidAppWebOtp) {
            AndroidAppWebOtp.provide(dotnetObj);
        }

        if (hasAndroidAppPhoneNumberHint) {
            AndroidAppPhoneNumberHint.provide(dotnetObj);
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

    /** Below 960px, the styles' md breakpoint, the menu stays closed until it is opened (See IJSRuntimeExtensions.IsNarrowWindow). */
    public static isNarrowWindow() {
        return matchMedia('(max-width: 959px)').matches;
    }

    /** The channel a sign-in or approval window hands its answer over when its opener was cut (See WebInteropApp.handOver). */
    public static readonly externalCallbackChannel = 'bit-external-callback';

    private static externalCallbackExpectedUntil = 0;

    /**
     * Called by `DefaultExternalNavigationService.cs` when it opens a sign-in or approval window, so this page, and no
     * other tab of the app, takes the answer that comes back over `externalCallbackChannel`.
     */
    public static expectExternalCallback() {
        App.externalCallbackExpectedUntil = Date.now() + 30 * 60 * 1000;
    }

    /** True once for the window this page opened: a second answer, or one half an hour later, is nobody's. */
    public static takeExternalCallback() {
        if (Date.now() > App.externalCallbackExpectedUntil) return false;
        App.externalCallbackExpectedUntil = 0;
        return true;
    }

    /**
     * Calls `OnNearScreen` on `dotnetObj` each time `element` comes within `margin` of the part of the page that is on the
     * screen. It's measured against the element's nearest scrolling ancestor (BitAppShell's main, not the window): the
     * window's observer would see the element clipped by that ancestor, so its margin would never bring anything in early.
     * Called by `AppHomePictureSlot.razor.cs`, which calls `stop` on what this returns.
     */
    public static watchNearScreen(element: HTMLElement, dotnetObj: DotNetObject, margin: string) {
        let root = element.parentElement;
        while (root && /(auto|scroll|overlay)/.test(getComputedStyle(root).overflowY) === false) {
            root = root.parentElement;
        }
        if (root === document.documentElement || root === document.body) {
            root = null; // The window itself scrolls
        }

        const observer = new IntersectionObserver(entries => {
            if (entries.some(entry => entry.isIntersecting) === false) return;
            // The .NET object may already be gone along with its component
            dotnetObj.invokeMethodAsync('OnNearScreen').catch(() => { });
        }, { root, rootMargin: margin });

        observer.observe(element);

        return { stop: () => observer.disconnect() };
    }

    private static stylesheets = new Map<string, Promise<void>>();

    /**
     * Adds the stylesheet at `href` to the page's head once, however many times it is asked for, and resolves once it has
     * arrived (or failed to), so what it styles can wait for it and not show unstyled first. A failed one is tried again
     * the next time it is asked for. Called by `AppHomePictureSlot.razor.cs` for bit Blow's stylesheet.
     */
    public static addStylesheet(href: string) {
        let arrival = App.stylesheets.get(href);
        if (arrival) return arrival;

        arrival = new Promise<void>(resolve => {
            const link = document.createElement('link');
            link.rel = 'stylesheet';
            link.href = href;
            link.onload = () => resolve();
            link.onerror = () => {
                link.remove();
                App.stylesheets.delete(href);
                resolve();
            };
            document.head.appendChild(link);
        });

        App.stylesheets.set(href, arrival);
        return arrival;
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

