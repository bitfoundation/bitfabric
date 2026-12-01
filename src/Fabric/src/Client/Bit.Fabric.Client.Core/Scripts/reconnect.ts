// What CSS can't do for AppReconnectIndicator.razor, the reconnect state of a Blazor Server circuit: Blazor sets the
// state's class on it, and this answers the components-reconnect-state-changed events Blazor raises there with the
// attempt number in the page's own digits, the buttons, and another try once the tab is in sight again.
// Server.Web loads it with app.js and the Workbench with workbench.js; a page without the indicator is left alone.
// https://learn.microsoft.com/aspnet/core/blazor/fundamentals/signalr#reflect-the-server-side-connection-state-in-the-ui

type ReconnectState = 'show' | 'hide' | 'retrying' | 'failed' | 'rejected' | 'paused' | 'resume-failed';

interface ReconnectStateChange {
    state: ReconnectState;
    currentAttempt?: number;
}

const stateClasses = ['show', 'hide', 'retrying', 'failed', 'rejected', 'paused', 'resume-failed'].map(state => `components-reconnect-${state}`);

function watchReconnectState(indicator: HTMLElement) {
    const blazor = () => (window as any).Blazor;
    const attempt = indicator.querySelector<HTMLElement>('[data-reconnect-attempt]');
    const reconnectingText = attempt?.textContent ?? '';
    const numberFormat = new Intl.NumberFormat(document.documentElement.lang || undefined);

    function showAttempt(currentAttempt?: number) {
        if (attempt === null) return;

        attempt.textContent = currentAttempt
            ? (attempt.dataset.reconnectAttempt ?? reconnectingText).replace('{0}', numberFormat.format(currentAttempt))
            : reconnectingText;
    }

    function setState(state: ReconnectState) {
        indicator.classList.remove(...stateClasses);
        indicator.classList.add(`components-reconnect-${state}`);
    }

    function retryOnceVisible() {
        if (document.visibilityState === 'visible') {
            retry();
        }
    }

    async function retry() {
        document.removeEventListener('visibilitychange', retryOnceVisible);
        showAttempt();
        setState('show');

        try {
            // Connected again, Blazor hides the indicator itself.
            if (await blazor().reconnect()) return;

            // The server answered but no longer has this circuit: it is resumed from what the page kept, or the page starts over.
            if (await blazor().resumeCircuit()) {
                setState('hide');
            } else {
                location.reload();
            }
        } catch {
            // The server is still out of reach.
            setState('failed');
            document.addEventListener('visibilitychange', retryOnceVisible);
        }
    }

    async function resume() {
        try {
            if (await blazor().resumeCircuit() === false) {
                location.reload();
            }
        } catch {
            setState('resume-failed');
        }
    }

    indicator.addEventListener('components-reconnect-state-changed', event => {
        const { state, currentAttempt } = (event as CustomEvent<ReconnectStateChange>).detail;

        if (state === 'retrying') {
            showAttempt(currentAttempt);
        } else if (state === 'show' || state === 'hide') {
            showAttempt();
        }

        if (state === 'failed') {
            document.addEventListener('visibilitychange', retryOnceVisible);
        } else if (state === 'hide') {
            document.removeEventListener('visibilitychange', retryOnceVisible);
        }
    });

    indicator.addEventListener('click', event => {
        switch ((event.target as Element).closest<HTMLElement>('[data-reconnect-action]')?.dataset.reconnectAction) {
            case 'retry': retry(); break;
            case 'resume': resume(); break;
            case 'reload': location.reload(); break;
        }
    });
}

function watchReconnectIndicator() {
    const indicator = document.getElementById('components-reconnect-modal');

    if (indicator?.classList.contains('app-reconnect')) {
        watchReconnectState(indicator);
    }
}

if (document.readyState === 'loading') {
    document.addEventListener('DOMContentLoaded', watchReconnectIndicator);
} else {
    watchReconnectIndicator();
}

export { };
