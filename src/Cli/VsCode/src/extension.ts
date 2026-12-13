import * as fs from 'fs';
import * as path from 'path';
import * as vscode from 'vscode';
import * as ai from './ai';
import { NoProject, Pages, tabViewType } from './pages';
import { BitRequest, BitServer } from './server';

/**
 * bit's VS Code extension: a frame around pages bit CLI serves, and the hands that do what only VS Code can for them
 * (vscode-extension.md, What the extension itself does).
 */
export async function activate(context: vscode.ExtensionContext): Promise<void> {
    const folder = findProject();

    if (!folder) {
        const noProject = new NoProject(context.extensionUri);

        context.subscriptions.push(
            noProject,
            statusBarItem(),
            vscode.window.registerWebviewViewProvider('bit.view', noProject),
            vscode.window.registerWebviewPanelSerializer(tabViewType, noProject),
            vscode.commands.registerCommand('bit.openTab', () => noProject.openTab())
        );

        return;
    }

    const log = vscode.window.createOutputChannel('bit', { log: true });
    log.info(`The project is in ${folder}; VS Code started this extension ${process.uptime().toFixed(1)} s after its extension host`);

    let pages: Pages | undefined;
    const server = new BitServer(folder, request => handle(request, pages!, context), log);
    pages = new Pages(server, context.extensionUri, log);

    // bit starts first, since its pages are what the window waits for.
    server.url().catch(() => undefined);
    void vscode.commands.executeCommand('setContext', 'bit.isProject', true);

    const sendState = () => server.send(state());

    context.subscriptions.push(
        log,
        server,
        pages,
        statusBarItem(),
        vscode.window.registerWebviewViewProvider('bit.view', pages, { webviewOptions: { retainContextWhenHidden: true } }),
        vscode.window.registerWebviewPanelSerializer(tabViewType, pages),
        vscode.commands.registerCommand('bit.openTab', () => pages!.openTab()),
        vscode.commands.registerCommand('bit.restart', () => pages!.restart()),
        vscode.extensions.onDidChange(sendState),
        vscode.env.onDidChangeTelemetryEnabled(sendState),
        vscode.workspace.onDidChangeConfiguration(e => {
            if (['chat', 'telemetry', ...watchedSettings].some(section => e.affectsConfiguration(section))) {
                sendState();
            }
        })
    );

    context.subscriptions.push(server.onReady(sendState));

    // The bit tab opens whenever a window of the project opens without it, once that window is in front: the user comes back to
    // it for their Workbench. One VS Code restores stays as it is.
    const openUnlessThere = () => {
        const there = vscode.window.tabGroups.all.some(group => group.tabs.some(tab => tab.input instanceof vscode.TabInputWebview && tab.input.viewType.endsWith(tabViewType)));

        if (!there) {
            pages!.openTab();
        }
    };

    if (vscode.window.state.focused) {
        openUnlessThere();
    } else {
        const waiting = vscode.window.onDidChangeWindowState(state => {
            if (state.focused) {
                waiting.dispose();
                openUnlessThere();
            }
        });
        context.subscriptions.push(waiting);
    }
}

export function deactivate(): void { }

/** bit's mark in the Status Bar, in every window, like the AI extensions' own: it opens the bit tab. */
function statusBarItem(): vscode.StatusBarItem {
    const item = vscode.window.createStatusBarItem('bit.status', vscode.StatusBarAlignment.Right);
    item.name = 'bit';
    item.text = '$(bit-logo)';
    item.tooltip = vscode.l10n.t('Open the bit tab');
    item.accessibilityInformation = { label: item.tooltip };
    item.command = 'bit.openTab';
    item.show();
    return item;
}

/**
 * The folder of the project's bit.json: the window's own folder, or one up to two levels below it, such as bitfabric's
 * src/Fabric. Read from the disk at once, without a workspace search or a wait on the extension host, which other
 * extensions keep busy while a window opens, so bit starts as early as it can.
 */
function findProject(): string | undefined {
    const skipped = new Set(['node_modules', 'bin', 'obj', 'artifacts', 'aspire-output']);

    const find = (folder: string, depth: number): string | undefined => {
        if (fs.existsSync(path.join(folder, 'bit.json'))) {
            return folder;
        }

        if (depth === 0) {
            return undefined;
        }

        try {
            for (const entry of fs.readdirSync(folder, { withFileTypes: true })) {
                if (entry.isDirectory() && !skipped.has(entry.name) && !entry.name.startsWith('.')) {
                    const found = find(path.join(folder, entry.name), depth - 1);

                    if (found) {
                        return found;
                    }
                }
            }
        } catch {
            // A folder that can't be read holds no project.
        }

        return undefined;
    };

    return (vscode.workspace.workspaceFolders ?? [])
        .filter(folder => folder.uri.scheme === 'file')
        .map(folder => find(folder.uri.fsPath, 2))
        .find(found => found !== undefined);
}

/** The commands bit's pages may run: the pickers VS Code has for its own language and theme, and its Language Models editor. */
const allowedCommands = new Set(['workbench.action.configureLocale', 'workbench.action.selectTheme', 'workbench.action.chat.manage']);

/** The settings bit's pages may change, each with the values it takes. */
const allowedSettings: Record<string, (value: unknown) => boolean> = {
    'window.zoomLevel': value => typeof value === 'number' && value >= -8 && value <= 8,
    'chat.disableAIFeatures': value => typeof value === 'boolean'
};

const watchedSettings = [...Object.keys(allowedSettings), 'workbench.colorTheme'];

/** What bit needs to know about this VS Code to show the pages right: the AI extensions installed, its telemetry, its language and the settings the pages change. */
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
        chatDisabledSet: vscode.workspace.getConfiguration().inspect('chat.disableAIFeatures')?.globalValue !== undefined,
        platform: process.platform,
        remoteName: vscode.env.remoteName ?? null,
        extensions: vscode.extensions.all.map(e => e.id.toLowerCase()),
        zoomLevel: vscode.workspace.getConfiguration().get<number>('window.zoomLevel') ?? 0,
        colorTheme: vscode.workspace.getConfiguration().get<string>('workbench.colorTheme') ?? null
    };
}

async function handle(request: BitRequest, pages: Pages, context: vscode.ExtensionContext): Promise<unknown> {
    const params = request.params ?? {};
    const text = (name: string) => typeof params[name] === 'string' ? params[name] as string : '';

    switch (request.method) {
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
        case 'openExternal': {
            const url = vscode.Uri.parse(text('url'));
            return { opened: (url.scheme === 'https' || url.scheme === 'http') && await vscode.env.openExternal(url) };
        }
        case 'openTab':
            pages.openTab();
            return { opened: true };
        case 'firstTime': {
            const key = `firstTime:${text('key')}`;
            const first = !context.globalState.get<boolean>(key);
            await context.globalState.update(key, true);
            return { first };
        }
        case 'command':
            if (!allowedCommands.has(text('command'))) {
                return { error: `bit's pages can't run ${text('command')}` };
            }

            await vscode.commands.executeCommand(text('command'));
            return { ran: true };
        case 'setting':
            if (!allowedSettings[text('section')]?.(params.value)) {
                return { error: `bit's pages can't set ${text('section')} to ${String(params.value)}` };
            }

            await vscode.workspace.getConfiguration().update(text('section'), params.value, vscode.ConfigurationTarget.Global);
            return { changed: true };
        default:
            return { error: `Unknown request ${request.method}` };
    }
}
