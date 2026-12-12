//+:cnd:noEmit
// Read Client.web/wwwroot/web-interop-app.html comments.

export class WebInteropApp {
    private static autoClose = true;

    public static async run() {
        try {
            const urlParams = new URLSearchParams(location.search);
            const action = urlParams.get('actionName');

            if (action === 'ExternalSignInCallback') {
                await WebInteropApp.externalSignInCallback();
            }
        }
        catch (err) {
            // Report the failure back to the app, which shows it and comes back to the front.
            const localHttpPort = new URLSearchParams(location.search).get('localHttpPort')?.toString();
            if (!localHttpPort) return; // Blazor WebAssembly, Auto or Server.

            // Blazor Hybrid:
            // A promise can be rejected with null/undefined (or an unserializable value), and a throw here would
            // skip the fetch below, leaving the user in the browser, so never let building the message fail.
            let errMsg = String(err);
            if (err != null) {
                try {
                    errMsg = `${JSON.stringify(err, Object.getOwnPropertyNames(err))} ${errMsg}`;
                } catch { }
            }
            await fetch(`http://localhost:${localHttpPort}/api/LogError`, {
                method: 'POST',
                credentials: 'omit',
                body: errMsg
            });

        }
        finally {
            if (!WebInteropApp.autoClose) return;

            window.close();
            location.href = 'about:blank';
        }
    }

    private static async externalSignInCallback() {
        const urlParams = new URLSearchParams(location.search);
        const urlToOpen = urlParams.get('url')!.toString();
        const localHttpPort = urlParams.get('localHttpPort')?.toString();
        const localHttpNonce = urlParams.get('localHttpNonce')?.toString() ?? '';

        try {
            const redirectUrl = new URL(urlToOpen, window.location.origin);
            if (redirectUrl.protocol !== "http:" && redirectUrl.protocol !== "https:") {
                throw new Error("Invalid protocol for redirection.");
            }
            if (redirectUrl.origin !== window.location.origin) {
                throw new Error("Redirect to a different origin is not allowed.");
            }
        } catch (e) {
            console.error("Invalid or malicious redirect URL detected:", e);
            return;
        }

        if (!localHttpPort) {
            // Blazor WebAssembly, Auto or Server:
            if (window.opener) {
                window.opener.postMessage({ key: 'PUBLISH_MESSAGE', message: 'EXTERNAL_SIGN_IN_CALLBACK', payload: urlToOpen });
            }
            else {
                WebInteropApp.autoClose = false;
                location.href = urlToOpen;
            }
            return;
        }

        // Blazor Hybrid:
        const response = await fetch(`http://localhost:${localHttpPort}/api/ExternalSignInCallback?urlToOpen=${encodeURIComponent(urlToOpen)}&nonce=${encodeURIComponent(localHttpNonce)}`, {
            method: 'POST',
            credentials: 'omit'
        });

        if (!response.ok) {
            throw new Error(`ExternalSignInCallback was refused with status ${response.status}.`);
        }
    }
}