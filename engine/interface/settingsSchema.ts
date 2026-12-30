/**
 * A description of every setting: what it is called, what it does and which values it takes.
 * The native apps draw their settings screens from it with their own controls, so no setting can be
 * missing or labelled differently on one platform. Every entry changes real behaviour. Each
 * section's scope says where the apps show it: "application" in Settings, "learning" on the
 * Exercises page beside the session types (see spec/ENGINE-PROTOCOL.md).
 */
import { ALL_LEVELS, getLevelName } from '../content/ContentLibrary.ts';
import { DEFAULT_SETTINGS, type Settings } from '../core/settings.ts';

export type SettingGroup = keyof Settings;

export interface Choice {
  value: string | number;
  label: string;
}

interface SliderRange {
  minimum: number;
  maximum: number;
  step: number;
  format: 'count' | 'percent' | 'speed';
}

export type SettingControl =
  | { type: 'toggle' }
  | { type: 'choice'; choices: Choice[] }
  | { type: 'multiple-choice'; choices: Choice[]; atLeastOne: boolean }
  | (SliderRange & { type: 'slider'; recommended: number })
  /**
   * The natural voices recorded for Akarui come first, as choices; the app adds the Japanese voices of
   * the device after them. A recorded voice's value names its files in the speech pack:
   * akarui-speech-<value>.caf and akarui-speech-<value>-index.json. When the chosen voice is missing
   * (a build without the pack, or a device voice since removed), the app uses the first recorded voice
   * it has, or else the device's best Japanese voice.
   */
  | { type: 'voice'; choices: Choice[] }
  /** Colour themes, drawn as swatches. */
  | { type: 'palette'; choices: Choice[] };

export interface SettingDescription {
  group: SettingGroup;
  key: string;
  title: string;
  description: string;
  control: SettingControl;
}

/**
 * Where a section belongs. Application settings (how the app looks and sounds) go in the app's
 * settings; learning settings shape every study session and go with the exercises, so that each
 * platform separates them the same way.
 */
export type SettingsScope = 'application' | 'learning';

export interface SettingsSection {
  id: string;
  title: string;
  scope: SettingsScope;
  /** Shown above the settings of the section, or empty. */
  explanation: string;
  settings: SettingDescription[];
}

const SIZES: Choice[] = [
  { value: 'small', label: 'Small' },
  { value: 'medium', label: 'Medium' },
  { value: 'large', label: 'Large' },
];

function setting(group: SettingGroup, key: string, title: string, control: SettingControl, description = ''): SettingDescription {
  return { group, key, title, description, control };
}

/** The recommendation always uses the original setting, in the same units as the slider. */
function slider<Group extends SettingGroup>(
  group: Group, key: keyof Settings[Group] & string, title: string, range: SliderRange, description = '',
): SettingDescription {
  const recommended = DEFAULT_SETTINGS[group][key];

  if (typeof recommended !== 'number') {
    throw new Error(`A slider needs a numeric default for ${group}.${key}.`);
  }

  return setting(group, key, title, { type: 'slider', ...range, recommended }, description);
}

const TOGGLE: SettingControl = { type: 'toggle' };

/** The voices of the speech pack (npm run speech), the default first. */
export const RECORDED_VOICES: Choice[] = [
  { value: 'female', label: 'Natural, female' },
  { value: 'male', label: 'Natural, male' },
];

