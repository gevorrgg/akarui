/** A collection is a live query, not a deck or a second copy of progress. Paging is for display only. */
import { ALL_LEVELS } from '../../content/ContentLibrary.ts';
import { toRomaji } from '../../core/kana.ts';
import type { EngineContext } from '../EngineContext.ts';
import { markState, type TargetKind } from '../markPresentation.ts';
import { getMainSoundOf } from '../presentation.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readOptionalNumber, readOptionalText } from '../requests.ts';
import { countMisses, countWordMisses, difficultGroups, difficultWords } from './repeats.ts';

const FILTERS = ['all', 'saved', 'difficult', 'marked', 'missed'] as const;
type Filter = typeof FILTERS[number];

export const COLLECTION_PINS = [
  { id: 'saved-characters', name: 'Saved Characters' },
  { id: 'saved-words', name: 'Saved Words' },
  { id: 'difficult-characters', name: 'Difficult Characters' },
  { id: 'difficult-words', name: 'Difficult Words' },
];

export function savedTexts(context: EngineContext, kind: TargetKind): string[] {
  const prefix = kind + ':';
  return context.requireLearner().savedIds.filter(id => id.startsWith(prefix)).map(id => id.slice(prefix.length));
}

/** The level holding a word is always one of the levels of its kanji. Kana is loaded on open. */
export function availableTexts(context: EngineContext, kind: TargetKind, texts: string[]): string[] {
  if (kind === 'word') {
    context.ensureSymbolsLoaded(texts.flatMap(text => [...text]));
    return texts.filter(text => context.library.findWord(text));
  }

  return texts.filter(text => context.library.has(text) || context.library.getLevel(text) !== undefined);
}

function members(context: EngineContext, kind: TargetKind, filter: Filter): string[] {
  const { library } = context;
  if (filter === 'all') {
    context.ensureLevelsLoaded(ALL_LEVELS);
    if (kind === 'word') return library.getAllWords().map(word => word.text).sort();
    return [...library.getKana('hiragana'), ...library.getKana('katakana'), ...library.getLoadedKanji()].map(card => card.symbol);
  }

  if (filter === 'saved') return savedTexts(context, kind);
  if (kind === 'word') {
    const { marked, suggested, practiceWords } = difficultWords(context.requireLearner());
    return filter === 'marked' ? marked : filter === 'missed' ? suggested : practiceWords;
  }

  const { marked, suggested, practiceSymbols } = difficultGroups(context);
  return filter === 'marked' ? marked : filter === 'missed' ? suggested : practiceSymbols;
}

function describeEntry(context: EngineContext, kind: TargetKind, text: string) {
  const learner = context.requireLearner();
  const word = kind === 'word' ? context.library.getWord(text) : undefined;
  const character = kind === 'character' ? context.findCharacter(text) : undefined;
  const reading = word ? word.reading : character!.romaji || getMainSoundOf(context.library, learner, character!);
  const meaning = (word ?? character!).meanings.slice(0, 2).join(', ');
  const misses = word ? countWordMisses(learner, text) : countMisses(learner, text);
  const missText = misses === 0 ? '' : misses === 1 ? 'missed once' : `missed ${misses} times`;
  return { text, reading, meaning, mark: markState(learner, kind, text), missText };
}

function matchingTexts(context: EngineContext, kind: TargetKind, filter: Filter, search: string) {
  const texts = availableTexts(context, kind, members(context, kind, filter));
  if (!search) return texts;

  return texts.filter(text => {
    if (text.includes(search)) return true;
    const card = kind === 'word' ? context.library.getWord(text) : context.findCharacter(text);
    const readings = 'reading' in card ? [card.reading] : [card.romaji, ...card.onReadings, ...card.kunReadings];
    return card.meanings.some(meaning => meaning.toLowerCase().includes(search))
      || readings.some(reading => reading.includes(search) || toRomaji(reading).includes(search));
  });
}

function emptyMessage(kind: TargetKind, filter: Filter, search: string): string {
  if (search) return 'No matching cards.';
  const noun = kind === 'word' ? 'words' : 'characters';
  switch (filter) {
    case 'saved': return `No saved ${noun} yet. Use the bookmark on a card or during practice.`;
    case 'difficult': case 'marked': return `No difficult ${noun} yet. Use the flag on a card or during practice.`;
    case 'missed': return `No frequently missed ${noun} right now.`;
    case 'all': return 'No cards available.';
  }
}

export function describeCollection(context: EngineContext, request: EngineRequest) {
  context.requireLearner();
  const { kind } = request;
  const filter = FILTERS.find(name => name === (request.filter ?? 'all'));
  if (!filter || (kind !== 'word' && kind !== 'character')) {
    throw new EngineFailure('invalid-request', 'Choose a character or word collection.');
  }

  const search = readOptionalText(request, 'search').trim().toLowerCase();
  const offset = Math.max(0, Math.floor(readOptionalNumber(request, 'offset') ?? 0));
  const limit = Math.min(200, Math.max(1, Math.floor(readOptionalNumber(request, 'limit') ?? 60)));
  const texts = matchingTexts(context, kind, filter, search);
  const entries = texts.slice(offset, offset + limit).map(text => describeEntry(context, kind, text));
  const quickId = filter === 'all' || !texts.length ? undefined : `${filter}-${kind}s`;
  return { entries, total: texts.length, quickId, emptyText: emptyMessage(kind, filter, search) };
}

/** Resolve at launch, not when the list opened: a removed bookmark cannot fall back to a regular session. */
export function collectionPractice(context: EngineContext, request: EngineRequest): EngineRequest | undefined {
  const id = request.quickId === 'difficult' ? 'difficult-characters' : readOptionalText(request, 'quickId');
  const match = /^(saved|difficult|marked|missed)-(character|word)s$/.exec(id);
  if (!match) return undefined;
  const filter = match[1] as Filter;
  const kind = match[2] as TargetKind;
  const search = readOptionalText(request, 'search').trim().toLowerCase();
  const texts = matchingTexts(context, kind, filter, search);
  const chosen = kind === 'word' ? { words: texts } : { symbols: texts };
  return { command: request.command, now: request.now, quickId: id, ...chosen, emptyText: texts.length ? undefined : emptyMessage(kind, filter, search) };
}
