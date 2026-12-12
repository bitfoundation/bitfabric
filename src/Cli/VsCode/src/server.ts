import * as cp from 'child_process';
import * as fs from 'fs';
import * as os from 'os';
import * as path from 'path';
import * as vscode from 'vscode';

/** A request bit sends: something only VS Code can do. */
export interface BitRequest {
    id: number;
    method: string;
    params?: Record<string, unknown>;
}

export type RequestHandler = (request: BitRequest) => Promise<unknown>;

export interface ServerProblem {
    /** No bit on this computer, as opposed to a bit that couldn't serve the pages. */
    missing: boolean;
    /** A bit from before it served these pages: the installed one, or the older one a project's template version runs. */
    old?: boolean;
    detail: string;
}

/**
 * `bit extension serve`, one per window: bit CLI serves the pages and this talks to it over standard input and output,
 * one JSON message per line (vscode-extension.md, How the extension and bit CLI talk).
 */
export class BitServer implements vscode.Disposable {
    private process: cp.ChildProcess | undefined;
    private starting: Promise<string> | undefined;
    private stderr = '';
    private readonly problemEmitter = new vscode.EventEmitter<ServerProblem>();
    private readonly readyEmitter = new vscode.EventEmitter<string>();

    readonly onProblem = this.problemEmitter.event;

    /** Each time bit starts serving, a restart included, with its address. */
    readonly onReady = this.readyEmitter.event;

    constructor(private readonly folder: string, private readonly handle: RequestHandler, private readonly log: vscode.LogOutputChannel) { }

    /** The pages' address, starting bit the first time it is asked for. */
    url(): Promise<string> {
        this.starting ??= this.start();
        return this.starting;
    }

    send(message: object): void {
        this.process?.stdin?.write(JSON.stringify(message) + '\n');
    }

    private start(): Promise<string> {
        const [command, ...args] = findBit();
        this.stderr = '';
        this.log.info(`Starting ${[command, ...args].join(' ')} extension serve --project ${this.folder}`);

        return new Promise<string>((resolve, reject) => {
            const child = cp.spawn(command, [...args, 'extension', 'serve', '--project', this.folder, '--host-pid', String(process.pid), '--language', vscode.env.language], {
                cwd: this.folder,
                env: { ...process.env, BIT_CLI_TELEMETRY_MAX: telemetryCap() },
                windowsHide: true
            });

            this.process = child;
            const started = Date.now();
            let ready = false;
            const waiting = setTimeout(() => {
                if (!ready && this.process === child) {
                    this.stop();
                    this.fail({ missing: false, detail: `${this.stderr.trim()}\n${vscode.l10n.t("bit didn't start within a minute.")}`.trim() }, reject);
                }
            }, 60000);
            let buffer = '';

            child.stdout?.setEncoding('utf8');
            child.stdout?.on('data', (chunk: string) => {
                buffer += chunk;
                let newline: number;

                while ((newline = buffer.indexOf('\n')) >= 0) {
                    const line = buffer.slice(0, newline).trim();
                    buffer = buffer.slice(newline + 1);
                    const message = parse(line);

                    if (message?.bit === 'ready' && typeof message.url === 'string') {
                        this.log.info(`bit is serving the pages, ${((Date.now() - started) / 1000).toFixed(1)} s after it started`);
                        ready = true;
                        clearTimeout(waiting);
                        resolve(message.url);
                        this.readyEmitter.fire(message.url);
                    } else if (message?.bit === 'request') {
                        this.answer(message as unknown as BitRequest);
                    } else if (line) {
                        this.log.info(line);
                    }
                }
            });

            child.stderr?.setEncoding('utf8');
            child.stderr?.on('data', (chunk: string) => {
                this.stderr = (this.stderr + chunk).slice(-4000);
                this.log.warn(chunk.trimEnd());
            });

            child.on('error', error => {
                const missing = (error as NodeJS.ErrnoException).code === 'ENOENT';
                this.fail({ missing, detail: missing ? '' : error.message }, reject);
            });

            child.on('exit', code => {
                clearTimeout(waiting);

                if (this.process !== child) {
                    return;
                }

                this.process = undefined;
                this.starting = undefined;
                const detail = this.stderr.trim() || `bit ended with exit code ${code}`;
                this.fail({ missing: false, old: /Unrecognized command or argument 'extension'/.test(detail), detail }, ready ? undefined : reject);
            });
        });
    }

    private fail(problem: ServerProblem, reject?: (reason: Error) => void): void {
        this.log.error(problem.missing ? 'bit is not installed' : problem.detail);
        this.starting = undefined;
        reject?.(new Error(problem.detail));
        this.problemEmitter.fire(problem);
    }

    private async answer(request: BitRequest): Promise<void> {
        let result: unknown;

        try {
            result = await this.handle(request);
        } catch (error) {
            result = { error: error instanceof Error ? error.message : String(error) };
        }

        this.send({ bit: 'response', id: request.id, result: result ?? null });
    }

    stop(): void {
        const child = this.process;
        this.process = undefined;
        this.starting = undefined;

        if (child && child.exitCode === null) {
            child.stdin?.end();
            child.kill();
        }
    }

    dispose(): void {
        this.stop();
        this.problemEmitter.dispose();
        this.readyEmitter.dispose();
    }
}

/** The `bit` to run: the one the user set for working on bit itself, the global tool on the PATH, or where dotnet installs global tools. */
function findBit(): string[] {
    const configured = vscode.workspace.getConfiguration('bit').get<string>('cliPath')?.trim();

    if (configured) {
        return configured.toLowerCase().endsWith('.dll') ? ['dotnet', configured] : [configured];
    }

    const tool = path.join(os.homedir(), '.dotnet', 'tools', process.platform === 'win32' ? 'bit.exe' : 'bit');
    const onPath = (process.env.PATH ?? '').split(path.delimiter).some(dir => dir && fs.existsSync(path.join(dir, process.platform === 'win32' ? 'bit.exe' : 'bit')));

    return [onPath || !fs.existsSync(tool) ? 'bit' : tool];
}

/** VS Code's own telemetry setting caps what bit sends from these pages below all, to the error reports (vscode-extension.md, Telemetry). */
export function telemetryCap(): string {
    const level = vscode.workspace.getConfiguration('telemetry').get<string>('telemetryLevel') ?? 'all';

    return vscode.env.isTelemetryEnabled && level === 'all' ? 'all' : 'errors';
}

function parse(line: string): Record<string, unknown> | undefined {
    if (!line.startsWith('{')) {
        return undefined;
    }

    try {
        return JSON.parse(line) as Record<string, unknown>;
    } catch {
        return undefined;
    }
}
