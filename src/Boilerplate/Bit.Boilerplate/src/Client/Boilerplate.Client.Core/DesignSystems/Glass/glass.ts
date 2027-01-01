// The Glass design system's behavior that its styles (_glass.scss) can't draw alone: refraction where the engine draws it,
// the cheap glass of a low-end Android, the large title that collapses into the bar, and the sheet that turns opaque once it
// fills the screen.

class Glass {
    public static init() {
        const root = document.documentElement;

        if (Glass.refracts()) {
            root.setAttribute('data-glass-refraction', '');
        }

        if (Glass.isLowEndAndroid()) {
            root.setAttribute('data-glass-lite', '');
        }

        // An iOS WebView sets :active only once the page listens to touches.
        document.addEventListener('touchstart', () => { }, { passive: true });

        const start = () => {
            if (root.hasAttribute('data-glass-refraction')) {
                Glass.addRefractionFilter();
            }

            document.addEventListener('scroll', () => Glass.isActive() && Glass.collapseTitles(), { capture: true, passive: true });

            const observer = new MutationObserver(() => Glass.watch());
            Glass.watch();
            observer.observe(document.body, { childList: true, subtree: true });
        };

        if (document.body) {
            start();
        } else {
            document.addEventListener('DOMContentLoaded', start);
        }
    }

    private static isActive() {
        return document.documentElement.getAttribute('data-design-system') === 'glass';
    }

    // Only Chromium draws an SVG filter in backdrop-filter, and Android's WebView is left out for its cost; Safari parses
    // it and draws nothing, so @supports can't tell.
    private static refracts() {
        const uaData = (navigator as any).userAgentData as { brands?: { brand: string }[], mobile?: boolean, platform?: string } | undefined;
        if (uaData?.brands === undefined) return false;

        return uaData.brands.some(b => b.brand === 'Chromium')
            && uaData.mobile === false
            && uaData.platform !== 'Android';
    }

    private static isLowEndAndroid() {
        if (/Android/i.test(navigator.userAgent) === false) return false;

        const memory = (navigator as any).deviceMemory as number | undefined;
        return (memory !== undefined && memory <= 2) || navigator.hardwareConcurrency <= 4;
    }

    // A displacement map that is neutral gray in the middle and bends the backdrop inward along each edge: red moves it
    // across, green down.
    private static addRefractionFilter() {
        if (document.getElementById('glass-refraction') !== null) return;

        const map = `<svg xmlns='http://www.w3.org/2000/svg' width='100' height='100' preserveAspectRatio='none'>`
            + `<linearGradient id='x'><stop offset='0' stop-color='#f00'/><stop offset='.14' stop-color='#800000'/><stop offset='.86' stop-color='#800000'/><stop offset='1' stop-color='#000'/></linearGradient>`
            + `<linearGradient id='y' x2='0' y2='1'><stop offset='0' stop-color='#0f0'/><stop offset='.14' stop-color='#008000'/><stop offset='.86' stop-color='#008000'/><stop offset='1' stop-color='#000'/></linearGradient>`
            + `<rect width='100' height='100' fill='url(#x)'/><rect width='100' height='100' fill='url(#y)' style='mix-blend-mode:screen'/></svg>`;

        const svg = document.createElementNS('http://www.w3.org/2000/svg', 'svg');
        svg.setAttribute('aria-hidden', 'true');
        svg.setAttribute('width', '0');
        svg.setAttribute('height', '0');
        svg.style.position = 'absolute';
        svg.innerHTML = `<filter id="glass-refraction" x="0" y="0" width="100%" height="100%" color-interpolation-filters="sRGB">`
            + `<feImage href="data:image/svg+xml,${encodeURIComponent(map)}" preserveAspectRatio="none" result="map"/>`
            + `<feDisplacementMap in="SourceGraphic" in2="map" scale="16" xChannelSelector="R" yChannelSelector="G"/>`
            + `</filter>`;

        document.body.appendChild(svg);
    }

    private static collapsePending = false;

    // The large title collapses into the bar's inline title once it has scrolled under the bar.
    private static collapseTitles() {
        if (Glass.collapsePending) return;
        Glass.collapsePending = true;

        requestAnimationFrame(() => {
            Glass.collapsePending = false;
            document.querySelectorAll<HTMLElement>('.glass-large-title').forEach(title => {
                const bar = title.previousElementSibling;
                if (bar === null) return;

                bar.toggleAttribute('data-glass-collapsed', title.getBoundingClientRect().bottom <= bar.getBoundingClientRect().bottom + 4);
            });
        });
    }

    // A sheet that fills the screen (the large detent, a full-screen modal) turns opaque; an inspector at the side stays glass.
    private static readonly sheetObserver = new ResizeObserver(entries => {
        for (const entry of entries) {
            const sheet = entry.target as HTMLElement;
            const box = sheet.getBoundingClientRect();
            sheet.toggleAttribute('data-glass-opaque', box.height >= window.innerHeight * 0.9 && box.width >= window.innerWidth * 0.9);
        }
    });

    private static readonly watched = new Set<Element>();

    private static watch() {
        if (Glass.isActive() === false) return;

        Glass.collapseTitles();

        Glass.watched.forEach(sheet => {
            if (sheet.isConnected) return;
            Glass.sheetObserver.unobserve(sheet);
            Glass.watched.delete(sheet);
        });

        document.querySelectorAll('.glass-sheet').forEach(sheet => {
            if (Glass.watched.has(sheet)) return;
            Glass.watched.add(sheet);
            Glass.sheetObserver.observe(sheet);
        });
    }
}

Glass.init();
