/**
 * How each phrase is said: its moras and its pitch accent. The accent comes from Kanjium's list where
 * the word is in it, otherwise from the engine's own dictionary. The engine reads the written word
 * (子牛, 思う), since kana alone does not tell a long vowel from two; its reading is only used when it
 * is the phrase's own reading.
 */
import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { dirname } from 'node:path';
import { toHiragana, toKatakana } from '../../engine/core/kana.ts';
import { analyzeKana, analyzeText } from './voicevox.ts';
import type { AccentPhrase } from './voicevox.ts';
import type { SpokenPhrase } from './phrases.ts';

const ACCENTS_ADDRESS = 'https://raw.githubusercontent.com/mvf/kanjium/master/data/source_files/raw/accents.txt';

const VOWEL_ROWS: Record<string, string> = {
  ア: 'アカサタナハマヤラワガザダバパァャヮ',
  イ: 'イキシチニヒミリギジヂビピィ',
  ウ: 'ウクスツヌフムユルグズヅブプゥュヴ',
  エ: 'エケセテネヘメレゲゼデベペェ',
  オ: 'オコソトノホモヨロヲゴゾドボポォョ',
};
/** Kana written differently and said the same. */
const SAME_SOUNDS: Record<string, string> = { ヂ: 'ジ', ヅ: 'ズ', ヲ: 'オ' };

export interface AccentList {
  /** By written word and reading. */
  byWord: Map<string, number>;
  /** By reading alone, only where every word with that reading has the same accent. */
  byReading: Map<string, number>;
}

/** The usual accent of each word: 0 when the pitch does not fall, else the mora it falls after. */
export async function loadAccents(cacheFile: string): Promise<AccentList> {
  if (!existsSync(cacheFile)) {
    const response = await fetch(ACCENTS_ADDRESS);

    if (!response.ok) {
      throw new Error(`The accent list could not be downloaded: ${response.status}`);
    }

    mkdirSync(dirname(cacheFile), { recursive: true });
    writeFileSync(cacheFile, await response.text());
  }

  const byWord = new Map<string, number>();
  const accentsOfReading = new Map<string, Set<number>>();

  for (const line of readFileSync(cacheFile, 'utf8').split(/\r?\n/)) {
    const [word, reading, accentText = ''] = line.split('\t');
    // Several accents may be listed ("0,2", "(名)1"); the first is the usual one.
    const usualAccent = /\d+/.exec(accentText)?.[0];

    if (usualAccent === undefined) {
      continue;
    }

    const spokenReading = toHiragana(reading || word);
    const accentsSoFar = accentsOfReading.get(spokenReading) ?? new Set();
    accentsSoFar.add(Number(usualAccent));
    accentsOfReading.set(spokenReading, accentsSoFar);
    byWord.set(accentKey(word, spokenReading), Number(usualAccent));
  }

  const agreedReadings = [...accentsOfReading].filter(([, accents]) => accents.size === 1);
  const byReading = new Map(agreedReadings.map(([reading, accents]) => [reading, [...accents][0]]));

  return { byWord, byReading };
}

function accentKey(word: string, reading: string): string {
  return `${word}|${toHiragana(reading)}`;
}

export function splitIntoMoras(kana: string): string[] {
  return toKatakana(kana).match(/.[ァィゥェォャュョヮ]?/gu) ?? [];
}

function findVowel(mora: string): string {
  const lastKana = mora.at(-1) ?? '';
  const row = Object.entries(VOWEL_ROWS).find(([, kana]) => kana.includes(lastKana));

  return row?.[0] ?? '';
}

/** The kana as they sound, so that two spellings of one sound compare as equal: センセイ → センセエ. */
export function toSound(kana: string): string {
  let previousVowel = '';
  let sound = '';

  for (const mora of splitIntoMoras(kana)) {
    const isLongO = previousVowel === 'オ' && mora === 'ウ';
    const isLongE = previousVowel === 'エ' && mora === 'イ';
    const isLengthened = isLongO || isLongE || mora === 'ー';
    const spokenMora = isLengthened ? previousVowel : SAME_SOUNDS[mora] ?? mora;

    sound += spokenMora;
    previousVowel = findVowel(spokenMora);
  }

  return sound;
}

/** The accent listed for this very word, 神 read かみ. */
export function findAccentOfWord(writtenForm: string, reading: string, accents: AccentList): number | undefined {
  return accents.byWord.get(accentKey(writtenForm, reading));
}

export function findListedAccent(phrase: SpokenPhrase, accents: AccentList): number | undefined {
  const candidates = [...phrase.writtenForms, phrase.reading];
  const listedForm = candidates.find(form => findAccentOfWord(form, phrase.reading, accents) !== undefined);

  if (listedForm === undefined) {
    return accents.byReading.get(toHiragana(phrase.reading));
  }

  return findAccentOfWord(listedForm, phrase.reading, accents);
}

/** The engine's analysis of the first spelling that it reads as the phrase should be read. */
async function findMatchingAnalysis(phrase: SpokenPhrase, voice: number): Promise<AccentPhrase[] | null> {
  const wantedSound = toSound(phrase.reading);
  // は and へ alone are read as particles in hiragana, and as letters in katakana.
  const spellings = [...phrase.writtenForms, phrase.reading, toKatakana(phrase.reading)];

  for (const spelling of spellings) {
    const analysis = await analyzeText(spelling, voice);
    const readKana = analysis.flatMap(part => part.moras).map(mora => mora.text).join('');

    if (toSound(readKana) === wantedSound) {
      return analysis;
    }
  }

  return null;
}

/** The accent phrase with the pitch falling where the list says. */
function applyAccent(analysis: AccentPhrase[], listedAccent: number): AccentPhrase[] {
  const moras = analysis.flatMap(part => part.moras);
  const isFlat = listedAccent === 0 || listedAccent > moras.length;
  const accent = isFlat ? moras.length : listedAccent;

  return [{ moras, accent, pause_mora: null, is_interrogative: false }];
}

export async function pronounce(phrase: SpokenPhrase, accents: AccentList, voice: number): Promise<AccentPhrase[]> {
  const matchingAnalysis = await findMatchingAnalysis(phrase, voice);
  const analysis = matchingAnalysis ?? await analyzeKana(splitIntoMoras(toSound(phrase.reading)), 1, voice);
  const listedAccent = findListedAccent(phrase, accents);

  return listedAccent === undefined ? analysis : applyAccent(analysis, listedAccent);
}
