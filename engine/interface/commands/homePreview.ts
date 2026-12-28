/** The number of available signs is not the number the next session can actually introduce. */
import { selectedKanji } from './lessonProgress.ts';
import { getStudyKanaRows } from '../../content/kanaRows.ts';
import { getTodaysWork, listStudiedKanji } from '../../training/progress.ts';
import type { Learner } from '../../core/Learner.ts';
import { RandomSource } from '../../core/random.ts';
import { vocabularyTurn, type VocabularyTurn } from '../../training/automaticCourse.ts';
import { DEFAULT_PROFILE_ID } from '../../core/profiles.ts';
import { Session } from '../../training/Session.ts';
import type { EngineContext } from '../EngineContext.ts';

interface Preview {
  key: string;
  symbols: string[];
  wordCount: number;
  turn?: VocabularyTurn;
  questionCount: number;
}

const previews = new WeakMap<Learner, Preview>();

/**
 * Use the course planner, not a second set of limits. A private seed and an unstarted Session
 * leave the actual question order, progress, and any open practice session alone. Never retain
 * the planner or its agenda between requests.
 */
function previewCourse(context: EngineContext, learner: Learner, questionCount: number): Preview {
  const key = [learner.courseVersion, context.hasAudio, questionCount, Math.floor(context.now / 60000)].join('|');
  const cached = previews.get(learner);
  if (cached?.key === key) return cached;
  const options = {
    library: context.library, learner, profile: learner.activeProfile,
    random: new RandomSource(0), hasAudio: context.hasAudio, getNow: () => context.now,
  };
  const turn = vocabularyTurn(options, questionCount);
  if (turn) {
    const preview = { key, symbols: [], wordCount: turn.newCount, questionCount: turn.questions, turn };
    previews.set(learner, preview);
    return preview;
  }
  const plan = new Session({ ...options, characterTurn: options.profile.id === DEFAULT_PROFILE_ID }, questionCount);
  const { characters, words, everydayWords } = plan.newMaterial;
  const preview = {
    key, symbols: plan.progress.totalCount ? characters.map(character => character.symbol) : [],
    wordCount: plan.progress.totalCount ? words.length + everydayWords.length : 0,
    questionCount: plan.progress.totalCount,
  };
  previews.set(learner, preview);
  return preview;
}

/** A full day or a review-only session may have no new character to preview.
 * Stay in the configured course, not at the first row returned by local storage or sync.
 */
function coursePosition(context: EngineContext, learner: Learner) {
  const { script, kanaGroups } = learner.settings.study;
  const signs = script === 'kanji'
    ? selectedKanji(context) ?? listStudiedKanji(context.library, learner)
    : getStudyKanaRows(script, kanaGroups).flatMap(row => row.symbols);
  return signs.find(symbol => learner.getProgress(symbol)?.learnedAt == null) ?? signs.at(-1) ?? '';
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
  const character = plan.symbols[0] ?? work.dueSymbols[0] ?? work.newSymbols[0] ?? coursePosition(context, learner);
  return { work, plan, character, nextSymbol: plan.turn?.texts[0] ?? character };
}
