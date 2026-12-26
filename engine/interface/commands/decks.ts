/**
 * The Lessons page shows the selected script: kana rows or the kanji plan (decks.json).
 * Any lesson can be started directly. Learners can make their own lessons in each script.
 * The protocol and saved progress call lessons decks.
 */
import { getNextReviewOf } from '../../training/scheduledReviews.ts';
import { isOftenMissed } from './repeats.ts';
import { getNextKanaRow, findKanaRow } from '../../content/kanaRows.ts';
import type { KanjiLevel, Lesson, Script, Word } from '../../content/types.ts';
import { findEnglishStem } from '../../core/englishStem.ts';
import { MASTERED_STRENGTH } from '../../core/memory.ts';
import { isKanji } from '../../core/kana.ts';
import { describeKanaStars, describeKanjiStars, getMastery } from '../../training/mastery.ts';
import { getOverallStrength, listStudiedKanji } from '../../training/progress.ts';
import { listChosenSymbols, saveChosenSymbols } from '../../training/studyList.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { presentKanaWord, presentWord } from '../presentation.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readOptionalText, readScript, readString } from '../requests.ts';
import { customLesson, deleteCustomLesson, describeLessonEditor, listCustomLessons, saveCustomLesson } from './customLessons.ts';
import { describeKanaLessons, findKanaLesson } from './kanaLessons.ts';

const DECKS_FILE = 'decks.json';
const PREVIEW_LENGTH = 8;
const WORDS_PER_CHARACTER_IN_LESSON = 2;
const LONGEST_KANJI_WORD = 3;
const KANJI = /[\u3400-\u9fff\uf900-\ufaff]/gu;

interface LibraryFile {
  searchPrefixes?: Record<string, number[]>;
  levels: { level: KanjiLevel; name: string; description: string }[];
  topics: { id: string; description: string; related: string[] }[];
  lessons: Lesson[];
  meanings: Record<string, string>;
}

/** A deck as every command sees it, built-in or the learner's own. */
export interface Deck {
  id: string;
  script: Script;
  name: string;
  description: string;
  symbols: string[];
  isCustom: boolean;
  level?: KanjiLevel;
  kanaRowLengths?: number[];
  /** "JLPT N4", "Hiragana · Basic" or "My lesson". */
  levelName: string;
  /** What search also looks through: the level and topic names and related words. */
  searchText: string;
}

type CharacterState = 'new' | 'learning' | 'learned';

/** Cache only the immutable catalogue. Counts, custom lessons and Up next always use the current learner. */
interface LessonLibrary extends LibraryFile {
  byLevel?: Map<KanjiLevel, Deck[]>;
}

const libraries = new WeakMap<EngineContext, LessonLibrary>();

function readLibrary(context: EngineContext): LessonLibrary {
  let library = libraries.get(context);

  if (!library) {
    library = context.readContentFile<LibraryFile>(DECKS_FILE);
    libraries.set(context, library);
  }

  return library;
}

/** The same lesson as on the page, without constructing every deck summary for each new card. */
export function getKanjiLesson(context: EngineContext, symbol: string): string[] {
  const lesson = readLibrary(context).lessons.find(candidate => candidate.symbols.includes(symbol));

  return lesson ? [...lesson.symbols] : [];
}

/** Use the same catalogue as Lessons, but preview only the current row of a kana family. */
export function homeLesson(context: EngineContext, symbol: string, script: Script, learner = context.requireLearner()) {
  const row = findKanaRow(symbol);
  const lesson = row
    ? findKanaLesson(context.library, 'kana-' + script + '-' + context.library.get(row.symbols[0]).romaji)
    : readLibrary(context).lessons.find(candidate => candidate.symbols.includes(symbol));
  const symbols = [...(lesson?.symbols ?? [])];
  const learned = symbols.filter(sign => learner.getProgress(sign)?.learnedAt != null).length;
  const name = script[0].toUpperCase() + script.slice(1);

  return {
    lessonName: lesson ? name + ' · ' + lesson.name : name,
    lessonPreview: (row?.symbols ?? symbols).join(' '),
    lessonProgress: learned / Math.max(symbols.length, 1),
  };
}

