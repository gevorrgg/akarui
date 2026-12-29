import type { WordClass } from '../../engine/content/types.ts';
import { isKanji, toHiragana } from '../../engine/core/kana.ts';
import { alignReading, type ReadingTable, type Segment } from './furigana.ts';
import { readTags, splitElements, type SourceFiles } from './sources.ts';

export interface DictionaryWord {
  text: string;
  reading: string;
  otherReadings?: string[];
  meanings: string[];
  wordClass: WordClass;
  segments: Segment[];
  /** Lower is more common. */
  rarity: number;
}

interface RawWord extends Omit<DictionaryWord, 'segments'> {
  usageNotes: string;
  isWrittenInKana: boolean;
}

export const UNSUITABLE_USAGE = /&(vulg|derog|arch|obs|rare|sl|X|hist|dated|sens);/;
export const UNSUITABLE_TOPIC = /\b(sex|sexual|rape|penis|vagina|intercourse|prostitut\w*|suicide|incest|masturbat\w*|semen)\b/i;
const LEAST_COMMON_BAND = 48;
const LONGEST_WORD = 6;
export const LONGEST_MEANING = 48;

/** JMdict marks newspaper frequency in bands of 500 words (nf01…nf48) plus curated common-word lists. */
function getRarity(priorityMarks: string[], text: string): number {
  const bandMark = priorityMarks.find(mark => mark.startsWith('nf'));
  let band = bandMark ? Number(bandMark.slice(2)) : LEAST_COMMON_BAND;

  const isEverydayWord = priorityMarks.includes('ichi1');
  const kanjiCount = [...text].filter(isKanji).length;

  if (isEverydayWord && kanjiCount === 1) {
    // Words like 食べる are under-counted in newspapers.
    band = Math.min(band, 8);
  }

  const everydayBonus = isEverydayWord ? 14 : 0;
  const newspaperBonus = priorityMarks.includes('news1') ? 4 : 0;
  const editorsBonus = priorityMarks.includes('spec1') ? 6 : 0;

  return band - everydayBonus - newspaperBonus - editorsBonus;
}

export function getWordClass(sense: string): WordClass {
  const isVerb = /<pos>&v/.test(sense);
  const isAdjective = /<pos>&adj-(i|na|ix)/.test(sense);

  if (isVerb) {
    return 'verb';
  }

  return isAdjective ? 'adjective' : 'noun';
}

function findReadingFor(text: string, readingElements: string[]): string | null {
  const matchingElement = readingElements.find(element => {
    const appliesToKanjiForm = !element.includes('<re_nokanji/>');
    const restrictions = readTags(element, 're_restr');
    const isAllowed = restrictions.length === 0 || restrictions.includes(text);

    return appliesToKanjiForm && isAllowed;
  });

  return matchingElement ? readTags(matchingElement, 'reb')[0] : null;
}

type VocabularyScope = 'course' | 'dictionary';

/** JMdict sometimes lists ２日 before 二日. Use its attested common kanji spelling for lookup,
 * without changing the source frequencies or vocabulary used to build the course. */
function preferredSpelling(forms: string[], scope: VocabularyScope): string {
  const primary = forms[0];
  if (scope === 'course' || !/[０-９]/.test(primary)) return primary;

  return forms.find(form => !/[０-９]/.test(form) && form.includes('<ke_pri>')) ?? primary;
}

/** A gloss may apply to only one of the listed spellings or pronunciations. */
function senseApplies(sense: string, text: string, reading: string): boolean {
  if (!sense.includes('<stag')) return true;
  const spellings = readTags(sense, 'stagk');
  const readings = readTags(sense, 'stagr');
  return (!spellings.length || spellings.includes(text)) && (!readings.length || readings.includes(reading));
}

/** Only index alternative pronunciations that JMdict marks as common for this
 * spelling and sense. Do not fold a different homograph into the same card.
 */
function otherCommonReadings(text: string, primary: string, sense: string, elements: string[]): string[] {
  const readings: string[] = [];
  for (const element of elements) {
    if (!element.includes('<re_pri>') || UNSUITABLE_USAGE.test(element)) continue;
    const reading = findReadingFor(text, [element]);
    if (reading && reading !== primary && senseApplies(sense, text, reading)) readings.push(reading);
  }
  return readings;
}

