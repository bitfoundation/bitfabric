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

/** AppClientCoordinator.StayOnBlazorServerKey, the mark of a device too slow for WebAssembly, which blazorStart.ts reads before each start. */
export const stayOnBlazorServerKey = 'stay-on-blazor-server';

/** What blazorStart.ts adds to the blazor-resource-hash keys it sets aside on a device kept on Blazor Server. */
export const setAsideSuffix = '.bak';

/**
 * The error card's Reload, for a page whose circuit can't start: the server is out of reach, or the page the service
 * worker kept carries a ticket the server can no longer read. WebAssembly needs neither.
 *
 * For example, a visitor opened the app last week, so their browser holds its WebAssembly files, and their slow phone is
 * kept on Blazor Server. Today the app's server can't be reached: the service worker shows the page it kept, and its
 * circuit can't start. After this Reload the page starts on WebAssembly from the worker's cache, so they can at least
 * read it, and StatusPageNotice, which asks the app's status page on another server, can tell them about the outage.
 *
 * Blazor Auto starts WebAssembly when the browser holds the app's hash under keys starting with blazor-resource-hash,
 * which blazorStart.ts sets aside on a device kept on Blazor Server: this puts them back and removes the device's mark, which
 * AppClientCoordinator sets again on that load if the device is still too slow. Without any key, the browser has never
 * downloaded the WebAssembly app, and it only reloads.
 */
function reloadAfterError() {
    const keys = Object.keys(localStorage).filter(key => key.startsWith('blazor-resource-hash'));

    for (const setAside of keys.filter(key => key.endsWith(setAsideSuffix))) {
        const key = setAside.slice(0, -setAsideSuffix.length);
        // A hash Auto's download wrote back on this visit is the newer one.
        if (localStorage.getItem(key) === null) {
            localStorage.setItem(key, localStorage.getItem(setAside)!);
        }
        localStorage.removeItem(setAside);
    }

    if (keys.length > 0) {
        localStorage.removeItem(stayOnBlazorServerKey);
    }

    location.reload();
}

document.addEventListener('click', event => {
    const action = event.target instanceof Element ? event.target.closest<HTMLElement>('[data-reconnect-action]') : null;
    if (action?.dataset.reconnectAction === 'reload-after-error') {
        reloadAfterError();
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