function kanjiLesson(library: LibraryFile, lesson: Lesson): Deck {
  const level = library.levels.find(candidate => candidate.level === lesson.level)!;
  const topic = library.topics.find(candidate => candidate.id === lesson.topic);
  const symbols = [...lesson.symbols];
  const description = symbols.map(symbol => library.meanings[symbol]?.split('; ')[0] ?? '').join(', ');
  const searchText = [level.name, lesson.name, topic?.description ?? '', ...topic?.related ?? []].join(' ').toLowerCase();

  return {
    id: lesson.id, script: 'kanji', name: lesson.name, description, symbols, isCustom: false, level: lesson.level, levelName: level.name, searchText,
  };
}

function lessonsByLevel(library: LessonLibrary): Map<KanjiLevel, Deck[]> {
  if (!library.byLevel) {
    library.byLevel = new Map(library.levels.map(({ level }) => [level, []]));
    for (const lesson of library.lessons) {
      library.byLevel.get(lesson.level)!.push(kanjiLesson(library, lesson));
    }
  }

  return library.byLevel;
}

function findDeck(context: EngineContext, id: string): Deck {
  const custom = context.requireLearner().decks.find(deck => deck.id === id);
  if (custom) {
    return customLesson(context, custom);
  }

  if (id.startsWith('kana-')) {
    const kana = findKanaLesson(context.library, id);
    if (kana) {
      return kana;
    }
  } else {
    const library = readLibrary(context);
    const lesson = library.lessons.find(candidate => candidate.id === id);
    if (lesson) {
      return kanjiLesson(library, lesson);
    }
  }

  throw new EngineFailure('invalid-request', `There is no lesson "${id}".`);
}

function getState(context: EngineContext, deck: Deck, symbol: string): CharacterState {
  const learner = context.requireLearner();
  const progress = learner.getProgress(symbol);

  if (!progress) {
    return 'new';
  }

  // Count known kana as Cards and Progress do, including a whole alphabet marked as known.
  // The strength shown by existing kanji lessons can still be below 80% after marking a card known.
  if (deck.script !== 'kanji') {
    return progress.learnedAt === null ? 'learning' : 'learned';
  }

  return getOverallStrength(learner, context.library, symbol, context.now) >= MASTERED_STRENGTH ? 'learned' : 'learning';
}

/** What every lesson is compared with: the learner's list and the next character in the plan. */
interface StudyPlan {
  chosenSymbols: Set<string>;
  nextSymbol: string | undefined;
}

/** Browsing another script previews its next lesson without switching the learner's daily study. */
function readStudyPlan(context: EngineContext, script: Script): StudyPlan {
  const learner = context.requireLearner();
  const { kanaGroups } = learner.settings.study;

  if (script !== 'kanji') {
    const row = getNextKanaRow(script, kanaGroups, symbol => learner.isIntroduced(symbol));

    return { chosenSymbols: new Set(), nextSymbol: row?.symbols.find(symbol => !learner.isIntroduced(symbol)) };
  }

  const nextSymbol = listStudiedKanji(context.library, learner).find(symbol => !learner.isIntroduced(symbol));

  return { chosenSymbols: new Set(listChosenSymbols(learner)), nextSymbol };
}

/** The kana tile fits three glyphs. A combined sound either fits in full or waits for the detail. */
function previewOf(deck: Deck): string {
  if (deck.script === 'kanji') {
    return deck.symbols.slice(0, PREVIEW_LENGTH).join('');
  }

  let preview = '';
  for (const symbol of deck.symbols) {
    if (preview.length + symbol.length > 3) {
      break;
    }
    preview += symbol;
  }
  return preview;
}

function presentSummary(context: EngineContext, deck: Deck, { chosenSymbols, nextSymbol }: StudyPlan) {
  const learner = context.requireLearner();
  const introduced = deck.symbols.filter(symbol => learner.isIntroduced(symbol));
  const learnedCount = introduced.filter(symbol => getState(context, deck, symbol) === 'learned').length;

  const dueCount = introduced.filter(symbol => {
    const due = getNextReviewOf(learner, context.library, symbol, deck.script, context.hasAudio);
    return due !== null && due <= context.now;
  }).length;
  const difficultSymbols = introduced.filter(symbol => learner.isRepeatedMoreOften(symbol) || isOftenMissed(learner, symbol));
  const isNext = !deck.isCustom && nextSymbol !== undefined && deck.symbols.includes(nextSymbol);
  const complete = learnedCount > 0 && learnedCount === deck.symbols.length;
  const state = dueCount ? 'review' : complete ? 'complete' : isNext ? 'next' : introduced.length ? 'learning' : 'new';
  const actionLabel = complete ? 'Review Lesson' : introduced.length ? 'Continue Lesson' : 'Start Lesson';

  return {
    id: deck.id,
    state, dueCount, actionLabel, difficultSymbols,
    script: deck.script,
    name: deck.name,
    description: deck.description,
    isCustom: deck.isCustom,
    levelName: deck.levelName,
    count: deck.symbols.length,
    learnedCount,
    learningCount: introduced.length - learnedCount,
    studyCount: deck.symbols.filter(symbol => chosenSymbols.has(symbol)).length,
    isNext,
    preview: previewOf(deck),
    ...(deck.script !== 'kanji' ? { isKana: true, countText: `${deck.symbols.length} kana` } : {}),
  };
}

