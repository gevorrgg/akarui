/** One learner's progress and preferences. Changes are kept in memory and handed to storage as they happen. */
import type { ExamEntry, ExamPreferences } from './exams.ts';
import type { LearnerIdentity } from './identity.ts';
import { afterPractice } from './flagRecovery.ts';
import { afterCourseAnswer, type CourseAttempt } from './coursePractice.ts';
import type { WordLesson } from './wordCourse.ts';
import { clamp, sum } from './numbers.ts';
import { DAY, toDayKey } from './dates.ts';
import {
  APP_NAME, createDay, createExerciseStatistics, createGeneralData, SKILLS_TO_BE_LEARNED,
  type CharacterProgress, type CustomDeck, type DayActivity, type ExerciseStatistics, type ExportFile, type GeneralData, type LearnerData,
  type ReviewRecord, type WordProgress,
} from './learnerData.ts';
import { getRecallChance, getStrength, isDue, MASTERED_STRENGTH, updateMemory, type Memory, type Rating, type ReviewPolicy } from './memory.ts';
import { isKanji } from './kana.ts';
import { LearnedWords, type WordReview, type WordStorage } from './LearnedWords.ts';
import { isBuiltInProfile, MY_LIST_ID, type TrainingProfile } from './profiles.ts';
import { recordEdit, recordListChanges } from './collectionEdits.ts';
import { startKanaCourse, type Settings } from './settings.ts';
import type { Skill } from './skills.ts';
import type { PreferredReadings } from '../content/ContentLibrary.ts';

export interface LearnerStorage extends WordStorage {
  load(): Promise<LearnerData>;
  saveCharacter(progress: CharacterProgress): void;
  deleteCharacter(symbol: string): void;
  saveGeneralData(general: GeneralData): void;
  addReviews(reviews: ReviewRecord[]): void;
  loadReviews(): Promise<ReviewRecord[]>;
  replaceEverything(file: ExportFile): Promise<void>;
}

export interface SkillReview {
  symbol: string;
  skill: Skill;
  score: number;
  rating: Rating;
  evidence: number;
  isUnaided: boolean;
  /** Credit for a skill that was only involved, not tested. */
  isSupporting: boolean;
}

export interface AnswerRecord {
  courseAttempt?: CourseAttempt;
  usedHint?: boolean;
  exerciseId: string;
  reviews: SkillReview[];
  /** Set when the question asked for the reading of a word. */
  wordReview?: WordReview;
  /** A matching board tests several words but consumes just one answer. */
  wordReviews?: WordReview[];
  isCorrect: boolean;
  milliseconds: number;
  traps: string[];
  confusions: { expected: string; given: string }[];
  answeredAt: number;
}

export interface CharacterSummary {
  strengthBySkill: Partial<Record<Skill, number>>;
  averageStrength: number;
  isMastered: boolean;
}

const LONGEST_COUNTED_ANSWER = 90_000;
const FEWEST_REVIEWS_TO_BE_LEARNED = 4;
/** A failed answer tells more than its evidence suggests: nobody guesses wrong on purpose. */
const LEAST_EVIDENCE_OF_A_MISS = 0.8;
function strengthenMiss<Review extends { rating: Rating; evidence: number }>(review: Review): Review {
  const wasMissed = review.rating === 'again';

  return wasMissed ? { ...review, evidence: Math.max(review.evidence, LEAST_EVIDENCE_OF_A_MISS) } : review;
}

/** The chance of recall wanted for characters marked "Repeat more often". At 95% intervals are 2.2 times shorter than at 90%. */
export const MARKED_RETENTION = 0.95;

/** The memory of something the learner already knew before the app asked, so it need not prove itself tomorrow. */
function createKnownMemory(now: number): Memory {
  const { rightDayCount, ...memory } = updateMemory(undefined, { rating: 'easy', reviewedAt: now, evidence: 1, isUnaided: true, exerciseId: '' });

  return memory;
}

export class Learner {
  private readonly storage: LearnerStorage;
  private readonly characters: Map<string, CharacterProgress>;
  private readonly words: LearnedWords;
  private general: GeneralData;
  private readonly listeners = new Set<() => void>();
  private changeCount = 0;
  private courseRevision = 0;

