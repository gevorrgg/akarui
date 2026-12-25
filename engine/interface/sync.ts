/**
 * Synchronisation between devices without an account or a server. Each device writes its progress
 * to a shared folder (iCloud Drive, OneDrive, Dropbox, Syncthing, a network drive) and merges in the
 * files of the others.
 *
 * The merge is designed to be safe whatever order devices sync in:
 *   - merging the same file twice changes nothing (idempotent)
 *   - two devices that merge each other's files end with the same progress
 *   - an interrupted sync loses nothing, because the local data is only replaced by a complete merge
 *
 * How conflicts are resolved:
 *   memories          per character and skill, the one reviewed last wins; it already contains the earlier history
 *   words             the reading reviewed last wins, like a memory; the days it was read right keep the higher count
 *   repeat marks      per character, the choice made last wins
 *   review history    the union of both, without duplicates
 *   daily activity    the higher count per day and field: never inflated by syncing again, but two devices used
 *                     on the same day count as the busier one
 *   notes, readings, session types   this device wins; the others fill in what is missing here
 *   settings          stay per device: a phone and a desktop may well want different ones
 *
 * Known limitation: forgetting a character on one device does not remove it from the others; the next
 * merge brings it back. spec/SYNC.md describes the file format.
 */
import type { CharacterProgress, DayActivity, ExerciseStatistics, ExportFile, GeneralData, RepeatMark, ReviewRecord, WordProgress } from '../core/learnerData.ts';
import type { Memory } from '../core/memory.ts';
import type { Skill } from '../core/skills.ts';

export interface MergeResult {
  file: ExportFile;
  hasChanges: boolean;
  addedReviewCount: number;
  updatedCharacterCount: number;
}

function getReviewKey(review: ReviewRecord): string {
  return `${review.reviewedAt}|${review.symbol}|${review.skill}|${review.exerciseId}`;
}

/** Plain character order, not the locale's: every device must sort the same way. */
function compareText(first: string, second: string): number {
  if (first === second) {
    return 0;
  }

  return first < second ? -1 : 1;
}

function compareReviews(first: ReviewRecord, second: ReviewRecord): number {
  const timeDifference = first.reviewedAt - second.reviewedAt;

  if (timeDifference !== 0) {
    return timeDifference;
  }

  return compareText(getReviewKey(first), getReviewKey(second));
}

/** The memory reviewed last; with equal times the one with more reviews; then the local one. */
function chooseMemory(local: Memory | undefined, other: Memory | undefined): Memory | undefined {
  if (!local || !other) {
    return local ?? other;
  }

  if (other.lastReviewedAt !== local.lastReviewedAt) {
    return other.lastReviewedAt > local.lastReviewedAt ? other : local;
  }

  return other.reviewCount > local.reviewCount ? other : local;
}

function chooseEarliest(first: number | null, second: number | null): number | null {
  if (first === null || second === null) {
    return first ?? second;
  }

  return Math.min(first, second);
}

function mergeCharacter(local: CharacterProgress, other: CharacterProgress): CharacterProgress {
  const skills = new Set([...Object.keys(local.memories), ...Object.keys(other.memories)] as Skill[]);
  const memories: CharacterProgress['memories'] = {};

  for (const skill of [...skills].sort()) {
    memories[skill] = chooseMemory(local.memories[skill], other.memories[skill]);
  }

  return {
    symbol: local.symbol,
    introducedAt: Math.min(local.introducedAt, other.introducedAt),
    learnedAt: chooseEarliest(local.learnedAt, other.learnedAt),
    memories,
  };
}

function mergeCharacters(local: CharacterProgress[], others: CharacterProgress[]): CharacterProgress[] {
  const merged = new Map(local.map(progress => [progress.symbol, progress]));

  for (const other of others) {
    const existing = merged.get(other.symbol) ?? other;
    merged.set(other.symbol, mergeCharacter(existing, other));
  }

  return [...merged.values()].sort((first, second) => compareText(first.symbol, second.symbol));
}

function mergeWord(local: WordProgress, other: WordProgress): WordProgress {
  return {
    text: local.text,
    shownAt: Math.min(local.shownAt, other.shownAt),
    reading: chooseMemory(local.reading ?? undefined, other.reading ?? undefined) ?? null,
    meaning: chooseMemory(local.meaning ?? undefined, other.meaning ?? undefined) ?? null,
    rightAnswerCount: Math.max(local.rightAnswerCount, other.rightAnswerCount),
    unaidedDayCount: Math.max(local.unaidedDayCount, other.unaidedDayCount),
    lastUnaidedDay: local.lastUnaidedDay > other.lastUnaidedDay ? local.lastUnaidedDay : other.lastUnaidedDay,
  };
}

function mergeWords(local: WordProgress[], others: WordProgress[]): WordProgress[] {
  const merged = new Map(local.map(progress => [progress.text, progress]));

  for (const other of others) {
    const existing = merged.get(other.text) ?? other;
    merged.set(other.text, mergeWord(existing, other));
  }

  return [...merged.values()].sort((first, second) => compareText(first.text, second.text));
}

