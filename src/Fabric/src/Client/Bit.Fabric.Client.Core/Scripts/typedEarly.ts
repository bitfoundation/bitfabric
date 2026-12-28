/// <reference path="typings.d.ts" />

const textFields = () => [...document.querySelectorAll<HTMLInputElement>('input:not([type=hidden], [type=checkbox], [type=radio], [type=file]), textarea')];

/**
 * What is typed into a page the server drew goes on into the app's own fields: Blazor empties the drawn ones as it starts,
 * and once the app runs, it puts its own in their place, empty and without the cursor.
 */
export function keepTypedText() {
    const drawn = textFields();
    const texts = drawn.map(field => field.value === field.defaultValue ? null : field.value);
    let focused = drawn.indexOf(document.activeElement as HTMLInputElement);

    const remember = (e: Event) => {
        focused = drawn.indexOf(e.target as HTMLInputElement);
        if (e.type === 'input' && focused !== -1) texts[focused] = drawn[focused].value;
    };
    addEventListener('focusin', remember);
    addEventListener('input', remember);

    new MutationObserver((_, observer) => {
        if (drawn.some(field => field.isConnected)) {
            drawn.forEach((field, i) => field.value = texts[i] ?? field.value);
            return;
        }

        observer.disconnect();
        removeEventListener('focusin', remember);
        removeEventListener('input', remember);

        const own = textFields();
        texts.forEach((text, i) => {
            if (text === null || own[i]?.type !== drawn[i].type) return;

            own[i].select();
            // Unlike a value a script sets, this one counts as typed: leaving the field or pressing Enter in it tells the app.
            document.execCommand('insertText', false, text);
            own[i].blur();
        });
        own[focused]?.focus();
    }).observe(document.body, { childList: true, subtree: true });
}
