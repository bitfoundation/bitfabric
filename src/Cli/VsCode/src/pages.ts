import * as crypto from 'crypto';
import * as vscode from 'vscode';
import { BitServer, ServerProblem } from './server';

const tabType = 'bit.tab';

/**
 * The extension's two webviews, the view in the sidebar and the bit tab, each a frame of one of bit's pages. The frame gets
 * the window's theme from here, and bit gets it too, for the pages it serves later (vscode-extension.md, Its theme is VS Code's).
 */
export class Pages implements vscode.WebviewViewProvider, vscode.WebviewPanelSerializer, vscode.Disposable {
    private tab: vscode.WebviewPanel | undefined;
    private readonly webviews = new Map<vscode.Webview, 'home' | 'side'>();
    private readonly disposables: vscode.Disposable[] = [];
    private problem: ServerProblem | undefined;

    constructor(private readonly server: BitServer, private readonly extensionUri: vscode.Uri) {
        this.disposables.push(server.onProblem(problem => {
            this.problem = problem;

            for (const webview of this.webviews.keys()) {
                webview.html = fallback(webview, problem);
            }
        }));
    }

    resolveWebviewView(view: vscode.WebviewView): void {
        this.show(view.webview, 'side', view.onDidDispose);
    }

    async deserializeWebviewPanel(panel: vscode.WebviewPanel): Promise<void> {
        this.adoptTab(panel);
    }

    openTab(): void {
        if (this.tab) {
            this.tab.reveal();
            return;
        }

        this.adoptTab(vscode.window.createWebviewPanel(tabType, 'bit', { viewColumn: vscode.ViewColumn.Active, preserveFocus: false }, options(this.extensionUri)));
    }

    async restart(): Promise<void> {
        this.problem = undefined;

        this.server.stop();

        for (const [webview, page] of this.webviews) {
            webview.html = shell(webview, page);
        }
    }

    private adoptTab(panel: vscode.WebviewPanel): void {
        this.tab = panel;
        panel.iconPath = vscode.Uri.joinPath(this.extensionUri, 'media', 'icon.png');
        panel.onDidDispose(() => this.tab = undefined);
        this.show(panel.webview, 'home', panel.onDidDispose);
    }

    private show(webview: vscode.Webview, page: 'home' | 'side', onDidDispose: vscode.Event<void>): void {
        webview.options = options(this.extensionUri);
        this.webviews.set(webview, page);
        webview.html = this.problem ? fallback(webview, this.problem) : shell(webview, page);

        const listening = webview.onDidReceiveMessage(async message => {
            if (message?.bit === 'theme') {
                this.server.send({ bit: 'theme', kind: message.kind, vars: message.vars });

                // The first theme goes to bit before the frame loads, so the page starts in it.
                if (message.first) {
                    try {
                        const url = await this.server.url();
                        this.server.send({ bit: 'theme', kind: message.kind, vars: message.vars });
                        const external = await vscode.env.asExternalUri(vscode.Uri.parse(url + page));
                        await webview.postMessage({ bit: 'src', url: external.toString(true) });
                    } catch {
                        // onProblem shows why.
                    }
                }
            } else if (message?.bit === 'copy' && typeof message.text === 'string') {
                await vscode.env.clipboard.writeText(message.text);
                vscode.window.showInformationMessage("Copied. Paste it into your AI's chat and press Enter.");
            } else if (message?.bit === 'retry') {
                await this.restart();
            } else if (message?.bit === 'terminal' && typeof message.command === 'string') {
                const terminal = vscode.window.createTerminal({ name: 'bit' });
                terminal.show();
                terminal.sendText(message.command);
            }
        });

        onDidDispose(() => {
            listening.dispose();
            this.webviews.delete(webview);
        });
    }

    dispose(): void {
        this.tab?.dispose();
        this.disposables.forEach(d => d.dispose());
    }
}

function options(extensionUri: vscode.Uri): vscode.WebviewOptions & vscode.WebviewPanelOptions {
    return { enableScripts: true, retainContextWhenHidden: true, localResourceRoots: [vscode.Uri.joinPath(extensionUri, 'media')] };
}

