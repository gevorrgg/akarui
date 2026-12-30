/** Vocabulary accompanies the selected script. It never changes the script, profile or character credit. */
import { FIRST_WORDS } from '../content/firstWords.ts';
import { COURSE_VOCABULARY } from '../content/courseVocabulary.ts';
import { getDaysBefore } from '../core/dates.ts';
import type { WordLesson } from '../core/wordCourse.ts';
import { DEFAULT_PROFILE_ID } from '../core/profiles.ts';
import { isKanji } from '../core/kana.ts';
import { isDue } from '../core/memory.ts';
import type { Learner } from '../core/Learner.ts';
import { selectTopic } from './topicTurn.ts';
import { courseRhythm, practiceTargets } from './courseRhythm.ts';
import { placementAfter } from './coursePlacement.ts';
import { MOST_NEW_WORDS_PER_SESSION } from './learningPlan.ts';
import { asPracticeWord, isStandaloneKanji, vocabulary, WORD_SKILLS, type PracticeWord } from './practiceWords.ts';
import { getTodaysWork } from './progress.ts';
import { Session } from './Session.ts';
import type { TrainingOptions } from './trainingOptions.ts';
import { WordPractice } from './WordPractice.ts';

interface RankedPool { key: string; words: PracticeWord[] }
const everyday = new Set([...FIRST_WORDS.map(word => word.text), ...COURSE_VOCABULARY]);
const pools = new WeakMap<Learner, RankedPool>();

/** Rebuild from the inverted character lists only on a change to spelling prerequisites.
 * Dictionary order carries frequency. Prefer useful familiar vocabulary and
 * short compounds to longer, equally readable specialist spellings.
 */
function unlockedWords(options: TrainingOptions): PracticeWord[] {
  const { library, learner } = options;
  const { script, levels } = learner.settings.study;
  const signs = learner.introducedSymbols;
  const key = [script, levels.join(), signs.join('|'), library.getLoadedKanji().length].join(':');
  const cached = pools.get(learner);
  if (cached?.key === key) return cached.words;
  const recent = new Set(signs.sort((left, right) => learner.getProgress(right)!.introducedAt
    - learner.getProgress(left)!.introducedAt).slice(0, 10));
  const introductory = new Set(library.everydayWords.map(word => word.text));
  const ranked: { target: PracticeWord; score: number }[] = [];
  for (const [text, rank] of vocabulary(library, learner, script, options)) {
    const word = library.findWord(text);
    if (!word || text.length > 8 || [...text].filter(isKanji).length > 3) continue;
    if (script !== 'kanji' && !everyday.has(text) && !introductory.has(text)) continue;
    const target = asPracticeWord(library, learner, word);
    if (!target || target.script !== script) continue;
    const kanji = target.parts.filter(isKanji);
    const context = kanji.length > 1 ? 2 : kanji.length && target.parts.length > 1 ? 1.5 : 0;
    const newSigns = target.symbols.some(sign => recent.has(sign)) ? 1 : 0;
    const priority = (everyday.has(text) ? 1.5 : 0) + (text === 'いいえ' || text === '日本' ? 2 : 0);
    const extraKanji = Math.max(0, kanji.length - 2);
    ranked.push({ target, score: context + newSigns + priority - extraKanji - Math.log1p(rank) });
  }
  const words = ranked.sort((left, right) => right.score - left.score
    || (left.target.word.text < right.target.word.text ? -1 : 1)).map(entry => entry.target);
  pools.set(learner, { key, words });
  return words;
}

/** Reopen the same cohort until every member has been introduced. Never materialise a backlog. */
export function nextWordLesson(options: TrainingOptions): WordLesson | undefined {
  const { learner } = options;
  const unlocked = unlockedWords(options);
  const readable = new Set(unlocked.map(target => target.word.text));
  const pending = learner.wordCourse.find(lesson => lesson.texts.some(text => !learner.isWordShown(text) && readable.has(text)));
  if (pending) return pending;
  const assigned = new Set(learner.wordCourse.flatMap(lesson => lesson.texts));
  // Keep legacy cohorts and genuine due work intact, but never fill new
  // vocabulary turns by reintroducing the same isolated sign as a word.
  const pool = unlocked.filter(target => !isStandaloneKanji(target)
    && !learner.isWordShown(target.word.text) && !assigned.has(target.word.text));
  const topic = selectTopic(pool, MOST_NEW_WORDS_PER_SESSION);
  const texts = topic?.texts ?? pool.slice(0, MOST_NEW_WORDS_PER_SESSION).map(target => target.word.text);
  if (!texts.length) return;
  const createdAt = (options.getNow ?? Date.now)();
  return { id: 'course-' + texts.join('-'), texts, createdAt, ...(topic && { topicId: topic.topicId }), afterSymbol: placementAfter(options.library, texts) };
}