  constructor(storage: LearnerStorage, data: LearnerData) {
    this.storage = storage;
    this.characters = data.characters;
    this.words = new LearnedWords(storage, data.words);
    this.general = data.general;
  }

  // Observing changes

  readonly subscribe = (listener: () => void): (() => void) => {
    this.listeners.add(listener);

    return () => this.listeners.delete(listener);
  };

  readonly getChangeCount = (): number => this.changeCount;

  /** A bookmark changes Cards but cannot affect the current lesson, progress or review queue. */
  get courseVersion(): number { return this.courseRevision; }

  private announceChange(affectsCourse = true): void {
    if (affectsCourse) this.courseRevision++;
    this.changeCount += 1;
    this.listeners.forEach(listener => listener());
  }

  private updateGeneralData(changes: Partial<GeneralData>): void {
    this.general = { ...this.general, ...changes };
    this.storage.saveGeneralData(this.general);
    this.announceChange(!changes.savedMarks);
  }

  // Preferences

  get identity(): LearnerIdentity | undefined { return this.general.identity; }

  /** Save only personal presentation. Neither statistics nor the course depend on this edit. */
  saveIdentity(identity: LearnerIdentity): () => void {
    const previous = this.general;
    this.general = { ...previous, identity };
    this.storage.saveGeneralData(this.general);
    return () => { this.general = previous; };
  }

  get settings(): Settings {
    return this.general.settings;
  }

  changeSettings<Group extends keyof Settings>(group: Group, changes: Partial<Settings[Group]>): void {
    const settings = { ...this.settings, [group]: { ...this.settings[group], ...changes } };
    this.updateGeneralData({ settings });
  }

  /**
   * When memories of a character, or of a word made of several, are due. A mark only raises the wanted
   * chance of recall; the memories themselves stay as they are, so removing it restores the usual dates.
   */
  getReviewPolicy(symbols: string[], wordText?: string): ReviewPolicy {
    const { study } = this.settings;
    const isMarked = (wordText !== undefined && this.isDifficultWord(wordText)) || symbols.some(symbol => this.isRepeatedMoreOften(symbol));

    return isMarked ? { ...study, desiredRetention: Math.max(study.desiredRetention, MARKED_RETENTION) } : study;
  }

  isRepeatedMoreOften(symbol: string): boolean {
    return this.general.repeatMarks[symbol]?.isMarked ?? false;
  }

  get symbolsRepeatedMoreOften(): string[] {
    return Object.keys(this.general.repeatMarks).filter(symbol => this.isRepeatedMoreOften(symbol));
  }

  repeatMoreOften(symbol: string, isMarked: boolean, now: number): void {
    this.setMark('repeatMarks', symbol, isMarked, now);
  }

  isDifficultWord(text: string): boolean {
    return this.general.wordRepeatMarks?.[text]?.isMarked ?? false;
  }

  isSaved(id: string): boolean {
    return this.general.savedMarks?.[id]?.isMarked ?? false;
  }

  get difficultWordTexts(): string[] {
    return Object.keys(this.general.wordRepeatMarks ?? {}).filter(text => this.isDifficultWord(text));
  }

  get savedIds(): string[] {
    return Object.keys(this.general.savedMarks ?? {}).filter(id => this.isSaved(id));
  }

  /** One copy-on-write edit. The host can undo it in memory if its local transaction fails.
   * Advance the edit clock even on the same millisecond or after a merge from a faster device.
   */
  setMark(collection: 'repeatMarks' | 'wordRepeatMarks' | 'savedMarks', key: string, isMarked: boolean, now: number): () => void {
    const previous = this.general;
    const marks = previous[collection] ?? {};
    const existing = marks[key];
    if ((existing?.isMarked ?? false) === isMarked) return () => {};
    const changedAt = Math.max(now, (existing?.changedAt ?? -1) + 1);
    this.updateGeneralData({ [collection]: { ...marks, [key]: { isMarked, changedAt } } });

    return () => {
      this.general = previous;
      this.announceChange(collection !== 'savedMarks');
    };
  }

  get practicePins(): string[] | undefined { return this.general.practicePins; }

  savePracticePins(practicePins: string[]): void {
    this.updateGeneralData({ practicePins });
  }

