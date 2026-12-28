/** A topic is an address in the library, not another copy of a learner's word memories. */
import { WORD_TOPICS } from '../content/wordTopics.ts';
import type { WordLesson } from '../core/wordCourse.ts';
import type { PracticeWord } from './practiceWords.ts';

const byId = new Map(WORD_TOPICS.map(lesson => [lesson.id, lesson]));
const byText = new Map(WORD_TOPICS.flatMap(lesson => lesson.texts.map(text => [text, lesson] as const)));

/** Only the eligible slice is frozen. A later unlock can resume a different part of the
 * same topic without changing a single saved ID or requiring a second copy of the lesson.
 */
export function sharedTopic(lesson: WordLesson) {
  const topic = lesson.topicId ? byId.get(lesson.topicId) : undefined;
  if (!topic || !lesson.texts.every(text => topic.texts.includes(text))) return;
  // Generated titles illustrate a family with its lead word. A partial turn
  // may unlock 山川 before 大山; never advertise the still-unknown spelling.
  const suffix = ' · ' + topic.texts[0];
  if (topic.name.endsWith(suffix) && !lesson.texts.includes(topic.texts[0])) {
    return { ...topic, name: topic.name.slice(0, -suffix.length) };
  }
  return topic;
}

/** Preserve the order of related counters; otherwise follow the ranked list
 * of readable words selected for this learner, not dictionary chapter order.
 */
export function selectTopic(pool: PracticeWord[], limit: number) {
  const ranked = pool.slice(0, limit);
  const first = ranked[0]?.word.text;
  if (!first || ranked[0].script !== 'kanji') return;
  const available = new Set(pool.map(target => target.word.text));
  const counters = byId.get('topic-words-counting');
  // Count in order even if only the first few digits have been introduced.
  // This never admits another counter just because it belongs to the same set.
  const counting = counters?.texts.filter(text => available.has(text)) ?? [];
  if (counters && counting.length && (counting.includes(first)
    || pool.every(target => target.symbols.every(symbol => !/\p{Script=Han}/u.test(symbol) || '一二三四五'.includes(symbol))))) {
    return { topicId: counters.id, texts: counting.slice(0, limit) };
  }
  const target = byText.get(first);
  if (!target) return;
  const texts = ranked.filter(entry => target.texts.includes(entry.word.text)).map(entry => entry.word.text);
  return { topicId: target.id, texts };
}
