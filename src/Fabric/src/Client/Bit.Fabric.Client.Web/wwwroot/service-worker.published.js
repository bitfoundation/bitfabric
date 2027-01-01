// [mirror] push notification and notificationclick handlers - keep in sync with:
// - src/Client/Bit.Fabric.Client.Web/wwwroot/service-worker.js

// bit version: 12.0.0-pre-04
// https://github.com/bitfoundation/bitplatform/tree/develop/src/Bswup


self.addEventListener('push', function (event) {

    const eventData = event.data.json();

    event.waitUntil(self.registration.showNotification(eventData.title, {

        data: eventData.data,
        body: eventData.message,
        icon: '/images/icons/bit-icon-512.png'

    }));

});

// A click on a real-time message's notification lands here too where a page can't show one itself, as on Chrome for
// Android: Butil shows it through this worker there.
function isAppRelativeUrl(pageUrl) {
    try {
        return new URL(pageUrl, self.registration.scope).href.startsWith(self.registration.scope);
    } catch {
        return false;
    }
}

self.addEventListener('notificationclick', function (event) {
    event.notification.close();
    const pageUrl = event.notification.data?.pageUrl;
    if (pageUrl != null && isAppRelativeUrl(pageUrl)) {
        event.waitUntil(
            clients
                .matchAll({
                    type: 'window',
                    includeUncontrolled: true,
                })
                .then((clientList) => {
                    for (const client of clientList) {
                        if (!client.focus || !client.postMessage) continue;
                        client.postMessage({ key: 'PUBLISH_MESSAGE', message: 'NAVIGATE_TO', payload: pageUrl });
                        return client.focus();
                    }
                    return clients.openWindow(pageUrl);
                })
        );
    }
});


// One worker serves two hosts: Server.Web's App.razor registers it as service-worker.js?host=server-web-project, the standalone
// app's index.html without the query. Each host serves assets the other does not, and caching those would only 404.
const isServerHosted = new URL(self.location.href).searchParams.get('host') === 'server-web-project';

self.assetsInclude = [];
self.assetsExclude = [
    /bit\.blazorui\.fluent\.css$/,
    /bit\.blazorui\.fluent-dark\.css$/,
    /bit\.blazorui\.fluent-light\.css$/,
    /bit\.blazorui\.cupertino\.css$/,
    /bit\.blazorui\.material\.css$/,

    // country flags
    /_content\/Bit\.BlazorUI\.Extras\/flags/,
    /_content\/Bit\.BlazorUI\.Assets\/flags/,

    // The in-app dev tools, which nobody downloads before opening them (See AppDevTools)
    /Bit\.BevTools/,

    // The host's own configuration, which it answers with 404.
    /staticwebapp\.config\.json$/,

    // The standalone app's css bundle; Server.Web serves that css inside its own bundle below instead.
    ...(isServerHosted ? [/Bit.Fabric\.Client\.Web\.styles\.css$/, /^_framework\/blazor\.webassembly\.js$/] : [])
];
// Client.Web has no .razor.scss, so no Bit.Fabric.Client.Web.bundle.scp.css is built to list here.
self.externalAssets = [
    {
        "url": "/"
    },
    ...(isServerHosted ? [
        {
            url: "_framework/bit.blazor.web.es2019.js"
        },
        {
            "url": "Bit.Fabric.Server.Web.styles.css"
        }
    ] : [])
];

// What the server answers itself when somebody opens it in a tab. An address missing here opens the app instead.
self.serverHandledUrls = [
    /\/api\//,
    /\/odata\//,
    /\/core\//,
    /\/healthchecks-ui/,
    /\/bitfabric\//,
    /\/health/,
    /\/alive/,
    /\/swagger/,
    /\/scalar/,
    /\/signin-/,
    /\/oauth\//,
    /\/.well-known/,
    /\/sitemap\.xml/,
    /\/sitemap_index\.xml/,
    /\/robots\.txt/,
    /\/deployment-configuration(\?|$)/,
    /\/web-interop-app\.html/
];

// How the app loads, one of ServerWebSettings.cs's ServiceWorkerMode: App.razor passes WebAppRender:ServiceWorkerMode in this
// file's url. A change re-registers the service worker, so it applies on the app's next start.
// bit Fabric runs AlwaysPrerender (Server.Web's appsettings.json): Production and Test prerender, and the output cache and the
// CDN keep the public pages (AppResponseCache), so every load shows the page's latest content at once while the app starts, and
// costs the server no pre-render. A host that doesn't prerender gets the app shell, as with NoPrerender.
// Client.Web's own index.html, with no Server.Web in front of it, passes no mode, so it gets the default below.
self.mode = new URL(self.location.href).searchParams.get('mode') || 'AlwaysPrerender';

if (self.mode === 'AlwaysPrerender') {
    // The page kept with the files shows only when the server can't answer, at any address, so it is the app's empty shell.
    self.noPrerenderQuery = 'no-prerender=true';
}

if (isServerHosted && self.mode === 'FullOffline') {
    // The home page kept with the files is the one a visitor who isn't signed in sees, in the language picked on the device.
    const fetchWithCookies = self.fetch;
    self.fetch = async (request, init) => {
        if (!(request instanceof Request) || request.mode === 'navigate' || new URL(request.url).pathname !== '/')
            return fetchWithCookies(request, init);

        const url = new URL(request.url);
        const culture = (await self.cookieStore?.get('.AspNetCore.Culture'))?.value.match(/uic(?:=|%3D)([\w-]+)/i)?.[1];
        if (culture) url.searchParams.set('culture', culture);

        return fetchWithCookies(new Request(url, request), { ...init, credentials: 'omit' });
    };
}

self.enableCacheControl = false; // false means origin's cache headers are respected, true means service worker would manage the cache headers.

self.importScripts('_content/Bit.Bswup/bit-bswup.sw.js');
