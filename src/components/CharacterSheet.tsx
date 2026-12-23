/** Everything about one character: card, strokes, drawing practice, readings, words, progress and a note. */
import { useEffect, useRef, useState } from 'react';
import { useApp, useLearner, useVoice } from '../app/AppContext.tsx';
import { practiseOnly } from '../app/routes.ts';
import { getDisplayedReadings, getLevelName } from '../content/ContentLibrary.ts';
import type { Character, ReadingKind } from '../content/types.ts';
import { formatInterval } from '../core/dates.ts';
import type { Learner } from '../core/Learner.ts';
import { getNextReviewTime } from '../core/memory.ts';
import { createProfile } from '../core/profiles.ts';
import { SKILL_NAMES } from '../core/skills.ts';
import { getMainSound } from '../exercises/readings.ts';
import { getMainPronunciation } from '../content/ContentLibrary.ts';
import { CharacterCard, Reading } from './CharacterCard.tsx';
import { IconButton, SegmentedControl, SpeakerButton } from './controls.tsx';
import { DrawingPad } from './DrawingPad.tsx';
import { getTolerance } from '../questions/drawingJudge.ts';
import { Furigana } from './Furigana.tsx';
import { StrokeOrderAnimation } from './StrokeDrawing.tsx';

type View = 'card' | 'strokes' | 'draw';

const MY_LIST_ID = 'my-list';
const NO_FREQUENCY_RANK = 9999;

export function useMainSound(): (character: Character) => string {
  const { library, learner } = useApp();

  return character => {
    if (character.script === 'kanji') {
      return getMainPronunciation(library, character, learner.getPreferredReadings(character.symbol));
    }

    return getMainSound({ library } as Parameters<typeof getMainSound>[0], character);
  };
}

function ReadingChoices({ character, kind }: { character: Character; kind: ReadingKind }) {
  const learner = useLearner();
  const isOn = kind === 'on';
  const commonReadings = isOn ? character.onReadings : character.kunReadings;
  const rareReadings = isOn ? character.rareOnReadings : character.rareKunReadings;
  const allReadings = [...commonReadings, ...rareReadings];
  const shownReading = getDisplayedReadings(character, learner.getPreferredReadings(character.symbol))[kind];

  if (allReadings.length === 0) {
    return null;
  }

  return (
    <div className="reading-choices">
      <h3>{isOn ? 'On’yomi' : 'Kun’yomi'}</h3>
      <div className="chips">
        {allReadings.map(reading => (
          <button
            key={reading}
            type="button"
            className={rareReadings.includes(reading) ? 'chip rare' : 'chip'}
            aria-pressed={reading === shownReading}
            onClick={() => learner.preferReadings(character.symbol, { [kind]: reading })}
          >
            <Reading reading={reading} />
          </button>
        ))}
      </div>
    </div>
  );
}

function SkillStrengths({ character }: { character: Character }) {
  const { library } = useApp();
  const learner = useLearner();
  const now = Date.now();

  function describeNextReview(skill: keyof typeof SKILL_NAMES): string {
    const memory = learner.getMemory(character.symbol, skill);

    if (!memory) {
      return 'not practised yet';
    }

    const timeLeft = getNextReviewTime(memory, learner.reviewPolicy) - now;

    return timeLeft <= 0 ? 'due now' : formatInterval(timeLeft);
  }

  return (
    <ul className="meters">
      {library.getSkills(character).map(skill => {
        const strength = learner.getStrength(character.symbol, skill, now);

        return (
          <li key={skill}>
            <span>{SKILL_NAMES[skill]}</span>
            <meter min={0} max={1} value={strength}>{Math.round(strength * 100)}%</meter>
            <small>{describeNextReview(skill)}</small>
          </li>
        );
      })}
    </ul>
  );
}

function WordList({ character }: { character: Character }) {
  const { library } = useApp();
  const words = library.getWordsFor(character.symbol).slice(0, 10);

  if (words.length === 0) {
    return null;
  }

  return (
    <section>
      <h3>Words</h3>
      <ul className="word-list">
        {words.map(word => (
          <li key={word.text}>
            <div>
              <Furigana markup={word.markup} />
              <span className="word-meaning">{word.meanings.slice(0, 2).join(', ')}</span>
            </div>
            <SpeakerButton text={word.reading} label={`Play ${word.text}`} />
            {word.sentences.slice(0, 1).map(sentence => (
              <p key={sentence.translation} className="example">
                <Furigana markup={sentence.markup} showsReading={false} />
                <small>{sentence.translation}</small>
              </p>
            ))}
          </li>
        ))}
      </ul>
    </section>
  );
}

