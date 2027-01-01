
import { AndroidAppWebOtp } from './AndroidAppWebOtp';
import { AndroidAppPhoneNumberHint } from './AndroidAppPhoneNumberHint';

export class App {
    // For additional details, see the JsBridge.cs file.
    private static jsBridgeObj: DotNetObject;

    public static registerJsBridge(dotnetObj: DotNetObject, hasAndroidAppWebOtp: boolean, hasAndroidAppPhoneNumberHint: boolean) {
        App.jsBridgeObj = dotnetObj;
        // The page answers now. Hidden, not removed: Blazor adds what comes at the page's end before this element (See AppStartIndicator.razor).
        document.getElementById('app-starting')?.style.setProperty('display', 'none');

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

    private static messagesCount = 0;

    /** Gives each invalid field its message as its description, for a screen reader, and takes the user to the first of them (See AppDataAnnotationsValidator.cs). */
    public static focusInvalidField(validatorId: string) {
        const form = document.getElementById(validatorId)?.closest('form');
        if (!form) return;

        for (const message of form.querySelectorAll('.validation-message')) {
            let place = message.previousElementSibling;
            while (place?.classList.contains('validation-message')) place = place.previousElementSibling;

            const field = place?.matches('[aria-invalid=true]') ? place : place?.querySelector('[aria-invalid=true]');
            if (!field) continue;

            message.id ||= `validation-message-${++App.messagesCount}`;
            const descriptions = (field.getAttribute('aria-describedby') ?? '').split(' ').filter(id => id !== message.id && document.getElementById(id));
            field.setAttribute('aria-describedby', [...descriptions, message.id].join(' '));
        }

        // A group of choices is marked invalid as a whole, so the focus goes to the first of them.
        [...form.querySelectorAll<HTMLElement>('input, textarea, button, [tabindex], [contenteditable]')]
            .find(field => field.closest('[aria-invalid=true]'))?.focus();
    }

    /** What only the next visit needs, which App.razor leaves idle in a template so it doesn't hold up this one. */
    public static prefetchNextVisit() {
        const links = document.querySelector<HTMLTemplateElement>('#next-visit');
        if (links) document.head.append(links.content.cloneNode(true));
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

    /* Checks for and applies updates if available.
       Called by `WebAppUpdateService.cs` when the user clicks the app version in `AppShell.razor`
       or when `ForceUpdateSnackbar.razor` appears after a forced update. */
    public static async tryUpdatePwa(autoReload: boolean) {
        const bswup = window.BitBswup; // https://bitplatform.dev/bswup
        if (!bswup) return;

        // Without a service worker, as in a private window, a reload brings the newest version.
        const registration = await navigator.serviceWorker?.getRegistration();
        if (autoReload && registration === undefined) return location.reload();

        if (autoReload) {
            if (await bswup.skipWaiting()) return; // Use new service worker if available and reload the page.
        }

        const bswupProgress = window.BitBswupProgress;
        if (!bswupProgress) return;

        bswupProgress.config({ autoReload });

        await bswup.checkForUpdate();

        // With nothing newer there, a version that comes later doesn't reload the page by itself.
        if (!registration?.installing && !registration?.waiting) bswupProgress.config({ autoReload: false });
    }
}

