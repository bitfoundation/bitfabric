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

    constructor(private readonly server: BitServer, private readonly extensionUri: vscode.Uri, private readonly log: vscode.LogOutputChannel) {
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
                vscode.window.showInformationMessage(vscode.l10n.t("Copied. Paste it into your AI's chat and press Enter."));
            } else if (message?.bit === 'loaded') {
                this.log.info(`The ${page} page showed`);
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

/** The view and the bit tab in a window without a bit project: they say so, with a button that opens one's folder. */
export class NoProject implements vscode.WebviewViewProvider, vscode.WebviewPanelSerializer, vscode.Disposable {
    private tab: vscode.WebviewPanel | undefined;

    constructor(private readonly extensionUri: vscode.Uri) { }

    resolveWebviewView(view: vscode.WebviewView): void {
        this.show(view.webview);
    }

    async deserializeWebviewPanel(panel: vscode.WebviewPanel): Promise<void> {
        this.adoptTab(panel);
    }

    openTab(): void {
        if (this.tab) {
            this.tab.reveal();
            return;
        }

        this.adoptTab(vscode.window.createWebviewPanel(tabType, 'bit', vscode.ViewColumn.Active, options(this.extensionUri)));
    }

    private adoptTab(panel: vscode.WebviewPanel): void {
        this.tab = panel;
        panel.iconPath = vscode.Uri.joinPath(this.extensionUri, 'media', 'icon.png');
        panel.onDidDispose(() => this.tab = undefined);
        this.show(panel.webview);
    }

    private show(webview: vscode.Webview): void {
        webview.options = options(this.extensionUri);
        webview.html = noProject();
        webview.onDidReceiveMessage(message => {
            if (message?.bit === 'openFolder') {
                void vscode.commands.executeCommand('vscode.openFolder');
            }
        });
    }

    dispose(): void {
        this.tab?.dispose();
    }
}

function options(extensionUri: vscode.Uri): vscode.WebviewOptions & vscode.WebviewPanelOptions {
    return { enableScripts: true, retainContextWhenHidden: true, localResourceRoots: [vscode.Uri.joinPath(extensionUri, 'media')] };
}

/** The frame of one of bit's pages, and the script that hands it the theme. */
function shell(webview: vscode.Webview, page: string): string {
    const nonce = crypto.randomBytes(16).toString('base64');

    return `<!DOCTYPE html>
<html lang="${escape(vscode.env.language)}">
<head>
<meta charset="UTF-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; frame-src http://127.0.0.1:* http://localhost:* https:; style-src 'unsafe-inline'; script-src 'nonce-${nonce}';">
<style>
html, body { margin: 0; padding: 0; height: 100%; overflow: hidden; background: transparent; }
iframe { display: block; width: 100%; height: 100vh; border: 0; visibility: hidden; }
iframe.loaded { visibility: visible; }
#starting { position: absolute; inset: 0; display: flex; flex-direction: column; align-items: center; justify-content: center; gap: 20px; padding: 24px; box-sizing: border-box;
    font-family: var(--vscode-font-family, system-ui, sans-serif); color: var(--vscode-foreground); text-align: center; opacity: 0; animation: appear 0.3s ease-out 0.2s forwards; }
#starting.gone { display: none; }
.grid { position: relative; width: 56px; height: 56px; flex: none; }
.grid i { position: absolute; width: 12px; height: 12px; border-radius: 50%; background: var(--vscode-progressBar-background, var(--vscode-textLink-foreground, #1276c6)); animation: blink 1.2s linear infinite; }
.grid i:nth-child(1) { top: 4px; left: 4px; animation-delay: 0s; }
.grid i:nth-child(2) { top: 4px; left: 22px; animation-delay: -0.4s; }
.grid i:nth-child(3) { top: 4px; left: 40px; animation-delay: -0.8s; }
.grid i:nth-child(4) { top: 22px; left: 4px; animation-delay: -0.4s; }
.grid i:nth-child(5) { top: 22px; left: 22px; animation-delay: -0.8s; }
.grid i:nth-child(6) { top: 22px; left: 40px; animation-delay: -1.2s; }
.grid i:nth-child(7) { top: 40px; left: 4px; animation-delay: -0.8s; }
.grid i:nth-child(8) { top: 40px; left: 22px; animation-delay: -1.2s; }
.grid i:nth-child(9) { top: 40px; left: 40px; animation-delay: -1.6s; }
.words { display: flex; flex-direction: column; gap: 6px; max-width: 300px; }
.title { margin: 0; font-size: 13px; font-weight: 600; letter-spacing: 0.01em; }
.hint { margin: 0; font-size: 12px; line-height: 1.5; color: var(--vscode-descriptionForeground); text-wrap: balance; opacity: 0; transition: opacity 0.4s ease-out; }
.hint.shown { opacity: 1; }
@keyframes blink { 0%, 100% { opacity: 1; } 50% { opacity: 0.35; } }
@keyframes appear { from { opacity: 0; transform: translateY(4px); } to { opacity: 1; transform: none; } }
@media (prefers-reduced-motion: reduce) { .grid i, #starting { animation: none; opacity: 1; } .hint { transition: none; } }
</style>
</head>
<body>
<div id="starting" role="status"><div class="grid" aria-hidden="true"><i></i><i></i><i></i><i></i><i></i><i></i><i></i><i></i><i></i></div>
<div class="words"><p class="title">${escape(vscode.l10n.t('bit is loading…'))}</p><p class="hint" id="hint">${escape(vscode.l10n.t('The first start after installing or updating bit takes a little longer.'))}</p></div></div>
<iframe id="page" title="bit" allow="clipboard-write"></iframe>
<script nonce="${nonce}">
const vscode = acquireVsCodeApi();
const frame = document.getElementById('page');
const page = ${JSON.stringify(page)};
setTimeout(() => document.getElementById('hint').classList.add('shown'), 6000);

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
    vscode.postMessage({ bit: 'loaded' });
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
    const install = 'dotnet tool install --global Bit.Cli --prerelease; bit setup';

    const t = (text: string) => escape(vscode.l10n.t(text));
    const upgrade = vscode.l10n.t('Upgrade this project to the newest version of its template, keeping our own changes.');
    const retry = `<button data-retry>${t('Try again')}</button>`;
    const body = problem.old
        ? `<h2>${t('This page needs a newer bit')}</h2>
<p>${t('The page comes from bit, the command line tool that made this project, and the bit this project runs is older than this extension.')}</p>
<p>${t("Update bit on this computer. If that isn't enough, the project itself is on an older version of its template: ask your AI to upgrade it.")}</p>
<button data-terminal="bit update">${t('Update bit')}</button> <button data-copy="${escape(upgrade)}">${t('Copy the upgrade prompt')}</button> ${retry}`
        : problem.missing
        ? `<h2>${t("bit isn't installed on this computer yet")}</h2>
<p>${t('This folder is a project made with bit Fabric. bit, the command line tool that made it, also gets it ready on a new computer and runs these pages.')}</p>
<p>${t('Setting it up installs what the project needs, such as .NET, and can take a few minutes.')}</p>
<button data-terminal="${escape(install)}">${t('Set up bit and this project')}</button> ${retry}
<p class="small">${escape(vscode.l10n.t("It runs {0} in a terminal. Once it's done, press Try again.", "{0}")).replace("{0}", `<code>${escape(install)}</code>`)}</p>`
        : `<h2>${t("bit couldn't open this page")}</h2>
<p>${t('Your AI can find out why: copy what bit said below into its chat, or try again.')}</p>
<pre>${escape(problem.detail)}</pre>
${retry}`;

    return notice(body);
}

/** What the view and the bit tab say in a window without a bit project. */
function noProject(): string {
    const t = (text: string) => escape(vscode.l10n.t(text));
    const heading = vscode.workspace.workspaceFolders?.length ? t("This folder isn't a project made with bit Fabric") : t('No folder is open');

    return notice(`<h2>${heading}</h2>
<p>${t('Open the folder of a project made with bit Fabric to pick your AI, see your Workbench and get started.')}</p>
<button data-open-folder>${t('Open Folder…')}</button>`);
}

/** A page of the extension's own, in VS Code's font and colors, with buttons that ask it to act. */
function notice(body: string): string {
    const nonce = crypto.randomBytes(16).toString('base64');

    return `<!DOCTYPE html>
<html lang="${escape(vscode.env.language)}">
<head>
<meta charset="UTF-8">
<meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'; script-src 'nonce-${nonce}';">
<style>
body { font-family: var(--vscode-font-family); font-size: var(--vscode-font-size); color: var(--vscode-foreground); padding: 1rem 1.25rem; max-width: 40rem; }
h2 { font-size: 1.15em; margin: 0.5rem 0; }
p { line-height: 1.5; color: var(--vscode-descriptionForeground); }
.small { font-size: 0.9em; }
pre { white-space: pre-wrap; padding: 0.75rem; border-radius: 4px; background: var(--vscode-textCodeBlock-background); max-height: 14rem; overflow: auto; }
button { font: inherit; margin-block-end: 0.5rem; color: var(--vscode-button-foreground); background: var(--vscode-button-background); border: 1px solid var(--vscode-button-border, transparent); border-radius: 4px; padding: 0.4rem 0.9rem; cursor: pointer; }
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
document.querySelectorAll('[data-open-folder]').forEach(b => b.addEventListener('click', () => vscode.postMessage({ bit: 'openFolder' })));
</script>
</body>
</html>`;
}

function escape(text: string): string {
    return text.replace(/[&<>"]/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;' }[c]!));
}

export const tabViewType = tabType;
