/**
 * The deck library: built-in decks (by topic within each JLPT level, in parts, from decks.json) and
 * the learner's own. A deck is a list of symbols, so a kanji in many decks is one character with one
 * progress. Search is local: names, descriptions, related words of topics, and what the kanji of a
 * deck mean; a smarter matcher can replace scoreDeck later without changing the protocol.
 */
import type { KanjiLevel } from '../../content/types.ts';
import { MASTERED_STRENGTH } from '../../core/memory.ts';
import { createProfile } from '../../core/profiles.ts';
import type { CustomDeck } from '../../core/learnerData.ts';
import { getOverallStrength } from '../../training/progress.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { MY_LIST_ID } from '../presentation.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readOptionalText, readString } from '../requests.ts';

const DECKS_FILE = 'decks.json';
const MAXIMUM_NAME_LENGTH = 40;
const MAXIMUM_DESCRIPTION_LENGTH = 120;
const PREVIEW_LENGTH = 8;
const KANJI = /[\u3400-\u9fff\uf900-\ufaff]/gu;

interface LibraryFile {
  levels: { level: KanjiLevel; name: string; description: string }[];
  topics: { id: string; name: string; description: string; related: string[] }[];
  decks: { id: string; level: KanjiLevel; topic: string; part: number; parts: number; symbols: string }[];
  meanings: Record<string, string>;
}

/** A deck as every command sees it, built-in or the learner's own. */
interface Deck {
  id: string;
  name: string;
  description: string;
  symbols: string[];
  isCustom: boolean;
  level?: KanjiLevel;
  /** "JLPT N4", or "My deck". */
  levelName: string;
  /** What search also looks through: the level and topic names and related words. */
  searchText: string;
}

type KanjiState = 'new' | 'learning' | 'learned';

const libraries = new WeakMap<EngineContext, LibraryFile>();

function readLibrary(context: EngineContext): LibraryFile {
  let library = libraries.get(context);

  if (!library) {
    library = context.readContentFile<LibraryFile>(DECKS_FILE);
    libraries.set(context, library);
  }

  return library;
}

function listBuiltInDecks(context: EngineContext): Deck[] {
  const library = readLibrary(context);

  return library.decks.map(deck => {
    const level = library.levels.find(candidate => candidate.level === deck.level)!;
    const topic = library.topics.find(candidate => candidate.id === deck.topic)!;
    const isPart = deck.parts > 1;
    const name = isPart ? `${topic.name} ${deck.part}` : topic.name;
    const description = isPart ? `Part ${deck.part} of ${deck.parts}: ${topic.description.charAt(0).toLowerCase()}${topic.description.slice(1)}` : topic.description;
    const searchText = [level.name, topic.name, topic.description, ...topic.related].join(' ').toLowerCase();

    return { id: deck.id, name, description, symbols: [...deck.symbols], isCustom: false, level: deck.level, levelName: level.name, searchText };
  });
}

function listCustomDecks(context: EngineContext): Deck[] {
  return context.requireLearner().decks.map(deck => ({
    id: deck.id, name: deck.name, description: deck.description, symbols: [...deck.symbols], isCustom: true, levelName: 'My deck', searchText: '',
  }));
}

function findDeck(context: EngineContext, id: string): Deck {
  const deck = [...listCustomDecks(context), ...listBuiltInDecks(context)].find(candidate => candidate.id === id);

  if (!deck) {
    throw new EngineFailure('invalid-request', `There is no deck "${id}".`);
  }

  return deck;
}

function getState(context: EngineContext, symbol: string): KanjiState {
  const learner = context.requireLearner();

  if (!learner.isIntroduced(symbol)) {
    return 'new';
  }

  return getOverallStrength(learner, context.library, symbol, context.now) >= MASTERED_STRENGTH ? 'learned' : 'learning';
}

function getStudySymbols(context: EngineContext): Set<string> {
  const myList = context.requireLearner().profiles.find(profile => profile.id === MY_LIST_ID);

  return new Set(myList?.customSymbols ?? '');
}

