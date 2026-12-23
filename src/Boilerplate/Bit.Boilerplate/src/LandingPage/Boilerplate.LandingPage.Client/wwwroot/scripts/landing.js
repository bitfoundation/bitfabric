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
    }
};

// A link to another page of the site, and the browser's Back and Forward, fade into it. The page being left stays on screen
// until the next one has its content and the pictures in sight: Blazor removes a page before the next one has read its
// content, so an empty page, then empty picture frames, would flash between the two otherwise.
(() => {
    if (!document.startViewTransition) return;

    // In milliseconds. The page takes no input while it waits, so a slow connection gets the next page as far as it is
    const contentLimit = 800;
    const picturesLimit = 400;

    const wait = duration => new Promise(resolve => setTimeout(resolve, duration));

    const nextPage = () => {
        const heading = document.querySelector('main h1');
        const text = heading?.textContent;
        let observer;

        const shown = new Promise(resolve => {
            observer = new MutationObserver(() => {
                const next = document.querySelector('main h1');
                if (next && (next !== heading || next.textContent !== text)) resolve();
            });
            observer.observe(document.body, { childList: true, characterData: true, subtree: true });
        });

        return Promise.race([shown, wait(contentLimit)]).finally(() => observer.disconnect());
    };

    const picturesInSight = () => {
        const pictures = [...document.querySelectorAll('main img')].filter(picture => {
            const box = picture.getBoundingClientRect();
            return box.height > 0 && box.top < innerHeight && box.bottom > 0;
        });

        // A lazy picture starts loading only once it is about to be painted, and nothing is until the fade starts
        for (const picture of pictures) picture.loading = 'eager';

        return Promise.race([Promise.allSettled(pictures.map(picture => picture.decode())), wait(picturesLimit)]);
    };

    let isPassedOn = false;

    // The event goes on, to the components and to Blazor, only once the browser has its picture of the page being left
    const fade = (event, passOn, scroll) => {
        event.preventDefault();
        event.stopImmediatePropagation();

        const transition = document.startViewTransition(async () => {
            const shown = nextPage();

            isPassedOn = true;
            try {
                passOn();
            } finally {
                isPassedOn = false;
            }

            await shown;
            scroll?.();
            await picturesInSight();
        });

        // A fade the browser skips, as for a second click during the first one's, only loses the effect
        for (const step of [transition.ready, transition.finished]) step.catch(() => { });
    };

    window.addEventListener('click', event => {
        if (isPassedOn || event.button !== 0 || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;

        const link = event.target instanceof Element ? event.target.closest('a[href]') : null;
        if (!link || (link.target && link.target !== '_self') || link.hasAttribute('download')
            || link.origin !== location.origin || link.pathname === location.pathname || link.hash) return;

        // Blazor's own scroll to the top is as smooth as the page's links to its sections, and would run after the fade
        fade(event, () => event.target.dispatchEvent(new MouseEvent('click', event)), () => scrollTo({ top: 0, behavior: 'instant' }));
    }, true);

    // The address being left, which popstate doesn't tell: the browser raises this one first
    let leftPath = null;
    window.navigation?.addEventListener('currententrychange', ({ from }) => leftPath = from.url && new URL(from.url).pathname);

    window.addEventListener('popstate', event => {
        // A browser that animates the move itself, as an iPhone does for a swipe, needs no second fade
        if (isPassedOn || !leftPath || leftPath === location.pathname || event.hasUAVisualTransition) return;

        fade(event, () => window.dispatchEvent(new PopStateEvent('popstate', { state: event.state })));
    }, true);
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
