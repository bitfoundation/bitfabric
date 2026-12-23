// The theme of the VS Code window, posted in by the webview that frames this page each time it changes.
(() => {
    const known = new Set(document.head.querySelector('style')?.textContent.match(/--vscode-[\w-]+/g));

    window.addEventListener('message', event => {
        const message = event.data;

        if (!message || message.bit !== 'theme') {
            return;
        }

        const root = document.documentElement;

        const vars = message.vars || {};
        Object.keys(vars).filter(name => name.startsWith('--vscode-')).forEach(name => known.add(name));

        // A color the new theme leaves out has to go, or the last theme's stays.
        for (const name of known) {
            root.style.setProperty(name, vars[name] ?? 'initial');
        }

        const kinds = ['vscode-light', 'vscode-dark', 'vscode-high-contrast', 'vscode-high-contrast-light'];
        root.classList.remove(...kinds);

        if (kinds.includes(message.kind)) {
            root.classList.add(message.kind);
        }

        root.setAttribute('bit-theme', message.kind === 'vscode-light' || message.kind === 'vscode-high-contrast-light' ? 'light' : 'dark');
    });
})();