  get examPreferences(): ExamPreferences {
    return this.general.examPreferences ?? { mode: 'mixed', questionCount: 20 };
  }

  get exams(): ExamEntry[] { return this.general.exams ?? []; }

  saveExamPreferences(examPreferences: ExamPreferences): void {
    this.updateGeneralData({ examPreferences });
  }

  /** An exam can expose a confusion but never introduces, graduates or reschedules a card. */
  finishExam(entry: ExamEntry, confusions: AnswerRecord['confusions']): void {
    this.countMistakes({ confusions, traps: [], answeredAt: entry.finishedAt });
    this.updateGeneralData({ exams: [entry, ...this.exams] });
  }

  get confusedAt(): Record<string, number> { return this.general.confusedAt ?? {}; }

  get profiles(): TrainingProfile[] {
    return this.general.profiles;
  }

  get activeProfile(): TrainingProfile {
    const { profiles, activeProfileId } = this.general;

    return profiles.find(profile => profile.id === activeProfileId) ?? profiles[0];
  }

  activateProfile(id: string): void {
    this.updateGeneralData({ activeProfileId: id });
  }

  saveProfile(profile: TrainingProfile, now: number): void {
    const exists = this.profiles.some(({ id }) => id === profile.id);
    const updatedProfiles = this.profiles.map(existing => existing.id === profile.id ? profile : existing);

    this.updateGeneralData({
      ...this.profileEdit(profile.id, profile.customSymbols, now),
      profiles: exists ? updatedProfiles : [...this.profiles, profile],
    });
  }

  get wordCourse(): readonly WordLesson[] {
    return this.general.wordCourse ?? [];
  }

  /** Freeze only the next cohort, never enqueue every word unlocked by a bulk import. */
  addWordLesson(lesson: WordLesson): void {
    if (this.wordCourse.some(existing => existing.id === lesson.id)) return;
    this.updateGeneralData({ wordCourse: [...this.wordCourse, lesson] });
  }

  get decks(): CustomDeck[] {
    return this.general.decks;
  }

  saveDeck(deck: CustomDeck, now: number): void {
    const exists = this.decks.some(({ id }) => id === deck.id);
    const updatedDecks = this.decks.map(existing => existing.id === deck.id ? deck : existing);

    this.updateGeneralData({
      decks: exists ? updatedDecks : [...this.decks, deck],
      deckChangedAt: recordEdit(this.general.deckChangedAt, deck.id, now),
    });
  }

  deleteDeck(id: string, now: number): void {
    this.updateGeneralData({
      decks: this.decks.filter(deck => deck.id !== id),
      deckChangedAt: recordEdit(this.general.deckChangedAt, id, now),
    });
  }

  deleteProfile(id: string, now: number): void {
    const remainingProfiles = this.profiles.filter(profile => profile.id !== id);

    if (remainingProfiles.length > 0 && remainingProfiles.length < this.profiles.length) {
      this.updateGeneralData({
        ...this.profileEdit(id, '', now),
        profiles: remainingProfiles,
        activeProfileId: this.general.activeProfileId === id ? remainingProfiles[0].id : this.general.activeProfileId,
      });
    }
  }

  /** Built-in session preferences stay on this device; user-created types travel with progress. */
  private profileEdit(id: string, symbols: string, now: number): Partial<GeneralData> {
    if (isBuiltInProfile(id)) {
      return {};
    }

    const profileChangedAt = recordEdit(this.general.profileChangedAt, id, now);
    if (id !== MY_LIST_ID) {
      return { profileChangedAt };
    }

    const previous = this.profiles.find(profile => profile.id === id)?.customSymbols ?? '';
    const listChanges = recordListChanges(this.general.listChanges, previous, symbols, profileChangedAt[id]);

    return { profileChangedAt, listChanges };
  }

  getPreferredReadings(symbol: string): PreferredReadings {
    return this.general.preferredReadings[symbol] ?? {};
  }

  get allPreferredReadings(): Record<string, PreferredReadings> {
    return this.general.preferredReadings;
  }

  preferReadings(symbol: string, readings: PreferredReadings): void {
    const merged = { ...this.getPreferredReadings(symbol), ...readings };
    this.updateGeneralData({ preferredReadings: { ...this.general.preferredReadings, [symbol]: merged } });
  }

