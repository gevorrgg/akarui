/**
 * The contract between the learning engine and the native apps.
 *
 * Every app (Apple, Android, Windows, Linux) runs this same engine in its platform's JavaScript
 * engine and talks to it through one function: handle(requestJson) returns responseJson. The engine
 * never touches files or databases. It reads content through the host, and it reports every change
 * to learning progress in the response, so that the app can save them in one transaction.
 *
 * spec/ENGINE-PROTOCOL.md describes each command for app developers.
 */
import type { CharacterProgress, ExportFile, GeneralData, ReviewRecord, WordProgress } from '../core/learnerData.ts';

/** What every native app provides to the engine. Both functions are called synchronously. */
export interface EngineHost {
  /** The JSON text of one content file, such as "index.json" or "kanji-level-5.json". */
  readContent(fileName: string): string;
  /** Every saved review as a JSON array, oldest first. Only read for statistics and backups. */
  readReviews(): string;
}

export interface EngineRequest {
  command: string;
  /** The current time in milliseconds since 1970. The engine never reads the clock itself. */
  now: number;
  [argument: string]: unknown;
}

/** A change to saved progress. Apply them in order, in one transaction. */
export type StorageChange =
  | { kind: 'save-character'; progress: CharacterProgress }
  | { kind: 'delete-character'; symbol: string }
  | { kind: 'save-word'; progress: WordProgress }
  | { kind: 'delete-word'; text: string }
  | { kind: 'save-general'; general: GeneralData }
  | { kind: 'add-reviews'; reviews: ReviewRecord[] }
  | { kind: 'replace-everything'; file: ExportFile };

export interface EngineError {
  /** "unknown-command", "invalid-request", "not-open", "no-session", "invalid-backup" or "internal". */
  code: string;
  message: string;
}

export type EngineResponse =
  | { ok: true; result: unknown; changes: StorageChange[] }
  | { ok: false; error: EngineError; changes: StorageChange[] };

/** The version of this protocol. Apps check it when they load the engine. */
export const PROTOCOL_VERSION = 2;

export class EngineFailure extends Error {
  readonly code: string;

  constructor(code: string, message: string) {
    super(message);
    this.code = code;
  }
}
