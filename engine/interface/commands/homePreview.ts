/** The number of available signs is not the number the next session can actually introduce. */
import { selectedKanji } from './lessonProgress.ts';
import { getStudyKanaRows } from '../../content/kanaRows.ts';
import { getTodaysWork, listStudiedKanji } from '../../training/progress.ts';
import type { Learner } from '../../core/Learner.ts';
import { RandomSource } from '../../core/random.ts';
import { toDayKey } from '../../core/dates.ts';
import { planCourse, type VocabularyTurn } from '../../training/automaticCourse.ts';
import { Session } from '../../training/Session.ts';
import type { EngineContext } from '../EngineContext.ts';

interface Preview {
  key: string;
  symbols: string[];
  wordCount: number;
  turn?: VocabularyTurn;
  questionCount: number;
  reviewSymbols: string[];
  consolidating: boolean;
}

const previews = new WeakMap<Learner, Preview>();

/**
 * Use the course planner, not a second set of limits. A private seed and an unstarted Session
 * leave the actual question order, progress, and any open practice session alone. Never retain
 * the planner or its agenda between requests.
 */
function previewCourse(context: EngineContext, learner: Learner, questionCount: number): Preview {
  const key = [learner.courseVersion, context.hasAudio, questionCount, toDayKey(context.now), Math.floor(context.now / 60000)].join('|');
  const cached = previews.get(learner);
  if (cached?.key === key) return cached;
  const options = {
    library: context.library, learner, profile: learner.activeProfile,
    random: new RandomSource(0), hasAudio: context.hasAudio, getNow: () => context.now,
  };
  const plan = planCourse(options, questionCount);
  if (!(plan instanceof Session)) {
    const preview = { key, symbols: [], wordCount: plan.newCount, questionCount: plan.questions, turn: plan,
      reviewSymbols: [], consolidating: false };
    previews.set(learner, preview);
    return preview;
  }
  const { characters, words, everydayWords } = plan.newMaterial;
  const hasWork = plan.progress.totalCount > 0;
  const preview = {
    key, symbols: hasWork ? characters.map(character => character.symbol) : [],
    wordCount: hasWork ? words.length + everydayWords.length : 0,
    questionCount: plan.progress.totalCount,
    reviewSymbols: hasWork && !characters.length ? plan.reviewSymbols : [],
    consolidating: plan.isConsolidating,
  };
  previews.set(learner, preview);
  return preview;
}

/** A full day or a review-only session may have no new character to preview.
 * Stay in the configured course, not at the first row returned by local storage or sync.
 */
function coursePosition(context: EngineContext, learner: Learner) {
  const { script, kanaGroups } = learner.settings.study;
  // An empty custom practice set has no position of its own. Show the saved
  // course position in Learn and My Path without expanding the session pool.
  const selection = script === 'kanji' ? selectedKanji(context) : undefined;
  const signs = script !== 'kanji'
    ? getStudyKanaRows(script, kanaGroups).flatMap(row => row.symbols)
    : selection?.length ? selection : listStudiedKanji(context.library, learner);
  return signs.find(symbol => !learner.isIntroduced(symbol))
    ?? signs.find(symbol => learner.getProgress(symbol)?.learnedAt == null) ?? signs.at(-1) ?? '';
}

/** Learn and My Path read the same next turn, including review-only and daily-limit fallbacks.
 * This projection is not a session and never admits a new lesson into saved progress.
 */
export function courseFocus(context: EngineContext, learner = context.requireLearner()) {
  const { questionsPerDay } = learner.settings.study;
  const work = getTodaysWork(context.library, learner, context.now, context.hasAudio);
  const remaining = questionsPerDay - learner.getDay(context.now).answerCount;
  const budget = learner.activeProfile.questionCount;
  const plan = previewCourse(context, learner, remaining > 0 ? Math.min(remaining, budget) : budget);
  const upcoming = plan.symbols[0] ?? work.newSymbols[0] ?? coursePosition(context, learner);
  const paused = !learner.settings.study.newPerDay && learner.activeProfile.source === 'new-and-known';
  const pause = paused && upcoming && !learner.isIntroduced(upcoming) ? 'New characters are paused in Settings.' : '';
  const character = plan.symbols[0] ?? plan.reviewSymbols[0] ?? upcoming;
  return { work, plan, character, upcoming, pause, nextSymbol: plan.turn?.texts[0] ?? character };
}