export function describeSettings(): SettingsSection[] {
  const levelChoices = ALL_LEVELS.map(level => ({ value: level, label: getLevelName(level) }));

  return [
    {
      id: 'study',
      title: 'Study',
      scope: 'learning',
      explanation: '',
      settings: [
        setting('study', 'levels', 'Kanji levels', { type: 'multiple-choice', choices: levelChoices, atLeastOne: true }, 'JLPT N5 is the easiest'),
        setting('study', 'kanaGroups', 'Kana groups', {
          type: 'multiple-choice',
          atLeastOne: true,
          choices: [{ value: 'basic', label: 'Basic あ' }, { value: 'voiced', label: 'Voiced が ぱ' }, { value: 'combined', label: 'Combined きゃ' }],
        }, 'Choose rows for regular sessions. Lessons group related rows and let you start any family.'),
        slider('study', 'newPerDay', 'New characters a day', { minimum: 0, maximum: 50, step: 1, format: 'count' },
          'Your planned amount. Continue Learning can add more after practice. Set to zero to pause introductions.'),
        slider('study', 'questionsPerDay', 'Questions a day', { minimum: 20, maximum: 500, step: 10, format: 'count' },
          'A daily goal. You can keep learning after reaching it.'),
      ],
    },
    {
      id: 'appearance',
      title: 'Appearance',
      scope: 'application',
      explanation: '',
      settings: [
        setting('appearance', 'palette', 'Colours', {
          type: 'palette',
          choices: [
            { value: 'blue', label: 'Blue' }, { value: 'indigo', label: 'Indigo' },
            { value: 'purple', label: 'Purple' }, { value: 'sakura', label: 'Sakura' },
            { value: 'azuki', label: 'Azuki' }, { value: 'red', label: 'Red' },
            { value: 'persimmon', label: 'Persimmon' }, { value: 'matcha', label: 'Matcha' },
          ],
        }),
        setting('appearance', 'colorMode', 'Theme', {
          type: 'choice',
          choices: [{ value: 'device', label: 'Like my device' }, { value: 'light', label: 'Light' }, { value: 'dark', label: 'Dark' }],
        }),
        setting('appearance', 'characterFont', 'Japanese typeface', {
          type: 'choice',
          choices: [{ value: 'textbook', label: 'Textbook, as written' }, { value: 'gothic', label: 'Gothic, as printed' }],
        }),
        setting('appearance', 'characterSize', 'Character size', { type: 'choice', choices: SIZES }),
        setting('appearance', 'layout', 'Spacing', {
          type: 'choice',
          choices: [{ value: 'comfortable', label: 'Comfortable' }, { value: 'compact', label: 'Compact' }],
        }),
        setting('appearance', 'usesAnimations', 'Animations', TOGGLE),
      ],
    },
    {
      id: 'sound',
      title: 'Sound',
      scope: 'application',
      explanation: '',
      settings: [
        setting('sound', 'playsAutomatically', 'Play automatically', TOGGLE, 'Says the most important reading when a card appears'),
        slider('sound', 'speed', 'Speed', { minimum: 0.5, maximum: 1.3, step: 0.1, format: 'speed' }),
        slider('sound', 'repetitions', 'Repetitions', { minimum: 1, maximum: 4, step: 1, format: 'count' }),
        setting('sound', 'voiceName', 'Voice', { type: 'voice', choices: RECORDED_VOICES }),
        setting('sound', 'playsEffects', 'Sound effects', TOGGLE, 'A soft tone after each answer'),
      ],
    },
    {
      id: 'card',
      title: 'Card',
      scope: 'learning',
      explanation: '',
      settings: [
        setting('card', 'showsMeaning', 'Show the meaning', TOGGLE, 'When off, tap the card to see it'),
        setting('card', 'showsReadings', 'Show the readings', TOGGLE),
        setting('card', 'showsRomaji', 'Show romaji', TOGGLE),
        setting('card', 'readingOrder', 'First reading', {
          type: 'choice',
          choices: [{ value: 'on-first', label: 'On’yomi' }, { value: 'kun-first', label: 'Kun’yomi' }],
        }),
      ],
    },
    {
      id: 'drawing',
      title: 'Writing',
      scope: 'learning',
      explanation: 'Each stroke is compared with the model for position, direction and order. This checks how you write; it is not handwriting recognition and not a judgement of beauty.',
      settings: [
        setting('drawing', 'judging', 'Check my strokes', {
          type: 'choice',
          choices: [{ value: 'adaptive', label: 'Freer as I improve' }, { value: 'each-stroke', label: 'One by one' }, { value: 'when-finished', label: 'When I finish' }],
        }),
        setting('drawing', 'strictness', 'Strictness', {
          type: 'choice',
          choices: [{ value: 'relaxed', label: 'Relaxed' }, { value: 'normal', label: 'Normal' }, { value: 'strict', label: 'Strict' }],
        }),
        setting('drawing', 'helpsWithOrder', 'Help with stroke order', TOGGLE, 'Shows the next stroke after two misses'),
        setting('drawing', 'showsDirection', 'Show stroke direction', TOGGLE, 'Marks where to start while tracing'),
        setting('drawing', 'showsGrid', 'Grid', TOGGLE),
        setting('drawing', 'clearsAutomatically', 'Clear automatically', TOGGLE, 'After each finished character in free practice'),
        setting('drawing', 'canvasSize', 'Size of the drawing area', { type: 'choice', choices: SIZES }),
      ],
    },
    {
      id: 'reviews',
      title: 'Reviews',
      scope: 'learning',
      explanation: 'The FSRS memory model estimates when you are about to forget each skill of each character and brings it back just before.',
      settings: [
        slider('study', 'desiredRetention', 'Remember at least', { minimum: 0.75, maximum: 0.97, step: 0.01, format: 'percent' }, 'Higher means more reviews'),
        setting('study', 'longestIntervalDays', 'Longest interval', {
          type: 'choice',
          choices: [{ value: 30, label: '1 month' }, { value: 90, label: '3 months' }, { value: 180, label: '6 months' }, { value: 365, label: '1 year' }, { value: 3650, label: '10 years' }],
        }),
        setting('study', 'relearningMinutes', 'Missed ones are due again', {
          type: 'choice',
          choices: [{ value: 0, label: 'At once' }, { value: 10, label: 'After 10 minutes' }, { value: 60, label: 'After an hour' }, { value: 1440, label: 'After a day' }],
        }),
        setting('study', 'questionsBeforeRetry', 'Ask missed ones again', {
          type: 'choice',
          choices: [{ value: 2, label: 'After 2 questions' }, { value: 3, label: 'After 3 questions' }, { value: 6, label: 'After 6 questions' }, { value: 10, label: 'After 10 questions' }, { value: 0, label: 'Not in this session' }],
        }),
      ],
    },
  ];
}

