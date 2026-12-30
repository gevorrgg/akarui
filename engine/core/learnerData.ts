/** What is saved about a learner, and how data from earlier versions is brought up to date. */
import type { PreferredReadings } from '../content/ContentLibrary.ts';
import type { KanjiLevel, Script } from '../content/types.ts';
import { completeRightDayCount, type Memory } from './memory.ts';
import { createBuiltInProfiles, createProfile, DEFAULT_PROFILE_ID, isBuiltInProfile, type TrainingProfile } from './profiles.ts';
import { completeSettings, type Settings } from './settings.ts';
import type { ExamEntry, ExamPreferences } from './exams.ts';
import type { Skill } from './skills.ts';
import type { LearnerIdentity } from './identity.ts';

export const DATA_VERSION = 4;
const OLDEST_EXPORT_VERSION = 2;

export interface CharacterProgress {
  symbol: string;
  introducedAt: number;
  /** The first time enough different skills had been answered correctly. */
  learnedAt: number | null;
  /** Explicit credit only. Missing on old profiles; never infer it from a date or score. */
  markedKnown?: true;
  memories: Partial<Record<Skill, Memory>>;
}

/**
 * What the learner knows about one word. It exists once the word's card has been shown, so its
 * presence alone says that the word may be asked.
 */
export interface WordProgress {
  text: string;
  shownAt: number;
  /** How well the word is read. Null until it has been asked. */
  reading: Memory | null;
  /** How well the meaning is known, independently of being able to read it. */
  meaning: Memory | null;
  /** Older progress has neither. A written answer never substitutes for a listening test, or vice versa. */
  listening?: Memory;
  writing?: Memory;
  recall?: Memory;
  /** On how many different days it was read right with nothing to choose from. */
  unaidedDayCount: number;
  /** The last of those days ("2026-12-23"), or empty. */
  lastUnaidedDay: string;
}

/** The learner's own "Repeat more often" for a character. The time decides which device's choice is newer. */
export interface RepeatMark {
  recovery?: import('./flagRecovery.ts').Recovery;
  isMarked: boolean;
  changedAt: number;
}

/** The position preserves the order of a whole lesson added in one step. Null records a removal. */
export interface ListChange {
  changedAt: number;
  position: number | null;
  /** Reordering existing symbols does not mean adding them again. */
  orderedAt?: number;
}

export interface DayActivity {
  answerCount: number;
  correctCount: number;
  activeMilliseconds: number;
  introducedCount: number;
  introducedWordCount: number;
  learnedCount: number;
}

export interface ExerciseStatistics {
  answerCount: number;
  correctCount: number;
  totalMilliseconds: number;
  /** Later reviews of something last practised with this exercise… */
  followUpCount: number;
  /** …and how much better they went than the memory model predicted, added up. */
  followUpSurprise: number;
}

export interface ReviewRecord {
  symbol: string;
  skill: Skill;
  exerciseId: string;
  score: number;
  reviewedAt: number;
}

/** Small data that is saved as one record. */
export interface GeneralData {
  version: typeof DATA_VERSION;
  coursePractice?: import('./coursePractice.ts').CoursePractice;
  /** Optional for pre-Profile saves. The home command installs the default once at open. */
  identity?: LearnerIdentity;
  days: Record<string, DayActivity>;
  exercises: Record<string, ExerciseStatistics>;
  traps: Record<string, number>;
  /** confusions[待][持] counts how often 持 was given for 待. */
  confusions: Record<string, Record<string, number>>;
  notes: Record<string, string>;
  preferredReadings: Record<string, PreferredReadings>;
  profiles: TrainingProfile[];
  activeProfileId: string;
  settings: Settings;
  /** Decks the learner made. Built-in decks come with the content and are not saved. */
  decks: CustomDeck[];
  wordCourse?: import('./wordCourse.ts').WordLesson[];
  /** By character. A removed mark stays as isMarked: false, so that other devices learn about it. */
  repeatMarks: Record<string, RepeatMark>;
  /** Vocabulary uses the dictionary spelling, not the character it was introduced through. */
  wordRepeatMarks?: Record<string, RepeatMark>;
  /** Independent bookmarks, keyed by a typed target so that e.g. 日 can occur twice. */
  savedMarks?: Record<string, RepeatMark>;
  /** Local dashboard and dialog choices. Missing in backups from before Quick Practice. */
  practicePins?: string[];
  examPreferences?: ExamPreferences;
  exams?: ExamEntry[];
  /** Latest observed confusion, keyed by the two symbols in stable order. */
  confusedAt?: Record<string, number>;
  /** A time with no matching deck or profile is a deletion. Older files have no edit times. */
  deckChangedAt?: Record<string, number>;
  profileChangedAt?: Record<string, number>;
  listChanges?: Record<string, ListChange>;
}

