import { useRef, useState, type ChangeEvent } from 'react';
import { useApp, useLearner, useVoice } from '../app/AppContext.tsx';
import { ChipGroup, Section, SelectRow, SettingRow, SliderRow, SwitchRow } from '../components/controls.tsx';
import { ALL_LEVELS, getLevelName } from '../content/ContentLibrary.ts';
import type { KanaGroup } from '../content/types.ts';
import type { AppearanceSettings, CardSettings, ColorMode, DrawingSettings, Palette } from '../core/settings.ts';
import { downloadBackup, parseBackup } from '../services/backup.ts';

const PALETTES: { value: Palette; label: string }[] = [
  { value: 'blue', label: 'Blue' },
  { value: 'red', label: 'Red' },
  { value: 'persimmon', label: 'Persimmon' },
  { value: 'yuzu', label: 'Yuzu' },
  { value: 'sakura', label: 'Sakura' },
  { value: 'azuki', label: 'Azuki' },
  { value: 'matcha', label: 'Matcha' },
  { value: 'indigo', label: 'Indigo' },
];

const KANA_GROUPS: { value: KanaGroup; label: string }[] = [
  { value: 'basic', label: 'Basic あ' },
  { value: 'voiced', label: 'Voiced が ぱ' },
  { value: 'combined', label: 'Combined きゃ' },
];

const SIZES = [{ value: 'small', label: 'Small' }, { value: 'medium', label: 'Medium' }, { value: 'large', label: 'Large' }] as const;

function StudySection() {
  const learner = useLearner();
  const { study } = learner.settings;

  return (
    <Section title="Study">
      <SettingRow title="Kanji levels" description="JLPT N5 is the easiest" isStacked>
        <ChipGroup label="Kanji levels" selected={study.levels} onChange={levels => learner.changeSettings('study', { levels })} choices={ALL_LEVELS.map(level => ({ value: level, label: getLevelName(level) }))} />
      </SettingRow>
      <SettingRow title="Kana" isStacked>
        <ChipGroup label="Kana groups" selected={study.kanaGroups} onChange={kanaGroups => learner.changeSettings('study', { kanaGroups })} choices={KANA_GROUPS} />
      </SettingRow>
      <SliderRow title="New characters a day" value={study.newPerDay} minimum={0} maximum={50} onChange={newPerDay => learner.changeSettings('study', { newPerDay })} />
      <SliderRow title="Questions a day" description="Sessions stop here, and Learn suggests a rest" value={study.questionsPerDay} minimum={20} maximum={500} step={10} onChange={questionsPerDay => learner.changeSettings('study', { questionsPerDay })} />
    </Section>
  );
}

function AppearanceSection() {
  const learner = useLearner();
  const { appearance } = learner.settings;
  const change = (changes: Partial<AppearanceSettings>) => learner.changeSettings('appearance', changes);

  return (
    <Section title="Appearance">
      <div className="palette-choices" role="group" aria-label="Colours">
        {PALETTES.map(({ value, label }) => (
          <button key={value} type="button" className="palette-choice" data-palette={value} aria-pressed={value === appearance.palette} onClick={() => change({ palette: value })}>
            <span className="palette-preview" aria-hidden="true"><i lang="ja">字</i></span>
            {label}
          </button>
        ))}
      </div>
      <SelectRow<ColorMode> title="Light or dark" value={appearance.colorMode} onChange={colorMode => change({ colorMode })} choices={[{ value: 'device', label: 'Like my device' }, { value: 'light', label: 'Light' }, { value: 'dark', label: 'Dark' }]} />
      <SelectRow<AppearanceSettings['characterFont']> title="Japanese typeface" value={appearance.characterFont} onChange={characterFont => change({ characterFont })} choices={[{ value: 'textbook', label: 'Textbook, as written' }, { value: 'gothic', label: 'Gothic, as printed' }]} />
      <SelectRow title="Character size" value={appearance.characterSize} onChange={characterSize => change({ characterSize })} choices={[...SIZES]} />
      <SelectRow<AppearanceSettings['layout']> title="Spacing" value={appearance.layout} onChange={layout => change({ layout })} choices={[{ value: 'comfortable', label: 'Comfortable' }, { value: 'compact', label: 'Compact' }]} />
      <SwitchRow title="Animations" isOn={appearance.usesAnimations} onChange={usesAnimations => change({ usesAnimations })} />
    </Section>
  );
}

