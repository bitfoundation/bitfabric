// bit version: 11.2.0
// https://github.com/bitfoundation/bitplatform/tree/develop/src/Bswup

self.assetsInclude = [];
// Country flags the landing page never shows, and link previews that only crawlers fetch
self.assetsExclude = [
    /_content\/Bit\.BlazorUI\.Extras\/flags/,
    /images\/og\//
];
// Files the server project serves, which the client's assets manifest doesn't list
self.externalAssets = [
    {
        url: "_framework/bit.blazor.web.es2019.js"
    },
    {
        url: "Bit.Fabric.LandingPage.Server.styles.css"
    }
];

self.serverHandledUrls = [
    /\/alive/,
    /\/health/,
    /\/.well-known/,
    /\/sitemap\.xml/,
    /\/sitemap_index\.xml/,
    // Text only the server writes: robots.txt, llms.txt, llms-full.txt, evaluate.txt and each page's copy for AI readers
    /\.txt(\?|$)/,
    /\/install\.(ps1|sh)(\?|$)/,
    /\/install\/bit-cli-version/
];

// Every page still comes prerendered from the server; only the app's files are served from the cache
self.mode = 'AlwaysPrerender';

self.enableCacheControl = false;

self.importScripts('_content/Bit.Bswup/bit-bswup.sw.js');
