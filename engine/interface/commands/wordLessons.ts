/** Vocabulary lessons are ordered dictionary references, never concatenated strings of signs. */
import type { VocabularyTurn } from '../../training/automaticCourse.ts';
import { sharedTopic } from '../../training/topicTurn.ts';
import { libraryProgress } from './lessonProgress.ts';
import { TOPIC_SECTIONS } from '../../content/wordTopics.ts';
import { TOPIC_PREVIEWS } from '../../content/topicCatalogue.generated.ts';
import { wordLessonPreview } from '../../content/wordLessonPreview.ts';
import { isDue } from '../../core/memory.ts';
import type { WordLesson } from '../../core/wordCourse.ts';
import { courseTitle } from '../../training/coursePlacement.ts';
import { courseFocus } from './homePreview.ts';
import { isWordKnown, MOST_NEW_WORDS_PER_SESSION } from '../../training/learningPlan.ts';
import { WORD_SKILLS } from '../../training/practiceWords.ts';
import { listSpellingSymbols } from '../../training/wordSymbols.ts';
import type { EngineContext } from '../EngineContext.ts';
import { EngineFailure, type EngineRequest } from '../protocol.ts';
import { readString } from '../requests.ts';
import { difficultWords } from './repeats.ts';
import { dictionaryText, wordDetail } from './wordBrowser.ts';
import { wordCatalogue, wordMatchRank } from './wordSearch.ts';

const editor = { label: 'Words', placeholder: 'Search the dictionary', hint: 'Choose words in learning order. Progress is shared across lessons.' };

export interface VocabularyLesson {
  id: string;
  name: string;
  description?: string;
  texts: string[];
  levelName: string;
  isCustom?: boolean;
  cohort?: WordLesson;
}

/** A preview is resolvable like a saved lesson, but does not enter the backup until practice starts. */
export function courseLessons(context: EngineContext, offer?: WordLesson): VocabularyLesson[] {
  const saved = context.requireLearner().wordCourse;
  const cohorts = offer && !saved.some(lesson => lesson.id === offer.id) ? [...saved, offer] : saved;
  if (!cohorts.length) return [];
  return cohorts.flatMap(cohort => {
    if (sharedTopic(cohort)) return [];
    const texts = cohort.texts.filter(text => wordCatalogue(context).has(text));
    if (!texts.length) return [];
    return [{ id: cohort.id, name: courseTitle(cohort), texts, levelName: 'Words', cohort }];
  });
}

/** Build once from the validated bundled references. Details and search load the dictionary lazily. */
export const topicSections = TOPIC_SECTIONS.map(({ level, name, pathTopic, lessons }) => ({
  level, name, pathTopic,
  lessons: lessons.map(lesson => ({ ...lesson, levelName: name })),
}));
const topicsById = new Map(topicSections.flatMap(section => section.lessons.map(lesson => [lesson.id, lesson] as const)));
const topicSpellings = [...new Set([...topicsById.values()].flatMap(lesson => lesson.texts))];

function personalLessons(context: EngineContext) {
  const available = (texts: string[]) => texts.filter(text => wordCatalogue(context).has(text));
  const custom: VocabularyLesson[] = context.requireLearner().decks.filter(deck => deck.script === 'words').map(deck => ({
    id: deck.id, name: deck.name, description: deck.description, levelName: 'My lesson', isCustom: true,
    texts: available((deck.wordIds ?? []).map(id => id.slice(5))),
  }));
  return custom;
}

export function summarizeWords(context: EngineContext) {
  const learner = context.requireLearner();
  const difficult = new Set(difficultWords(learner).practiceWords);
  return ({ texts, name, id, levelName, isCustom = false }: VocabularyLesson) => {
    const introduced = texts.filter(text => learner.isWordShown(text));
    const learnedCount = introduced.filter(text => isWordKnown(learner.getWordProgress(text)!)).length;
    const dueCount = introduced.filter(text => {
      const policy = learner.getReviewPolicy(listSpellingSymbols(context.library, text), text);
      return WORD_SKILLS.some(skill => {
        const memory = learner.getWordProgress(text)?.[skill];
        return memory && (skill !== 'listening' || context.hasAudio) && isDue(memory, policy, context.now);
      });
    }).length;
    const complete = learnedCount > 0 && learnedCount === texts.length;
    const caption = TOPIC_PREVIEWS[id] ?? wordLessonPreview(texts, text => wordCatalogue(context).get(text)?.[2]);
    return {
      id, name, levelName, isCustom, isNext: false, ...caption, script: 'words',
      count: texts.length, learnedCount, learningCount: introduced.length - learnedCount, studyCount: 0, dueCount,
      countText: texts.length === 1 ? '1 word' : texts.length + ' words',
      state: dueCount ? 'review' : complete ? 'complete' : introduced.length ? 'learning' : 'new',
      actionLabel: complete ? 'Review Lesson' : introduced.length ? 'Continue Lesson' : 'Start Lesson',
      difficultSymbols: texts.filter(text => difficult.has(text)),
      ...(isCustom ? { wordIds: texts.map(text => 'word:' + text) } : {}),
    };
  };
}