/**
 * Settings that have their own control elsewhere, not a row in the settings screens: the script is
 * switched by Kanji · Hiragana · Katakana on the Learn page (the `home` command lists its choices).
 * They are still checked like every other setting when an app changes them.
 */
function describeSettingsChangedElsewhere(): SettingDescription[] {
  return [
    setting('study', 'script', 'Script', {
      type: 'choice',
      choices: [{ value: 'kanji', label: 'Kanji' }, { value: 'hiragana', label: 'Hiragana' }, { value: 'katakana', label: 'Katakana' }],
    }),
  ];
}

function allControls(): SettingDescription[] {
  return [...describeSettings().flatMap(section => section.settings), ...describeSettingsChangedElsewhere()];
}

/** Check all saved controls once, using the same rules as an individual settings change. */
export function validateSavedSettings(settings: Settings): string | null {
  const { followsKanaCourse } = settings.study;
  if (followsKanaCourse !== undefined && typeof followsKanaCourse !== 'boolean') {
    return 'The automatic kana course must be on or off.';
  }

  for (const description of allControls()) {
    const value = Reflect.get(settings[description.group], description.key);
    // Retired colours still belong to saved profiles and incoming backups, not the picker.
    if (description.control.type === 'palette' && value === 'yuzu') continue;
    const problem = validateValue(description, value);

    if (problem) {
      return problem;
    }
  }

  return null;
}

/** Rejects values that the description does not allow, so a bug in an app cannot corrupt settings. */
export function validateSettingChange(group: SettingGroup, key: string, value: unknown): string | null {
  const description = allControls().find(candidate => candidate.group === group && candidate.key === key);

  if (!description) {
    return `There is no setting "${group}.${key}".`;
  }

  return validateValue(description, value);
}

function validateValue(description: SettingDescription, value: unknown): string | null {
  const { control } = description;

  switch (control.type) {
    case 'toggle':
      return typeof value === 'boolean' ? null : `${description.title} must be on or off.`;
    case 'voice':
      return typeof value === 'string' ? null : `${description.title} must be a voice name.`;
    case 'slider': {
      const isNumber = typeof value === 'number' && Number.isFinite(value);
      const isInRange = isNumber && value >= control.minimum && value <= control.maximum;

      if (control.format === 'count' && !Number.isInteger(value)) {
        return `${description.title} must be a whole number.`;
      }

      return isInRange ? null : `${description.title} must be between ${control.minimum} and ${control.maximum}.`;
    }
    case 'choice':
    case 'palette': {
      const isAllowed = control.choices.some(choice => choice.value === value);

      return isAllowed ? null : `${String(value)} is not a choice for ${description.title}.`;
    }
    case 'multiple-choice': {
      if (!Array.isArray(value)) {
        return `${description.title} must be a list.`;
      }

      const allowedValues = new Set(control.choices.map(choice => choice.value));
      const hasOnlyAllowedValues = value.every(item => allowedValues.has(item));
      const isEmptyButMustNotBe = control.atLeastOne && value.length === 0;

      if (!hasOnlyAllowedValues) {
        return `Some values are not choices for ${description.title}.`;
      }

      return isEmptyButMustNotBe ? `Choose at least one for ${description.title}.` : null;
    }
  }
}
