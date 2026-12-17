// Browsers offer the number they keep to a field that asks for the user's own one (autocomplete="tel", as every
// BitPhoneInput's does). Android's WebView has none to offer, so in the Android app the first tap into such an empty
// field opens Android's list of the SIM's numbers instead (see IAndroidAppPhoneNumberHintService), and the number picked
// is filled in the way a browser fills it.
export class AndroidAppPhoneNumberHint {
    private static jsBridgeObj: DotNetObject;
    private static askedFields = new WeakSet<HTMLInputElement>();
    private static isAsking = false;
    // Once the list is closed without a pick, or the device has no number, it isn't offered again until the app starts again.
    private static isDeclined = false;

    public static provide(jsBridgeObj: DotNetObject) {
        if (!AndroidAppPhoneNumberHint.jsBridgeObj) {
            document.addEventListener('click', AndroidAppPhoneNumberHint.onClick, true);
        }

        AndroidAppPhoneNumberHint.jsBridgeObj = jsBridgeObj;
    }

    private static async onClick(e: MouseEvent) {
        const field = e.target;

        if (!(field instanceof HTMLInputElement)
            || AndroidAppPhoneNumberHint.isDeclined
            || AndroidAppPhoneNumberHint.isAsking
            || AndroidAppPhoneNumberHint.askedFields.has(field)
            || field.value || field.readOnly || field.disabled
            || field.getAttribute('autocomplete')?.trim().split(/\s+/).pop() !== 'tel') return;

        AndroidAppPhoneNumberHint.askedFields.add(field);
        AndroidAppPhoneNumberHint.isAsking = true;

        try {
            const phoneNumber = await AndroidAppPhoneNumberHint.jsBridgeObj.invokeMethodAsync<string | null>('GetAndroidAppPhoneNumberHint');

            if (!phoneNumber) {
                AndroidAppPhoneNumberHint.isDeclined = true;
                return;
            }

            // Typed into meanwhile, or gone with its page.
            if (field.value || !field.isConnected) return;

            field.value = phoneNumber;
            field.dispatchEvent(new Event('input', { bubbles: true }));
            field.dispatchEvent(new Event('change', { bubbles: true }));
        } finally {
            AndroidAppPhoneNumberHint.isAsking = false;
        }
    }
}
