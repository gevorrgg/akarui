/** Runtime checks for saved data: a valid JSON envelope alone is not a restorable backup. */
import { EXAM_MODES, MAX_EXAM_LENGTH } from './exams.ts';
import { isProfilePhoto } from './profilePhoto.ts';
import { ALL_SKILLS } from './skills.ts';
import { isAvatarId, isDisplayName } from './identity.ts';
import { readKanaSymbols } from '../content/kanaRows.ts';
import type { CustomDeck, ExportFile, GeneralData, ReviewRecord, WordProgress } from './learnerData.ts';
import type { Memory } from './memory.ts';

function requireValid(valid: boolean, section: string): void {
  if (!valid) {
    throw new Error(`This backup contains invalid ${section}.`);
  }
}

function isRecord(value: unknown): boolean {
  return value !== null && typeof value === 'object' && !Array.isArray(value);
}

function isKey(value: string): boolean {
  return typeof value === 'string' && value.length > 0 && !(value in Object.prototype);
}

function validEntries<Value>(record: Record<string, Value>, check: (value: Value, key: string) => boolean): boolean {
  return isRecord(record) && Object.entries(record).every(([key, value]) => isKey(key) && check(value, key));
}

function isCount(value: number): boolean {
  return Number.isSafeInteger(value) && value >= 0;
}

function isTimestamp(value: number): boolean {
  return isCount(value) && value <= 8_640_000_000_000_000;
}

function isDay(value: string): boolean {
  return /^\d{4}-\d{2}-\d{2}$/.test(value) && Number.isFinite(Date.parse(value))
    && new Date(value).toISOString().slice(0, 10) === value;
}

function isMemory(memory: Memory): boolean {
  return isRecord(memory)
    && Number.isFinite(memory.stability) && memory.stability > 0
    && Number.isFinite(memory.difficulty) && memory.difficulty >= 1 && memory.difficulty <= 10
    && isTimestamp(memory.lastReviewedAt) && isCount(memory.reviewCount) && isCount(memory.lapseCount)
    && isCount(memory.unaidedSuccessCount) && typeof memory.wasLastAnswerCorrect === 'boolean'
    && typeof memory.lastExerciseId === 'string'
    && (memory.rightDayCount === undefined || isCount(memory.rightDayCount));
}

function isWord(word: WordProgress): boolean {
  return isRecord(word) && isKey(word.text) && isTimestamp(word.shownAt)
    && (word.reading === null || isMemory(word.reading))
    && (word.meaning === null || word.meaning === undefined || isMemory(word.meaning))
    && (word.listening === undefined || isMemory(word.listening))
    && (word.recall === undefined || isMemory(word.recall))
    && (word.writing === undefined || isMemory(word.writing))
    && isCount(word.unaidedDayCount) && (word.lastUnaidedDay === '' || isDay(word.lastUnaidedDay));
}

function isReview(review: ReviewRecord): boolean {
  return isRecord(review) && isKey(review.symbol) && ALL_SKILLS.includes(review.skill)
    && typeof review.exerciseId === 'string' && isTimestamp(review.reviewedAt)
    && Number.isFinite(review.score) && review.score >= 0 && review.score <= 1;
}

function uniqueKeys<Row>(rows: Row[], key: (row: Row) => string): boolean {
  return new Set(rows.map(key)).size === rows.length;
}

/** Check shapes before the upgrade helpers spread records or fill missing fields from defaults. */
export function validateSavedRows(file: ExportFile): void {
  const { characters, words = [], general, reviews = [] } = file;
  requireValid(characters.every(character => isRecord(character) && isKey(character.symbol)
    && (character.markedKnown === undefined || character.markedKnown === true)
    && isTimestamp(character.introducedAt) && (character.learnedAt === null || isTimestamp(character.learnedAt))
    && validEntries(character.memories, (memory, skill) => ALL_SKILLS.some(name => name === skill) && isMemory(memory)))
    && uniqueKeys(characters, character => character.symbol), 'characters');
  requireValid(words.every(isWord) && uniqueKeys(words, word => word.text), 'words');
  requireValid(reviews.every(isReview), 'reviews');
  requireValid(isRecord(general) && isRecord(general.days) && isRecord(general.settings)
    && Object.values(general.settings).every(isRecord), 'progress');
  requireValid(Array.isArray(general.profiles) && general.profiles.length > 0
    && general.profiles.every(profile => isRecord(profile) && isKey(profile.id))
    && uniqueKeys(general.profiles, profile => profile.id), 'session types');
}

