/** Reading the arguments of a request, with a clear failure for anything malformed. */
import { ALL_LEVELS } from '../content/ContentLibrary.ts';
import type { KanjiLevel, Script } from '../content/types.ts';
import type { Rating } from '../core/memory.ts';
import type { Point } from '../core/strokePath.ts';
import type { CardFilter } from '../training/progress.ts';
import { EngineFailure, type EngineRequest } from './protocol.ts';

export const ALL_SCRIPTS: Script[] = ['kanji', 'hiragana', 'katakana'];
export const ALL_RATINGS: Rating[] = ['again', 'hard', 'good', 'easy'];

export function parseRequest(requestJson: string): EngineRequest {
  let request: unknown;

  try {
    request = JSON.parse(requestJson);
  } catch {
    throw new EngineFailure('invalid-request', 'The request is not JSON.');
  }

  const candidate = request as Partial<EngineRequest> | null;
  const hasCommand = typeof candidate?.command === 'string';
  const hasTime = typeof candidate?.now === 'number' && Number.isFinite(candidate.now);

  if (!hasCommand || !hasTime) {
    throw new EngineFailure('invalid-request', 'A request needs a "command" and the time as "now".');
  }

  return candidate as EngineRequest;
}

export function readString(request: EngineRequest, name: string): string {
  const value = request[name];

  if (typeof value !== 'string') {
    throw new EngineFailure('invalid-request', `"${name}" must be text.`);
  }

  return value;
}

export function readOptionalText(request: EngineRequest, name: string): string {
  const value = request[name];

  return typeof value === 'string' ? value : '';
}

export function readOptionalNumber(request: EngineRequest, name: string): number | undefined {
  const value = request[name];

  return typeof value === 'number' ? value : undefined;
}

export function readOptionalStrings(request: EngineRequest, name: string): string[] | undefined {
  const value = request[name];

  if (value === undefined || value === null) {
    return undefined;
  }

  const isListOfText = Array.isArray(value) && value.every(item => typeof item === 'string');

  if (!isListOfText) {
    throw new EngineFailure('invalid-request', `"${name}" must be a list of text.`);
  }

  return value as string[];
}

export function readArray<Item>(request: EngineRequest, name: string): Item[] {
  const value = request[name];

  if (value === undefined || value === null) {
    return [];
  }

  if (!Array.isArray(value)) {
    throw new EngineFailure('invalid-request', `"${name}" must be a list.`);
  }

  return value as Item[];
}

export function readRating(request: EngineRequest): Rating {
  const rating = request.rating as Rating;

  if (!ALL_RATINGS.includes(rating)) {
    throw new EngineFailure('invalid-request', '"rating" must be again, hard, good or easy.');
  }

  return rating;
}

export function readChoice<Value extends string>(value: unknown, choices: Value[], fallback: Value): Value {
  const isOneOfTheChoices = choices.includes(value as Value);

  return isOneOfTheChoices ? value as Value : fallback;
}

export function readCardFilter(request: EngineRequest): CardFilter {
  return readChoice<CardFilter>(request.filter, ['all', 'studying', 'strong', 'unseen'], 'all');
}

export function readScript(value: unknown, fallback: Script): Script {
  return readChoice<Script>(value, ALL_SCRIPTS, fallback);
}

export function readLevel(value: unknown, fallback: KanjiLevel): KanjiLevel {
  const isKnownLevel = ALL_LEVELS.includes(value as KanjiLevel);

  return isKnownLevel ? value as KanjiLevel : fallback;
}

function isFiniteNumber(value: unknown): value is number {
  return typeof value === 'number' && Number.isFinite(value);
}

export function readPoints(value: unknown, name: string): Point[] {
  if (!Array.isArray(value)) {
    throw new EngineFailure('invalid-request', `"${name}" must be a list of points.`);
  }

  return value.map((point: Partial<Point>) => {
    const hasCoordinates = isFiniteNumber(point?.x) && isFiniteNumber(point?.y);

    if (!hasCoordinates) {
      throw new EngineFailure('invalid-request', `Every point in "${name}" needs x and y.`);
    }

    return { x: point.x!, y: point.y! };
  });
}

export function describeError(error: unknown): { code: string; message: string } {
  if (error instanceof EngineFailure) {
    return { code: error.code, message: error.message };
  }

  const message = error instanceof Error ? error.message : String(error);

  return { code: 'internal', message };
}
