// [mirror] push notification and notificationclick handlers - keep in sync with:
// - src/Client/Bit.Fabric.Client.Web/wwwroot/service-worker.js

// bit version: 12.0.0-pre-01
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

    // Host configuration, not app assets: the host consumes them and answers 404, which stalls the offline install.
    /staticwebapp\.config\.json$/,
    /_headers$/,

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
    // Text only the server writes: robots.txt, llms.txt, llms-full.txt, evaluate.txt and each page's copy for AI readers
    // (/index.txt, /pricing.txt, ...). Without this a returning visitor opening one got the app instead.
    /\.txt(\?|$)/,
    /\/install\.(ps1|sh)(\?|$)/,
    /\/deployment-configuration(\?|$)/,
    /\/web-interop-app\.html/
];

// Pages only the server renders ([ExcludeFromInteractiveRouting]): opening one goes to the server, not to the cached app.
self.serverRenderedUrls = [
    /\/llms-full(\?|$)/
];

// How the app loads, from the App settings page's Advanced group (WebAppRender:ServiceWorkerMode), which App.razor passes in
// this file's url. A change re-registers the service worker, so it applies on the app's next start. The modes:
//
// 'FullOffline': A traditional PWA app that **first** downloads all assets and **then** runs the app.
// This ensures the app won't break if network connectivity is lost and the user navigates to a new page requiring lazy-loaded JS/WASM/image files.
// Recommended if the app primarily uses PWA for offline support and keeps its data on the device (check out Bit.Bsync)
// Demo: https://todo-offline.bitfabric.co/offline-todo
//
// 'NoPrerender': A modern PWA app that **starts immediately** and lazy-loads assets as needed.
// If network connectivity is lost and the user navigates to a new page requiring lazy-loaded JS/WASM/image files, the app might break.
// Recommended if the app uses PWA for benefits other than offline support, such as installability, push notifications, etc.
// Demo: https://adminpanel.bitfabric.co/
//
// 'InitialPrerender': If pre-rendering is enabled in the `Server.Web` configuration, this mode fetches the site's document only on the first load of the app.
// Useful for SEO-friendly apps, and to display content on the initial visit while files download. Subsequent visits avoid server pressure from pre-rendering.
// Demo: https://todo.bitfabric.co/
//
// 'AlwaysPrerender': If pre-rendering is enabled in the Server.Web configuration, this mode fetches the site's document on every load of the app.
// The reason behind fetching the document on every app load is that Blazor WebAssembly's runtime might takes some time to kick in on low-end mobile devices,
// so if the user refreshes the page or visits a new page, it shows the pre-rendered document while the Blazor WebAssembly runtime is loading.
// Downside: Increases server load due to frequent pre-rendering.
// Demo: https://sales.bitfabric.co/
//
// bit Fabric runs AlwaysPrerender (Server.Web's appsettings.json): Production and Test prerender, and the output cache and the
// CDN keep the public pages (AppResponseCache), so every load shows the page's latest content at once while the app starts, and
// costs the server no pre-render. A host that doesn't prerender gets the app shell, as with NoPrerender.
// Client.Web's own index.html, with no Server.Web in front of it, passes no mode, so it gets the default below.
self.mode = new URL(self.location.href).searchParams.get('mode') || 'AlwaysPrerender';

self.enableCacheControl = false; // false means origin's cache headers are respected, true means service worker would manage the cache headers.

self.importScripts('_content/Bit.Bswup/bit-bswup.sw.js');