function readCommonWords(sources: SourceFiles, scope: VocabularyScope): RawWord[] {
  const entries = splitElements(sources.readCompressedText('JMdict_e.gz'), 'entry');
  const words: RawWord[] = [];

  for (const entry of entries) {
    const kanjiElements = splitElements(entry, 'k_ele');
    const readingElements = splitElements(entry, 'r_ele');
    const [firstSense] = splitElements(entry, 'sense');
    const usageNotes = (firstSense.match(/<misc>&[^;]+;/g) ?? []).join(' ');
    const isWrittenInKana = kanjiElements.length === 0 || usageNotes.includes('&uk;');

    const mainElement = isWrittenInKana ? readingElements[0] : preferredSpelling(kanjiElements, scope);
    const [text] = readTags(mainElement, isWrittenInKana ? 'reb' : 'keb');
    const priorityMarks = readTags(mainElement, isWrittenInKana ? 're_pri' : 'ke_pri');
    const reading = isWrittenInKana ? text : findReadingFor(text, readingElements);

    const meanings = readTags(firstSense, 'gloss').filter(gloss => gloss.length < LONGEST_MEANING);
    const isCommon = priorityMarks.length > 0;
    const isSuitable = !UNSUITABLE_USAGE.test(usageNotes) && !UNSUITABLE_TOPIC.test(meanings.join(' '));

    if (!isCommon || !isSuitable || !reading || meanings.length === 0) {
      continue;
    }
    if (scope === 'dictionary' && !senseApplies(firstSense, text, reading)) continue;
    const alternatives = scope === 'dictionary' && !isWrittenInKana
      ? otherCommonReadings(text, reading, firstSense, readingElements) : [];

    words.push({
      text,
      reading,
      ...(alternatives.length && { otherReadings: alternatives }),
      meanings: meanings.slice(0, 3),
      wordClass: getWordClass(firstSense),
      rarity: getRarity(priorityMarks, text),
      usageNotes,
      isWrittenInKana,
    });
  }

  return words;
}

export class CommonWords {
  private readonly words: RawWord[];

  constructor(sources: SourceFiles, scope: VocabularyScope = 'course') {
    this.words = readCommonWords(sources, scope);
  }

  countKanjiUses(): Map<string, number> {
    const uses = new Map<string, number>();

    for (const word of this.words) {
      for (const letter of word.text) {
        uses.set(letter, (uses.get(letter) ?? 0) + 1);
      }
    }

    return uses;
  }

  /** Words written with the given kanji, with furigana. */
  getKanjiWords(readingTables: Map<string, ReadingTable>): Map<string, DictionaryWord> {
    const kanjiWords = new Map<string, DictionaryWord>();

    for (const word of this.words) {
      const letters = [...word.text];
      const hasKanji = letters.some(isKanji);
      const usesOnlyKnownLetters = letters.every(letter => {
        return readingTables.has(letter) || letter === '々' || /[ぁ-ヿ]/.test(letter);
      });

      if (word.isWrittenInKana || !hasKanji || !usesOnlyKnownLetters || letters.length > LONGEST_WORD) {
        continue;
      }

      const existing = kanjiWords.get(word.text);
      const isLessCommonHomograph = existing !== undefined && existing.rarity <= word.rarity;

      if (isLessCommonHomograph) {
        continue;
      }

      const segments = alignReading(word.text, word.reading, readingTables);

      if (segments) {
        const hasKatakana = /[ァ-ヴ]/.test(word.text);
        const reading = hasKatakana ? word.reading : toHiragana(word.reading);
        kanjiWords.set(word.text, { ...word, reading, segments });
      }
    }

    return kanjiWords;
  }

  /** Everyday words written entirely in one kana script. */
  getKanaWords(): DictionaryWord[] {
    const suitableWords = this.words.filter(word => {
      const isOneScript = /^[ぁ-ゖー]{2,6}$/.test(word.text) || /^[ァ-ヶー]{2,7}$/.test(word.text);

      return word.isWrittenInKana && isOneScript;
    });

    return suitableWords.map(word => ({ ...word, segments: [] }));
  }
}
