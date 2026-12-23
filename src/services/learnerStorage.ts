/** Keeps learning progress in IndexedDB, on this device only. */
import {
  completeGeneralData, createGeneralData, isVersionOneData, upgradeFromVersionOne,
  type CharacterProgress, type ExportFile, type GeneralData, type LearnerData, type ReviewRecord,
} from '../core/learnerData.ts';
import type { LearnerStorage } from '../core/Learner.ts';

/**
 * The database keeps the name the app had when it was first published as Fude, so that progress
 * saved by those versions is still found. Learners never see it.
 */
const DATABASE_NAME = 'fude';
/** Raise this and extend upgradeDatabase when the stores change. */
const DATABASE_VERSION = 1;
const GENERAL_KEY = 'general';
const VERSION_ONE_KEY = 'kanji-trainer.v1';

const STORES = { characters: 'characters', general: 'general', reviews: 'reviews' } as const;
type StoreName = keyof typeof STORES;

function upgradeDatabase(database: IDBDatabase, oldVersion: number): void {
  if (oldVersion < 1) {
    database.createObjectStore(STORES.characters, { keyPath: 'symbol' });
    database.createObjectStore(STORES.general);
    database.createObjectStore(STORES.reviews, { autoIncrement: true });
  }
}

function openDatabase(): Promise<IDBDatabase> {
  return new Promise((resolve, reject) => {
    const request = indexedDB.open(DATABASE_NAME, DATABASE_VERSION);
    request.onupgradeneeded = event => upgradeDatabase(request.result, event.oldVersion);
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error);
  });
}

function waitForResult<Result>(request: IDBRequest<Result>): Promise<Result> {
  return new Promise((resolve, reject) => {
    request.onsuccess = () => resolve(request.result);
    request.onerror = () => reject(request.error);
  });
}

function waitForTransaction(transaction: IDBTransaction): Promise<void> {
  return new Promise((resolve, reject) => {
    transaction.oncomplete = () => resolve();
    transaction.onerror = () => reject(transaction.error);
    transaction.onabort = () => reject(transaction.error);
  });
}

export class IndexedDbStorage implements LearnerStorage {
  private readonly database: IDBDatabase;
  private readonly onSaveFailed: (error: unknown) => void;

  private constructor(database: IDBDatabase, onSaveFailed: (error: unknown) => void) {
    this.database = database;
    this.onSaveFailed = onSaveFailed;
  }

  static async open(onSaveFailed: (error: unknown) => void): Promise<IndexedDbStorage> {
    const database = await openDatabase();
    // Lets a newer version of the app in another tab upgrade the database.
    database.onversionchange = () => database.close();

    return new IndexedDbStorage(database, onSaveFailed);
  }

  private read(storeName: StoreName): IDBObjectStore {
    return this.database.transaction(storeName, 'readonly').objectStore(storeName);
  }

  private write(storeName: StoreName, change: (store: IDBObjectStore) => void): void {
    try {
      const transaction = this.database.transaction(storeName, 'readwrite');
      change(transaction.objectStore(storeName));
      waitForTransaction(transaction).catch(this.onSaveFailed);
    } catch (error) {
      this.onSaveFailed(error);
    }
  }

  async load(): Promise<LearnerData> {
    const general = await waitForResult<GeneralData | undefined>(this.read('general').get(GENERAL_KEY));

    if (!general) {
      return this.createFirstData();
    }

    const characters = await waitForResult<CharacterProgress[]>(this.read('characters').getAll());

    return {
      characters: new Map(characters.map(progress => [progress.symbol, progress])),
      general: completeGeneralData(general),
    };
  }

  /** Starts with the progress from the first version of the app, if there is any. */
  private async createFirstData(): Promise<LearnerData> {
    const oldFile = readVersionOneProgress();

    if (!oldFile) {
      return { characters: new Map(), general: createGeneralData() };
    }

    await this.replaceEverything(oldFile);

    return {
      characters: new Map(oldFile.characters.map(progress => [progress.symbol, progress])),
      general: oldFile.general,
    };
  }

  saveCharacter(progress: CharacterProgress): void {
    this.write('characters', store => store.put(progress));
  }

  deleteCharacter(symbol: string): void {
    this.write('characters', store => store.delete(symbol));
  }

  saveGeneralData(general: GeneralData): void {
    this.write('general', store => store.put(general, GENERAL_KEY));
  }

  addReviews(reviews: ReviewRecord[]): void {
    this.write('reviews', store => reviews.forEach(review => store.add(review)));
  }

  loadReviews(): Promise<ReviewRecord[]> {
    return waitForResult<ReviewRecord[]>(this.read('reviews').getAll());
  }

  /** One transaction: either the whole file is taken over or nothing changes. */
  async replaceEverything(file: ExportFile): Promise<void> {
    const transaction = this.database.transaction(Object.values(STORES), 'readwrite');
    const characters = transaction.objectStore(STORES.characters);
    const general = transaction.objectStore(STORES.general);
    const reviews = transaction.objectStore(STORES.reviews);

    characters.clear();
    reviews.clear();
    file.characters.forEach(progress => characters.put(progress));
    file.reviews.forEach(review => reviews.add(review));
    general.put(file.general, GENERAL_KEY);

    await waitForTransaction(transaction);
  }
}

function readVersionOneProgress(): ExportFile | null {
  try {
    const saved: unknown = JSON.parse(localStorage.getItem(VERSION_ONE_KEY) ?? 'null');

    return isVersionOneData(saved) ? upgradeFromVersionOne(saved) : null;
  } catch {
    return null;
  }
}

/** Asks the browser not to clear progress when the device runs low on space. */
export async function requestLastingStorage(): Promise<void> {
  const isAlreadyLasting = await navigator.storage?.persisted?.();

  if (!isAlreadyLasting) {
    await navigator.storage?.persist?.();
  }
}
