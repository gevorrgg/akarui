/** One read-only projection of the Learn plan, not a separately persisted curriculum. */
import { getStudyKanaRows } from '../../content/kanaRows.ts';
import type { Learner } from '../../core/Learner.ts';
import { toDayKey } from '../../core/dates.ts';
import { placementAfter } from '../../training/coursePlacement.ts';
import { listStudiedKanji } from '../../training/progress.ts';
import { listChosenSymbols } from '../../training/studyList.ts';
import type { EngineContext } from '../EngineContext.ts';
import { candidateLessons, createDeckScorer, presentSummary } from './characterLessons.ts';
import { courseFocus } from './homePreview.ts';
import { courseIndex } from './courseChapters.ts';
import { courseProgress, selectedKanji } from './lessonProgress.ts';
import { sharedTopic } from '../../training/topicTurn.ts';
import { lessonsByLevel, readLibrary } from './lessonCatalogue.ts';
import { courseLessons, summarizeWords, wordLessonMatcher, wordTurnDetail } from './wordLessons.ts';

type Cohort = ReturnType<typeof courseLessons>[number];
type PathRow = (ReturnType<typeof presentSummary> | ReturnType<ReturnType<typeof summarizeWords>>) & { isCurrent: boolean; topicHeading?: string; pathTurnId?: string };
type CourseIndex = ReturnType<typeof courseIndex>;

/** The next distinct enabled lesson, not necessarily the adjacent row (My List and disabled groups). */
function nextCharacterLesson(context: EngineContext, index: CourseIndex, current?: string) {
  const learner = context.requireLearner();
  const { script, kanaGroups, followsKanaCourse } = learner.settings.study;
  const order = script === 'kanji' ? ['kanji'] as const
    : !followsKanaCourse ? [script] : script === 'hiragana' ? ['hiragana', 'katakana', 'kanji'] as const
      : ['katakana', 'kanji'] as const;
  for (const stage of order) {
    const symbols = stage === 'kanji' ? selectedKanji(context) ?? listStudiedKanji(context.library, learner)
      : getStudyKanaRows(stage, kanaGroups).flatMap(row => row.symbols);
    for (const symbol of symbols) {
      if (learner.isIntroduced(symbol)) continue;
      const candidate = index.bySymbol.get(symbol);
      if (candidate && candidate.id !== current) return candidate;
    }
  }
}

/** Legacy cohorts have no anchor. Resolve it from the immutable ordered content, never from today's settings. */
function placeWords(context: EngineContext, index: CourseIndex, course: Cohort[]) {
  const following = new Map<string, Cohort[]>();
  for (const lesson of course) {
    const anchor = index.bySymbol.get(lesson.cohort?.afterSymbol ?? '')
      ?? index.bySymbol.get(placementAfter(context.library, lesson.texts) ?? '');
    if (!anchor) continue;
    const group = following.get(anchor.id) ?? [];
    group.push(lesson);
    following.set(anchor.id, group);
  }
  return following;
}