/** The frame of one of bit's pages, and the script that hands it the theme. */
function shell(webview: vscode.Webview, page: string): string {
    const nonce = crypto.randomBytes(16).toString('base64');

    return `<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="UTF-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; frame-src http://127.0.0.1:* http://localhost:* https:; style-src 'unsafe-inline'; script-src 'nonce-${nonce}';">
<style>
html, body { margin: 0; padding: 0; height: 100%; overflow: hidden; background: transparent; }
iframe { display: block; width: 100%; height: 100vh; border: 0; visibility: hidden; }
iframe.loaded { visibility: visible; }
#starting { position: absolute; inset: 0; display: flex; align-items: center; justify-content: center; gap: 0.5rem; font-family: var(--vscode-font-family); font-size: var(--vscode-font-size); color: var(--vscode-descriptionForeground); }
#starting.gone { display: none; }
</style>
</head>
<body>
<div id="starting" role="status">Starting bit…</div>
<iframe id="page" title="bit" allow="clipboard-write"></iframe>
<script nonce="${nonce}">
const vscode = acquireVsCodeApi();
const frame = document.getElementById('page');
const page = ${JSON.stringify(page)};

function theme() {
    const vars = {};
    const style = document.documentElement.style;
    for (let i = 0; i < style.length; i++) {
        const name = style[i];
        if (name.startsWith('--vscode-')) vars[name] = style.getPropertyValue(name).trim();
    }
    const kinds = ['vscode-high-contrast-light', 'vscode-high-contrast', 'vscode-light', 'vscode-dark'];
    const kind = kinds.find(k => document.body.classList.contains(k)) || 'vscode-dark';
    return { kind, vars };
}

function post(first) {
    const t = theme();
    if (frame.src) frame.contentWindow.postMessage({ bit: 'theme', ...t }, new URL(frame.src).origin);
    vscode.postMessage({ bit: 'theme', first, ...t });
}

window.addEventListener('message', event => {
    if (event.data && event.data.bit === 'src' && !frame.src) frame.src = event.data.url;
});

frame.addEventListener('load', () => {
    if (!frame.src) return;
    frame.classList.add('loaded');
    document.getElementById('starting').classList.add('gone');
    post(false);
});
new MutationObserver(() => post(false)).observe(document.documentElement, { attributes: true, attributeFilter: ['style', 'class'] });
new MutationObserver(() => post(false)).observe(document.body, { attributes: true, attributeFilter: ['class'] });
if (page) post(true);
</script>
</body>
</html>`;
}

/** What shows when bit can't serve the pages: no bit on this computer, or one that failed to start. */
function fallback(webview: vscode.Webview, problem: ServerProblem): string {
    const nonce = crypto.randomBytes(16).toString('base64');
    const escape = (text: string) => text.replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]!));
    const install = 'dotnet tool install --global Bit.Cli --prerelease; bit setup';

    const upgrade = 'Upgrade this project to the newest bit Boilerplate, keeping our own changes.';
    const body = problem.old
        ? `<h2>This page needs a newer bit</h2>
<p>The page comes from bit, the command line tool that made this project, and the bit this project runs is older than this extension.</p>
<p>Update bit on this computer. If that isn't enough, the project itself is on an older bit Boilerplate: ask your AI to upgrade it.</p>
<button data-terminal="bit update">Update bit</button> <button data-copy="${escape(upgrade)}">Copy the upgrade prompt</button> <button data-retry>Try again</button>`
        : problem.missing
        ? `<h2>bit isn't installed on this computer yet</h2>
<p>This folder is a project made with bit Boilerplate. bit, the command line tool that made it, also gets it ready on a new computer and runs these pages.</p>
<p>Setting it up installs what the project needs, such as .NET, and can take a few minutes.</p>
<button data-terminal="${escape(install)}">Set up bit and this project</button> <button data-retry>Try again</button>
<p class="small">It runs <code>${escape(install)}</code> in a terminal. Once it's done, press Try again.</p>`
        : `<h2>bit couldn't open this page</h2>
<p>Your AI can find out why: copy what bit said below into its chat, or try again.</p>
<pre>${escape(problem.detail)}</pre>
<button data-retry>Try again</button>`;

    return `<!DOCTYPE html>
<html lang="en">
<head>
<meta charset="UTF-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; script-src 'nonce-${nonce}';">
<style>
body { font-family: var(--vscode-font-family); font-size: var(--vscode-font-size); color: var(--vscode-foreground); padding: 1rem 1.25rem; max-width: 40rem; }
h2 { font-size: 1.15em; margin: 0.5rem 0; }
p { line-height: 1.5; color: var(--vscode-descriptionForeground); }
.small { font-size: 0.9em; }
pre { white-space: pre-wrap; padding: 0.75rem; border-radius: 4px; background: var(--vscode-textCodeBlock-background); max-height: 14rem; overflow: auto; }
button { font: inherit; color: var(--vscode-button-foreground); background: var(--vscode-button-background); border: 0; border-radius: 4px; padding: 0.4rem 0.9rem; cursor: pointer; }
button:hover { background: var(--vscode-button-hoverBackground); }
</style>
</head>
<body>
${body}
<script nonce="${nonce}">
const vscode = acquireVsCodeApi();
document.querySelectorAll('[data-terminal]').forEach(b => b.addEventListener('click', () => vscode.postMessage({ bit: 'terminal', command: b.dataset.terminal })));
document.querySelectorAll('[data-retry]').forEach(b => b.addEventListener('click', () => vscode.postMessage({ bit: 'retry' })));
document.querySelectorAll('[data-copy]').forEach(b => b.addEventListener('click', () => vscode.postMessage({ bit: 'copy', text: b.dataset.copy })));
</script>
</body>
</html>`;
}

export const tabViewType = tabType;
