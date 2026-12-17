// [mirror] the reconnect card's script - keep in sync with:
// - src/LandingPage/Boilerplate.LandingPage.Client/wwwroot/scripts/landing.js
/// <reference path="typings.d.ts" />
// What CSS can't do for AppReconnectIndicator.razor, the reconnect state of a Blazor Server circuit: Blazor sets the
// state's class on it, and this answers the components-reconnect-state-changed events Blazor raises there with the
// attempt number in the page's own digits, the buttons, and another try once the tab is in sight again.
// Server.Web loads it with app.js and the Workbench with workbench.js. It listens on the document rather than on the
// indicator, which a static page doesn't have and an enhanced navigation from it to an interactive page brings in.
// https://learn.microsoft.com/aspnet/core/blazor/fundamentals/signalr#reflect-the-server-side-connection-state-in-the-ui

type ReconnectState = 'show' | 'hide' | 'retrying' | 'failed' | 'rejected' | 'paused' | 'resume-failed';

interface ReconnectStateChange {
    state: ReconnectState;
    currentAttempt?: number;
    /** Set on a pause the server asked for (See CircuitPauseOnShutdown). */
    remote?: boolean;
}

const stateClasses = ['show', 'hide', 'retrying', 'failed', 'rejected', 'paused', 'resume-failed'].map(state => `components-reconnect-${state}`);

/** The text each attempt line had when the page was rendered, to go back to once the attempts start over. */
const reconnectingTexts = new WeakMap<HTMLElement, string>();

/** The indicator that failed, tried again once the tab is in sight. */
let failedIndicator: HTMLElement | null = null;

const blazor = () => (window as any).Blazor;

function indicatorOf(target: EventTarget | null) {
    const indicator = target instanceof Element ? target.closest<HTMLElement>('#components-reconnect-modal') : null;

    return indicator?.classList.contains('app-reconnect') ? indicator : null;
}

function showAttempt(indicator: HTMLElement, currentAttempt?: number) {
    const attempt = indicator.querySelector<HTMLElement>('[data-reconnect-attempt]');
    if (attempt === null) return;

    if (reconnectingTexts.has(attempt) === false) {
        reconnectingTexts.set(attempt, attempt.textContent ?? '');
    }

    const reconnectingText = reconnectingTexts.get(attempt)!;
    const numberFormat = new Intl.NumberFormat(document.documentElement.lang || undefined);

    attempt.textContent = currentAttempt
        ? (attempt.dataset.reconnectAttempt ?? reconnectingText).replace('{0}', numberFormat.format(currentAttempt))
        : reconnectingText;
}

function setState(indicator: HTMLElement, state: ReconnectState) {
    indicator.classList.remove(...stateClasses);
    indicator.classList.add(`components-reconnect-${state}`);
}

function retryOnceVisible(indicator: HTMLElement | null) {
    document.removeEventListener('visibilitychange', retryWhenVisible);
    failedIndicator = indicator;

    if (indicator !== null) {
        document.addEventListener('visibilitychange', retryWhenVisible);
    }
}

function retryWhenVisible() {
    if (document.visibilityState === 'visible' && failedIndicator?.isConnected) {
        retry(failedIndicator);
    }
}

async function retry(indicator: HTMLElement) {
    retryOnceVisible(null);
    showAttempt(indicator);
    setState(indicator, 'show');

    try {
        // Connected again, Blazor hides the indicator itself.
        if (await blazor().reconnect()) return;

        // The server answered but no longer has this circuit: it is resumed from what the page kept, or the page starts over.
        if (await blazor().resumeCircuit()) {
            setState(indicator, 'hide');
        } else {
            location.reload();
        }
    } catch {
        // The server is still out of reach.
        setState(indicator, 'failed');
        retryOnceVisible(indicator);
    }
}

/**
 * The waits, in seconds, between the tries to resume a pause the server asked for while it restarts: about 3 minutes.
 * Each one varies by up to half either way, so the pages one restart paused don't all reach the next server at once.
 */
const resumeDelays = [1, 2, 3, 5, 5, 10, 10, 10, 15, 15, 30, 30, 30, 30];

/**
 * Blazor waits for the Resume button after a pause the server asked for. The server asks only when it stops, so this
 * resumes the circuit by itself, as a reconnect, once a server answers.
 */
