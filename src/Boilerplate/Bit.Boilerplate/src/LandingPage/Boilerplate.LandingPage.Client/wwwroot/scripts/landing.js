// A browser can refuse storage, which Blazor Auto, and the page's own code, read without asking first: there they get one
// that lasts as long as the page
for (const name of ['localStorage', 'sessionStorage']) {
    try {
        if (window[name]) continue;
    } catch { /* Refused */ }

    const items = new Map();
    Object.defineProperty(window, name, {
        value: {
            getItem: key => items.get(key) ?? null,
            setItem: (key, value) => { items.set(key, `${value}`); },
            removeItem: key => { items.delete(key); }
        }
    });
}

window.landing = {
    // Each asset's download, so a caller asking while it's under way waits for the same one
    assets: new Map(),

    // Each once however often it's asked for, and a failed one again the next time
    loadAssets(styles, scripts) {
        const load = (tag, attributes, url, selector) => {
            const known = landing.assets.get(url);
            if (known) return known;

            // One the page itself carries
            if (document.querySelector(selector)) return Promise.resolve();

            const loading = new Promise((resolve, reject) => {
                const element = Object.assign(document.createElement(tag), attributes);

                element.onload = () => resolve();
                element.onerror = () => {
                    // Gone, so that asking again downloads it again rather than finding the element and taking it as loaded
                    element.remove();
                    landing.assets.delete(url);
                    reject(new Error(`Failed to load ${url}`));
                };

                (tag === 'link' ? document.head : document.body).appendChild(element);
            });

            landing.assets.set(url, loading);

            return loading;
        };

        return Promise.all([
            ...styles.map(href => load('link', { rel: 'stylesheet', href }, href, `link[href="${href}"]`)),
            ...scripts.map(src => load('script', { src }, src, `script[src="${src}"]`))
        ]);
    },

    // Clicks the toggle itself, so the component's own state changes, and only when it isn't already as asked
    setExpanded(selector, expanded) {
        const toggle = document.querySelector(selector);
        if (toggle && (toggle.getAttribute('aria-expanded') === 'true') !== expanded) {
            toggle.click();
        }
    },

    async press(selector, count, pause) {
        for (let pressed = 0; pressed < count; pressed++) {
            await new Promise(resolve => setTimeout(resolve, pause));
            // Looked up again for every press, as the one pressed last may be gone, like a checked-in guest's button
            const button = document.querySelector(selector);
            if (!button) return;
            button.click();
        }
    },

    // What only the next visit needs, which App.razor leaves idle in a template so it doesn't hold up this one
    prefetchNextVisit() {
        const links = document.getElementById('lp-next-visit');
        if (links) document.head.append(links.content.cloneNode(true));
    }
};

// "Skip to content" takes the focus along, which Blazor's own way with a link inside the page leaves on the link
document.addEventListener('click', event => {
    const main = event.target instanceof Element && event.target.closest('.lp-skip') ? document.getElementById('main') : null;
    if (!main) return;

    event.preventDefault();
    main.tabIndex = -1;
    main.focus();
}, true);

// An email address typed into the waiting list's form, kept in the tab: Blazor draws the fields again, empty, when it starts and
// when the page reloads, and WaitlistForm takes it back from here
(() => {
    const keep = input => {
        if (input instanceof Element && input.closest('.lp-waitlist-email')) sessionStorage.setItem('lp-waitlist-email', input.value);
    };

    document.addEventListener('input', event => keep(event.target), true);

    // Typed before this script arrived
    document.querySelectorAll('.lp-waitlist-email input').forEach(input => { if (input.value) keep(input); });
})();

// Back and Forward return to where the visitor was: the browser restores the position while the page being left is still
// shown, and gets no further down than that one is long
(() => {
    const positions = new Map();

    addEventListener('scroll', () => positions.set(location.href, scrollY), { passive: true });
    addEventListener('popstate', () => {
        const top = positions.get(location.href);
        if (top === undefined) return;

        const until = performance.now() + 3000;
        const restore = () => {
            if (document.documentElement.scrollHeight >= top + innerHeight) {
                scrollTo(0, top);
            } else if (performance.now() < until) {
                requestAnimationFrame(restore);
            }
        };

        requestAnimationFrame(restore);
    });
})();