function SoundSection() {
  const { speech } = useApp();
  const learner = useLearner();
  const voice = useVoice();
  const { sound } = learner.settings;

  return (
    <Section title="Sound">
      {!voice.isAvailable && <p className="notice">This device has no Japanese voice, so listening exercises are left out. You can add one in the language settings of your system.</p>}
      <SwitchRow title="Play automatically" description="Says the most important reading when a card appears" isOn={sound.playsAutomatically} onChange={playsAutomatically => learner.changeSettings('sound', { playsAutomatically })} />
      <SliderRow title="Speed" value={sound.speed} minimum={0.5} maximum={1.3} step={0.1} formatValue={value => `${value.toFixed(1)}×`} onChange={speed => learner.changeSettings('sound', { speed })} />
      <SliderRow title="Repetitions" value={sound.repetitions} minimum={1} maximum={4} onChange={repetitions => learner.changeSettings('sound', { repetitions })} />
      {speech.voiceNames.length > 0 && (
        <SelectRow title="Voice" value={sound.voiceName} onChange={voiceName => learner.changeSettings('sound', { voiceName })} choices={[{ value: '', label: 'Best available' }, ...speech.voiceNames.map(name => ({ value: name, label: name }))]} />
      )}
      {voice.isAvailable && <button type="button" className="button quiet" onClick={() => voice.say('日本語を勉強しています')}>Listen to a sample</button>}
      <SwitchRow title="Sound effects" description="A soft tone after each answer" isOn={sound.playsEffects} onChange={playsEffects => learner.changeSettings('sound', { playsEffects })} />
    </Section>
  );
}

function CardSection() {
  const learner = useLearner();
  const { card } = learner.settings;
  const change = (changes: Partial<CardSettings>) => learner.changeSettings('card', changes);

  return (
    <Section title="Card">
      <SwitchRow title="Show the meaning" description="When off, tap the card to see it" isOn={card.showsMeaning} onChange={showsMeaning => change({ showsMeaning })} />
      <SwitchRow title="Show the readings" isOn={card.showsReadings} onChange={showsReadings => change({ showsReadings })} />
      <SwitchRow title="Show romaji" isOn={card.showsRomaji} onChange={showsRomaji => change({ showsRomaji })} />
      <SelectRow<CardSettings['readingOrder']> title="First reading" value={card.readingOrder} onChange={readingOrder => change({ readingOrder })} choices={[{ value: 'on-first', label: 'On’yomi' }, { value: 'kun-first', label: 'Kun’yomi' }]} />
    </Section>
  );
}

function DrawingSection() {
  const learner = useLearner();
  const { drawing } = learner.settings;
  const change = (changes: Partial<DrawingSettings>) => learner.changeSettings('drawing', changes);

  return (
    <Section title="Writing">
      <SelectRow<DrawingSettings['judging']>
        title="Check my strokes"
        value={drawing.judging}
        onChange={judging => change({ judging })}
        choices={[{ value: 'adaptive', label: 'Freer as I improve' }, { value: 'each-stroke', label: 'One by one' }, { value: 'when-finished', label: 'When I finish' }]}
      />
      <SelectRow<DrawingSettings['strictness']> title="Strictness" value={drawing.strictness} onChange={strictness => change({ strictness })} choices={[{ value: 'relaxed', label: 'Relaxed' }, { value: 'normal', label: 'Normal' }, { value: 'strict', label: 'Strict' }]} />
      <SwitchRow title="Help with stroke order" description="Shows the next stroke after two misses" isOn={drawing.helpsWithOrder} onChange={helpsWithOrder => change({ helpsWithOrder })} />
      <SwitchRow title="Show stroke direction" description="Marks where to start while tracing" isOn={drawing.showsDirection} onChange={showsDirection => change({ showsDirection })} />
      <SwitchRow title="Grid" isOn={drawing.showsGrid} onChange={showsGrid => change({ showsGrid })} />
      <SwitchRow title="Clear automatically" description="After each finished character in free practice" isOn={drawing.clearsAutomatically} onChange={clearsAutomatically => change({ clearsAutomatically })} />
      <SelectRow title="Size of the drawing area" value={drawing.canvasSize} onChange={canvasSize => change({ canvasSize })} choices={[...SIZES]} />
      <p className="hint-text">Each stroke is compared with the model for position, direction and order. This checks how you write; it is not a judgement of beauty.</p>
    </Section>
  );
}