/** A personal lesson only references cards; editing it never moves or copies their progress. */
export interface CustomDeck {
  id: string;
  /** Lessons saved without a script predate kana lessons and always contain kanji. */
  script?: Script | 'words';
  wordIds?: string[];
  name: string;
  description: string;
  symbols: string;
}

export interface LearnerData {
  characters: Map<string, CharacterProgress>;
  words: Map<string, WordProgress>;
  general: GeneralData;
}

/** Backups and sync files of this app. Files written before the app was renamed say "fude". */
export const APP_NAME = 'akarui';
export const FORMER_APP_NAME = 'fude';

export interface ExportFile {
  app: typeof APP_NAME | typeof FORMER_APP_NAME;
  version: typeof DATA_VERSION;
  exportedAt: string;
  characters: CharacterProgress[];
  words: WordProgress[];
  general: GeneralData;
  reviews: ReviewRecord[];
}

export function createDay(): DayActivity {
  return { answerCount: 0, correctCount: 0, activeMilliseconds: 0, introducedCount: 0, introducedWordCount: 0, learnedCount: 0 };
}

export function createExerciseStatistics(): ExerciseStatistics {
  return { answerCount: 0, correctCount: 0, totalMilliseconds: 0, followUpCount: 0, followUpSurprise: 0 };
}

export function createGeneralData(): GeneralData {
  return {
    version: DATA_VERSION,
    days: {},
    exercises: {},
    traps: {},
    confusions: {},
    notes: {},
    preferredReadings: {},
    profiles: createBuiltInProfiles(),
    activeProfileId: DEFAULT_PROFILE_ID,
    settings: completeSettings(undefined),
    decks: [],
    repeatMarks: {},
  };
}

/** General data as this or an earlier version of the app saved it. */
export type SavedGeneralData = Partial<Omit<GeneralData, 'version'>> & { version?: number };

/** Until version 3 persimmon was the default, so having it was rarely a choice. */
function upgradePalette(settings: Settings, savedVersion: number): Settings {
  const hasFormerDefault = savedVersion < 3 && settings.appearance.palette === 'persimmon';

  if (!hasFormerDefault) {
    return settings;
  }

  return { ...settings, appearance: { ...settings.appearance, palette: 'blue' } };
}

/** Adds fields that were introduced after this data was saved. */
/** The four retired beginner aliases were created in 3.4, not inferred from pronunciation.
 * Transfer explicit user choices only. Their archived memory never qualifies a new spelling as read.
 */
function migrateAliases(marks: Record<string, RepeatMark>, prefix: string): Record<string, RepeatMark> {
  const upgraded = { ...marks };
  for (const [former, current] of Object.entries({ あい: '愛', いえ: '家', うえ: '上', あお: '青' })) {
    const old = upgraded[prefix + former];
    if (!old) continue;
    const existing = upgraded[prefix + current];
    if (!existing || existing.changedAt < old.changedAt || (existing.changedAt === old.changedAt && !old.isMarked)) {
      upgraded[prefix + current] = old;
    }
    delete upgraded[prefix + former];
  }
  return upgraded;
}

export function completeGeneralData(saved: SavedGeneralData): GeneralData {
  const defaults = createGeneralData();
  const profiles = saved.profiles?.map(createProfile) ?? defaults.profiles;
  const activeProfileExists = profiles.some(profile => profile.id === saved.activeProfileId);

  return {
    ...defaults,
    ...saved,
    ...(saved.savedMarks ? { savedMarks: migrateAliases(saved.savedMarks, 'word:') } : {}),
    ...(saved.wordRepeatMarks ? { wordRepeatMarks: migrateAliases(saved.wordRepeatMarks, '') } : {}),
    version: DATA_VERSION,
    profiles,
    activeProfileId: activeProfileExists ? saved.activeProfileId! : profiles[0].id,
    settings: upgradePalette(completeSettings(saved.settings), saved.version ?? DATA_VERSION),
  };
}

export function completeCharacterProgress(saved: CharacterProgress): CharacterProgress {
  const memories = Object.entries(saved.memories).map(([skill, memory]) => [skill, completeRightDayCount(memory, saved.introducedAt)]);

  return { ...saved, memories: Object.fromEntries(memories) };
}

export function completeWordProgress(saved: WordProgress): WordProgress {
  const reading = saved.reading && completeRightDayCount(saved.reading, saved.shownAt);

  return { ...saved, reading, meaning: saved.meaning ?? null };
}