  getNote(symbol: string): string {
    return this.general.notes[symbol] ?? '';
  }

  writeNote(symbol: string, text: string): void {
    const notes = { ...this.general.notes, [symbol]: text };

    if (text.trim() === '') {
      delete notes[symbol];
    }

    this.updateGeneralData({ notes });
  }

  // Progress

  get introducedSymbols(): string[] {
    return [...this.characters.keys()];
  }

  isIntroduced(symbol: string): boolean {
    return this.characters.has(symbol);
  }

  getProgress(symbol: string): CharacterProgress | undefined {
    return this.characters.get(symbol);
  }

  getMemory(symbol: string, skill: Skill): Memory | undefined {
    return this.characters.get(symbol)?.memories[skill];
  }

  getStrength(symbol: string, skill: Skill, now: number): number {
    return getStrength(this.getMemory(symbol, skill), skill, now);
  }

  isSkillDue(symbol: string, skill: Skill, now: number): boolean {
    const memory = this.getMemory(symbol, skill);

    return memory !== undefined && isDue(memory, this.getReviewPolicy([symbol]), now);
  }

  /** Mastered means that every skill that applies to the character is strong. */
  summarize(symbol: string, skills: Skill[], now: number): CharacterSummary {
    const strengths = skills.map(skill => this.getStrength(symbol, skill, now));
    const strengthBySkill = Object.fromEntries(skills.map((skill, index) => [skill, strengths[index]]));
    const isMastered = skills.length > 0 && strengths.every(strength => strength >= MASTERED_STRENGTH);
    const averageStrength = skills.length > 0 ? sum(strengths) / skills.length : 0;

    return { strengthBySkill, averageStrength, isMastered };
  }

  introduce(symbol: string, now: number): void {
    if (this.isIntroduced(symbol)) {
      return;
    }

    const progress: CharacterProgress = { symbol, introducedAt: now, learnedAt: null, memories: {} };
    this.characters.set(symbol, progress);
    this.storage.saveCharacter(progress);
    this.changeDay(now, day => ({ introducedCount: day.introducedCount + 1 }));
    this.announceChange();
  }

  /** For characters the learner already knew before using the app. */
  markAsKnown(symbol: string, skills: Skill[], now: number): void {
    const existing = this.getProgress(symbol);
    const memories: CharacterProgress['memories'] = {};

    for (const skill of skills) {
      memories[skill] = createKnownMemory(now);
    }

    const introducedAt = existing?.introducedAt ?? now;
    const progress: CharacterProgress = { symbol, introducedAt, markedKnown: true, learnedAt: existing?.learnedAt ?? now, memories };
    this.characters.set(symbol, progress);
    this.storage.saveCharacter(progress);

    if (!existing || existing.learnedAt === null) {
      // A reminder can be for a card first seen days ago. Only return a slot it used today.
      const wasIntroducedToday = existing && toDayKey(introducedAt) === toDayKey(now);
      this.changeDay(now, day => ({
        introducedCount: wasIntroducedToday ? Math.max(0, day.introducedCount - 1) : day.introducedCount,
        learnedCount: day.learnedCount + 1,
      }));
    }

    this.announceChange();
  }

  /**
   * For a whole alphabet the learner already knows. Unlike markAsKnown it only fills in what is missing:
   * a memory from real practice stays as it is. It counts neither as today's new characters nor as learned today.
   */
  markMissingSkillsAsKnown(symbol: string, skills: Skill[], now: number): void {
    const existing = this.getProgress(symbol);
    const missingSkills = skills.filter(skill => existing?.memories[skill] === undefined);

    if (existing && existing.learnedAt !== null && missingSkills.length === 0) {
      return;
    }

    const missingMemories = Object.fromEntries(missingSkills.map(skill => [skill, createKnownMemory(now)]));
    const progress: CharacterProgress = {
      symbol,
      introducedAt: existing?.introducedAt ?? now,
      learnedAt: existing?.learnedAt ?? now,
      ...((existing?.learnedAt == null || existing.markedKnown) && { markedKnown: true }),
      memories: { ...existing?.memories, ...missingMemories },
    };

    this.characters.set(symbol, progress);
    this.storage.saveCharacter(progress);
    this.announceChange();
  }