async function resumeAfterServerPause(indicator: HTMLElement) {
    showAttempt(indicator);
    setState(indicator, 'show');

    for (let attempt = 1; attempt <= resumeDelays.length; attempt++) {
        await new Promise(resolve => setTimeout(resolve, resumeDelays[attempt - 1] * (0.5 + Math.random()) * 1000));
        if (indicator.isConnected === false) return;

        showAttempt(indicator, attempt);

        try {
            if (await blazor().resumeCircuit()) {
                setState(indicator, 'hide');
            } else {
                location.reload();
            }
            return;
        } catch {
            // The server is still out of reach.
        }
    }

    setState(indicator, 'resume-failed');
}

async function resume(indicator: HTMLElement) {
    try {
        if (await blazor().resumeCircuit() === false) {
            location.reload();
        }
    } catch {
        setState(indicator, 'resume-failed');
    }
}

// Blazor raises the event on the indicator without bubbling, so the document hears it while it is captured.
document.addEventListener('components-reconnect-state-changed', event => {
    const indicator = indicatorOf(event.target);
    if (indicator === null) return;

    const { state, currentAttempt, remote } = (event as CustomEvent<ReconnectStateChange>).detail;

    if (state === 'retrying') {
        showAttempt(indicator, currentAttempt);
    } else if (state === 'show' || state === 'hide') {
        showAttempt(indicator);
    }

    if (state === 'failed') {
        retryOnceVisible(indicator);
    } else if (state === 'hide') {
        retryOnceVisible(null);
    } else if (state === 'paused' && remote) {
        resumeAfterServerPause(indicator);
    } else if (state === 'rejected') {
        // The server answered but has neither the circuit nor its state, as after a restart: Blazor's own modal reloads here.
        location.reload();
    }
}, true);

/** Read by App.razor's start of Blazor Auto (AppReconnectIndicator.StartOnWebAssemblyKey). */
const startOnWebAssemblyKey = 'start-on-webassembly';

/** The longest the error card's Reload waits for Blazor Auto to download the WebAssembly app. */
const webAssemblyDownloadWait = 2 * 60 * 1000;

/**
 * The error card's Reload. A circuit can't start when the server is out of reach, or when the page the service worker
 * kept carries a ticket whose key the server no longer has, and a plain reload would get that same page back. Under
 * Blazor Auto the page downloads the WebAssembly app meanwhile, which needs no circuit: once Blazor notes its hash in
 * blazor-resource-hash (.NET 10 under blazor-resource-hash:<assembly> only), the page reloads, and Auto starts it on
 * WebAssembly from the service worker's cache, a device kept on Blazor Server included. Under Blazor Server, with no
 * WebAssembly app to start, bit Bswup empties the caches.
 */
async function reloadFresh(card: HTMLElement | null) {
    const autoStart = window.blazorAutoStart;
    if (autoStart === undefined) {
        if (window.BitBswup) {
            window.BitBswup.forceRefresh();
        } else {
            location.reload();
        }
        return;
    }

    card?.classList.add('app-circuit-error-starting');
    card?.setAttribute('aria-busy', 'true');

    const downloaded = () => Object.keys(localStorage)
        .some(key => key.startsWith('blazor-resource-hash') && localStorage.getItem(key) !== autoStart.resourceHashes[key]);

    const until = Date.now() + webAssemblyDownloadWait;
    while (downloaded() === false && Date.now() < until) {
        await new Promise(resolve => setTimeout(resolve, 500));
    }

    sessionStorage.setItem(startOnWebAssemblyKey, 'true');
    location.reload();
}

document.addEventListener('click', event => {
    const action = event.target instanceof Element ? event.target.closest<HTMLElement>('[data-reconnect-action]') : null;
    if (action?.dataset.reconnectAction === 'reload-fresh') {
        const card = action.closest<HTMLElement>('.app-circuit-error-card');
        if (card?.classList.contains('app-circuit-error-starting') !== true) {
            reloadFresh(card);
        }
        return;
    }

    const indicator = indicatorOf(action);
    if (action === null || indicator === null) return;

    switch (action.dataset.reconnectAction) {
        case 'retry': retry(indicator); break;
        case 'resume': resume(indicator); break;
        case 'reload': location.reload(); break;
    }
});

export { };