function ScheduleSection() {
  const learner = useLearner();
  const { study } = learner.settings;

  return (
    <Section title="Reviews">
      <p className="hint-text">The FSRS memory model estimates when you are about to forget each skill of each character and brings it back just before.</p>
      <SliderRow title="Remember at least" description="Higher means more reviews" value={study.desiredRetention} minimum={0.75} maximum={0.97} step={0.01} formatValue={value => `${Math.round(value * 100)}%`} onChange={desiredRetention => learner.changeSettings('study', { desiredRetention })} />
      <SelectRow title="Longest interval" value={String(study.longestIntervalDays)} onChange={days => learner.changeSettings('study', { longestIntervalDays: Number(days) })} choices={[{ value: '30', label: '1 month' }, { value: '90', label: '3 months' }, { value: '180', label: '6 months' }, { value: '365', label: '1 year' }, { value: '3650', label: '10 years' }]} />
      <SelectRow title="Missed ones are due again" value={String(study.relearningMinutes)} onChange={minutes => learner.changeSettings('study', { relearningMinutes: Number(minutes) })} choices={[{ value: '0', label: 'At once' }, { value: '10', label: 'After 10 minutes' }, { value: '60', label: 'After an hour' }, { value: '1440', label: 'After a day' }]} />
      <SelectRow title="Ask missed ones again" value={String(study.questionsBeforeRetry)} onChange={count => learner.changeSettings('study', { questionsBeforeRetry: Number(count) })} choices={[{ value: '2', label: 'After 2 questions' }, { value: '3', label: 'After 3 questions' }, { value: '6', label: 'After 6 questions' }, { value: '10', label: 'After 10 questions' }, { value: '0', label: 'Not in this session' }]} />
    </Section>
  );
}

function BackupSection() {
  const learner = useLearner();
  const fileInput = useRef<HTMLInputElement>(null);
  const [message, setMessage] = useState('');

  async function exportProgress() {
    downloadBackup(await learner.exportEverything(Date.now()));
    setMessage('Backup saved to your downloads.');
  }

  async function importProgress(event: ChangeEvent<HTMLInputElement>) {
    const file = event.target.files?.[0];
    event.target.value = '';

    if (!file) {
      return;
    }

    try {
      const backup = parseBackup(await file.text());
      const question = `Replace your current progress with this backup of ${backup.characters.length} characters?`;

      if (window.confirm(question)) {
        await learner.importEverything(backup);
        setMessage('Backup restored.');
      }
    } catch (error) {
      setMessage(error instanceof Error ? error.message : 'This file could not be read.');
    }
  }

  async function eraseProgress() {
    if (window.confirm('Erase all learning progress on this device? This cannot be undone without a backup.')) {
      await learner.eraseProgress(Date.now());
      setMessage('Progress erased. Settings were kept.');
    }
  }

  return (
    <Section title="Your data">
      <p className="hint-text">Everything stays on this device. Save a backup now and then, or to move to another device.</p>
      <div className="button-row">
        <button type="button" className="button quiet" onClick={exportProgress}>Save a backup</button>
        <button type="button" className="button quiet" onClick={() => fileInput.current!.click()}>Restore a backup</button>
        <button type="button" className="button quiet danger" onClick={eraseProgress}>Erase progress</button>
      </div>
      <input ref={fileInput} type="file" accept="application/json,.json" hidden aria-label="Backup file" onChange={importProgress} />
      <p role="status">{message}</p>
    </Section>
  );
}

function CreditsSection() {
  return (
    <details className="section">
      <summary><h2>Sources and licences</h2></summary>
      <ul className="credits">
        <li><a href="https://kanjivg.tagaini.net">KanjiVG</a> stroke data by Ulrich Apel, CC BY-SA 3.0, simplified for this app</li>
        <li><a href="https://www.edrdg.org/edrdg/licence.html">KANJIDIC2, JMdict and KRADFILE</a> by the Electronic Dictionary Research and Development Group, CC BY-SA 4.0</li>
        <li><a href="https://tatoeba.org">Tatoeba</a> and the Tanaka Corpus for example sentences, CC BY</li>
        <li><a href="https://github.com/fontworks-fonts/Klee">Klee One</a> typeface by Fontworks, SIL Open Font License</li>
        <li>JLPT levels follow community lists; no official list has existed since 2010</li>
      </ul>
    </details>
  );
}

export function SettingsPage() {
  return (
    <main className="page">
      <header className="page-header"><h1>Settings</h1></header>
      <AppearanceSection />
      <StudySection />
      <SoundSection />
      <CardSection />
      <DrawingSection />
      <ScheduleSection />
      <BackupSection />
      <CreditsSection />
    </main>
  );
}