  /** Forgets a character, and the words that no other character the learner has met still needs. */
  forget(symbol: string): void {
    this.characters.delete(symbol);
    this.storage.deleteCharacter(symbol);

    this.words.forgetWordsWith(symbol, text => {
      const isEverydayWord = ![...text].some(isKanji) && (this.words.find(text)?.meaning ?? null) !== null;

      return isEverydayWord || [...text].some(other => this.isIntroduced(other));
    });
    this.announceChange();
  }

  // Words

  get shownWordTexts(): string[] {
    return this.words.texts;
  }

  isWordShown(text: string): boolean {
    return this.words.find(text) !== undefined;
  }

  getWordProgress(text: string): WordProgress | undefined {
    return this.words.find(text);
  }

  /** The shown words written with this character. */
  shownWordsWith(symbol: string): WordProgress[] {
    return this.words.listWith(symbol);
  }

  /** Called when the learner goes on from the card of a new word. From then on the word may be asked. */
  showWord(text: string, now: number): void {
    if (this.isWordShown(text)) {
      return;
    }

    this.words.show(text, now);
    this.changeDay(now, day => ({ introducedWordCount: day.introducedWordCount + 1 }));
    this.announceChange();
  }

  /** For a word the learner could already read when it was shown. It does not count as one of today's new words. */
  markWordAsKnown(text: string, now: number): void {
    const previous = this.getWordProgress(text);
    const introducedToday = previous && toDayKey(previous.shownAt) === toDayKey(now);
    this.words.markAsKnown(text, createKnownMemory(now), now);
    if (introducedToday && !previous.reading && !previous.meaning) {
      this.changeDay(now, day => ({ introducedWordCount: Math.max(0, day.introducedWordCount - 1) }));
    }
    this.announceChange();
  }

  get coursePractice() { return this.general.coursePractice; }

  recordAnswer(record: AnswerRecord, countApplicableSkills: (symbol: string) => number): void {
    const { exerciseId, reviews, isCorrect, answeredAt } = record;
    const changedSymbols = new Set<string>();
    const log: ReviewRecord[] = [];

    for (const review of reviews) {
      const progress = this.characters.get(review.symbol);

      if (!progress) {
        continue;
      }

      const wasMissed = review.rating === 'again';
      const previousMemory = progress.memories[review.skill];
      this.noteFollowUp(previousMemory, !wasMissed, answeredAt);

      // A miss says something only about the skill under test.
      if (wasMissed && review.isSupporting) {
        continue;
      }

      const { evidence } = strengthenMiss(review);

      progress.memories[review.skill] = updateMemory(previousMemory, {
        rating: review.rating,
        reviewedAt: answeredAt,
        evidence: clamp(evidence, 0, 1),
        isUnaided: review.isUnaided && !review.isSupporting,
        exerciseId,
      });
      changedSymbols.add(review.symbol);

      if (!review.isSupporting) {
        const { symbol, skill, score } = review;
        log.push({ symbol, skill, exerciseId, score, reviewedAt: answeredAt });
      }
    }

    changedSymbols.forEach(symbol => {
      const progress = this.characters.get(symbol)!;
      this.markLearnedWhenReady(progress, countApplicableSkills(symbol), answeredAt);
      this.storage.saveCharacter(progress);
    });

    if (record.wordReview) {
      this.words.review(strengthenMiss(record.wordReview), exerciseId, answeredAt);
    }

    for (const review of record.wordReviews ?? []) {
      this.words.review(strengthenMiss(review), exerciseId, answeredAt);
    }

    this.noteFlagRecovery(record);
    this.storage.addReviews(log);
    this.updateExerciseStatistics(record);
    this.countMistakes(record);
    if (record.courseAttempt) {
      const coursePractice = afterCourseAnswer(this.coursePractice, record.courseAttempt, answeredAt,
        this.getDay(answeredAt).introducedCount, isCorrect);
      this.general = { ...this.general, coursePractice };
    }
    this.changeDay(answeredAt, day => ({
      answerCount: day.answerCount + 1,
      correctCount: day.correctCount + (isCorrect ? 1 : 0),
    }));
    this.announceChange();
  }

