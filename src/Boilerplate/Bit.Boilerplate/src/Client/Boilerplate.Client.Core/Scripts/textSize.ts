//+:cnd:noEmit
// The text size someone set on their iPhone or iPad, which reaches a page only through the system font keywords: a probe reads
// Body in it, and the page's text grows by its ratio to the usual size, up to the last size before the accessibility sizes.

const defaultBody = 17;
const largestBody = 23;
//#if (theme == "Glass")
const smallestBody = 14;
//#endif

function followTextSize() {
    const probe = document.createElement('span');
    probe.style.cssText = 'font: -apple-system-body; position: absolute; visibility: hidden;';
    document.body.appendChild(probe);
    const body = parseFloat(getComputedStyle(probe).fontSize);
    probe.remove();

    if (Number.isFinite(body) === false || body <= 0) return;

    const root = document.documentElement;
    //#if (theme == "Glass")
    // Glass sizes its letters alone, both ways (See glass-pt).
    if (root.getAttribute('data-design-system') === 'glass') {
        root.style.setProperty('--glass-text-scale', (Math.min(Math.max(body, smallestBody), largestBody) / defaultBody).toFixed(4));
        return;
    }
    //#endif
    const scale = Math.max(1, Math.min(body, largestBody) / defaultBody);
    root.style.fontSize = scale === 1 ? '' : `${(scale * 100).toFixed(2)}%`;
}

// macOS's -apple-system-body is its own 13pt, which follows no setting.
function isIOS() {
    return /iPhone|iPad|iPod/.test(navigator.userAgent) || (navigator.platform === 'MacIntel' && navigator.maxTouchPoints > 1);
}

if (isIOS() && CSS.supports('font', '-apple-system-body')) {
    const start = () => {
        followTextSize();
        document.addEventListener('visibilitychange', () => document.visibilityState === 'visible' && followTextSize());
    };

    if (document.body) {
        start();
    } else {
        document.addEventListener('DOMContentLoaded', start);
    }
}

export { };
