import type { Character, ReadingKind } from '../../engine/content/types.ts';
import { isKanji, readingStem, toHiragana, withoutOkuriganaDot } from '../../engine/core/kana.ts';

/** A stretch of a word with the kana that read it. Plain kana have no reading of their own. */
export interface Segment {
  text: string;
  reading: string | null;
  kind: ReadingKind | 'irregular' | null;
  /** The dictionary reading behind this one, before sound changes. */
  source: string | null;
}

interface ReadingSource {
  kind: ReadingKind;
  source: string;
}

export type ReadingTable = Map<string, ReadingSource>;

const VOICED = pairUp('かきくけこさしすせそたちつてとはひふへほ', 'がぎぐげござじずぜぞだぢづでどばびぶべぼ');
const HALF_VOICED = pairUp('はひふへほ', 'ぱぴぷぺぽ');
const VERB_TO_NOUN_ENDING = pairUp('うくぐすつぬぶむる', 'いきぎしちにびみり');
const ENDINGS_THAT_DOUBLE = 'つちくき';

function pairUp(from: string, to: string): Map<string, string> {
  return new Map([...from].map((kana, index) => [kana, to[index]]));
}

function changeFirstKana(reading: string, changes: Map<string, string>): string | null {
  const changed = changes.get(reading[0]);

  return changed ? changed + reading.slice(1) : null;
}

export function voiceFirstKana(reading: string): string | null {
  return changeFirstKana(reading, VOICED);
}

/** Every way a kanji can sound inside a word, including rendaku (かみ→がみ) and gemination (がく→がっ). */
export function buildReadingTable(kanji: Character): ReadingTable {
  const table: ReadingTable = new Map();

  function add(reading: string | null, kind: ReadingKind, source: string) {
    if (reading && !table.has(reading)) {
      table.set(reading, { kind, source });
    }
  }

  const baseReadings: { reading: string; kind: ReadingKind; source: string }[] = [];

  for (const source of kanji.onReadings) {
    baseReadings.push({ reading: toHiragana(withoutOkuriganaDot(source)), kind: 'on', source });
  }

  for (const source of kanji.kunReadings) {
    const fullReading = withoutOkuriganaDot(source);
    baseReadings.push({ reading: readingStem(source), kind: 'kun', source });
    baseReadings.push({ reading: fullReading, kind: 'kun', source });

    const nounEnding = VERB_TO_NOUN_ENDING.get(fullReading.slice(-1));
    const canBecomeNoun = source.includes('.') && fullReading.length > 1 && nounEnding;

    if (canBecomeNoun) {
      add(fullReading.slice(0, -1) + nounEnding, 'kun', source);
    }
  }

  for (const { reading, kind, source } of baseReadings) {
    add(reading, kind, source);
  }

  for (const { reading, kind, source } of baseReadings) {
    const halfVoiced = changeFirstKana(reading, HALF_VOICED);
    add(voiceFirstKana(reading), kind, source);
    add(halfVoiced, kind, source);

    const canDoubleNextConsonant = reading.length > 1 && ENDINGS_THAT_DOUBLE.includes(reading.slice(-1));

    if (canDoubleNextConsonant) {
      add(`${reading.slice(0, -1)}っ`, kind, source);
      add(halfVoiced && `${halfVoiced.slice(0, -1)}っ`, kind, source);
    }
  }

  return table;
}

function plainSegment(text: string): Segment {
  return { text, reading: null, kind: null, source: null };
}

/** For readings that belong to the whole word (今日 → きょう): one reading over the kanji block. */
function alignIrregularWord(word: string, reading: string): Segment[] | null {
  const match = word.match(/^([^\u4e00-\u9fff々]*)([\u4e00-\u9fff々]+)([^\u4e00-\u9fff々]*)$/);

  if (!match) {
    return null;
  }

  const [, before, kanjiBlock, after] = match;
  const isFramedByItsKana = reading.startsWith(toHiragana(before)) && reading.endsWith(toHiragana(after));
  const blockReading = reading.slice(before.length, reading.length - after.length);

  if (!isFramedByItsKana || !blockReading) {
    return null;
  }

  const segments: Segment[] = [{ text: kanjiBlock, reading: blockReading, kind: 'irregular', source: null }];

  if (before) {
    segments.unshift(plainSegment(before));
  }

  if (after) {
    segments.push(plainSegment(after));
  }

  return segments;
}

/** Splits a word's reading over its kanji. */
export function alignReading(word: string, wordReading: string, tables: Map<string, ReadingTable>): Segment[] | null {
  const letters = [...word];
  const reading = toHiragana(wordReading);

  function alignFrom(letterIndex: number, readingIndex: number, previousKanji: string): Segment[] | null {
    if (letterIndex === letters.length) {
      return readingIndex === reading.length ? [] : null;
    }

    const letter = letters[letterIndex];

    if (!isKanji(letter)) {
      const matchesReading = toHiragana(letter) === reading[readingIndex];
      const rest = matchesReading ? alignFrom(letterIndex + 1, readingIndex + 1, '') : null;

      return rest && [plainSegment(letter), ...rest];
    }

    const kanji = letter === '々' ? previousKanji : letter;
    const table = tables.get(kanji) ?? new Map<string, ReadingSource>();
    const longestFirst = [...table.keys()].sort((first, second) => second.length - first.length);

    for (const candidate of longestFirst) {
      if (!reading.startsWith(candidate, readingIndex)) {
        continue;
      }

      const rest = alignFrom(letterIndex + 1, readingIndex + candidate.length, kanji);

      if (rest) {
        const { kind, source } = table.get(candidate)!;

        return [{ text: letter, reading: candidate, kind, source }, ...rest];
      }
    }

    return null;
  }

  return alignFrom(0, 0, '') ?? alignIrregularWord(word, reading);
}

export function toMarkup(segments: Pick<Segment, 'text' | 'reading'>[]): string {
  return segments.map(({ text, reading }) => (reading === null ? text : `{${text}|${reading}}`)).join('');
}

/** Carries furigana from the dictionary form over to an inflected one: 忙しい → 忙しく. */
export function alignInflectedForm(dictionarySegments: Segment[], inflectedForm: string): Segment[] | null {
  const aligned: Segment[] = [];
  let position = 0;

  for (const segment of dictionarySegments) {
    if (segment.reading === null) {
      break;
    }

    if (!inflectedForm.startsWith(segment.text, position)) {
      return null;
    }

    aligned.push(segment);
    position += segment.text.length;
  }

  const ending = inflectedForm.slice(position);
  const hasUnreadKanji = [...ending].some(isKanji);

  if (aligned.length === 0 || hasUnreadKanji) {
    return null;
  }

  return ending ? [...aligned, plainSegment(ending)] : aligned;
}