/** The format of the first version of the app, which kept everything in localStorage. */
export interface VersionOneData {
  v: 1;
  mem: Record<string, Partial<Record<Skill, { s: number; d: number; t: number; n: number; x: number; p: number; ok: boolean; by: string }>>>;
  types: Record<string, { n: number; ok: number; ms: number; liftN: number; lift: number }>;
  traps: Record<string, number>;
  confused: Record<string, Record<string, number>>;
  days: Record<string, { n: number; ok: number; ms: number; fresh: number }>;
  tips: Record<string, string>;
  log: [number, string, Skill, string, number][];
  profiles: { id: string; name: string; levels: KanjiLevel[]; length: number; mix: TrainingProfile['categoryShares']; recall: number }[] | null;
  active: string;
}

export function isVersionOneData(value: unknown): value is VersionOneData {
  const candidate = value as VersionOneData | null;

  return candidate?.v === 1 && !!candidate.mem && typeof candidate.mem === 'object' && !Array.isArray(candidate.mem)
    && Array.isArray(candidate.log);
}

export function isExportFile(value: unknown): value is ExportFile {
  const candidate = value as ExportFile | null;
  const hasExpectedShape = Array.isArray(candidate?.characters) && !!candidate.general
    && typeof candidate.general === 'object' && !Array.isArray(candidate.general)
    && typeof candidate.exportedAt === 'string' && Number.isFinite(Date.parse(candidate.exportedAt))
    && (Array.isArray(candidate.words) || (candidate.version < 4 && candidate.words === undefined))
    && (Array.isArray(candidate.reviews) || (candidate.version < 4 && candidate.reviews === undefined));

  const version: number = candidate?.version ?? 0;
  const isKnownVersion = Number.isInteger(version) && version >= OLDEST_EXPORT_VERSION && version <= DATA_VERSION;

  const isFromThisApp = candidate?.app === APP_NAME || candidate?.app === FORMER_APP_NAME;

  return isFromThisApp && isKnownVersion && hasExpectedShape;
}

export function upgradeFromVersionOne(old: VersionOneData): ExportFile {
  const general = createGeneralData();

  const characters = Object.entries(old.mem).map(([symbol, oldMemories]): CharacterProgress => {
    const memories: CharacterProgress['memories'] = {};

    for (const [skill, memory] of Object.entries(oldMemories)) {
      memories[skill as Skill] = {
        stability: memory.s,
        difficulty: memory.d,
        lastReviewedAt: memory.t,
        reviewCount: memory.n,
        lapseCount: memory.x,
        unaidedSuccessCount: memory.p,
        wasLastAnswerCorrect: memory.ok,
        lastExerciseId: memory.by,
      };
    }

    const firstReview = old.log.find(([, reviewedSymbol]) => reviewedSymbol === symbol);
    const latestReview = Math.max(0, ...Object.values(memories).map(memory => memory.lastReviewedAt));
    const successCount = Object.values(memories).filter(memory => memory.wasLastAnswerCorrect).length;
    const isLearned = successCount >= SKILLS_TO_BE_LEARNED;

    return {
      symbol,
      introducedAt: firstReview?.[0] ?? latestReview,
      learnedAt: isLearned ? latestReview : null,
      memories,
    };
  });

  for (const [day, activity] of Object.entries(old.days)) {
    general.days[day] = {
      answerCount: activity.n,
      correctCount: activity.ok,
      activeMilliseconds: activity.ms,
      introducedCount: activity.fresh,
      introducedWordCount: 0,
      learnedCount: 0,
    };
  }

  for (const [exerciseId, statistics] of Object.entries(old.types)) {
    general.exercises[exerciseId] = {
      answerCount: statistics.n,
      correctCount: statistics.ok,
      totalMilliseconds: statistics.ms,
      followUpCount: statistics.liftN,
      followUpSurprise: statistics.lift,
    };
  }

  const activeOldProfile = old.profiles?.find(profile => profile.id === old.active);
  const ownOldProfiles = old.profiles?.filter(profile => profile.id.startsWith('p') && !isBuiltInProfile(profile.id)) ?? [];

  general.settings.study.levels = activeOldProfile?.levels ?? general.settings.study.levels;
  general.traps = old.traps;
  general.confusions = old.confused;
  general.notes = old.tips;

  for (const profile of ownOldProfiles) {
    general.profiles.push(createProfile({
      id: profile.id,
      name: profile.name,
      questionCount: profile.length,
      categoryShares: profile.mix,
      recallShare: profile.recall,
    }));
  }

  const reviews = old.log.map(([reviewedAt, symbol, skill, exerciseId, score]): ReviewRecord => {
    return { reviewedAt, symbol, skill, exerciseId, score };
  });

  return { app: APP_NAME, version: DATA_VERSION, exportedAt: new Date().toISOString(), characters, words: [], general, reviews };
}

/** A character counts as learned after a correct answer in this many different skills. */
export const SKILLS_TO_BE_LEARNED = 3;
