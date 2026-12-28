/** The learner's own lessons. Editing the list never copies or deletes character progress. */
import { findKanaRow, readKanaSymbols } from '../../content/kanaRows.ts';
import type { Script } from '../../content/types.ts';
import type { CustomDeck } from '../../core/learnerData.ts';
import type { EngineContext } from '../EngineContext.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { ALL_SCRIPTS, readString } from '../requests.ts';
import { dictionaryText } from './wordBrowser.ts';
import { capitalize } from '../wording.ts';
import type { Deck } from './decks.ts';

const MAXIMUM_NAME_LENGTH = 40;
const MAXIMUM_DESCRIPTION_LENGTH = 120;

/** New and existing editors get the same instructions, whether or not the library is searched. */
export function describeLessonEditor(script: Script) {
  const example = script === 'hiragana' ? 'きゃ' : 'キャ';
  const rule = script === 'kanji'
    ? 'Only kanji are kept, each once.'
    : `Only ${script} are kept, each sound once. ${example} counts as one sound.`;

  return { label: capitalize(script), placeholder: `Type or paste ${script}`, hint: `${rule} Progress is shared across lessons.` };
}

/** Keep the order used in the editor. Break a line wherever the chart row changes. */
function rowLengths(symbols: string[]): number[] {
  const lengths: number[] = [];

  for (const [index, symbol] of symbols.entries()) {
    if (index === 0 || findKanaRow(symbol) !== findKanaRow(symbols[index - 1])) {
      lengths.push(1);
    } else {
      lengths[lengths.length - 1]++;
    }
  }

  return lengths;
}

/** Kanji can be validated against the level index without loading any of the level files. */
function listSymbols(context: EngineContext, script: Script, text: string): string[] {
  if (script !== 'kanji') {
    return readKanaSymbols(text, script);
  }

  return [...new Set(text)].filter(symbol => context.library.getLevel(symbol) !== undefined);
}

export function customLesson(context: EngineContext, deck: CustomDeck): Deck {
  if (deck.script === 'words') throw new EngineFailure('invalid-request', 'Use a word lesson for vocabulary.');
  const script = deck.script ?? 'kanji';
  const symbols = listSymbols(context, script, deck.symbols);
  const isKana = script !== 'kanji';

  return {
    id: deck.id, script, name: deck.name, description: deck.description, symbols, isCustom: true,
    levelName: 'My lesson',
    kanaRowLengths: isKana ? rowLengths(symbols) : undefined,
    searchText: isKana ? symbols.map(symbol => context.library.get(symbol).romaji).join(' ') : '',
  };
}

export function listCustomLessons(context: EngineContext, script: Script): Deck[] {
  return context.requireLearner().decks
    .filter(deck => (deck.script ?? 'kanji') === script)
    .map(deck => customLesson(context, deck));
}

function findCustomDeck(context: EngineContext, id: string): CustomDeck {
  const deck = context.requireLearner().decks.find(candidate => candidate.id === id);

  if (!deck) {
    throw new EngineFailure('invalid-request', `There is no lesson of yours "${id}". The lessons of the plan cannot be changed.`);
  }

  return deck;
}

function readDeckText(request: EngineRequest, name: 'name' | 'description'): string {
  const text = readString(request, name).trim();
  const minimum = name === 'name' ? 1 : 0;
  const maximum = name === 'name' ? MAXIMUM_NAME_LENGTH : MAXIMUM_DESCRIPTION_LENGTH;

  if (text.length < minimum || text.length > maximum) {
    throw new EngineFailure('invalid-request', `A lesson's ${name} has ${minimum} to ${maximum} characters.`);
  }

  return text;
}

function nextId(context: EngineContext, script: Script | 'words'): string {
  const takenIds = new Set(context.requireLearner().decks.map(deck => deck.id));
  // Simultaneous edits on two devices must not collapse different alphabets into one lesson.
  const prefix = `deck-${script === 'kanji' ? '' : script + '-'}${context.now.toString(36)}`;
  let id = prefix;

  for (let suffix = 2; takenIds.has(id); suffix++) {
    id = `${prefix}-${suffix}`;
  }

  return id;
}

/** Older clients create kanji lessons without sending a script. An edit cannot switch the alphabet. */
export function saveCustomLesson(context: EngineContext, request: EngineRequest): string {
  const existing = request.command === 'deck.save' ? findCustomDeck(context, readString(request, 'id')) : undefined;
  const script = request.script === undefined ? existing?.script ?? 'kanji' : readString(request, 'script') as Script | 'words';

  if ((script !== 'words' && !ALL_SCRIPTS.includes(script)) || (existing && script !== (existing.script ?? 'kanji'))) {
    throw new EngineFailure('invalid-request', 'Choose one script when creating a lesson and keep it when editing.');
  }

  const id = existing?.id ?? nextId(context, script);
  const name = existing && request.name === undefined ? existing.name : readDeckText(request, 'name');
  const description = request.description === undefined ? existing?.description ?? '' : readDeckText(request, 'description');
  if (script === 'words') {
    const words = request.wordIds === undefined ? existing?.wordIds : request.wordIds;
    if (!Array.isArray(words) || !words.length || !words.every(id => typeof id === 'string' && dictionaryText(context, id))) {
      throw new EngineFailure('invalid-request', 'Choose at least one dictionary word.');
    }
    context.requireLearner().saveDeck({ id, script, name, description, wordIds: [...new Set<string>(words)], symbols: '' }, context.now);
    return id;
  }
  const symbols = request.symbols === undefined ? existing?.symbols ?? '' : listSymbols(context, script, readString(request, 'symbols')).join('');
  context.requireLearner().saveDeck({ id, script, name, description, symbols }, context.now);

  return id;
}

export function deleteCustomLesson(context: EngineContext, request: EngineRequest): null {
  const deck = findCustomDeck(context, readString(request, 'id'));
  context.requireLearner().deleteDeck(deck.id, context.now);

  return null;
}