  /** Only direct, graded answers can retire a flag; no hints, tracing or incidental evidence. */
  private noteFlagRecovery(record: AnswerRecord): void {
    if (record.exerciseId === 'trace' || record.usedHint) return;
    const now = record.answeredAt;
    for (const { symbol, skill, rating, isSupporting } of record.reviews) {
      const marks = this.general.repeatMarks;
      const progress = this.characters.get(symbol);
      if (!progress || isSupporting || !marks[symbol]?.isMarked) continue;
      const next = afterPractice(marks[symbol], skill, progress.memories, now, rating !== 'again');
      this.updateGeneralData({ repeatMarks: { ...marks, [symbol]: next } });
    }
    for (const { text, tested, rating } of record.wordReviews ?? (record.wordReview ? [record.wordReview] : [])) {
      const marks = this.general.wordRepeatMarks;
      const progress = this.words.find(text);
      if (!progress || !marks?.[text]?.isMarked) continue;
      const { meaning, reading, listening, writing, recall } = progress;
      const next = afterPractice(marks[text], tested, { meaning, reading, listening, writing, recall }, now, rating !== 'again');
      this.updateGeneralData({ wordRepeatMarks: { ...marks, [text]: next } });
    }
  }

  private markLearnedWhenReady(progress: CharacterProgress, applicableSkillCount: number, now: number): void {
    const memories = Object.values(progress.memories);
    const answeredSkillCount = memories.filter(memory => memory.wasLastAnswerCorrect).length;
    const reviewCount = sum(memories.map(memory => memory.reviewCount));
    const requiredSkillCount = Math.min(SKILLS_TO_BE_LEARNED, applicableSkillCount);

    const isNewlyLearned = progress.learnedAt === null
      && answeredSkillCount >= requiredSkillCount
      && reviewCount >= FEWEST_REVIEWS_TO_BE_LEARNED;

    if (isNewlyLearned) {
      progress.learnedAt = now;
      this.changeDay(now, day => ({ learnedCount: day.learnedCount + 1 }));
    }
  }

  private countMistakes(record: Pick<AnswerRecord, 'confusions' | 'traps' | 'answeredAt'>): void {
    const traps = { ...this.general.traps };
    const confusions = { ...this.general.confusions };

    for (const trap of record.traps) {
      traps[trap] = (traps[trap] ?? 0) + 1;
    }

    const confusedAt = { ...this.confusedAt };
    for (const { expected, given } of record.confusions) {
      confusedAt[[expected, given].sort().join('|')] = record.answeredAt;
      const givenCounts = { ...confusions[expected] };
      givenCounts[given] = (givenCounts[given] ?? 0) + 1;
      confusions[expected] = givenCounts;
    }

    this.general = { ...this.general, traps, confusions, ...(record.confusions.length ? { confusedAt } : {}) };
  }

  // Statistics

  get days(): Record<string, DayActivity> {
    return this.general.days;
  }

  getDay(timestamp: number): DayActivity {
    // Older versions may omit counts or have returned a slot for a previous day's card.
    const day = { ...createDay(), ...this.days[toDayKey(timestamp)] };
    day.introducedCount = Math.max(0, day.introducedCount);

    return day;
  }

  private changeDay(timestamp: number, getChanges: (day: DayActivity) => Partial<DayActivity>): void {
    const day = this.getDay(timestamp);
    const changedDay = { ...day, ...getChanges(day) };

    this.general = { ...this.general, days: { ...this.days, [toDayKey(timestamp)]: changedDay } };
    this.storage.saveGeneralData(this.general);
  }

  addActiveTime(milliseconds: number, now: number): void {
    this.changeDay(now, day => ({ activeMilliseconds: day.activeMilliseconds + milliseconds }));
    this.announceChange();
  }

  get traps(): Record<string, number> {
    return this.general.traps;
  }

  get confusions(): Record<string, Record<string, number>> {
    return this.general.confusions;
  }

  getExerciseStatistics(exerciseId: string): ExerciseStatistics {
    return this.general.exercises[exerciseId] ?? createExerciseStatistics();
  }

