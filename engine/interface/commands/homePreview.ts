/** The number of available signs is not the number the next session can actually introduce. */
import type { Learner } from '../../core/Learner.ts';
import { RandomSource } from '../../core/random.ts';
import { Session } from '../../training/Session.ts';
import type { EngineContext } from '../EngineContext.ts';

interface Preview {
  key: string;
  symbols: string[];
  wordCount: number;
  questionCount: number;
}

const previews = new WeakMap<Learner, Preview>();

/**
 * Use the course planner, not a second set of limits. A private seed and an unstarted Session
 * leave the actual question order, progress, and any open practice session alone. Never retain
 * the planner or its agenda between requests.
 */
export function previewCourse(context: EngineContext, learner: Learner, questionCount: number): Preview {
  const key = [learner.getChangeCount(), context.hasAudio, questionCount, Math.floor(context.now / 60000)].join('|');
  const cached = previews.get(learner);
  if (cached?.key === key) return cached;
  const plan = new Session({
    library: context.library, learner, profile: learner.activeProfile,
    random: new RandomSource(0), hasAudio: context.hasAudio, getNow: () => context.now,
  }, questionCount);
  const { characters, words, everydayWords } = plan.newMaterial;
  const preview = {
    key, symbols: plan.progress.totalCount ? characters.map(character => character.symbol) : [],
    wordCount: plan.progress.totalCount ? words.length + everydayWords.length : 0,
    questionCount: plan.progress.totalCount,
  };
  previews.set(learner, preview);
  return preview;
}
