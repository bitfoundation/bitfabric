// The Material design system's behavior that its styles (_material.scss) can't draw alone: the press ripple, and the empty
// state the outlined field's floating label reads.

const rippleTargets = 'button, a[href], [role="button"], [role="tab"], [role="menuitem"], [role="menuitemcheckbox"], [role="menuitemradio"], [role="option"], .m3-ripple';

// Compose's ripple: it starts at 0.3 of the longer side and grows to half the diagonal plus 10dp in 225ms while its center
// moves from the press to the middle, fades in over 75ms and fades out over 150ms once released.
const rippleGrowth = { duration: 225, easing: 'cubic-bezier(0.4, 0, 0.2, 1)' };
const rippleFadeIn = 75;
const rippleFadeOut = 150;
const rippleOpacity = 0.1;

class Material {
    public static init() {
        document.addEventListener('pointerdown', e => Material.ripple(e), { passive: true, capture: true });

        const observer = new MutationObserver(() => Material.markEmptyFields());
        const start = () => {
            Material.markEmptyFields();
            observer.observe(document.body, { childList: true, subtree: true });
        };

        if (document.body) {
            start();
        } else {
            document.addEventListener('DOMContentLoaded', start);
        }
    }

    private static isActive() {
        return document.documentElement.getAttribute('data-design-system') === 'material';
    }

    private static ripple(e: PointerEvent) {
        if (e.button !== 0 || Material.isActive() === false) return;

        const host = (e.target as Element | null)?.closest?.(rippleTargets) as HTMLElement | null;
        if (host === null || host === undefined || Material.isDisabled(host)) return;

        // bit's reduced motion, the device's or a view's, turns the factor to 0.
        if (getComputedStyle(host).getPropertyValue('--bit-mot-duration-factor').trim() === '0') return;

        const rect = host.getBoundingClientRect();
        if (rect.width === 0 || rect.height === 0) return;

        if (getComputedStyle(host).position === 'static') {
            host.setAttribute('data-m3-ripple-host', '');
        }

        const surface = document.createElement('span');
        surface.className = 'm3-ripple-surface';
        surface.setAttribute('aria-hidden', 'true');

        const wave = document.createElement('span');
        wave.className = 'm3-ripple-wave';

        const endRadius = Math.hypot(rect.width, rect.height) / 2 + 10;
        const startRadius = Math.max(rect.width, rect.height) * 0.3;
        const size = endRadius * 2;
        wave.style.width = `${size}px`;
        wave.style.height = `${size}px`;
        wave.style.left = `${(rect.width - size) / 2}px`;
        wave.style.top = `${(rect.height - size) / 2}px`;

        surface.appendChild(wave);
        host.appendChild(surface);

        const fromX = e.clientX - rect.left - rect.width / 2;
        const fromY = e.clientY - rect.top - rect.height / 2;
        wave.animate([
            { transform: `translate(${fromX}px, ${fromY}px) scale(${startRadius / endRadius})` },
            { transform: 'translate(0, 0) scale(1)' }
        ], { ...rippleGrowth, fill: 'forwards' });
        const fadeIn = wave.animate([{ opacity: 0 }, { opacity: rippleOpacity }], { duration: rippleFadeIn, fill: 'forwards' });

        const release = () => {
            window.removeEventListener('pointerup', release, true);
            window.removeEventListener('pointercancel', release, true);
            fadeIn.finished.catch(() => { }).then(() => {
                const fadeOut = wave.animate([{ opacity: rippleOpacity }, { opacity: 0 }], { duration: rippleFadeOut, fill: 'forwards' });
                fadeOut.finished.catch(() => { }).then(() => {
                    surface.remove();
                    if (host.querySelector(':scope > .m3-ripple-surface') === null) {
                        host.removeAttribute('data-m3-ripple-host');
                    }
                });
            });
        };

        window.addEventListener('pointerup', release, true);
        window.addEventListener('pointercancel', release, true);
    }

    private static isDisabled(element: HTMLElement) {
        return element.matches(':disabled, [aria-disabled="true"], [role="switch"]') || element.closest('[inert]') !== null;
    }

    // An input without a placeholder never matches :placeholder-shown, so the label would read it as filled:
    // https://github.com/bitfoundation/bitplatform/issues/15826
    private static markEmptyFields() {
        if (Material.isActive() === false) return;

        document.querySelectorAll<HTMLInputElement | HTMLTextAreaElement>('.m3-field :is(input, textarea):not([placeholder]), .m3-float input:not([placeholder])').forEach(input => {
            input.setAttribute('placeholder', ' ');
        });

        // An underlined field lays its label out beside the input, where a floating label has no room.
        document.querySelectorAll<HTMLElement>('.m3-field-wrapper:not([data-m3-field-checked])').forEach(wrapper => {
            wrapper.setAttribute('data-m3-field-checked', '');
            if (getComputedStyle(wrapper).display === 'flex') {
                wrapper.setAttribute('data-m3-inline-label', '');
            }
        });
    }
}

Material.init();