  private changeExerciseStatistics(exerciseId: string, changes: Partial<ExerciseStatistics>): void {
    const statistics = { ...this.getExerciseStatistics(exerciseId), ...changes };
    this.general = { ...this.general, exercises: { ...this.general.exercises, [exerciseId]: statistics } };
  }

  private updateExerciseStatistics({ exerciseId, isCorrect, milliseconds }: AnswerRecord): void {
    const { answerCount, correctCount, totalMilliseconds } = this.getExerciseStatistics(exerciseId);

    this.changeExerciseStatistics(exerciseId, {
      answerCount: answerCount + 1,
      correctCount: correctCount + (isCorrect ? 1 : 0),
      totalMilliseconds: totalMilliseconds + Math.min(milliseconds, LONGEST_COUNTED_ANSWER),
    });
  }

  /** Credits the exercise used last time with how well the memory held up since. */
  private noteFollowUp(previousMemory: Memory | undefined, isCorrect: boolean, now: number): void {
    if (!previousMemory?.lastExerciseId) {
      return;
    }

    const wasLongAgo = now - previousMemory.lastReviewedAt > DAY / 2;

    if (!wasLongAgo) {
      return;
    }

    const { lastExerciseId } = previousMemory;
    const { followUpCount, followUpSurprise } = this.getExerciseStatistics(lastExerciseId);
    const outcome = isCorrect ? 1 : 0;

    this.changeExerciseStatistics(lastExerciseId, {
      followUpCount: followUpCount + 1,
      followUpSurprise: followUpSurprise + outcome - getRecallChance(previousMemory, now),
    });
  }

  /**
   * Is recall better after this exercise than after the others? Compares outcomes with the memory
   * model's prediction and this learner's own average, held near 0 until there is enough data.
   */
  getEffectiveness(exerciseId: string): number {
    const cautiousCount = 12;
    const { followUpCount, followUpSurprise } = this.getExerciseStatistics(exerciseId);

    if (followUpCount === 0) {
      return 0;
    }

    const allStatistics = Object.values(this.general.exercises);
    const totalSurprise = sum(allStatistics.map(statistics => statistics.followUpSurprise));
    const totalCount = sum(allStatistics.map(statistics => statistics.followUpCount));
    const averageSurprise = totalSurprise / totalCount;
    const surpriseAboveAverage = followUpSurprise - followUpCount * averageSurprise;

    return surpriseAboveAverage / (followUpCount + cautiousCount);
  }

  loadReviews(): Promise<ReviewRecord[]> {
    return this.storage.loadReviews();
  }

  // Backup

  async exportEverything(now: number): Promise<ExportFile> {
    const reviews = await this.storage.loadReviews();

    return this.createExportFile(now, reviews);
  }

  createExportFile(now: number, reviews: ReviewRecord[]): ExportFile {
    return {
      app: APP_NAME,
      version: this.general.version,
      exportedAt: new Date(now).toISOString(),
      characters: [...this.characters.values()],
      words: this.words.all,
      general: this.general,
      reviews,
    };
  }

  async importEverything(file: ExportFile): Promise<void> {
    await this.storage.replaceEverything(file);
    this.adoptEverything(file);
  }

  /** Takes over a backup in memory. The caller has already saved it, or will save it in the same step. */
  adoptEverything(file: ExportFile): void {
    this.characters.clear();
    file.characters.forEach(progress => this.characters.set(progress.symbol, progress));
    this.words.replaceAll(file.words);
    this.general = file.general;
    this.announceChange();
  }

  /** Restarts the automatic course, keeping other preferences and session types. */
  async eraseProgress(now: number): Promise<void> {
    await this.importEverything(this.createErasedFile(now));
  }

  /** A completed kana course and a manual kanji plan both have the automatic flag off. */
  createErasedFile(now: number): ExportFile {
    const { settings, profiles, activeProfileId, profileChangedAt, listChanges } = this.general;

    return {
      app: APP_NAME,
      version: this.general.version,
      exportedAt: new Date(now).toISOString(),
      characters: [],
      words: [],
      general: { ...createGeneralData(), settings: { ...settings, study: startKanaCourse(settings.study) },
        profiles, activeProfileId, profileChangedAt, listChanges,
        practicePins: this.practicePins, examPreferences: this.general.examPreferences, identity: this.identity },
      reviews: [],
    };
  }
}