function dueWords(options: TrainingOptions, now: number): string[] {
  const { learner, library } = options;
  const due: { text: string; score: number }[] = [];
  for (const text of learner.shownWordTexts) {
    const word = library.findWord(text);
    if (!word) continue;
    const target = asPracticeWord(library, learner, word);
    if (!target) continue;
    const progress = learner.getWordProgress(text)!;
    const policy = learner.getReviewPolicy(target.symbols, text);
    const memories = WORD_SKILLS.flatMap(skill => skill === 'listening' && !options.hasAudio ? [] : progress[skill] ?? []);
    const waiting = memories.filter(memory => isDue(memory, policy, now));
    if (memories.length && !waiting.length) continue;
    const priority = waiting.some(memory => !memory.wasLastAnswerCorrect) ? 2 : learner.isDifficultWord(text) ? 1 : 0;
    due.push({ text, score: priority + (now - Math.max(progress.shownAt, ...waiting.map(memory => memory.lastReviewedAt))) / 86400000 });
  }
  return due.sort((left, right) => right.score - left.score).map(entry => entry.text);
}

export interface VocabularyTurn {
  lesson?: WordLesson;
  number: number;
  texts: string[];
  newCount: number;
  reviews: number;
  questions: number;
}

/** Take a short vocabulary turn after a new cohort of signs or when reviews need attention.
 * Defer to the character queue when it is longer; an overdue skill is not a reason to
 * introduce a new batch. Another cohort of signs can unlock another short vocabulary turn.
 */
export function vocabularyTurn(options: TrainingOptions, count: number): VocabularyTurn | undefined {
  const { learner, library, profile, hasAudio } = options;
  if (profile.id !== DEFAULT_PROFILE_ID || profile.source !== 'new-and-known' || options.onlySymbols
    || options.onlyLevel !== undefined || options.includesExtraExercises || Object.values(profile.exactQuestionCounts).some(count => count > 0)) return;
  const now = (options.getNow ?? Date.now)();
  const day = learner.getDay(now);
  const work = getTodaysWork(library, learner, now, hasAudio);
  // Begin each new alphabet with its first actual row. Reviews of the previous stage
  // remain scheduled; they never replace the first card after confirming an alphabet.
  if (work.newSymbols.length && !learner.introducedSymbols.some(sign => library.find(sign)?.script === learner.settings.study.script)) return;
  const due = dueWords(options, now);
  const outstanding = work.dueSymbols.length;
  const lastWord = learner.shownWordTexts.reduce((latest, text) => Math.max(latest, learner.getWordProgress(text)!.shownAt), -1);
  const unlockedSince = learner.introducedSymbols.some(sign => learner.getProgress(sign)!.introducedAt > lastWord);
  // A learner with time for one short session a day must not spend every morning
  // clearing yesterday's word reviews while the next row waits indefinitely.
  // Leave the reviews due: they can follow the row, even later the same day.
  const firstSessionToday = !day.answerCount && !day.introducedCount && !day.introducedWordCount;
  const finishingAlphabet = learner.settings.study.script !== 'kanji' && !work.newSymbols.length
    && work.dueSymbols.some(symbol => learner.getProgress(symbol)?.learnedAt == null);
  // A full row needs a longer uninterrupted block than a single kanji. When
  // yesterday had room for several sessions, keep the short kana reviews first.
  const reserveOpening = learner.settings.study.script === 'kanji'
    || learner.getDay(getDaysBefore(now, 1).getTime()).answerCount <= count;
  if (reserveOpening && firstSessionToday && (finishingAlphabet || (work.newSymbols.length && !unlockedSince))) return;
  // A kana word needs a card, a check and retrieval in addition to the row.
  // In kanji, reading a compound also practises the signs, so reserve just the
  // two questions. The two queues can refer to the same spelling in that stage.
  const studyingKana = learner.settings.study.script !== 'kanji';
  const free = count - due.length;
  const openings = studyingKana ? (free - outstanding) / 3 : free / 2;
  const allowance = options.courseRhythm?.newWords ?? learner.settings.study.newPerDay - day.introducedWordCount;
  const capacity = Math.min(allowance,
    Math.max(1, Math.floor(openings)));
  const hasRoomForNewWords = outstanding < count && due.length < count && (!options.courseRhythm?.continued || !outstanding);
  const finishedRow = unlockedSince && (options.courseRhythm?.continued || !studyingKana || !day.introducedWordCount);
  const catchingUp = !work.newSymbols.length && !day.introducedWordCount;
  const canIntroduce = capacity > 0 && hasRoomForNewWords && (finishedRow || catchingUp);
  const lesson = canIntroduce ? nextWordLesson(options) : undefined;
  const fresh = lesson?.texts.filter(text => {
    const word = library.findWord(text);
    return !learner.isWordShown(text) && word && asPracticeWord(library, learner, word)?.script === learner.settings.study.script;
  }).slice(0, Math.min(capacity, MOST_NEW_WORDS_PER_SESSION)) ?? [];
  // A school lesson may unlock just 学生. Do not spend a full vocabulary turn on a
  // single item if a short mixed check can also introduce other ready words. These
  // extra entries belong to their own lessons; never append them to the frozen slice.
  const room = Math.min(capacity, MOST_NEW_WORDS_PER_SESSION) - fresh.length;
  if (lesson?.topicId && fresh.length && room > 0 && !learner.wordCourse.includes(lesson)) {
    const assigned = new Set([...learner.wordCourse.flatMap(entry => entry.texts), ...lesson.texts]);
    for (const target of unlockedWords(options)) {
      if (isStandaloneKanji(target)) continue;
      const { word } = target;
      if (assigned.has(word.text) || learner.isWordShown(word.text)) continue;
      fresh.push(word.text);
      if (fresh.length >= Math.min(capacity, MOST_NEW_WORDS_PER_SESSION)) break;
    }
  }
  if (!fresh.length && (!due.length || (outstanding > due.length && work.newSymbols.length && due.length < count))) return;
  // The cards and mixed board have just tested meaning. Do not schedule another
  // identical pass. After spaced success, use spare room for a different skill.
  const reviews = due.slice(0, count - fresh.length);
  const firstReview = reviews.length ? learner.getWordProgress(reviews[0]) : undefined;
  const primary = firstReview?.reading ?? firstReview?.meaning;
  const extendReview = !fresh.length && reviews.length > 1 && !outstanding
    && firstReview && primary?.wasLastAnswerCorrect && primary.reviewCount >= 2
    && WORD_SKILLS.some(skill => !firstReview[skill] && (skill !== 'listening' || hasAudio));
  const texts = [...fresh, ...reviews];
  if (!texts.length) return;
  const number = lesson ? learner.wordCourse.findIndex(entry => entry.id === lesson.id) : -1;
  return { lesson, number: number < 0 ? learner.wordCourse.length + 1 : number + 1, texts,
    newCount: fresh.length, reviews: reviews.length, questions: Math.min(count, texts.length + (extendReview ? 1 : 0)) };
}