function describeFacts(character: Character): string {
  const { script, level, strokeCount, schoolGrade, radical, frequencyRank } = character;

  if (script !== 'kanji') {
    return strokeCount > 0 ? `${script}, ${strokeCount} strokes` : script;
  }

  const facts = [getLevelName(level), `${strokeCount} strokes`, `radical ${radical}`];

  if (schoolGrade > 0 && schoolGrade <= 6) {
    facts.push(`school grade ${schoolGrade}`);
  }

  if (frequencyRank < NO_FREQUENCY_RANK) {
    facts.push(`no. ${frequencyRank} by use in newspapers`);
  }

  return facts.join(' · ');
}

/** "My list" is a session type of its own, created with the first kanji added to it. */
function toggleInMyList(learner: Learner, symbol: string): void {
  const existingList = learner.profiles.find(profile => profile.id === MY_LIST_ID);
  const list = existingList ?? createProfile({
    id: MY_LIST_ID, name: 'My list', description: 'The kanji you collected', source: 'custom', adaptsToWeakSkills: true,
  });
  const isListed = list.customSymbols.includes(symbol);
  const customSymbols = isListed ? list.customSymbols.replace(symbol, '') : list.customSymbols + symbol;

  learner.saveProfile({ ...list, customSymbols });
}

function CharacterDetails({ character }: { character: Character }) {
  const { library } = useApp();
  const learner = useLearner();
  const { symbol, script } = character;
  const isKanji = script === 'kanji';
  const isIntroduced = learner.isIntroduced(symbol);
  const isListed = learner.profiles.some(({ id, customSymbols }) => id === MY_LIST_ID && customSymbols.includes(symbol));

  function forget() {
    if (window.confirm(`Forget all progress for ${symbol}?`)) {
      learner.forget(symbol);
    }
  }

  return (
    <div className="character-details">
      <p className="facts">{describeFacts(character)}</p>
      {isKanji && (
        <section>
          <p className="hint-text">Choose the readings for the front of the card. Rare ones are dashed.</p>
          <ReadingChoices character={character} kind="on" />
          <ReadingChoices character={character} kind="kun" />
        </section>
      )}
      <WordList character={character} />
      {isIntroduced && <section><h3>Memory</h3><SkillStrengths character={character} /></section>}
      <section>
        <h3>My note</h3>
        <textarea
          key={symbol}
          rows={2}
          aria-label="My note"
          placeholder={`What helps you remember ${symbol}?`}
          defaultValue={learner.getNote(symbol)}
          onBlur={event => learner.writeNote(symbol, event.target.value)}
        />
      </section>
      <div className="button-row">
        {isKanji && <button type="button" className="button quiet" onClick={() => toggleInMyList(learner, symbol)}>{isListed ? 'Remove from my list' : 'Add to my list'}</button>}
        {!isIntroduced && <button type="button" className="button quiet" onClick={() => learner.markAsKnown(symbol, library.getSkills(character), Date.now())}>I know this already</button>}
        {isIntroduced && <button type="button" className="button quiet danger" onClick={forget}>Forget progress</button>}
      </div>
    </div>
  );
}

interface CharacterSheetProps {
  character: Character;
  onClose: () => void;
}

export function CharacterSheet({ character, onClose }: CharacterSheetProps) {
  const { symbol, strokeCount } = character;
  const learner = useLearner();
  const voice = useVoice();
  const getSound = useMainSound();
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [view, setView] = useState<View>('card');
  const { strictness } = learner.settings.drawing;

  useEffect(() => {
    dialogRef.current!.showModal();

    if (learner.settings.sound.playsAutomatically) {
      voice.say(getSound(character));
    }
  }, [symbol]);

  function practise() {
    onClose();
    practiseOnly([symbol]);
  }

  return (
    <dialog
      ref={dialogRef}
      className="sheet"
      aria-label={`About ${symbol}`}
      onClose={onClose}
      onClick={event => event.target === dialogRef.current && onClose()}
    >
      <div className="sheet-content">
        <header className="sheet-header">
          {strokeCount > 0 && (
            <SegmentedControl<View>
              label="View"
              value={view}
              onChange={setView}
              choices={[{ value: 'card', label: 'Card' }, { value: 'strokes', label: 'Strokes' }, { value: 'draw', label: 'Draw' }]}
            />
          )}
          <IconButton icon="close" label="Close" onClick={onClose} />
        </header>
        {view === 'card' && <CharacterCard character={character} />}
        {view === 'strokes' && <StrokeOrderAnimation symbol={symbol} />}
        {view === 'draw' && <DrawingPad symbol={symbol} mode="practice" isTraced={learner.settings.drawing.helpsWithOrder} tolerance={getTolerance(strictness, 0.3)} />}
        <button type="button" className="button primary wide" onClick={practise}>Practise <span lang="ja">{symbol}</span></button>
        <CharacterDetails character={character} />
      </div>
    </dialog>
  );
}
