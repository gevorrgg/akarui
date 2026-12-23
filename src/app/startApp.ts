import { ContentLibrary } from '../content/ContentLibrary.ts';
import { Learner } from '../core/Learner.ts';
import { IndexedDbStorage, requestLastingStorage } from '../services/learnerStorage.ts';
import { BrowserSpeech, type Speech } from '../services/speech.ts';

export interface StartedApp {
  library: ContentLibrary;
  learner: Learner;
  speech: Speech;
}

async function fetchContent(fileName: string): Promise<unknown> {
  const response = await fetch(`./content/${fileName}`);

  if (!response.ok) {
    throw new Error(`${fileName} could not be loaded (${response.status}).`);
  }

  return response.json();
}

export async function startApp(onSaveFailed: () => void): Promise<StartedApp> {
  const library = new ContentLibrary(fetchContent);
  const storage = await IndexedDbStorage.open(error => {
    console.error('Progress could not be saved', error);
    onSaveFailed();
  });
  const [data] = await Promise.all([storage.load(), library.loadBasics()]);
  const learner = new Learner(storage, data);

  // Not needed for the first screen, but it makes the first session start at once.
  library.loadLevels(learner.settings.study.levels).catch(() => undefined);
  requestLastingStorage().catch(() => undefined);

  return { library, learner, speech: new BrowserSpeech() };
}