// [mirror] the reconnect card's script - keep in sync with:
// - src/Client/Boilerplate.Client.Core/Scripts/reconnect.ts
// What CSS can't do for LandingReconnect.razor, the reconnect state of a Blazor Server circuit: Blazor sets the state's
// class on it, and this answers the components-reconnect-state-changed events Blazor raises there with the attempt number
// in the page's own digits, the buttons, and another try once the tab is in sight again. It listens on the document, so a
// card that an enhanced navigation brings in is followed too.
(() => {
    const stateClasses = ['show', 'hide', 'retrying', 'failed', 'rejected', 'paused', 'resume-failed'].map(state => `components-reconnect-${state}`);
    // The text each attempt line had when the page was rendered, to go back to once the attempts start over
    const reconnectingTexts = new WeakMap();
    // The card that failed, tried again once the tab is in sight
    let failedIndicator = null;

    const indicatorOf = target => {
        const indicator = target instanceof Element ? target.closest('#components-reconnect-modal') : null;
        return indicator?.classList.contains('lp-reconnect') ? indicator : null;
    };

    const showAttempt = (indicator, currentAttempt) => {
        const attempt = indicator.querySelector('[data-reconnect-attempt]');
        if (!attempt) return;

        if (!reconnectingTexts.has(attempt)) reconnectingTexts.set(attempt, attempt.textContent ?? '');

        const reconnectingText = reconnectingTexts.get(attempt);
        const numberFormat = new Intl.NumberFormat(document.documentElement.lang || undefined);

        attempt.textContent = currentAttempt
            ? (attempt.dataset.reconnectAttempt ?? reconnectingText).replace('{0}', numberFormat.format(currentAttempt))
            : reconnectingText;
    };

    const setState = (indicator, state) => {
        indicator.classList.remove(...stateClasses);
        indicator.classList.add(`components-reconnect-${state}`);
    };

    const retryWhenVisible = () => {
        if (document.visibilityState === 'visible' && failedIndicator?.isConnected) retry(failedIndicator);
    };

    const retryOnceVisible = indicator => {
        document.removeEventListener('visibilitychange', retryWhenVisible);
        failedIndicator = indicator;
        if (indicator) document.addEventListener('visibilitychange', retryWhenVisible);
    };

    const retry = async indicator => {
        retryOnceVisible(null);
        showAttempt(indicator);
        setState(indicator, 'show');

        try {
            // Connected again, Blazor hides the card itself
            if (await Blazor.reconnect()) return;

            // The server answered but no longer has this circuit: it is resumed from what the page kept, or the page starts over
            if (await Blazor.resumeCircuit()) {
                setState(indicator, 'hide');
            } else {
                location.reload();
            }
        } catch {
            // The server is still out of reach
            setState(indicator, 'failed');
            retryOnceVisible(indicator);
        }
    };

    const resume = async indicator => {
        try {
            if (await Blazor.resumeCircuit() === false) location.reload();
        } catch {
            setState(indicator, 'resume-failed');
        }
    };

    // Blazor raises the event on the card without bubbling, so the document hears it while it is captured
    document.addEventListener('components-reconnect-state-changed', event => {
        const indicator = indicatorOf(event.target);
        if (!indicator) return;

        const { state, currentAttempt } = event.detail;

        if (state === 'retrying') {
            showAttempt(indicator, currentAttempt);
        } else if (state === 'show' || state === 'hide') {
            showAttempt(indicator);
        }

        if (state === 'failed') {
            retryOnceVisible(indicator);
        } else if (state === 'hide') {
            retryOnceVisible(null);
        } else if (state === 'rejected') {
            // The server answered but has neither the circuit nor its state, as after a restart: Blazor's own modal reloads here
            location.reload();
        }
    }, true);

    // The error card's Reload, for a page whose circuit can't start: the server is out of reach, or the page a CDN kept
    // carries a ticket the server can no longer read. WebAssembly needs neither. Blazor Auto starts WebAssembly when the
    // browser holds the site's hash under keys starting with blazor-resource-hash, which the start below sets aside with .bak on a
    // device kept on Blazor Server: this puts them back and removes the device's mark, which LandingClientCoordinator sets
    // again on that load if the device is still too slow. Without any key, the browser has never downloaded the site, and
    // it only reloads.
    const reloadAfterError = () => {
        // Putting the hash back is best-effort: storage a browser refuses must not stop the reload
        try {
            const keys = Object.keys(localStorage).filter(key => key.startsWith('blazor-resource-hash'));

            for (const setAside of keys.filter(key => key.endsWith('.bak'))) {
                const key = setAside.slice(0, -'.bak'.length);
                // A hash Auto's download wrote back on this visit is the newer one
                if (localStorage.getItem(key) === null) {
                    localStorage.setItem(key, localStorage.getItem(setAside));
                }
                localStorage.removeItem(setAside);
            }

            if (keys.length > 0) {
                // LandingClientCoordinator.StayOnBlazorServerKey
                localStorage.removeItem('stay-on-blazor-server');
            }
        } finally {
            location.reload();
        }
    };

    document.addEventListener('click', event => {
        const action = event.target instanceof Element ? event.target.closest('[data-reconnect-action]') : null;
        if (action?.dataset.reconnectAction === 'reload-after-error') {
            reloadAfterError();
            return;
        }

        const indicator = indicatorOf(action);
        if (!action || !indicator) return;

        switch (action.dataset.reconnectAction) {
            case 'retry': retry(indicator); break;
            case 'resume': resume(indicator); break;
            case 'reload': location.reload(); break;
        }
    });
})();

// [mirror] which visits of Blazor Auto stay on Blazor Server - keep in sync with: src/Client/Boilerplate.Client.Core/Scripts/blazorStart.ts
(() => {
    const start = window.Blazor?.start;
    if (!start) return;

    //#if (framework == 'net11.0')
    // Whether the browser has the exception handling .NET's WebAssembly runtime needs. No browser API names it, so this asks
    // with a tiny module that uses it, as .NET's dotnet.js does: Chrome and Edge 137, Firefox 131, Safari 18.4
    const canRunWebAssembly = () =>
        typeof WebAssembly === 'object' && WebAssembly.validate(Uint8Array.from(atob('AGFzbQEAAAABBAFgAAADAgEAChABDgACaR9AAQMAAAsACxoL'), c => c.charCodeAt(0)));

    //#endif
    // Bswup calls Blazor.start itself. Blazor Auto starts WebAssembly when it finds its blazor-resource-hash keys, so they are
    // set aside before every start: the download Auto still runs on such a visit writes them back.
    Blazor.start = options => {
        // LandingClientCoordinator.StayOnBlazorServerKey
        if (localStorage.getItem('stay-on-blazor-server')
            //#if (framework == 'net11.0')
            || canRunWebAssembly() === false
            //#endif
        ) {
            for (const key of Object.keys(localStorage).filter(key => key.startsWith('blazor-resource-hash') && key.endsWith('.bak') === false)) {
                localStorage.setItem(`${key}.bak`, localStorage.getItem(key));
                localStorage.removeItem(key);
            }
        }

        return start(options);
    };
})();