export function hasPendingWordWork(options: TrainingOptions): boolean {
  return Boolean(vocabularyTurn(options, options.profile.questionCount));
}

/** The same planner for Learn, My Path and launch. A preview never persists a cohort. */
export function planCourse(options: TrainingOptions, count: number) {
  const rhythm = courseRhythm(options);
  const course = { ...options, automatic: true, characterTurn: options.profile.id === DEFAULT_PROFILE_ID, courseRhythm: rhythm };
  const words = vocabularyTurn(course, count);
  if (words) return words;
  const scheduled = new Session(course, count);
  if (!rhythm || scheduled.progress.totalCount) return scheduled;

  // No due work. Revisit the current cohort alongside earlier signs before opening the
  // next one. A short recall turn must not repeat a target merely to fill the budget.
  const targets = practiceTargets(options.learner, scheduled.practicePool, rhythm.recovering);
  const practice = new Session({ ...course, practiceTargets: targets }, Math.min(count, rhythm.practiceLeft || count, 12));
  if (practice.progress.totalCount || !rhythm.practiceLeft) return practice;

  // Restricted skills or explicitly known cards can leave nothing to consolidate.
  // Do not turn a spacing preference into a dead end.
  const newCharacters = Math.min(1, options.learner.settings.study.newPerDay);
  return new Session({ ...course, courseRhythm: { ...rhythm, newCharacters } }, count);
}

/** Older clients explicitly request a familiar-only session. Learn no longer sends this flag. */
export function extraPractice(options: TrainingOptions) {
  const profile = { ...options.profile, source: 'known' as const };
  return new Session({ ...options, profile }, profile.questionCount);
}

/** Preview and launch share this plan. Only dispatch or explicit lesson creation freezes membership. */
export function createAutomaticSession(options: TrainingOptions, count: number) {
  const turn = planCourse(options, count);
  if (turn instanceof Session) return turn;
  if (turn.lesson) options.learner.addWordLesson(turn.lesson);
  return new WordPractice(options, turn.questions, turn.texts, 'course');
}
