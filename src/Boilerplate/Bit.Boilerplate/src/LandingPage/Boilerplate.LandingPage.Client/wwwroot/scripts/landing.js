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

    // The error card's Reload. A circuit that can't start may come from the page the service worker kept, whose ticket names
    // a key the server no longer has, and a plain reload would get that same page back, so bit Bswup empties the caches first.
    function reloadFresh() {
        if (window.BitBswup) {
            window.BitBswup.forceRefresh();
        } else {
            location.reload();
        }
    }

    document.addEventListener('click', event => {
        const action = event.target instanceof Element ? event.target.closest('[data-reconnect-action]') : null;
        if (action?.dataset.reconnectAction === 'reload-fresh') {
            reloadFresh();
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
