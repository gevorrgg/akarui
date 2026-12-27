/** Marks are independent edits to general preferences, never answers or changes to a session. */
import { normalizeReading } from '../../core/kana.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { markState, type TargetKind } from '../markPresentation.ts';
import { presentWord } from '../presentation.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readOptionalText, readString } from '../requests.ts';
import { describeCollection } from './collections.ts';

export function createMarkCommands(context: EngineContext): CommandTable {
  return {
    'marks.get': request => {
      const target = resolveTarget(context, request);
      return target ? { mark: markState(context.requireLearner(), target.kind, target.text) } : {};
    },
    'marks.set': request => setMark(context, request),
    'marks.rollback': () => {
      const undo = context.undoMark;
      context.undoMark = undefined;
      undo?.();
      return { rolledBack: Boolean(undo) };
    },
    'word.detail': request => {
      const target = resolveTarget(context, request);
      if (target?.kind !== 'word') throw new EngineFailure('invalid-request', 'Choose a dictionary word.');
      const word = context.library.getWord(target.text);
      return { ...presentWord(word), mark: markState(context.requireLearner(), 'word', word.text) };
    },
    collections: request => describeCollection(context, request),
  };
}

/** Reading uses a separate dictionary. Never infer a headword from an inflection, translation
 * or first kanji. A homograph with a different pronunciation is not our vocabulary entry.
 */
function resolveTarget(context: EngineContext, request: EngineRequest): { kind: TargetKind; text: string } | undefined {
  context.requireLearner();
  const id = request.id === undefined ? undefined : readString(request, 'id');
  const kind = id === undefined ? request.kind : id.split(':')[0];
  const text = id === undefined ? readString(request, 'text') : id.slice(id.indexOf(':') + 1);
  if (!text || (kind !== 'character' && kind !== 'word')) return undefined;

  if (kind === 'word') {
    context.ensureSymbolsLoaded([...text]);
    const word = context.library.findWord(text);
    const reading = readOptionalText(request, 'reading');
    if (!word || (reading && normalizeReading(word.reading) !== normalizeReading(reading))) return undefined;
  } else {
    context.ensureSymbolsLoaded([text]);
    if (!context.library.has(text)) return undefined;
  }

  return { kind, text };
}

function setMark(context: EngineContext, request: EngineRequest) {
  const learner = context.requireLearner();
  const target = resolveTarget(context, request);
  const { field, value } = request;
  if (!target || typeof value !== 'boolean' || (field !== 'saved' && field !== 'difficult')) {
    throw new EngineFailure('invalid-request', 'Choose a card and a mark to change.');
  }

  const { kind, text } = target;
  const collection = kind === 'word' ? 'wordRepeatMarks' : 'repeatMarks';
  context.undoMark = field === 'saved'
    ? learner.setMark('savedMarks', `${kind}:${text}`, value, context.now)
    : learner.setMark(collection, text, value, context.now);
  return markState(learner, kind, text);
}