export function createDeckCommands(context: EngineContext): CommandTable {
  return {
    decks: request => describeDecks(context, request),
    deck: request => describeDeck(context, readString(request, 'id')),
    'deck.study': request => changeStudy(context, request),
    'deck.create': request => describeDeck(context, saveCustomLesson(context, request)),
    'deck.save': request => describeDeck(context, saveCustomLesson(context, request)),
    'deck.delete': request => deleteCustomLesson(context, request),
  };
}

/** The library by level, with the learner's decks; or, with a search, the decks that match it. */
function describeDecks(context: EngineContext, request: EngineRequest): unknown {
  const search = readOptionalText(request, 'search').trim();
  const study = context.requireLearner().settings.study;
  const script = readScript(request.script, study.script);
  const studyPlan = readStudyPlan(context, script);
  const present = (deck: Deck) => presentSummary(context, deck, studyPlan);
  const custom = listCustomLessons(context, script);
  const page = { script, editor: describeLessonEditor(script), search };

  if (script !== 'kanji') {
    return { ...page, ...describeKanaLessons(context.library, script, study.kanaGroups, search, custom, present) };
  }

  const library = readLibrary(context);
  const byLevel = lessonsByLevel(library);

  if (search === '') {
    const learner = context.requireLearner();
    const isLearned = (symbol: string) => learner.getProgress(symbol)?.learnedAt != null;

    return {
      ...page,
      levels: library.levels.map(level => {
        const decks = byLevel.get(level.level)!;
        // Learned as Cards and Progress count it, of the level's kanji, each once however many decks have it.
        const symbols = context.library.getSymbolsOfLevel(level.level);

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

  const builtIn = candidateLessons(library, [...byLevel.values()].flat(), search);
  const scoreDeck = createDeckScorer(search, library.meanings);
  const scored = [...custom, ...builtIn]
    .map((deck, order) => ({ deck, order, ...scoreDeck(deck) }))
    .filter(({ score }) => score > 0)
    .sort((first, second) => second.score - first.score || first.order - second.order);

  return {
    ...page,
    results: scored.map(({ deck, matches }) => ({ ...present(deck), matches })),
  };
}

/** Short, literal and Japanese queries still use the original full scorer. */
function candidateLessons(library: LibraryFile, decks: Deck[], query: string): Deck[] {
  const { searchPrefixes } = library;
  const term = query.toLowerCase().split(/\s+/u).find(word => /^[a-z]{3,}$/u.test(word));
  if (!searchPrefixes || !term || query.match(KANJI)) return decks;

  const prefix = term.slice(0, 3);
  const stem = findEnglishStem(term).slice(0, 3);
  if (stem.length < 3) return decks;
  const orders = new Set([...(searchPrefixes[prefix] ?? []), ...(searchPrefixes[stem] ?? [])]);
  return [...orders].sort((first, second) => first - second).map(index => decks[index]);
}

/**
 * Compile a query once per keystroke, not once for each of the thousands of kanji meanings.
 * A name counts most, then the description and related words, then the meanings of the kanji.
 */
function createDeckScorer(search: string, meanings: Record<string, string>) {
  const searchedKanji = search.match(KANJI) ?? [];

  if (searchedKanji.length > 0) {
    return (deck: Deck) => {
      const found = searchedKanji.filter(kanji => deck.symbols.includes(kanji));

      return { score: found.length > 0 ? 2 : 0, matches: found.join('') };
    };
  }

  const terms = search.toLowerCase().split(/\s+/u).map(createWordMatcher);
  const matchesAll = (text: string) => terms.every(matches => matches(text));

  return (deck: Deck) => {
    const name = deck.name.toLowerCase();
    const text = `${deck.description} ${deck.searchText}`.toLowerCase();
    const matchingKanji = deck.symbols.filter(symbol => {
      const meaning = meanings[symbol]?.toLowerCase();
      return meaning !== undefined && matchesAll(meaning);
    });
    const score = (matchesAll(name) ? 6 : 0) + (matchesAll(text) ? 3 : 0) + (matchingKanji.length > 0 ? 1 : 0);

    return { score, matches: matchingKanji.slice(0, PREVIEW_LENGTH).join('') };
  };
}

/**
 * A searched word is found as the start of a word, so that a lesson is found while the word is still being
 * typed, or as another form of the same word: "hesitation" finds "hesitate".
 */
function createWordMatcher(searchedWord: string) {
  const prefix = new RegExp(`\\b${escape(searchedWord)}`, 'u');
  const searchedStem = findEnglishStem(searchedWord);

  return (text: string) => prefix.test(text) || text.split(/[^a-z]+/u).some(word => findEnglishStem(word) === searchedStem);
}

function escape(text: string): string {
  return text.replace(/[.*+?^${}()|[\]\\]/gu, '\\$&');
}

/** The historical 'kanji' field holds one tile per character, including each combined kana sound. */
function describeDeck(context: EngineContext, id: string): unknown {
  const deck = findDeck(context, id);
  context.ensureSymbolsLoaded(deck.symbols);
  const isKana = deck.script !== 'kanji';
  const words = chooseWordsOfLesson(context, deck).map(isKana ? presentKanaWord : presentWord);

  const kanji = deck.symbols.flatMap(symbol => {
    const character = context.library.find(symbol);

    if (!character) {
      return [];
    }

    const mastery = getMastery(context.requireLearner(), context.library, character);

    return [{
      symbol,
      meaning: isKana ? character.romaji : character.meanings[0] ?? '',
      kunReading: formatKun(character.kunReadings[0] ?? ''),
      onReading: character.onReadings[0] ?? '',
      state: getState(context, deck, symbol),
      starCount: mastery.starCount,
      mostStars: mastery.mostStars,
    }];
  });

  const starsExplanation = isKana ? describeKanaStars() : describeKanjiStars();

  const summary = presentSummary(context, deck, readStudyPlan(context, deck.script));

  return { ...summary, editor: describeLessonEditor(deck.script), kanji, kanaRowLengths: deck.kanaRowLengths, words, starsExplanation };
}

/** Short compounds first for kanji. Keep the curated kana words even when longer, like きゅうり. */
function chooseWordsOfLesson({ library }: EngineContext, deck: Deck): Word[] {
  const isCompound = ({ text }: Word) => text.length === 2 && [...text].every(isKanji);
  const words = deck.symbols.flatMap(symbol => {
    const common = library.getWordsFor(symbol).filter(({ text }) => text !== symbol && (deck.script !== 'kanji' || text.length <= LONGEST_KANJI_WORD));
    const compoundsFirst = [...common.filter(isCompound), ...common.filter(word => !isCompound(word))];

    return compoundsFirst.slice(0, WORDS_PER_CHARACTER_IN_LESSON);
  });

  return [...new Set(words)];
}

/** "た.べる" as "た(べる)": the okurigana in brackets, as dictionaries print them. */
function formatKun(reading: string): string {
  const [stem, okurigana] = reading.replace(/^-|-$/gu, '').split('.');

  return okurigana ? `${stem}(${okurigana})` : stem;
}

/** Puts a lesson next, by adding its kanji to the learner's list, or takes it out again. Progress is never touched. */
function changeStudy(context: EngineContext, request: EngineRequest): unknown {
  const learner = context.requireLearner();
  const deck = findDeck(context, readString(request, 'id'));

  if (deck.script !== 'kanji') {
    throw new EngineFailure('invalid-request', 'Only kanji can be added to My list. Start this lesson directly instead.');
  }

  const isAdding = request.add !== false;
  const chosen = listChosenSymbols(learner);

  saveChosenSymbols(learner, isAdding ? [...chosen, ...deck.symbols] : chosen.filter(symbol => !deck.symbols.includes(symbol)), context.now);
  context.ensureStudyLevelsLoaded();

  return describeDeck(context, deck.id);
}