/** The same reading, spelling, romaji and translation index serves both parts of Lessons. */
export function wordLessonMatcher(context: EngineContext, search: string) {
  const rankMatch = wordMatchRank(search);
  const catalogue = wordCatalogue(context);
  const term = search.toLowerCase();
  return (lesson: VocabularyLesson) => [lesson.name, lesson.description ?? '', lesson.levelName].join(' ').toLowerCase().includes(term)
    || lesson.texts.some(text => catalogue.has(text) && rankMatch(catalogue.get(text)!) >= 0);
}

export function wordLessons(context: EngineContext, search: string) {
  const custom = personalLessons(context);
  const topics = topicSections;
  const present = summarizeWords(context);
  const page = { script: 'words', search, editor };
  if (search) {
    const results = [...custom, ...topics.flatMap(section => section.lessons)]
      .filter(wordLessonMatcher(context, search)).map(present);
    return { ...page, results };
  }
  const learner = context.requireLearner();
  const levels = topics.map(({ level, name, lessons }) => {
    const texts = [...new Set(lessons.flatMap(lesson => lesson.texts))];
    return { level, name, description: '', decks: lessons.map(present), totalCount: texts.length,
      learnedCount: texts.filter(text => learner.isWordShown(text) && isWordKnown(learner.getWordProgress(text)!)).length };
  });
  const learned = topicSpellings.filter(text => learner.isWordShown(text) && isWordKnown(learner.getWordProgress(text)!)).length;
  return { ...page, custom: custom.map(present), levels, progress: libraryProgress('Words', learned, topicSpellings.length, 'words') };
}

/** A path link opens a frozen cohort, never all the words sharing its topic.
 * Keep the original cohort intact when a remaining daily budget admits fewer
 * words. Already shown members can still be reviewed after leaving the session.
 */
export function wordTurnDetail(context: EngineContext, cohort: WordLesson, turn?: VocabularyTurn): VocabularyLesson {
  const topic = sharedTopic(cohort);
  const current = turn?.lesson?.id === cohort.id;
  const available = current ? new Set(turn.texts.slice(0, turn.newCount)) : undefined;
  const learner = context.requireLearner();
  const texts = cohort.texts.filter(text => (!available || available.has(text) || learner.isWordShown(text))
    && wordCatalogue(context).has(text));
  return { id: cohort.id, name: topic?.name ?? courseTitle(cohort), texts, levelName: 'Words', cohort };
}

function findWordLesson(context: EngineContext, id: string): VocabularyLesson {
  if (id.startsWith('course-')) {
    const turn = courseFocus(context).plan.turn;
    const cohort = context.requireLearner().wordCourse.find(lesson => lesson.id === id) ?? turn?.lesson;
    if (cohort?.id === id) return wordTurnDetail(context, cohort, turn);
  } else {
    const lesson = topicsById.get(id) ?? personalLessons(context).find(entry => entry.id === id);
    if (lesson) return lesson;
  }
  throw new EngineFailure('invalid-request', 'This word lesson is not available.');
}

export function describeWordLesson(context: EngineContext, id: string) {
  const lesson = findWordLesson(context, id);
  // The editor owns the learner's original note. Never save an auto-generated row caption over it.
  return { ...summarizeWords(context)(lesson), description: lesson.description ?? '', editor, kanji: [], starsExplanation: '',
    wordIds: lesson.texts.map(text => 'word:' + text), words: lesson.texts.map(text => wordDetail(context, text)) };
}

export function addWordToLesson(context: EngineContext, request: EngineRequest) {
  const learner = context.requireLearner();
  const id = readString(request, 'id');
  const wordId = readString(request, 'wordId');
  dictionaryText(context, wordId);
  const lesson = learner.decks.find(deck => deck.id === id && deck.script === 'words');
  if (!lesson?.wordIds) throw new EngineFailure('invalid-request', 'Choose one of your word lessons.');
  if (!lesson.wordIds.includes(wordId)) learner.saveDeck({ ...lesson, wordIds: [...lesson.wordIds, wordId] }, context.now);
  return describeWordLesson(context, id);
}

/** Manual lessons may reach ahead. Continue at the first unseen member without forgetting earlier reviews. */
export function lessonPractice(context: EngineContext, id: string, difficultOnly: boolean) {
  const lesson = findWordLesson(context, id);
  const learner = context.requireLearner();
  const texts = difficultOnly ? summarizeWords(context)(lesson).difficultSymbols : lesson.texts;
  if (texts.length && lesson.cohort) learner.addWordLesson({ ...lesson.cohort, createdAt: context.now });
  const newWords = texts.filter(text => !learner.isWordShown(text)).slice(0, MOST_NEW_WORDS_PER_SESSION);
  return [...newWords, ...texts.filter(text => learner.isWordShown(text))];
}
