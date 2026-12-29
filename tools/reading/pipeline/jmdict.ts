/**
 * JMdict (EDRDG, CC BY-SA 4.0), the dictionary AKARUI's own words already come from, indexed by every
 * written form: to confirm the analyzer's readings, to read compounds the analyzer splits (三百,
 * 一冊), to give each vocabulary item its dictionary reading and a short English gloss, and to tell
 * common words from rare ones.
 */
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { gunzipSync } from 'node:zlib';
import { readTags, splitElements } from '../../data/sources.ts';
import { toHiragana } from '../../../engine/core/kana.ts';

export interface DictionaryEntry {
  /** Readings in hiragana (katakana words keep their katakana). */
  readings: string[];
  glosses: string[];
  partOfSpeech: string;
  /** Lower is more common; 99 for words without any frequency mark. */
  rarity: number;
  isCommon: boolean;
  isUsuallyKana: boolean;
}

const UNMARKED_RARITY = 99;
export const JMDICT_URL = 'http://ftp.edrdg.org/pub/Nihongo/JMdict_e.gz';

/** The same file `npm run data` uses, in the same cache folder, fetched only if missing. */
async function readJmdictXml(cacheDirectory: string): Promise<string> {
  const path = join(cacheDirectory, 'JMdict_e.gz');

  if (!existsSync(path)) {
    console.log('Downloading JMdict');
    mkdirSync(cacheDirectory, { recursive: true });
    const response = await fetch(JMDICT_URL);

    if (!response.ok) {
      throw new Error(`Could not download ${JMDICT_URL}: ${response.status}`);
    }

    writeFileSync(path, Buffer.from(await response.arrayBuffer()));
  }

  return new TextDecoder().decode(gunzipSync(readFileSync(path)));
}

function readRarity(marks: string[]): number {
  if (marks.length === 0) {
    return UNMARKED_RARITY;
  }

  const band = marks.find(mark => mark.startsWith('nf'));
  const newspaperBand = band ? Number(band.slice(2)) : 48;
  const everyday = marks.includes('ichi1') ? 14 : 0;
  const news = marks.includes('news1') ? 4 : 0;
  const editors = marks.includes('spec1') ? 6 : 0;

  return Math.max(0, newspaperBand - everyday - news - editors);
}

export class Jmdict {
  private readonly entriesByForm = new Map<string, DictionaryEntry[]>();

  private constructor() {}

  static async load(cacheDirectory: string): Promise<Jmdict> {
    const dictionary = new Jmdict();
    const xml = await readJmdictXml(cacheDirectory);

    for (const entryXml of splitElements(xml, 'entry')) {
      dictionary.addEntry(entryXml);
    }

    return dictionary;
  }

  private addEntry(entryXml: string): void {
    const kanjiElements = splitElements(entryXml, 'k_ele');
    const readingElements = splitElements(entryXml, 'r_ele');
    const [firstSense = ''] = splitElements(entryXml, 'sense');
    const priority = [...kanjiElements, ...readingElements].flatMap(element => [...readTags(element, 'ke_pri'), ...readTags(element, 're_pri')]);
    const misc = firstSense.match(/<misc>&([^;]+);/gu) ?? [];
    const partOfSpeech = (firstSense.match(/<pos>&([^;]+);/u) ?? [])[1] ?? '';
    const glosses = readTags(firstSense, 'gloss').filter(gloss => gloss.length <= 60).slice(0, 3);
    const rarity = readRarity(priority);
    const isUsuallyKana = misc.some(mark => mark.includes('uk'));

    const readingsFor = (form: string | null) => readingElements
      .filter(element => {
        if (form === null) {
          return true;
        }

        const restrictions = readTags(element, 're_restr');
        return !element.includes('<re_nokanji/>') && (restrictions.length === 0 || restrictions.includes(form));
      })
      .map(element => readTags(element, 'reb')[0])
      .map(reading => (/^[ァ-ヿ]+$/u.test(reading) ? reading : toHiragana(reading)));

    const forms: { form: string; readings: string[] }[] = [
      ...kanjiElements.map(element => readTags(element, 'keb')[0]).map(form => ({ form, readings: readingsFor(form) })),
      ...readingElements.map(element => readTags(element, 'reb')[0]).map(form => ({ form, readings: [form] })),
    ];

    for (const { form, readings } of forms) {
      const entries = this.entriesByForm.get(form) ?? [];
      entries.push({ readings, glosses, partOfSpeech, rarity, isCommon: priority.length > 0, isUsuallyKana });
      this.entriesByForm.set(form, entries);
    }
  }

  lookUp(form: string): DictionaryEntry[] {
    return this.entriesByForm.get(form) ?? [];
  }

  /** Every reading the dictionary knows for a written form, in hiragana. */
  readingsOf(form: string): Set<string> {
    return new Set(this.lookUp(form).flatMap(entry => entry.readings.map(toHiragana)));
  }

  /** Prefer a matching part of speech to a more frequent homophone (e.g. the particle は
   * is not a tooth). Never silently switch to a different reading to fill a missing gloss. */
  glossFor(lemma: string, reading: string | null, partOfSpeech: string): string | null {
    const category: Record<string, RegExp> = {
      動詞: /^v/u, 助動詞: /^(aux|cop)/u, 名詞: /^(n|pn|num|adv|ctr|suf|adj-na|vs)/u,
      形容詞: /^adj/u, 副詞: /^adv/u, 助詞: /^prt/u, 感動詞: /^int/u, 接続詞: /^conj/u,
    };
    const compatible = category[partOfSpeech];
    const candidates = this.lookUp(lemma).filter(entry =>
      entry.glosses.length && (!reading || entry.readings.some(candidate => toHiragana(candidate) === toHiragana(reading)))
    ).sort((first, second) => first.rarity - second.rarity);
    const match = compatible ? candidates.find(entry => compatible.test(entry.partOfSpeech)) : candidates[0];
    if (match) return match.glosses.join('; ');
    // A dictionary noun should not masquerade as the meaning of a grammatical ending.
    if (partOfSpeech === '助詞' || partOfSpeech === '助動詞' || partOfSpeech === '数詞') return null;
    return candidates.length === 1 ? candidates[0].glosses.join('; ') : null;
  }

  /** The entry for a form read a certain way, the commonest first. */
  findEntry(form: string, reading: string | null): DictionaryEntry | undefined {
    const entries = this.lookUp(form).toSorted((first, second) => first.rarity - second.rarity);

    if (reading === null) {
      return entries[0];
    }

    const hiragana = toHiragana(reading);

    return entries.find(entry => entry.readings.some(candidate => toHiragana(candidate) === hiragana));
  }
}
