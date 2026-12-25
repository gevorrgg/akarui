/**
 * Runs the built engine (engine-dist/akarui-engine.js) the way a native app does: in a sandbox with
 * nothing but standard JavaScript, reading content through the host and saving the changes it
 * reports. Used by the tests and to record the shared test vectors in spec/vectors.
 */
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { runInNewContext } from 'node:vm';
import type { CharacterProgress, GeneralData, ReviewRecord, WordProgress } from '../engine/core/learnerData.ts';
import type { EngineResponse, StorageChange } from '../engine/interface/protocol.ts';

export const ENGINE_BUNDLE_PATH = 'engine-dist/akarui-engine.js';
export const CONTENT_DIRECTORY = 'public/content';

interface EngineHandle {
  handle(requestJson: string): string;
}

interface BundleGlobals {
  AkaruiEngine: { protocolVersion: number; create(host: unknown): EngineHandle };
}

export interface RecordedExchange {
  request: Record<string, unknown>;
  response: EngineResponse;
}

/** A stand-in for the database of a native app. */
export class SavedProgress {
  characters = new Map<string, CharacterProgress>();
  words = new Map<string, WordProgress>();
  general: GeneralData | null = null;
  reviews: ReviewRecord[] = [];

  apply(changes: StorageChange[]): void {
    for (const change of changes) {
      this.applyChange(change);
    }
  }

  private applyChange(change: StorageChange): void {
    switch (change.kind) {
      case 'save-character':
        this.characters.set(change.progress.symbol, change.progress);
        break;
      case 'delete-character':
        this.characters.delete(change.symbol);
        break;
      case 'save-word':
        this.words.set(change.progress.text, change.progress);
        break;
      case 'delete-word':
        this.words.delete(change.text);
        break;
      case 'save-general':
        this.general = change.general;
        break;
      case 'add-reviews':
        this.reviews.push(...change.reviews);
        break;
      case 'replace-everything':
        this.characters = new Map(change.file.characters.map(progress => [progress.symbol, progress]));
        this.words = new Map(change.file.words.map(progress => [progress.text, progress]));
        this.general = change.file.general;
        this.reviews = [...change.file.reviews];
        break;
    }
  }
}

export function loadEngineBundle(bundlePath = ENGINE_BUNDLE_PATH): BundleGlobals {
  const source = readFileSync(bundlePath, 'utf8');
  const sandbox = {} as BundleGlobals;
  runInNewContext(source, sandbox, { filename: bundlePath });

  return sandbox;
}

export class HarnessApp {
  readonly saved = new SavedProgress();
  readonly exchanges: RecordedExchange[] = [];
  private readonly engine: EngineHandle;
  now: number;

  constructor(startTime: number, bundlePath = ENGINE_BUNDLE_PATH) {
    this.now = startTime;
    const { AkaruiEngine } = loadEngineBundle(bundlePath);

    this.engine = AkaruiEngine.create({
      readContent: (fileName: string) => readFileSync(join(CONTENT_DIRECTORY, fileName), 'utf8'),
      readReviews: () => JSON.stringify(this.saved.reviews),
    });
  }

  /** Sends a request and saves its changes. Returns the whole response. */
  send(command: string, argumentsByName: Record<string, unknown> = {}): EngineResponse {
    const request = { command, now: this.now, ...argumentsByName };
    const response = JSON.parse(this.engine.handle(JSON.stringify(request))) as EngineResponse;
    this.saved.apply(response.changes);
    this.exchanges.push({ request, response });

    return response;
  }

  /** Sends a request that must succeed and returns its result. */
  call<Result = any>(command: string, argumentsByName: Record<string, unknown> = {}): Result {
    const response = this.send(command, argumentsByName);

    if (!response.ok) {
      throw new Error(`${command} failed: ${response.error.code}: ${response.error.message}`);
    }

    return response.result as Result;
  }

  /** Opens the engine with whatever is saved, as an app does at start. */
  open(hasAudio = true): any {
    return this.call('open', {
      characters: [...this.saved.characters.values()],
      words: [...this.saved.words.values()],
      general: this.saved.general,
      hasAudio,
    });
  }
}