function isStringList(value: string[]): boolean {
  return Array.isArray(value) && value.every(item => typeof item === 'string');
}

/** A broken or mixed-script deck must not replace the good copy on another device. */
function isCustomDeck(deck: CustomDeck): boolean {
  if (!isRecord(deck) || !isKey(deck.id) || typeof deck.name !== 'string' || !deck.name.trim()
    || typeof deck.description !== 'string' || typeof deck.symbols !== 'string') {
    return false;
  }

  if (deck.script === 'words') {
    return !deck.symbols && Array.isArray(deck.wordIds) && deck.wordIds.every(id => typeof id === 'string' && /^word:.+$/u.test(id))
      && new Set(deck.wordIds).size === deck.wordIds.length;
  }
  if (deck.wordIds !== undefined) return false;
  if (deck.script === undefined || deck.script === 'kanji') {
    return /^[\u3400-\u9fff\uf900-\ufaff]*$/u.test(deck.symbols);
  }

  return (deck.script === 'hiragana' || deck.script === 'katakana')
    && readKanaSymbols(deck.symbols, deck.script).join('') === deck.symbols;
}

/** Fields added over time are checked after migration, so older files can omit them. */
export function validateGeneral(general: GeneralData): void {
  const practice = general.coursePractice;
  if (practice !== undefined) {
    requireValid(isRecord(practice) && isKey(practice.profileId) && ['kanji', 'hiragana', 'katakana'].includes(practice.script)
      && isTimestamp(practice.answeredAt) && isCount(practice.introducedCount) && isCount(practice.practiceCount)
      && typeof practice.recall === 'string' && /^[01]{0,20}$/.test(practice.recall), 'course practice');
  }
  const { identity } = general;
  if (identity !== undefined) {
    requireValid(isRecord(identity) && isDisplayName(identity.name) && isAvatarId(identity.avatarId)
      && isTimestamp(identity.createdAt) && (identity.editedAt === undefined || isTimestamp(identity.editedAt))
      && (identity.photoEditedAt === undefined || isTimestamp(identity.photoEditedAt))
      && (identity.photo === undefined || (identity.photoEditedAt !== undefined && isProfilePhoto(identity.photo))), 'learner profile');
  }
  requireValid(validEntries(general.days, (day, date) => isDay(date) && isRecord(day)
    && isCount(day.answerCount) && isCount(day.correctCount) && Number.isFinite(day.activeMilliseconds)
    && Number.isSafeInteger(day.introducedCount)
    && (day.introducedWordCount === undefined || isCount(day.introducedWordCount))
    && (day.learnedCount === undefined || isCount(day.learnedCount))), 'daily activity');
  requireValid(validEntries(general.exercises, exercise => isRecord(exercise)
    && isCount(exercise.answerCount) && isCount(exercise.correctCount) && Number.isFinite(exercise.totalMilliseconds)
    && isCount(exercise.followUpCount) && Number.isFinite(exercise.followUpSurprise)), 'exercise statistics');
  requireValid(validEntries(general.traps, isCount)
    && validEntries(general.confusions, counts => validEntries(counts, isCount)), 'mistake counts');
  requireValid(validEntries(general.notes, note => typeof note === 'string')
    && validEntries(general.preferredReadings, preference => isRecord(preference)
      && Object.values(preference).every(reading => typeof reading === 'string')), 'notes or readings');
  for (const marks of [general.repeatMarks, general.wordRepeatMarks ?? {}, general.savedMarks ?? {}]) {
    requireValid(validEntries(marks, mark => isRecord(mark) && typeof mark.isMarked === 'boolean'
      && isTimestamp(mark.changedAt)
      && (!mark.recovery || (isTimestamp(mark.recovery.resetAt) && validEntries(mark.recovery.successes,
        days => Array.isArray(days) && days.length <= 3 && days.every(isTimestamp))))), 'card marks');
  }
  requireValid(Object.keys(general.savedMarks ?? {}).every(id => /^(word|character):.+$/u.test(id)), 'bookmark identities');

  const { exercises } = general.settings;
  requireValid(isStringList(exercises.liked) && isStringList(exercises.disliked)
    && ['less', 'exclude'].includes(exercises.dislikedHandling) && typeof exercises.favorsLiked === 'boolean', 'settings');
  requireValid(general.profiles.every(profile => typeof profile.description === 'string'
    && isRecord(profile.categoryShares) && isRecord(profile.exerciseFrequencies)
    && isRecord(profile.exactQuestionCounts)), 'session types');
  requireValid(Array.isArray(general.decks) && general.decks.every(isCustomDeck)
    && uniqueKeys(general.decks, deck => deck.id), 'lessons');

  if (general.wordCourse !== undefined) {
    const lessons = general.wordCourse;
    requireValid(Array.isArray(lessons) && lessons.every(lesson => isRecord(lesson) && isKey(lesson.id)
      && lesson.id.startsWith('course-') && isTimestamp(lesson.createdAt) && Array.isArray(lesson.texts)
      && (lesson.topicId === undefined || (isKey(lesson.topicId) && lesson.topicId.startsWith('topic-words-')))
      && (lesson.afterSymbol === undefined || isKey(lesson.afterSymbol))
      && lesson.texts.length > 0 && lesson.texts.every(isKey)) && uniqueKeys(lessons, lesson => lesson.id)
      && uniqueKeys(lessons.flatMap(lesson => lesson.texts), text => text), 'personal vocabulary course');
  }

  const { exams, practicePins, examPreferences, confusedAt } = general;
  requireValid(practicePins === undefined || (Array.isArray(practicePins) && practicePins.every(isKey)
    && new Set(practicePins).size === practicePins.length), 'quick practice');
  requireValid(examPreferences === undefined || (isRecord(examPreferences) && EXAM_MODES.includes(examPreferences.mode)
    && isCount(examPreferences.questionCount) && examPreferences.questionCount <= MAX_EXAM_LENGTH), 'exam settings');
  requireValid(exams === undefined || (Array.isArray(exams) && exams.every(entry => isRecord(entry)
    && isKey(entry.id) && isKey(entry.key) && isKey(entry.category) && isTimestamp(entry.finishedAt)
    && (entry.coversAll === undefined || typeof entry.coversAll === 'boolean')
    && EXAM_MODES.includes(entry.mode) && isCount(entry.questionCount) && entry.questionCount > 0 && (entry.coversAll || entry.questionCount <= MAX_EXAM_LENGTH)
    && isCount(entry.rightCount) && entry.rightCount <= entry.questionCount && Array.isArray(entry.missedSymbols)
    && (entry.missedWords === undefined || (Array.isArray(entry.missedWords) && entry.missedWords.every(isKey)))
    && entry.missedSymbols.every(isKey)) && uniqueKeys(exams, entry => entry.id)), 'exam history');
  requireValid(confusedAt === undefined || validEntries(confusedAt, isTimestamp), 'confusion dates');

  const { deckChangedAt, profileChangedAt, listChanges } = general;
  requireValid((deckChangedAt === undefined || validEntries(deckChangedAt, isTimestamp))
    && (profileChangedAt === undefined || validEntries(profileChangedAt, isTimestamp))
    && (listChanges === undefined || validEntries(listChanges, (edit, symbol) => [...symbol].length === 1
      && isRecord(edit) && isTimestamp(edit.changedAt) && (edit.orderedAt === undefined || isTimestamp(edit.orderedAt))
      && (edit.position === null || isCount(edit.position)))), 'sync history');
}
