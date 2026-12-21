declare const google: {
    accounts: {
        id: {
            initialize(config: object): void;
            renderButton(parent: HTMLElement, options: object): void;
        }
    }
};

/** Google's own sign-in button, from Google Identity Services: Chrome and Edge show the account's name and picture on it. */
export class GoogleSignIn {
    private static script: Promise<void> | undefined;
    private static initialized = false;
    private static lastState = 0;
    // Google keeps one callback per page, and the sign-in page's and the sign-in dialog's buttons can be on it together,
    // so each button's state brings its token back to its own component.
    private static buttons = new Map<string, { dotnetObj: DotNetObject, themeListener: AbortController }>();
    private static states = new WeakMap<HTMLElement, string>();

    public static async render(element: HTMLElement, clientId: string, isSignUp: boolean, locale: string, shape: 'pill' | 'rectangular', dotnetObj: DotNetObject) {
        try {
            await (GoogleSignIn.script ??= GoogleSignIn.loadScript());
        } catch {
            GoogleSignIn.script = undefined;
            return false;
        }

        if (!GoogleSignIn.initialized) {
            google.accounts.id.initialize({
                client_id: clientId,
                ux_mode: 'popup',
                use_fedcm_for_button: true,
                callback: (response: { credential: string, state?: string }) => {
                    const button = GoogleSignIn.buttons.get(response.state ?? '') ?? Array.from(GoogleSignIn.buttons.values()).pop();
                    button?.dotnetObj.invokeMethodAsync('SignIn', response.credential);
                }
            });
            GoogleSignIn.initialized = true;
        }

        const state = `${++GoogleSignIn.lastState}`;

        const render = () => google.accounts.id.renderButton(element, {
            type: 'standard',
            size: 'large',
            shape,
            logo_alignment: 'center',
            theme: (document.documentElement.getAttribute('bit-theme') || '').endsWith('dark') ? 'filled_black' : 'outline',
            text: isSignUp ? 'signup_with' : 'signin_with',
            width: Math.min(400, Math.max(200, element.clientWidth)),
            // An app built without cultures has none to give, and Google would otherwise pick a language by the visitor's country.
            locale: locale || navigator.language,
            state
        });

        render();

        const themeListener = new AbortController();
        document.addEventListener('bit-theme-change', render, { signal: themeListener.signal });
        GoogleSignIn.buttons.set(state, { dotnetObj, themeListener });
        GoogleSignIn.states.set(element, state);

        return true;
    }

    public static dispose(element: HTMLElement) {
        const state = GoogleSignIn.states.get(element);
        if (state === undefined) return;

        GoogleSignIn.buttons.get(state)?.themeListener.abort();
        GoogleSignIn.buttons.delete(state);
        GoogleSignIn.states.delete(element);
    }

    private static loadScript() {
        return new Promise<void>((resolve, reject) => {
            const script = document.createElement('script');
            script.src = 'https://accounts.google.com/gsi/client';
            script.async = true;
            script.onload = () => resolve();
            script.onerror = () => { script.remove(); reject(); };
            document.head.appendChild(script);
        });
    }
}
