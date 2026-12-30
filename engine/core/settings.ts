import type { KanaGroup, KanjiLevel, Script } from '../content/types.ts';
import type { ReviewPolicy } from './memory.ts';

export type Palette = 'blue' | 'red' | 'persimmon' | 'matcha' | 'sakura' | 'yuzu' | 'azuki' | 'indigo' | 'purple';
export type ColorMode = 'device' | 'light' | 'dark';

export interface StudySettings extends ReviewPolicy {
  script: Script;
  /** New and explicitly restarted courses follow both alphabets. Older settings stay manual. */
  followsKanaCourse?: boolean;
  levels: KanjiLevel[];
  kanaGroups: KanaGroup[];
  newPerDay: number;
  /** Questions per day after which Learn suggests stopping. */
  questionsPerDay: number;
  /** After a miss, how many other questions come before it is asked again. 0 means not in this session. */
  questionsBeforeRetry: number;
}

export interface AppearanceSettings {
  colorMode: ColorMode;
  palette: Palette;
  characterFont: 'textbook' | 'gothic';
  characterSize: 'small' | 'medium' | 'large';
  layout: 'comfortable' | 'compact';
  usesAnimations: boolean;
}

export interface SoundSettings {
  playsAutomatically: boolean;
  speed: number;
  repetitions: number;
  /** A recorded voice ("female", "male"; see RECORDED_VOICES) or the name of a device voice. */
  voiceName: string;
  playsEffects: boolean;
}

export interface CardSettings {
  showsMeaning: boolean;
  showsReadings: boolean;
  showsRomaji: boolean;
  readingOrder: 'on-first' | 'kun-first';
}

export interface DrawingSettings {
  showsGrid: boolean;
  /** Shows the next stroke after two misses. */
  helpsWithOrder: boolean;
  /** Marks where the next stroke starts and which way it goes, while tracing. */
  showsDirection: boolean;
  judging: 'adaptive' | 'each-stroke' | 'when-finished';
  strictness: 'relaxed' | 'normal' | 'strict';
  canvasSize: 'small' | 'medium' | 'large';
  clearsAutomatically: boolean;
}

/** How the learner feels about single exercises. Shapes automatic sessions, never explicit choices. */
export interface ExerciseSettings {
  liked: string[];
  disliked: string[];
  /** "less": disliked exercises come up less often. "exclude": not at all, unless always included. */
  dislikedHandling: 'less' | 'exclude';
  /** Liked exercises come up more often. */
  favorsLiked: boolean;
}

export interface Settings {
  study: StudySettings;
  exercises: ExerciseSettings;
  appearance: AppearanceSettings;
  sound: SoundSettings;
  card: CardSettings;
  drawing: DrawingSettings;
}

/** Start at the first enabled hiragana row, without changing the learner's filters or limits. */
export function startKanaCourse(study: StudySettings): StudySettings {
  return { ...study, script: 'hiragana', followsKanaCourse: true };
}

export const DEFAULT_SETTINGS: Settings = {
  study: {
    script: 'kanji',
    levels: [5],
    kanaGroups: ['basic'],
    newPerDay: 10,
    questionsPerDay: 200,
    desiredRetention: 0.9,
    relearningMinutes: 0,
    longestIntervalDays: 365,
    questionsBeforeRetry: 3,
  },
  exercises: {
    liked: [],
    disliked: [],
    dislikedHandling: 'less',
    favorsLiked: true,
  },
  appearance: {
    colorMode: 'device',
    palette: 'blue',
    characterFont: 'textbook',
    characterSize: 'medium',
    layout: 'comfortable',
    usesAnimations: true,
  },
  sound: {
    playsAutomatically: true,
    speed: 1,
    repetitions: 1,
    voiceName: 'female',
    playsEffects: false,
  },
  card: {
    showsMeaning: true,
    showsReadings: true,
    showsRomaji: false,
    readingOrder: 'on-first',
  },
  drawing: {
    showsGrid: true,
    helpsWithOrder: true,
    showsDirection: true,
    judging: 'adaptive',
    strictness: 'normal',
    canvasSize: 'medium',
    clearsAutomatically: false,
  },
};

/**
 * Fills in anything a file from an earlier version does not have yet. Earlier versions saved an empty
 * voice name for "the natural voice", which is now the female one.
 */
export function completeSettings(saved: Partial<Settings> | undefined): Settings {
  const sound = { ...DEFAULT_SETTINGS.sound, ...saved?.sound };
  const savedTheEarlierNaturalVoice = sound.voiceName === '';

  return {
    study: { ...DEFAULT_SETTINGS.study, ...saved?.study },
    exercises: { ...DEFAULT_SETTINGS.exercises, ...saved?.exercises },
    appearance: { ...DEFAULT_SETTINGS.appearance, ...saved?.appearance },
    sound: savedTheEarlierNaturalVoice ? { ...sound, voiceName: DEFAULT_SETTINGS.sound.voiceName } : sound,
    card: { ...DEFAULT_SETTINGS.card, ...saved?.card },
    drawing: { ...DEFAULT_SETTINGS.drawing, ...saved?.drawing },
  };
}
