/**
 * Lessons opens on the personal path. The four independent libraries show kanji,
 * kana families or word topics, plus custom lessons. Any lesson can be started directly.
 * The protocol and saved progress call lessons decks.
 */
import type { Word } from '../../content/types.ts';
import { isKanji } from '../../core/kana.ts';
import { describeKanaStars, describeKanjiStars, getMastery } from '../../training/mastery.ts';
import { listChosenSymbols, saveChosenSymbols } from '../../training/studyList.ts';
import type { CommandTable, EngineContext } from '../EngineContext.ts';
import { presentKanaWord, presentWord } from '../presentation.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readOptionalText, readScript, readString } from '../requests.ts';
import { customLesson, deleteCustomLesson, describeLessonEditor, listCustomLessons, saveCustomLesson } from './customLessons.ts';
import { addWordToLesson, describeWordLesson, wordLessons } from './wordLessons.ts';
import { describeKanaLessons, findKanaLesson } from './kanaLessons.ts';
import { kanjiLesson, lessonsByLevel, readLibrary, type Deck } from './lessonCatalogue.ts';
import { getState, readStudyPlan, presentSummary, createDeckScorer, candidateLessons } from './characterLessons.ts';
import { libraryProgress } from './lessonProgress.ts';
import { myPath } from './myPath.ts';
import { overallProgress } from './overallProgress.ts';

export type { Deck } from './lessonCatalogue.ts';
export { homeLesson, getKanjiLesson } from './lessonCatalogue.ts';

const WORDS_PER_CHARACTER_IN_LESSON = 2;
const LONGEST_KANJI_WORD = 3;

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

export function createDeckCommands(context: EngineContext): CommandTable {
  return {
    decks: request => ({ ...describeDecks(context, request), overall: overallProgress(context) }),
    deck: request => describeDeck(context, readString(request, 'id')),
    'deck.study': request => changeStudy(context, request),
    'deck.create': request => describeDeck(context, saveCustomLesson(context, request)),
    'deck.save': request => describeDeck(context, saveCustomLesson(context, request)),
    'deck.add-word': request => addWordToLesson(context, request),
    'deck.delete': request => deleteCustomLesson(context, request),
  };
}

/** The library by level, with the learner's decks; or, with a search, the decks that match it. */
function describeDecks(context: EngineContext, request: EngineRequest) {
  const search = readOptionalText(request, 'search').trim();
  if (request.script === 'path') return myPath(context, search);
  if (request.script === 'words') return wordLessons(context, search);
  const study = context.requireLearner().settings.study;
  const script = readScript(request.script, study.script);
  const studyPlan = readStudyPlan(context, script);
  const present = (deck: Deck) => presentSummary(context, deck, studyPlan);
  const custom = listCustomLessons(context, script);
  const page = { script, editor: describeLessonEditor(script), search };

  if (script !== 'kanji') {
    const shelf = describeKanaLessons(context.library, script, study.kanaGroups, search, custom, present);
    if (!shelf.levels) return { ...page, ...shelf };
    const learned = shelf.levels.reduce((sum, group) => sum + group.learnedCount, 0);
    const total = shelf.levels.reduce((sum, group) => sum + group.totalCount, 0);
    const progress = libraryProgress('', learned, total, 'kana');
    return { ...page, ...shelf, progress };
  }

  const library = readLibrary(context);
  const byLevel = lessonsByLevel(library);

  if (search === '') {
    const learner = context.requireLearner();
    const isLearned = (symbol: string) => learner.getProgress(symbol)?.learnedAt != null;

    const all = library.levels.flatMap(stage => context.library.getSymbolsOfLevel(stage.level));
    return {
      ...page,
      progress: libraryProgress('Kanji', all.filter(isLearned).length, all.length, 'kanji'),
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

/** The historical 'kanji' field holds one tile per character, including each combined kana sound. */
function describeDeck(context: EngineContext, id: string): unknown {
  if (id.startsWith('topic-words-') || id.startsWith('course-')
    || context.requireLearner().decks.some(deck => deck.id === id && deck.script === 'words')) return describeWordLesson(context, id);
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
      state: getState(context, symbol),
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
