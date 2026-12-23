/** The card: the one place where everything important about a character comes together. */
import { useState } from 'react';
import { useApp, useLearner } from '../app/AppContext.tsx';
import { getDisplayedReadings } from '../content/ContentLibrary.ts';
import type { Character } from '../content/types.ts';
import { toHiragana, toKatakana, toRomaji, withoutOkuriganaDot } from '../core/kana.ts';
import type { CardRow } from '../questions/types.ts';
import { getKanaSpeech } from '../exercises/readings.ts';
import { SpeakerButton } from './controls.tsx';

/** "た.べる" with the kana tail set back: た べる */
export function Reading({ reading }: { reading: string }) {
  const [stem, okurigana] = reading.split('.');

  return (
    <span lang="ja">
      {stem}
      {okurigana && <span className="okurigana">{okurigana}</span>}
    </span>
  );
}

interface ReadingRowProps {
  label: string;
  reading: string | null;
  /** Real, but not found in common words. */
  isRare: boolean;
  showsRomaji: boolean;
}

function ReadingRow({ label, reading, isRare, showsRomaji }: ReadingRowProps) {
  if (!reading) {
    return null;
  }

  const spokenReading = withoutOkuriganaDot(reading);

  return (
    <div className="card-row">
      <dt>{label}</dt>
      <dd>
        <Reading reading={reading} />
        {isRare && <small className="rare-mark">rare</small>}
        {showsRomaji && <span className="romaji">{toRomaji(spokenReading)}</span>}
      </dd>
      <SpeakerButton text={spokenReading} label={`Play ${label}`} />
    </div>
  );
}

function HiddenRow({ label, onShow }: { label: string; onShow: () => void }) {
  return (
    <button type="button" className="card-row hidden-row" onClick={onShow}>
      <span>{label}</span>
      <span>Tap to show</span>
    </button>
  );
}

function KanjiRows({ character }: { character: Character }) {
  const learner = useLearner();
  const { card } = learner.settings;
  const { on, kun } = getDisplayedReadings(character, learner.getPreferredReadings(character.symbol));
  const rareOn = on ? null : character.rareOnReadings[0] ?? null;
  const rareKun = kun ? null : character.rareKunReadings[0] ?? null;
  const [shownRows, setShownRows] = useState<CardRow[]>([]);

  const isMeaningShown = card.showsMeaning || shownRows.includes('meaning');
  const areReadingsShown = card.showsReadings || shownRows.includes('on');
  const onRow = <ReadingRow key="on" label="On’yomi" reading={on ?? rareOn} isRare={rareOn !== null} showsRomaji={card.showsRomaji} />;
  const kunRow = <ReadingRow key="kun" label="Kun’yomi" reading={kun ?? rareKun} isRare={rareKun !== null} showsRomaji={card.showsRomaji} />;
  const readingRows = card.readingOrder === 'on-first' ? [onRow, kunRow] : [kunRow, onRow];

  return (
    <dl className="card-rows">
      {isMeaningShown
        ? <div className="card-row meaning-row"><dd>{character.meanings.slice(0, 3).join(', ')}</dd></div>
        : <HiddenRow label="Meaning" onShow={() => setShownRows([...shownRows, 'meaning'])} />}
      {areReadingsShown
        ? readingRows
        : <HiddenRow label="Readings" onShow={() => setShownRows([...shownRows, 'on'])} />}
    </dl>
  );
}

function KanaRows({ character }: { character: Character }) {
  const isHiragana = character.script === 'hiragana';
  const counterpart = isHiragana ? toKatakana(character.symbol) : toHiragana(character.symbol);
  const counterpartName = isHiragana ? 'Katakana' : 'Hiragana';

  return (
    <dl className="card-rows">
      <div className="card-row meaning-row"><dd>{character.romaji}</dd></div>
      <div className="card-row">
        <dt>Sound</dt>
        <dd>{character.romaji}</dd>
        <SpeakerButton text={getKanaSpeech(character.symbol)} label="Play the sound" />
      </div>
      <div className="card-row"><dt>{counterpartName}</dt><dd lang="ja">{counterpart}</dd></div>
    </dl>
  );
}

function CardWords({ character }: { character: Character }) {
  const { library } = useApp();
  const words = library.getWordsFor(character.symbol).slice(0, 3);

  if (words.length === 0) {
    return null;
  }

  return (
    <ul className="card-words">
      {words.map(word => (
        <li key={word.text}>
          <span lang="ja">{word.text}</span>
          {word.reading !== word.text && <span className="word-reading" lang="ja">{word.reading}</span>}
          <span className="word-meaning">{word.meanings[0]}</span>
          <SpeakerButton text={word.reading} label={`Play ${word.text}`} />
        </li>
      ))}
    </ul>
  );
}

export function CharacterCard({ character }: { character: Character }) {
  return (
    <article className="character-card" aria-label={`Card for ${character.symbol}`}>
      <div className="big-character" lang="ja">{character.symbol}</div>
      {character.script === 'kanji' ? <KanjiRows character={character} /> : <KanaRows character={character} />}
      <CardWords character={character} />
    </article>
  );
}
