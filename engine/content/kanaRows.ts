/** The order shared by the content builder, Lessons and ordinary study sessions. */
import { toHiragana, toKatakana } from '../core/kana.ts';
import type { KanaGroup, Script } from './types.ts';

export type KanaScript = Exclude<Script, 'kanji'>;

/** Combined sounds such as きゃ occupy one place in a row, not two. */
export interface KanaRow {
  script: KanaScript;
  group: KanaGroup;
  symbols: string[];
}

/** One lesson: first a base row, then its voiced and half-voiced variants, if any. */
export interface KanaFamily {
  rows: KanaRow[];
  symbols: string[];
}

const BASIC_ROWS = ['あいうえお', 'かきくけこ', 'さしすせそ', 'たちつてと', 'なにぬねの', 'はひふへほ', 'まみむめも', 'やゆよ', 'らりるれろ', 'わをん'];
const VOICED_ROWS = ['がぎぐげご', 'ざじずぜぞ', 'だぢづでど', 'ばびぶべぼ', 'ぱぴぷぺぽ'];
const COMBINED_STEMS = 'きしちにひみりぎじびぴ';
const BASE_ROW: Record<string, string> = {
  が: 'か', ざ: 'さ', だ: 'た', ば: 'は', ぱ: 'は',
  ぎゃ: 'きゃ', じゃ: 'しゃ', びゃ: 'ひゃ', ぴゃ: 'ひゃ',
};

function createRows(script: KanaScript): KanaRow[] {
  function row(group: KanaGroup, hiragana: string[]): KanaRow {
    return { script, group, symbols: script === 'katakana' ? hiragana.map(toKatakana) : hiragana };
  }

  return [
    ...BASIC_ROWS.map(symbols => row('basic', [...symbols])),
    ...VOICED_ROWS.map(symbols => row('voiced', [...symbols])),
    ...[...COMBINED_STEMS].map(stem => row('combined', [stem + 'ゃ', stem + 'ゅ', stem + 'ょ'])),
  ];
}

const ROWS = { hiragana: createRows('hiragana'), katakana: createRows('katakana') };
const ROW_BY_SYMBOL = new Map(Object.values(ROWS).flat().flatMap(row => row.symbols.map(symbol => [symbol, row] as const)));

/** The chart on Cards and in the content file keeps the original three separate groups. */
export function getKanaRows(script: KanaScript, groups?: KanaGroup[]): KanaRow[] {
  return ROWS[script].filter(row => !groups || groups.includes(row.group));
}

export function findKanaRow(symbol: string): KanaRow | undefined {
  return ROW_BY_SYMBOL.get(symbol);
}

/**
 * Read pasted kana in the learner's order. Match a whole sound before its first letter:
 * きゃ and き are separate cards. Ignore separators, other scripts and repeats.
 */
export function readKanaSymbols(text: string, script: KanaScript): string[] {
  const symbols = new Set<string>();
  const normalized = text.normalize('NFKC');

  for (let index = 0; index < normalized.length; index++) {
    const pair = normalized.slice(index, index + 2);

    if (pair.length === 2 && findKanaRow(pair)?.script === script) {
      symbols.add(pair);
      index++;
    } else if (findKanaRow(normalized[index])?.script === script) {
      symbols.add(normalized[index]);
    }
  }

  return [...symbols];
}

/** Only rows that repeat a base form with dakuten or handakuten are derived, including ぎゃ and ぴゃ. */
export function isDerivedKana(symbol: string): boolean {
  const row = findKanaRow(symbol);

  return row !== undefined && BASE_ROW[toHiragana(row.symbols[0])] !== undefined;
}

/** In the chart, base rows already come before their variants in both scripts. */
function groupIntoLessons(script: KanaScript): KanaFamily[] {
  const families = new Map<string, KanaFamily>();

  for (const row of ROWS[script]) {
    const first = toHiragana(row.symbols[0]);
    const key = BASE_ROW[first] ?? first;
    const family: KanaFamily = families.get(key) ?? { rows: [], symbols: [] };
    family.rows.push(row);
    family.symbols.push(...row.symbols);
    families.set(key, family);
  }

  return [...families.values()];
}

const FAMILIES = { hiragana: groupIntoLessons('hiragana'), katakana: groupIntoLessons('katakana') };

export function getKanaFamilies(script: KanaScript): KanaFamily[] {
  return FAMILIES[script];
}

export function findKanaFamily(symbol: string): KanaFamily | undefined {
  const row = findKanaRow(symbol);

  return row && FAMILIES[row.script].find(family => family.rows.includes(row));
}

/** Filtering comes after grouping: voiced-only still starts with が, basic-only skips it. */
export function getStudyKanaRows(script: KanaScript, groups?: KanaGroup[]): KanaRow[] {
  return FAMILIES[script].flatMap(family => family.rows.filter(row => !groups || groups.includes(row.group)));
}

/** A row stays next until its last card has been confirmed, even after an interrupted session. */
export function getNextKanaRow(script: KanaScript, groups: KanaGroup[], isIntroduced: (symbol: string) => boolean): KanaRow | undefined {
  return getStudyKanaRows(script, groups).find(row => row.symbols.some(symbol => !isIntroduced(symbol)));
}
