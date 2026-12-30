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

        //#if (framework == 'net11.0')
        // .NET's WebAssembly runtime needs exnref: Chrome and Edge 137, Firefox 131, Safari 18.4.
        const isTooOld = BitButil.webAssembly.isFeatureSupported('exnref') === false;

        // An interactive page without the reconnect card (See App.razor) runs on WebAssembly alone.
        const card = document.getElementById('app-starting');
        if (isTooOld && card !== null && document.getElementById('components-reconnect-modal') === null) {
            card.classList.add('too-old');
            return Promise.resolve();
        }
        //#endif

        if (localStorage.getItem(stayOnBlazorServerKey) !== null
            //#if (framework == 'net11.0')
            || isTooOld
            //#endif
        ) {
            keepOnBlazorServer();
        }

        return start(withVisitor(options));
    };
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
function findCulture() {
    const url = new URL(location.href);
    const cookie = document.cookie.match(/\.AspNetCore\.Culture=[^;]*uic(?:=|%3D)([\w-]+)/i)?.[1];

    return [url.searchParams.get('culture'), url.pathname.split('/')[1], cookie]
        .map(name => cultures.find(culture => culture.toLowerCase() === name?.toLowerCase()))
        .find(culture => culture !== undefined);
}

function withVisitor(options?: any) {
    const culture = findCulture();

    return {
        ...options,
        // blazor.webassembly.js reads this one, and blazor.web.js the two below.
        ...(culture && { applicationCulture: culture, webAssembly: { ...options?.webAssembly, applicationCulture: culture } }),
        circuit: {
            ...options?.circuit,
            configureSignalR: (builder: any) => {
                options?.circuit?.configureSignalR?.(builder);
                // A circuit's WebSocket request says nothing else of the page's culture (See UseLocalization) or the visitor's time zone.
                const visitor = new URLSearchParams({ 'time-zone': localStorage.getItem('time-zone') ?? Intl.DateTimeFormat().resolvedOptions().timeZone });
                if (culture) visitor.set('culture', culture);
                builder.withUrl(`_blazor?${visitor}`);
            }
        }
    };
}
