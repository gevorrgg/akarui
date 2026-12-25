/** Listens to recordings with a recogniser of Japanese sounds (listener.py), so that a word said unclearly is noticed. */
import { spawn } from 'node:child_process';
import type { ChildProcessWithoutNullStreams } from 'node:child_process';
import { createInterface } from 'node:readline';

const PYTHON = process.env.AKARUI_PYTHON ?? 'python';

export interface Impression {
  /** The sounds heard, named as the engine names them: b e N ky o o. */
  heard: string[];
  /** How much surer the first sound is than the one it is most easily taken for; above 5 it is clear. */
  clarity: number;
}

/** One recogniser, asked one recording after another. */
export class Listener {
  private readonly program: ChildProcessWithoutNullStreams;
  private readonly waiting: { resolve: (impression: Impression) => void; reject: (error: Error) => void }[] = [];

  constructor() {
    this.program = spawn(PYTHON, ['-X', 'utf8', 'tools/speech/listener.py']);
    let complaints = '';
    this.program.stderr.on('data', chunk => { complaints = (complaints + String(chunk)).slice(-2000); });
    this.program.on('error', error => this.giveUp(error));
    this.program.on('exit', () => this.giveUp(new Error(`The listener stopped (see tools/speech/listener.py for what it needs): ${complaints}`)));
    createInterface({ input: this.program.stdout }).on('line', line => this.waiting.shift()?.resolve(JSON.parse(line) as Impression));
  }

  private giveUp(error: Error): void {
    this.waiting.splice(0).forEach(({ reject }) => reject(error));
  }

  listen(samples: Int16Array, sampleRate: number, phonemes: string[]): Promise<Impression> {
    const recording = Buffer.from(samples.buffer, samples.byteOffset, samples.byteLength).toString('base64');

    return new Promise((resolve, reject) => {
      this.waiting.push({ resolve, reject });
      this.program.stdin.write(`${JSON.stringify({ samples: recording, sampleRate, phonemes })}\n`);
    });
  }

  close(): void {
    this.program.removeAllListeners('exit');
    this.program.stdin.end();
  }
}
