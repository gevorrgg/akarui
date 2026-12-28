/** The whole built-in course, independent of the learner's current route or visible results. */
import { getKanaFamilies } from '../../content/kanaRows.ts';
import { WORD_TOPICS } from '../../content/wordTopics.ts';
import type { Learner } from '../../core/Learner.ts';
import { DAYS_UNTIL_CONFIDENT, hasBeenRecalled } from '../../training/learningPlan.ts';
import type { EngineContext } from '../EngineContext.ts';
import { readLibrary } from './lessonCatalogue.ts';

const characterLessons = new WeakMap<EngineContext, string[][]>();
const snapshots = new WeakMap<Learner, { version: number; overall: ReturnType<typeof describeCompletion> }>();

/** Each original family, kanji lesson and topic occurs once at its source. The path
 * is a projection of those lessons plus personal cohorts, never a second source.
 */
function builtInCharacterLessons(context: EngineContext) {
  const cached = characterLessons.get(context);
  if (cached) return cached;
  const kanji = context.library.indexedKanjiLessons()
    ?? readLibrary(context).lessons.map(lesson => [...lesson.symbols]);
  const kana = [...getKanaFamilies('hiragana'), ...getKanaFamilies('katakana')];
  const lessons = [...kana.map(family => family.symbols), ...kanji];
  characterLessons.set(context, lessons);
  return lessons;
}

/** The same recall milestone as isWordKnown, without its volatile last-answer
 * condition. Due dates and new mistakes cannot undo earlier successful days.
 */
function reachedWordMilestone(learner: Learner, text: string) {
  const word = learner.getWordProgress(text);
  return word !== undefined && word.unaidedDayCount >= DAYS_UNTIL_CONFIDENT
    && (hasBeenRecalled(word.reading) || hasBeenRecalled(word.meaning));
}

/** Reserve the endpoints for an untouched or a fully completed course. The
 * ring uses the unrounded percentage, even for the first and last lessons.
 */
export function describeCompletion(completed: number, total: number) {
  const percent = total ? completed * 100 / total : 0;
  const decimals = percent < 1 || percent > 99 ? 2 : 1;
  const rounded = Number(percent.toFixed(decimals));
  let label = rounded + '%';
  if (completed > 0 && rounded === 0) label = '<0.01%';
  if (completed < total && rounded === 100) label = '>99.99%';
  return { completed, total, percent, label, detail: completed + ' of ' + total + ' lessons completed' };
}

/** A new learner after import or sync gets its own snapshot. Searching and
 * changing shelves reuse the count without scanning the catalogue per keystroke.
 */
export function overallProgress(context: EngineContext) {
  const learner = context.requireLearner();
  const cached = snapshots.get(learner);
  if (cached?.version === learner.courseVersion) return cached.overall;
  const lessons = builtInCharacterLessons(context);
  let completed = 0;
  for (const signs of lessons) {
    if (signs.length && signs.every(symbol => learner.getProgress(symbol)?.learnedAt != null)) completed++;
  }
  for (const { texts } of WORD_TOPICS) {
    if (texts.length && texts.every(text => reachedWordMilestone(learner, text))) completed++;
  }
  const overall = describeCompletion(completed, lessons.length + WORD_TOPICS.length);
  snapshots.set(learner, { version: learner.courseVersion, overall });
  return overall;
}
