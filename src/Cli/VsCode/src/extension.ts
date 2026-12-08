import * as path from 'path';
import * as vscode from 'vscode';
import * as ai from './ai';
import { Pages, tabViewType } from './pages';
import { BitRequest, BitServer } from './server';

/**
 * bit's VS Code extension: a frame around pages bit CLI serves, and the hands that do what only VS Code can for them
 * (vscode-extension.md, What the extension itself does).
 */
export async function activate(context: vscode.ExtensionContext): Promise<void> {
    const folder = await findProject();

    if (!folder) {
        return;
    }

    await vscode.commands.executeCommand('setContext', 'bit.isProject', true);

    const log = vscode.window.createOutputChannel('bit', { log: true });
    let pages: Pages | undefined;
    const server = new BitServer(folder, request => handle(request, pages!), log);
    pages = new Pages(server, context.extensionUri);

    const sendState = () => server.send(state());

    context.subscriptions.push(
        log,
        server,
        pages,
        vscode.window.registerWebviewViewProvider('bit.view', pages, { webviewOptions: { retainContextWhenHidden: true } }),
        vscode.window.registerWebviewPanelSerializer(tabViewType, pages),
        vscode.commands.registerCommand('bit.openTab', () => pages!.openTab()),
        vscode.commands.registerCommand('bit.restart', () => pages!.restart()),
        vscode.extensions.onDidChange(sendState),
        vscode.env.onDidChangeTelemetryEnabled(sendState),
        vscode.workspace.onDidChangeConfiguration(e => {
            if (e.affectsConfiguration('chat') || e.affectsConfiguration('telemetry')) {
                sendState();
            }
        })
    );

    context.subscriptions.push(server.onReady(sendState));
    server.url().catch(() => undefined);

    // The bit tab opens by itself once per project, the first time the window that has it is in front, and never again on its own.
    const opened = `opened:${folder.toLowerCase()}`;
    const openOnce = async () => {
        if (!context.globalState.get<boolean>(opened)) {
            await context.globalState.update(opened, true);
            pages!.openTab();
        }
    };

    if (vscode.window.state.focused) {
        await openOnce();
    } else {
        const waiting = vscode.window.onDidChangeWindowState(async state => {
            if (state.focused) {
                waiting.dispose();
                await openOnce();
            }
        });
        context.subscriptions.push(waiting);
    }
}

export function deactivate(): void { }

/** The folder of the project's bit.json: the window's own folder, or one below it, such as bitfabric's src/Fabric. */
async function findProject(): Promise<string | undefined> {
    const found = await vscode.workspace.findFiles('**/bit.json', '**/{node_modules,bin,obj,.git}/**', 10);

    return found
        .map(uri => path.dirname(uri.fsPath))
        .sort((a, b) => a.length - b.length)[0];
}

/** What bit needs to know about this VS Code to show the pages right: the AI extensions installed, its telemetry and its language. */
function state(): object {
    return {
        bit: 'state',
        isKnown: true,
        appName: vscode.env.appName,
        uriScheme: vscode.env.uriScheme,
        version: vscode.version,
        language: vscode.env.language,
        telemetryLevel: vscode.env.isTelemetryEnabled ? vscode.workspace.getConfiguration('telemetry').get<string>('telemetryLevel') ?? 'all' : 'off',
        chatDisabled: vscode.workspace.getConfiguration('chat').get<boolean>('disableAIFeatures') ?? false,
        platform: process.platform,
        remoteName: vscode.env.remoteName ?? null,
        extensions: vscode.extensions.all.map(e => e.id.toLowerCase())
    };
}

async function handle(request: BitRequest, pages: Pages): Promise<unknown> {
    const params = request.params ?? {};
    const text = (name: string) => typeof params[name] === 'string' ? params[name] as string : '';

    switch (request.method) {
        case 'ask':
            return { how: await ai.ask(text('id'), text('name'), text('prompt')) };
        case 'openChat':
            return { opened: await ai.openChat(text('id')) };
        case 'install':
            return { installed: await ai.install(text('id')) };
        case 'showExtension':
            await vscode.commands.executeCommand('extension.open', text('id'));
            return { shown: true };
        case 'copy':
            await vscode.env.clipboard.writeText(text('text'));
            return { copied: true };
        case 'openExternal':
            return { opened: await vscode.env.openExternal(vscode.Uri.parse(text('url'))) };
        case 'openTab':
            pages.openTab();
            return { opened: true };
        default:
            return { error: `Unknown request ${request.method}` };
    }
}
