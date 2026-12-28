/** Immutable cohorts, independent of progress. A dictionary key occurs once in the personal course. */
export interface WordLesson {
  id: string;
  texts: string[];
  createdAt: number;
  /** A complete sign (including contracted kana). Older lessons derive this from their spelling. */
  afterSymbol?: string;
  /** Stable public library address for an automatically admitted subset. */
  topicId?: string;
}

/** Offline starts can overlap. Give each word to the earliest cohort, breaking simultaneous starts by ID.
 * Keep the surviving lesson IDs and order so a second merge cannot create a second copy of a lesson.
 */
export function mergeWordCourse(first: WordLesson[] = [], second: WordLesson[] = []): WordLesson[] {
  const used = new Set<string>();
  const lessons: WordLesson[] = [];
  const byId = new Map<string, WordLesson>();
  for (const lesson of [...first, ...second].sort((left, right) => left.createdAt - right.createdAt
    || (left.id < right.id ? -1 : left.id > right.id ? 1 : 0))) {
    const previous = byId.get(lesson.id);
    if (previous) {
      // Coalesce a legacy unanchored copy and its upgraded counterpart in either merge direction.
      if (lesson.afterSymbol && (!previous.afterSymbol || lesson.afterSymbol < previous.afterSymbol)) {
        previous.afterSymbol = lesson.afterSymbol;
      }
      // Devices may have admitted the same cohort before and after topic support.
      // Resolve an equal-clock merge identically in both directions.
      if (lesson.topicId && (!previous.topicId || lesson.topicId < previous.topicId)) {
        previous.topicId = lesson.topicId;
      }
      continue;
    }
    const texts = lesson.texts.filter(text => !used.has(text));
    if (!texts.length) continue;
    texts.forEach(text => used.add(text));
    const merged = { ...lesson, texts };
    byId.set(lesson.id, merged);
    lessons.push(merged);
  }
  return lessons;
}
