import { createContext, use, useCallback, useMemo, useSyncExternalStore } from 'react';
import type { ContentLibrary } from '../content/ContentLibrary.ts';
import type { Learner } from '../core/Learner.ts';
import type { Speech } from '../services/speech.ts';

export interface AppServices {
  library: ContentLibrary;
  learner: Learner;
  speech: Speech;
  openCharacter: (symbol: string) => void;
}

export const AppContext = createContext<AppServices | null>(null);

export function useApp(): AppServices {
  const services = use(AppContext);

  if (!services) {
    throw new Error('useApp needs an AppContext around it.');
  }

  return services;
}

/** The learner, with a new render after every change to progress or settings. */
export function useLearner(): Learner {
  const { learner } = useApp();
  useSyncExternalStore(learner.subscribe, learner.getChangeCount);

  return learner;
}

export interface Voice {
  isAvailable: boolean;
  /** Speaks with the learner's speed, voice and number of repetitions. */
  say: (text: string) => void;
  /** Once and slowly, to catch every sound. */
  saySlowly: (text: string) => void;
  stop: () => void;
}

export function useVoice(): Voice {
  const { speech, learner } = useApp();
  const isAvailable = useSyncExternalStore(
    useCallback(listener => speech.subscribe(listener), [speech]),
    () => speech.isAvailable,
  );

  return useMemo(() => ({
    isAvailable,
    say: text => speech.speak(text, learner.settings.sound),
    saySlowly: text => {
      const { voiceName, speed } = learner.settings.sound;
      speech.speak(text, { voiceName, speed: speed * 0.6, repetitions: 1 });
    },
    stop: () => speech.stop(),
  }), [speech, learner, isAvailable]);
}
