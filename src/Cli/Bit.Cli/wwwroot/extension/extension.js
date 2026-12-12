// The theme of the VS Code window, posted in by the webview that frames this page each time it changes.
(() => {
    window.addEventListener('message', event => {
        const message = event.data;

        if (!message || message.bit !== 'theme') {
            return;
        }

        const root = document.documentElement;

        for (const [name, value] of Object.entries(message.vars || {})) {
            if (name.startsWith('--vscode-')) {
                root.style.setProperty(name, value);
            }
        }

        const kinds = ['vscode-light', 'vscode-dark', 'vscode-high-contrast', 'vscode-high-contrast-light'];
        root.classList.remove(...kinds);

        if (kinds.includes(message.kind)) {
            root.classList.add(message.kind);
        }

        root.setAttribute('bit-theme', message.kind === 'vscode-light' || message.kind === 'vscode-high-contrast-light' ? 'light' : 'dark');
    });
})();
