//+:cnd:noEmit
// [mirror] which visits of Blazor Auto stay on Blazor Server - keep in sync with:
// - src/LandingPage/Boilerplate.LandingPage.Server/Components/App.razor
/// <reference path="typings.d.ts" />

import { setAsideSuffix, stayOnBlazorServerKey } from './reconnect';

// Bswup calls Blazor.start itself, once the page has fully arrived, so what a start needs is added to it here. The page
// passes what only it knows on this script's own tag: data-cultures, the app's cultures, and data-blazor-auto, set when
// Blazor Auto picks where the visit runs.
const { cultures = '', blazorAuto } = (document.currentScript as HTMLScriptElement | null)?.dataset ?? {};
const blazor = (window as any).Blazor;
const start = blazor?.start;

if (start) {
    blazor.start = (options?: any) => {
        // A page that calls NotFound() after its html started streaming leaves this message, on which Blazor.start fails (See specs/workarounds.md).
        document.querySelector('blazor-ssr template[type="not-found"]')?.remove();

        if (blazorAuto !== undefined && (localStorage.getItem(stayOnBlazorServerKey) !== null || canRunWebAssembly() === false)) {
            keepOnBlazorServer();
        }

        return start(withCulture(options));
    };
}

/**
 * Whether the browser has what .NET's WebAssembly runtime needs, asked with the same small modules as the runtime's own
 * dotnet.js. Without it, a page Blazor Auto starts on WebAssembly never becomes interactive.
 */
function canRunWebAssembly() {
    return typeof WebAssembly === 'object' && [
        // SIMD
        [0, 97, 115, 109, 1, 0, 0, 0, 1, 5, 1, 96, 0, 1, 123, 3, 2, 1, 0, 10, 10, 1, 8, 0, 65, 0, 253, 15, 253, 98, 11],
        //#if (framework == 'net10.0')
        // Exception handling: Chrome and Edge 95, Firefox 100, Safari 15.2
        [0, 97, 115, 109, 1, 0, 0, 0, 1, 4, 1, 96, 0, 0, 3, 2, 1, 0, 10, 8, 1, 6, 0, 6, 64, 25, 11, 11],
        //#endif
        //#if (framework == 'net11.0')
        // Exception handling with exnref: Chrome and Edge 137, Firefox 131, Safari 18.4
        [0, 97, 115, 109, 1, 0, 0, 0, 1, 4, 1, 96, 0, 0, 3, 2, 1, 0, 10, 16, 1, 14, 0, 2, 105, 31, 64, 1, 3, 0, 0, 11, 0, 11, 26, 11],
        //#endif
    ].every(module => WebAssembly.validate(new Uint8Array(module)));
}

/**
 * Without its blazor-resource-hash keys (.NET 10 writes blazor-resource-hash:<assembly>, .NET 11 that and
 * blazor-resource-hash), Blazor Auto runs a visit on Blazor Server. They are set aside before every start of a device
 * AppClientCoordinator found too slow for WebAssembly, or whose browser can't run it, since the download Auto still runs
 * on such a visit writes them back. The error card's Reload puts them back (See reconnect.ts).
 */
function keepOnBlazorServer() {
    for (const key of Object.keys(localStorage).filter(key => key.startsWith('blazor-resource-hash') && key.endsWith(setAsideSuffix) === false)) {
        localStorage.setItem(key + setAsideSuffix, localStorage.getItem(key)!);
        localStorage.removeItem(key);
    }
}

/**
 * The culture the app starts in, so the browser downloads only that culture's ICU data (See CultureService.IsCultureDataLoaded).
 * It is read from the address and the culture cookie the way Client.Web's Program.cs reads it, rather than passed by the
 * page, since the service worker and a shared cache serve a page whichever culture it was rendered in.
 *
 * A circuit is told the same culture: its WebSocket request carries no culture in its path and no Referer, and would run in
 * whatever the culture cookie or the browser languages say, which a page served for a shared cache never sets.
 * QueryStringRequestCultureProvider reads it (See UseLocalization).
 */
function withCulture(options?: any) {
    const url = new URL(location.href);
    const culture = supportedCulture(url.searchParams.get('culture')) ?? supportedCulture(url.pathname.split('/')[1]) ?? supportedCulture(cultureOfCookie());
    if (culture === undefined) return options;

    return {
        ...options,
        // blazor.webassembly.js reads this one, and blazor.web.js the two below.
        applicationCulture: culture,
        circuit: {
            ...options?.circuit,
            configureSignalR: (builder: any) => {
                options?.circuit?.configureSignalR?.(builder);
                builder.withUrl(`_blazor?culture=${culture}`);
            }
        },
        webAssembly: { ...options?.webAssembly, applicationCulture: culture }
    };
}

function supportedCulture(name?: string | null) {
    return cultures.split(',').find(culture => culture !== '' && culture.toLowerCase() === name?.toLowerCase());
}

function cultureOfCookie() {
    const cookie = document.cookie.split('; ').find(cookie => cookie.startsWith('.AspNetCore.Culture='));

    try {
        return decodeURIComponent(cookie?.slice(cookie.indexOf('=') + 1) ?? '').split('|uic=')[1];
    } catch {
        return undefined;
    }
}
