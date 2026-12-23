/** Storage for the native apps: collects changes instead of saving them, so the app can save them itself. */
import type { LearnerStorage } from '../core/Learner.ts';
import type { CharacterProgress, ExportFile, GeneralData, LearnerData, ReviewRecord } from '../core/learnerData.ts';
import type { StorageChange } from './protocol.ts';

export class RecordingStorage implements LearnerStorage {
  private readonly readSavedReviews: () => ReviewRecord[];
  private changes: StorageChange[] = [];
  /** Reviews added since the app last read them all, so that statistics include this session. */
  private unsavedReviewCount = 0;

  constructor(readSavedReviews: () => ReviewRecord[]) {
    this.readSavedReviews = readSavedReviews;
  }

  /** The changes since the last call, merged where a later change makes an earlier one pointless. */
  takeChanges(): StorageChange[] {
    const changes = mergeChanges(this.changes);
    this.changes = [];
    this.unsavedReviewCount = 0;

    return changes;
  }

  load(): Promise<LearnerData> {
    throw new Error('The app passes saved progress to the engine when it opens it.');
  }

  saveCharacter(progress: CharacterProgress): void {
    this.changes.push({ kind: 'save-character', progress: structuredCopy(progress) });
  }

  deleteCharacter(symbol: string): void {
    this.changes.push({ kind: 'delete-character', symbol });
  }

  saveGeneralData(general: GeneralData): void {
    this.changes.push({ kind: 'save-general', general });
  }

  addReviews(reviews: ReviewRecord[]): void {
    if (reviews.length === 0) {
      return;
    }

    this.changes.push({ kind: 'add-reviews', reviews });
    this.unsavedReviewCount += reviews.length;
  }

  /** Saved reviews and the ones this request added, which the app has not saved yet. */
  loadReviews(): Promise<ReviewRecord[]> {
    return Promise.resolve(this.loadReviewsNow());
  }

  loadReviewsNow(): ReviewRecord[] {
    const savedReviews = this.readSavedReviews();
    const pendingReviews = this.listPendingReviews();

    return [...savedReviews, ...pendingReviews];
  }

  private listPendingReviews(): ReviewRecord[] {
    if (this.unsavedReviewCount === 0) {
      return [];
    }

    return this.changes.flatMap(change => change.kind === 'add-reviews' ? change.reviews : []);
  }

  replaceEverything(file: ExportFile): Promise<void> {
    this.changes.push({ kind: 'replace-everything', file });

    return Promise.resolve();
  }
}

/** Progress objects are changed in place later on, so the recorded change keeps its own copy. */
function structuredCopy<Value>(value: Value): Value {
  return JSON.parse(JSON.stringify(value)) as Value;
}

/**
 * Keeps only what matters: the last general data, the last state of each character, and every
 * review. Everything before a replacement of all progress is dropped.
 */
export function mergeChanges(changes: StorageChange[]): StorageChange[] {
  const lastReplacementIndex = changes.findLastIndex(change => change.kind === 'replace-everything');
  const relevantChanges = lastReplacementIndex >= 0 ? changes.slice(lastReplacementIndex) : changes;

  const lastGeneralIndex = relevantChanges.findLastIndex(change => change.kind === 'save-general');
  const lastIndexBySymbol = new Map<string, number>();

  relevantChanges.forEach((change, index) => {
    const symbol = getChangedSymbol(change);

    if (symbol !== null) {
      lastIndexBySymbol.set(symbol, index);
    }
  });

  const mergedChanges = relevantChanges.filter((change, index) => {
    if (change.kind === 'save-general') {
      return index === lastGeneralIndex;
    }

    const symbol = getChangedSymbol(change);

    if (symbol !== null) {
      return lastIndexBySymbol.get(symbol) === index;
    }

    return true;
  });

  return mergedChanges;
}

function getChangedSymbol(change: StorageChange): string | null {
  if (change.kind === 'save-character') {
    return change.progress.symbol;
  }

  if (change.kind === 'delete-character') {
    return change.symbol;
  }

  return null;
}
