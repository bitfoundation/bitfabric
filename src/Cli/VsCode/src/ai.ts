import * as vscode from 'vscode';

/** How a prompt reached the AI: filled into a new chat, copied for the user to paste, or not at all because the AI isn't installed. */
export type Handed = 'filled' | 'copied' | 'missing';

interface AiWay {
    /** Fills a new chat with the prompt, where the AI has a way in; false when it hasn't, so the prompt is copied instead. */
    fill?: (prompt: string) => Promise<boolean>;
    /** Opens the AI's chat, empty. */
    open: string[];
}

/**
 * Each AI's own way into its chat, read in each extension's code and docs on 2026-12-08 (vscode-extension.md, Handing a
 * prompt to the AI). Nothing is sent by itself: the user reads the prompt and presses Enter.
 */
const ways: Record<string, AiWay> = {
    'anthropic.claude-code': {
        // Its documented command, which VS Code runs without the confirmation its own link asks for.
        fill: async prompt => {
            if (await has('claude-vscode.sidebar.open')) {
                await vscode.commands.executeCommand('claude-vscode.sidebar.open', { prompt });
            } else {
                await vscode.env.openExternal(vscode.Uri.parse(`${vscode.env.uriScheme}://anthropic.claude-code/open?prompt=${encodeURIComponent(prompt)}`));
            }

            return true;
        },
        open: ['claude-vscode.sidebar.open', 'claude-vscode.editor.open']
    },
    'github.copilot-chat': {
        fill: async prompt => {
            await vscode.commands.executeCommand('workbench.action.chat.open');

            if (await has('workbench.action.chat.newChat')) {
                await vscode.commands.executeCommand('workbench.action.chat.newChat', { inputValue: prompt, agentMode: true, isPartialQuery: true });
            } else {
                await vscode.commands.executeCommand('workbench.action.chat.open', { query: prompt, mode: 'agent', isPartialQuery: true });
            }

            return true;
        },
        open: ['workbench.action.chat.open']
    },
    'kiro.kiro-for-vscode': {
        fill: async prompt => {
            if (!await has('kiroAgent.focusChatInput')) {
                return false;
            }

            await vscode.commands.executeCommand('kiroAgent.focusChatInput', { prompt, newSession: true, clear: true, submit: false, reference: '' });
            return true;
        },
        open: ['kiroAgent.focusChatInput']
    },
    'openai.chatgpt': { open: ['chatgpt.newCodexPanel', 'chatgpt.newChat', 'chatgpt.openSidebar'] },
    'google.geminicodeassist': { open: ['geminicodeassist.chat.new'] },
    'saoudrizwan.claude-dev': { open: ['cline.plusButtonClicked', 'cline.focusChatInput'] },
    // Its commands take no prompt; the one that does wraps it as terminal output (read in 7.8.40 on 2026-12-09).
    'kilocode.kilo-code': { open: ['kilo-code.new.plusButtonClicked', 'kilo-code.SidebarProvider.focus'] },
    'mistralai.mistral-vibe-code': { open: ['mistral-vibe-code.open'] }
};

export function isInstalled(id: string): boolean {
    if (id === 'github.copilot-chat') {
        return !vscode.workspace.getConfiguration('chat').get<boolean>('disableAIFeatures');
    }

    return vscode.extensions.getExtension(id) !== undefined;
}

export async function ask(id: string, name: string, prompt: string): Promise<Handed> {
    if (!isInstalled(id)) {
        return 'missing';
    }

    await activate(id);
    const way = ways[id];

    try {
        if (way?.fill && await way.fill(prompt)) {
            return 'filled';
        }
    } catch {
        // An undocumented way in that moved: copy and open instead.
    }

    await vscode.env.clipboard.writeText(prompt);
    const opened = await openChat(id);

    // The AI's chat may cover the bit tab, so VS Code itself says what to do next.
    const paste = process.platform === 'darwin' ? '⌘V' : 'Ctrl+V';
    vscode.window.showInformationMessage(opened
        ? vscode.l10n.t('The prompt is copied. Paste it into the chat with {0} and press Enter.', paste)
        : name
            ? vscode.l10n.t("The prompt is copied. Open {0}'s chat, paste it with {1} and press Enter.", name, paste)
            : vscode.l10n.t("The prompt is copied. Open your AI's chat, paste it with {0} and press Enter.", paste));
    return 'copied';
}

export async function openChat(id: string): Promise<boolean> {
    await activate(id);

    for (const command of ways[id]?.open ?? []) {
        if (await has(command)) {
            try {
                // An AI that is still starting can take long to open its chat; the user sees it open either way.
                await Promise.race([vscode.commands.executeCommand(command), new Promise(resolve => setTimeout(resolve, 3000))]);
                return true;
            } catch {
                // The next one.
            }
        }
    }

    return false;
}

/** Installs an AI's extension from the Marketplace with VS Code's own command, and waits until VS Code has it. */
export async function install(id: string): Promise<boolean> {
    if (isInstalled(id)) {
        return true;
    }

    try {
        await vscode.commands.executeCommand('workbench.extensions.installExtension', id);
    } catch {
        return false;
    }

    for (let i = 0; i < 60 && !isInstalled(id); i++) {
        await new Promise(resolve => setTimeout(resolve, 500));
    }

    return isInstalled(id);
}

async function activate(id: string): Promise<void> {
    try {
        await vscode.extensions.getExtension(id)?.activate();
    } catch {
        // Its commands say whether it can take a prompt.
    }
}

async function has(command: string): Promise<boolean> {
    return (await vscode.commands.getCommands(true)).includes(command);
}