/** The choice made last; two made at the same moment keep the mark, whichever device merges. */
function mergeRepeatMarks(local: Record<string, RepeatMark>, other: Record<string, RepeatMark>): Record<string, RepeatMark> {
  const merged = { ...local };

  for (const [symbol, mark] of Object.entries(other)) {
    const existing = merged[symbol];
    const isNewer = !existing || mark.changedAt > existing.changedAt;
    const winsTie = existing?.changedAt === mark.changedAt && mark.isMarked;

    if (isNewer || winsTie) {
      merged[symbol] = mark;
    }
  }

  return merged;
}

function mergeReviews(local: ReviewRecord[], others: ReviewRecord[]): ReviewRecord[] {
  const reviewsByKey = new Map<string, ReviewRecord>();

  for (const review of [...local, ...others]) {
    const key = getReviewKey(review);

    if (!reviewsByKey.has(key)) {
      reviewsByKey.set(key, review);
    }
  }

  const reviews = [...reviewsByKey.values()];

  return reviews.sort(compareReviews);
}

/** Combines two records of numbers field by field, keeping the higher value. */
function keepHigherValues<Values extends object>(local: Values, other: Values): Values {
  const merged = { ...local } as Record<string, number>;

  for (const [field, value] of Object.entries(other as Record<string, number>)) {
    merged[field] = Math.max(merged[field] ?? 0, value);
  }

  return merged as Values;
}

function mergeRecords<Values extends object>(local: Record<string, Values>, other: Record<string, Values>): Record<string, Values> {
  const merged = { ...local };

  for (const [key, values] of Object.entries(other)) {
    const existing = merged[key];
    merged[key] = existing ? keepHigherValues(existing, values) : values;
  }

  return merged;
}

/** The other values only fill in what this device does not have. */
function fillIn<Value>(local: Record<string, Value>, other: Record<string, Value>): Record<string, Value> {
  return { ...other, ...local };
}

function mergeGeneral(local: GeneralData, other: GeneralData): GeneralData {
  const localProfileIds = new Set(local.profiles.map(profile => profile.id));
  const missingProfiles = other.profiles.filter(profile => !localProfileIds.has(profile.id));

  return {
    ...local,
    days: mergeRecords<DayActivity>(local.days, other.days),
    exercises: mergeRecords<ExerciseStatistics>(local.exercises, other.exercises),
    traps: keepHigherValues(local.traps, other.traps),
    confusions: mergeRecords(local.confusions, other.confusions),
    notes: fillIn(local.notes, other.notes),
    preferredReadings: fillIn(local.preferredReadings, other.preferredReadings),
    profiles: [...local.profiles, ...missingProfiles],
    repeatMarks: mergeRepeatMarks(local.repeatMarks, other.repeatMarks),
    decks: [...local.decks, ...other.decks.filter(deck => !local.decks.some(({ id }) => id === deck.id))],
  };
}

/** JSON with the keys of every object in order, so that equal content always reads the same. */
function toCanonicalJson(value: unknown): string {
  return JSON.stringify(value, (_key, nestedValue: unknown) => {
    const isPlainObject = nestedValue !== null && typeof nestedValue === 'object' && !Array.isArray(nestedValue);

    if (!isPlainObject) {
      return nestedValue;
    }

    const sortedEntries = Object.entries(nestedValue).sort(([first], [second]) => compareText(first, second));

    return Object.fromEntries(sortedEntries);
  });
}

function describeContent(file: ExportFile): string {
  return toCanonicalJson([file.characters, file.words, file.general, file.reviews]);
}

export function mergeProgressFiles(local: ExportFile, others: ExportFile[], now: number): MergeResult {
  let characters = local.characters;
  let words = local.words;
  let general = local.general;
  let reviews = local.reviews;

  for (const other of others) {
    characters = mergeCharacters(characters, other.characters);
    words = mergeWords(words, other.words);
    general = mergeGeneral(general, other.general);
    reviews = mergeReviews(reviews, other.reviews);
  }

  const file: ExportFile = { ...local, exportedAt: new Date(now).toISOString(), characters, words, general, reviews };
  const localCharactersBySymbol = new Map(local.characters.map(progress => [progress.symbol, toCanonicalJson(progress)]));

  const updatedCharacters = characters.filter(progress => {
    const localVersion = localCharactersBySymbol.get(progress.symbol);

    return localVersion !== toCanonicalJson(progress);
  });

  const sortedLocal: ExportFile = {
    ...local,
    characters: mergeCharacters(local.characters, []),
    words: mergeWords(local.words, []),
    reviews: mergeReviews(local.reviews, []),
  };
  const hasChanges = describeContent(sortedLocal) !== describeContent(file);

  return {
    file,
    hasChanges,
    addedReviewCount: reviews.length - local.reviews.length,
    updatedCharacterCount: updatedCharacters.length,
  };
}
