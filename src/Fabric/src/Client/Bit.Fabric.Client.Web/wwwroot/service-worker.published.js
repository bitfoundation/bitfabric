// [mirror] push notification and notificationclick handlers - keep in sync with:
// - src/Client/Bit.Fabric.Client.Web/wwwroot/service-worker.js

// bit version: 11.1.0-pre-01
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

    // country flags
    /_content\/Bit\.BlazorUI\.Extras\/flags/,
    /_content\/Bit\.BlazorUI\.Assets\/flags/,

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
    /\/hangfire/,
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
    /\/status\/[^/?#]+(\?|$)/,
    /\/llms-full(\?|$)/
];

// self.mode = 'FullOffline'; // Traditional PWA app that **first** downloads all assets and **then** runs the app.
// This ensures the app won't break if network connectivity is lost and the user navigates to a new page requiring lazy-loaded JS/WASM/image files.
// Recommended if the app primarily uses PWA for offline support and has local/offline database such as IndexedDB or SQLite (check out Bit.Bsqlite)
// Demo: https://todo-offline.bitfabric.co/offline-todo

// self.mode = 'NoPrerender'; // Modern PWA app that **starts immediately** and lazy-loads assets as needed.
// If network connectivity is lost and the user navigates to a new page requiring lazy-loaded JS/WASM/image files, the app might break.
// Recommended if the app uses PWA for benefits other than offline support, such as installability, push notifications, etc.
// Demo: https://adminpanel.bitfabric.co/

// Production and Test prerender (Server.Web's appsettings.Production.json and appsettings.Test.json), and Bswup gives this mode the
// same settings as NoPrerender, so a host that doesn't runs as it did: the first visit gets the server's page, later ones the cached app.
self.mode = 'InitialPrerender'; // If pre-rendering is enabled in the `Server.Web` configuration, this mode fetches the site's document only on the first load of the app.
// Useful for SEO-friendly apps, and to display content on the initial visit while files download. Subsequent visits avoid server pressure from pre-rendering.
// Demo: https://bitfabric.co/

// self.mode = 'AlwaysPrerender'; // If pre-rendering is enabled in the Server.Web configuration, this mode fetches the site's document on every load of the app.
// The reason behind fetching the document on every app load is that Blazor WebAssembly's runtime might takes some time to kick in on low-end mobile devices,
// so if the user refreshes the page or visits a new page, it shows the pre-rendered document while the Blazor WebAssembly runtime is loading.
// Downside: Increases server load due to frequent pre-rendering.
// Demo: https://sales.bitfabric.co/

// Blazor Server and Auto, which Server.Web's App.razor marks with circuit=true in this worker's address: their pages
// carry the ticket a circuit starts with, and ASP.NET Core lets it live 5 minutes after the page is rendered, with no
// setting to change it. A page this worker kept any longer could no longer start the app, so forcePrerender takes
// every page from the server: pre-rendered with its data when Server.Web's WebAppRender.PrerenderEnabled is true, the
// bare app shell when it's false. The kept copy is served only when the server can't answer.
if (isServerHosted && new URL(self.location.href).searchParams.get('circuit') === 'true') {
    self.forcePrerender = true;
}

self.enableCacheControl = false; // false means origin's cache headers are respected, true means service worker would manage the cache headers.

self.importScripts('_content/Bit.Bswup/bit-bswup.sw.js');
