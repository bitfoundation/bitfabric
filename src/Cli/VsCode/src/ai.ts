import * as vscode from 'vscode';

/**
 * The commands that open each AI's chat, empty, the first one VS Code has, read in each extension's code on 2026-12-08
 * and 2026-12-09. bit only opens the chat: the user writes in it (vscode-extension.md, Opening the AI's chat).
 */
const chats: Record<string, string[]> = {
    'anthropic.claude-code': ['claude-vscode.sidebar.open', 'claude-vscode.editor.open'],
    'github.copilot-chat': ['workbench.action.chat.open'],
    'kiro.kiro-for-vscode': ['kiroAgent.focusChatInput'],
    'openai.chatgpt': ['chatgpt.newCodexPanel', 'chatgpt.newChat', 'chatgpt.openSidebar'],
    'google.geminicodeassist': ['geminicodeassist.chat.new'],
    'saoudrizwan.claude-dev': ['cline.plusButtonClicked', 'cline.focusChatInput'],
    'kilocode.kilo-code': ['kilo-code.new.plusButtonClicked', 'kilo-code.SidebarProvider.focus'],
    'mistralai.mistral-vibe-code': ['mistral-vibe-code.open']
};

export function isInstalled(id: string): boolean {
    if (id === 'github.copilot-chat') {
        return !vscode.workspace.getConfiguration('chat').get<boolean>('disableAIFeatures');
    }

    return vscode.extensions.getExtension(id) !== undefined;
}

export async function openChat(id: string): Promise<boolean> {
    await activate(id);

    for (const command of chats[id] ?? []) {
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