function presentSummary(context: EngineContext, deck: Deck, studySymbols: Set<string>): unknown {
  const learner = context.requireLearner();
  const introduced = deck.symbols.filter(symbol => learner.isIntroduced(symbol));
  const learnedCount = introduced.filter(symbol => getState(context, symbol) === 'learned').length;

  return {
    id: deck.id,
    name: deck.name,
    description: deck.description,
    isCustom: deck.isCustom,
    levelName: deck.levelName,
    count: deck.symbols.length,
    learnedCount,
    learningCount: introduced.length - learnedCount,
    studyCount: deck.symbols.filter(symbol => studySymbols.has(symbol)).length,
    preview: deck.symbols.slice(0, PREVIEW_LENGTH).join(''),
  };
}

export function createDeckCommands(context: EngineContext): CommandTable {
  return {
    decks: request => describeDecks(context, request),
    deck: request => describeDeck(context, readString(request, 'id')),
    'deck.study': request => changeStudy(context, request),
    'deck.create': request => createDeck(context, request),
    'deck.save': request => saveDeck(context, request),
    'deck.delete': request => deleteDeck(context, request),
  };
}

/** The library by level, with the learner's decks; or, with a search, the decks that match it. */
function describeDecks(context: EngineContext, request: EngineRequest): unknown {
  const search = readOptionalText(request, 'search').trim();
  const library = readLibrary(context);
  const studySymbols = getStudySymbols(context);
  const builtIn = listBuiltInDecks(context);
  const custom = listCustomDecks(context);
  const present = (deck: Deck) => presentSummary(context, deck, studySymbols);

  if (search === '') {
    const learner = context.requireLearner();
    const isLearned = (symbol: string) => Boolean(learner.getProgress(symbol)?.learnedAt);

    return {
      search,
      levels: library.levels.map(level => {
        const decks = builtIn.filter(deck => deck.level === level.level);
        // Learned as Cards and Progress count it, of the level's kanji, each once however many decks have it.
        const symbols = [...new Set(decks.flatMap(deck => deck.symbols))];

        return {
          level: level.level,
          name: level.name,
          description: level.description,
          learnedCount: symbols.filter(isLearned).length,
          totalCount: symbols.length,
          decks: decks.map(present),
        };
      }),
      custom: custom.map(present),
    };
  }

  const scored = [...custom, ...builtIn]
    .map((deck, order) => ({ deck, order, ...scoreDeck(deck, search, library.meanings) }))
    .filter(({ score }) => score > 0)
    .sort((first, second) => second.score - first.score || first.order - second.order);

  return {
    search,
    results: scored.map(({ deck, matches }) => ({ ...(present(deck) as object), matches })),
  };
}

/**
 * How well a deck answers a search, and which of its kanji made it match. A name counts most, then
 * the description and related words, then kanji that mean what was searched for.
 */
function scoreDeck(deck: Deck, search: string, meanings: Record<string, string>): { score: number; matches: string } {
  const query = search.toLowerCase();
  const words = query.split(/\s+/u).filter(word => word.length > 0);
  const searchedKanji = search.match(KANJI) ?? [];
  const name = deck.name.toLowerCase();
  const text = `${deck.description} ${deck.searchText}`.toLowerCase();
  const matchesWord = (haystack: string) => words.every(word => new RegExp(`\\b${escape(word)}`, 'u').test(haystack));

  if (searchedKanji.length > 0) {
    const found = searchedKanji.filter(kanji => deck.symbols.includes(kanji));

    return { score: found.length > 0 ? 2 : 0, matches: found.join('') };
  }

  const matchingKanji = deck.symbols.filter(symbol => {
    const meaning = meanings[symbol]?.toLowerCase();
    return meaning !== undefined && matchesWord(meaning);
  });
  // Decks that match equally well keep the library's order, N5 first.
  const score = (matchesWord(name) ? 6 : 0) + (matchesWord(text) ? 3 : 0) + (matchingKanji.length > 0 ? 1 : 0);

  return { score, matches: matchingKanji.slice(0, PREVIEW_LENGTH).join('') };
}

function escape(text: string): string {
  return text.replace(/[.*+?^${}()|[\]\\]/gu, '\\$&');
}