function projectPath(context: EngineContext) {
  const learner = context.requireLearner();
  const index = courseIndex(context);
  const { plan, character, upcoming, pause } = courseFocus(context);
  const course = courseLessons(context, plan.turn?.lesson).map(lesson =>
    lesson.cohort && lesson.id === plan.turn?.lesson?.id ? wordTurnDetail(context, lesson.cohort, plan.turn) : lesson);
  const following = placeWords(context, index, course);
  const offering = plan.turn?.lesson;
  const topic = offering && sharedTopic(offering);
  const currentId = topic?.id ?? offering?.id ?? index.bySymbol.get(character)?.id
    ?? nextCharacterLesson(context, index)?.id;
  const next = nextCharacterLesson(context, index, currentId);
  const study = { chosenSymbols: new Set(listChosenSymbols(learner)), nextSymbol: next?.symbols[0] };
  const presentWords = summarizeWords(context);
  // An early eligible slice (学生) can precede the complete lesson (including 教室).
  // Use the catalogue identity for navigation and progress, but expose only Learn's
  // admitted words through the current row. Never display a second copy further down.
  const turn = topic && offering && wordTurnDetail(context, offering, plan.turn);
  const anchor = turn && index.bySymbol.get(placementAfter(context.library, turn.texts) ?? '');
  const levels = index.chapters.map(({ level, name, lessons }) => {
    const decks: PathRow[] = [];
    let learnedCount = 0;
    let totalCount = 0;
    let previousHeading: string | undefined;
    function append(row: PathRow, heading?: string) {
      if (heading && heading !== previousHeading) row.topicHeading = heading;
      previousHeading = heading;
      decks.push(row);
    }
    for (const lesson of lessons) {
      totalCount += lesson.symbols.length;
      learnedCount += lesson.symbols.filter(sign => learner.getProgress(sign)?.learnedAt != null).length;
      const subject = index.headings.get(lesson.id);
      const summary = presentSummary(context, lesson, study);
      if (pause && lesson.symbols.includes(upcoming)) summary.description = pause;
      append({ ...summary, isCurrent: lesson.id === currentId }, subject);
      if (anchor === lesson && turn && topic) {
        append({ ...presentWords(turn), id: topic.id, pathTurnId: turn.id, isCurrent: true }, index.headings.get(topic.id));
      }
      for (const cohort of following.get(lesson.id) ?? []) {
        append({ ...presentWords(cohort), isCurrent: cohort.id === currentId }, subject);
      }
      for (const entry of index.following.get(lesson.id) ?? []) {
        if (anchor && entry.id === currentId) continue;
        append({ ...presentWords(entry), isCurrent: entry.id === currentId }, index.headings.get(entry.id));
      }
    }
    // Words have their own row counts and never inflate or dilute the sign meter.
    const progressText = level === 11 || level === 12 ? learnedCount + '/' + totalCount
      : Math.floor(100 * learnedCount / Math.max(1, totalCount)) + '%';
    return { level, name, description: '', learnedCount, totalCount, progressText, decks, isCurrent: decks.some(deck => deck.isCurrent) };
  });
  // A match must be visible after opening the result. For example, searching
  // for 学校 must not return a current classroom turn containing only 学生.
  // The full library remains searchable independently on the Words shelf.
  const searchable = turn && topic && anchor ? index.words.map(lesson =>
    lesson.id === topic.id ? { ...lesson, name: turn.name, texts: turn.texts } : lesson) : index.words;
  return { levels, course: [...course, ...searchable], progress: courseProgress(context) };
}

type Projection = ReturnType<typeof projectPath>;
const paths = new WeakMap<Learner, { key: string; projection: Projection }>();

/** Reuse summaries while typing, navigating and saving bookmarks. The minute bucket matches Learn. */
function currentProjection(context: EngineContext) {
  const learner = context.requireLearner();
  const key = [learner.courseVersion, context.hasAudio, toDayKey(context.now), Math.floor(context.now / 60_000)].join('|');
  const cached = paths.get(learner);
  if (cached?.key === key) return cached.projection;
  const projection = projectPath(context);
  paths.set(learner, { key, projection });
  return projection;
}

/** Search never relies on the client's disclosure state. Matches remain in course order. */
function findLessons(context: EngineContext, { levels, course }: Projection, search: string) {
  const matching = new Set<string>();
  const query = search.toLowerCase();
  const library = readLibrary(context);
  const score = createDeckScorer(search, library.meanings);
  const kanji = [...lessonsByLevel(library).values()].flat();
  const candidates = new Set(candidateLessons(library, kanji, search));
  for (const chapter of courseIndex(context).chapters) {
    for (const lesson of chapter.lessons) {
      const found = lesson.script === 'kanji' ? candidates.has(lesson) && score(lesson).score > 0
        : lesson.name.toLowerCase().includes(query) || lesson.symbols.join('').includes(query)
          || lesson.searchText.split(' ').some(sound => sound.startsWith(query));
      if (found) matching.add(lesson.id);
    }
  }
  if (course.length) {
    for (const lesson of course.filter(wordLessonMatcher(context, search))) matching.add(lesson.id);
  }
  return levels.flatMap(level => {
    const wholeLevel = (query.length >= 3 || /^n[1-5]$/u.test(query)) && level.name.toLowerCase().includes(query);
    let matchesHeading = false;
    return level.decks.flatMap(({ topicHeading, ...lesson }) => {
      if (topicHeading) matchesHeading = query.length >= 2 && topicHeading.toLowerCase().includes(query);
      return wholeLevel || matchesHeading || matching.has(lesson.id) ? [lesson] : [];
    });
  });
}

export function myPath(context: EngineContext, search: string) {
  const projection = currentProjection(context);
  const page = { script: 'path', editor: { label: 'New Lesson', placeholder: '', hint: '' }, search };
  if (search) return { ...page, results: findLessons(context, projection, search) };
  return { ...page, levels: projection.levels, progress: projection.progress, custom: [] };
}
