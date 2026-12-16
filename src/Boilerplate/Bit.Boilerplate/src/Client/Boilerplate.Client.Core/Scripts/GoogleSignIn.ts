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

    public static async render(element: HTMLElement, clientId: string, isSignUp: boolean, locale: string, dotnetObj: DotNetObject) {
        try {
            await (GoogleSignIn.script ??= GoogleSignIn.loadScript());
        } catch {
            GoogleSignIn.script = undefined;
            return false;
        }

        google.accounts.id.initialize({
            client_id: clientId,
            context: isSignUp ? 'signup' : 'signin',
            ux_mode: 'popup',
            use_fedcm_for_button: true,
            callback: (response: { credential: string }) => dotnetObj.invokeMethodAsync('SignIn', response.credential)
        });

        const render = () => google.accounts.id.renderButton(element, {
            type: 'standard',
            size: 'large',
            shape: 'rectangular',
            logo_alignment: 'center',
            theme: (document.documentElement.getAttribute('bit-theme') || '').endsWith('dark') ? 'filled_black' : 'outline',
            text: isSignUp ? 'signup_with' : 'signin_with',
            width: Math.min(400, Math.max(200, element.clientWidth)),
            locale
        });

        render();

        const onThemeChange = () => element.isConnected ? render() : document.removeEventListener('bit-theme-change', onThemeChange);
        document.addEventListener('bit-theme-change', onThemeChange);

        return true;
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
