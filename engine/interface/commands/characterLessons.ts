/** Shared character progress, review states and matching for the route and script shelves. */
import { getNextKanaRow } from '../../content/kanaRows.ts';
import type { Script } from '../../content/types.ts';
import { findEnglishStem } from '../../core/englishStem.ts';
import { listStudiedKanji } from '../../training/progress.ts';
import { getNextReviewOf } from '../../training/scheduledReviews.ts';
import { listChosenSymbols } from '../../training/studyList.ts';
import type { EngineContext } from '../EngineContext.ts';
import { isOftenMissed } from './repeats.ts';
import type { Deck, readLibrary } from './lessonCatalogue.ts';

const PREVIEW_LENGTH = 8;
const KANJI = /[\u3400-\u9fff\uf900-\ufaff]/gu;

type CharacterState = 'new' | 'learning' | 'learned';

/** Completion uses the recorded learning date, just like section totals and Learn.
 * A due review or temporarily weaker skill can change review state without erasing completion.
 */
export function getState(context: EngineContext, symbol: string): CharacterState {
  const progress = context.requireLearner().getProgress(symbol);
  if (!progress) return 'new';
  return progress.learnedAt === null ? 'learning' : 'learned';
}

/** What every lesson is compared with: the learner's list and the next character in the plan. */
interface StudyPlan {
  chosenSymbols: Set<string>;
  nextSymbol: string | undefined;
}

/** Browsing another script previews its next lesson without switching the learner's daily study. */
export function readStudyPlan(context: EngineContext, script: Script): StudyPlan {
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

export function presentSummary(context: EngineContext, deck: Deck, { chosenSymbols, nextSymbol }: StudyPlan) {
  const learner = context.requireLearner();
  const introduced = deck.symbols.filter(symbol => learner.isIntroduced(symbol));
  const learnedCount = introduced.filter(symbol => getState(context, symbol) === 'learned').length;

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
    ...(complete && introduced.some(sign => learner.getProgress(sign)?.markedKnown) && { isMarkedKnown: true }),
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

/** Short, literal and Japanese queries still use the original full scorer. */
export function candidateLessons(library: ReturnType<typeof readLibrary>, decks: Deck[], query: string): Deck[] {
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
export function createDeckScorer(search: string, meanings: Record<string, string>) {
  const searchedKanji = search.match(KANJI) ?? [];

  if (searchedKanji.length > 0) {
    return (deck: Deck) => {
      const found = searchedKanji.filter(kanji => deck.symbols.includes(kanji));

      // A radical in a title (e.g. Grass 艹 1) need not be one of the cards.
      const matchesName = deck.name.toLowerCase() === search.toLowerCase();
      return { score: matchesName ? 6 : found.length > 0 ? 2 : 0, matches: found.join('') };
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
