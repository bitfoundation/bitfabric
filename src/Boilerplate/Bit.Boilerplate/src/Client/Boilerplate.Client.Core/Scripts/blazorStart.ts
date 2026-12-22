//+:cnd:noEmit
// [mirror] which visits of Blazor Auto stay on Blazor Server - keep in sync with:
// - src/LandingPage/Boilerplate.LandingPage.Client/wwwroot/scripts/landing.js
/// <reference path="typings.d.ts" />

import { setAsideSuffix, stayOnBlazorServerKey } from './reconnect';

// The app's cultures, which the page passes on this script's own tag.
const cultures = (document.currentScript as HTMLScriptElement | null)?.dataset.cultures?.split(',') ?? [];

// Bswup calls Blazor.start itself, so what a start needs is added to it here.
const blazor = (window as any).Blazor;
const start = blazor?.start;

if (start) {
    blazor.start = (options?: any) => {
        // A page that calls NotFound() after its html started streaming leaves this message, on which Blazor.start fails (See specs/workarounds.md).
        document.querySelector('blazor-ssr template[type="not-found"]')?.remove();

        if (localStorage.getItem(stayOnBlazorServerKey) !== null || canRunWebAssembly() === false) {
            keepOnBlazorServer();
        }

        return start(withCulture(options));
    };
}

/** Whether the browser has the exception handling .NET's WebAssembly runtime needs. */
function canRunWebAssembly() {
    return typeof WebAssembly === 'object'
        //#if (framework == 'net10.0')
        // Chrome and Edge 95, Firefox 100, Safari 15.2
        && 'Tag' in WebAssembly
        //#endif
        //#if (framework == 'net11.0')
        // No browser API names it, so this asks with a tiny module that uses it, as .NET's dotnet.js does: Chrome and Edge 137, Firefox 131, Safari 18.4.
        && WebAssembly.validate(Uint8Array.from(atob('AGFzbQEAAAABBAFgAAADAgEAChABDgACaR9AAQMAAAsACxoL'), c => c.charCodeAt(0)))
        //#endif
        ;
}

/**
 * Blazor Auto starts WebAssembly when it finds its blazor-resource-hash keys, so they are set aside before every start: the
 * download Auto still runs on such a visit writes them back. The error card's Reload puts them back (See reconnect.ts).
 */
function keepOnBlazorServer() {
    for (const key of Object.keys(localStorage).filter(key => key.startsWith('blazor-resource-hash') && key.endsWith(setAsideSuffix) === false)) {
        localStorage.setItem(key + setAsideSuffix, localStorage.getItem(key)!);
        localStorage.removeItem(key);
    }
}

/**
 * The culture the app starts in, so the browser downloads only its ICU data (See CultureService.IsCultureDataLoaded). It is
 * read here the way Client.Web's Program.cs reads it, since a cached page is served whichever culture it was rendered in.
 */
function withCulture(options?: any) {
    const url = new URL(location.href);
    const cookie = document.cookie.match(/\.AspNetCore\.Culture=[^;]*uic(?:=|%3D)([\w-]+)/i)?.[1];
    const culture = [url.searchParams.get('culture'), url.pathname.split('/')[1], cookie]
        .map(name => cultures.find(culture => culture.toLowerCase() === name?.toLowerCase()))
        .find(culture => culture !== undefined);

    if (culture === undefined) return options;

    return {
        ...options,
        // blazor.webassembly.js reads this one, and blazor.web.js the two below.
        applicationCulture: culture,
        webAssembly: { ...options?.webAssembly, applicationCulture: culture },
        circuit: {
            ...options?.circuit,
            configureSignalR: (builder: any) => {
                options?.circuit?.configureSignalR?.(builder);
                // A circuit's WebSocket request says nothing else of the page's culture (See UseLocalization).
                builder.withUrl(`_blazor?culture=${culture}`);
            }
        }
    };
}