/** One deck with each of its kanji: the character, its first meaning, a kun reading and its state. */
function describeDeck(context: EngineContext, id: string): unknown {
  const deck = findDeck(context, id);
  context.ensureSymbolsLoaded(deck.symbols);

  const kanji = deck.symbols.flatMap(symbol => {
    const character = context.library.find(symbol);

    if (!character) {
      return [];
    }

    return [{
      symbol,
      meaning: character.meanings[0] ?? '',
      kunReading: formatKun(character.kunReadings[0] ?? ''),
      onReading: character.onReadings[0] ?? '',
      state: getState(context, symbol),
    }];
  });

  return { ...(presentSummary(context, deck, getStudySymbols(context)) as object), kanji };
}

/** "た.べる" as "た(べる)": the okurigana in brackets, as dictionaries print them. */
function formatKun(reading: string): string {
  const [stem, okurigana] = reading.replace(/^-|-$/gu, '').split('.');

  return okurigana ? `${stem}(${okurigana})` : stem;
}

/**
 * Adds a deck's kanji to the study list ("My list", a session type of its own), or takes them out.
 * Progress is never touched; a kanji already in the list is not added twice.
 */
function changeStudy(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const deck = findDeck(context, readString(request, 'id'));
  const isAdding = request.add !== false;
  const existing = learner.profiles.find(profile => profile.id === MY_LIST_ID);
  const list = existing ?? createProfile({
    id: MY_LIST_ID, name: 'My list', description: 'The kanji you collected', source: 'custom', adaptsToWeakSkills: true,
  });
  const listed = [...list.customSymbols];
  const deckSymbols = new Set(deck.symbols);
  const customSymbols = isAdding
    ? [...listed, ...deck.symbols.filter(symbol => !listed.includes(symbol))].join('')
    : listed.filter(symbol => !deckSymbols.has(symbol)).join('');

  learner.saveProfile({ ...list, customSymbols });

  return describeDeck(context, deck.id);
}

function readDeckText(request: EngineRequest, name: string, maximum: number, isRequired: boolean): string | undefined {
  if (request[name] === undefined && !isRequired) {
    return undefined;
  }

  const text = readOptionalText(request, name).trim();

  if ((isRequired && text === '') || text.length > maximum) {
    throw new EngineFailure('invalid-request', `A deck's ${name} has ${isRequired ? 1 : 0} to ${maximum} characters.`);
  }

  return text;
}

/** Only kanji the content knows, each once, in the order given. */
function readDeckSymbols(context: EngineContext, request: EngineRequest): string | undefined {
  if (request.symbols === undefined) {
    return undefined;
  }

  const kanji = readOptionalText(request, 'symbols').match(KANJI) ?? [];

  return [...new Set(kanji)].filter(symbol => context.library.getLevel(symbol) !== undefined).join('');
}

function createDeck(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const takenIds = new Set(learner.decks.map(deck => deck.id));
  let id = `deck-${context.now.toString(36)}`;

  for (let suffix = 2; takenIds.has(id); suffix += 1) {
    id = `deck-${context.now.toString(36)}-${suffix}`;
  }

  const deck: CustomDeck = {
    id,
    name: readDeckText(request, 'name', MAXIMUM_NAME_LENGTH, true)!,
    description: readDeckText(request, 'description', MAXIMUM_DESCRIPTION_LENGTH, false) ?? '',
    symbols: readDeckSymbols(context, request) ?? '',
  };
  learner.saveDeck(deck);

  return describeDeck(context, id);
}

function findCustomDeck(context: EngineContext, id: string): CustomDeck {
  const deck = context.requireLearner().decks.find(candidate => candidate.id === id);

  if (!deck) {
    throw new EngineFailure('invalid-request', `There is no deck of yours "${id}". Built-in decks cannot be changed.`);
  }

  return deck;
}

function saveDeck(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const existing = findCustomDeck(context, readString(request, 'id'));

  learner.saveDeck({
    ...existing,
    name: readDeckText(request, 'name', MAXIMUM_NAME_LENGTH, request.name !== undefined) ?? existing.name,
    description: readDeckText(request, 'description', MAXIMUM_DESCRIPTION_LENGTH, false) ?? existing.description,
    symbols: readDeckSymbols(context, request) ?? existing.symbols,
  });

  return describeDeck(context, existing.id);
}

function deleteDeck(context: EngineContext, request: EngineRequest): unknown {
  const deck = findCustomDeck(context, readString(request, 'id'));
  context.requireLearner().deleteDeck(deck.id);

  return null;
}
