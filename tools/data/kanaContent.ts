import type { Character, KanaFile, KanaGroup, Script, Word } from '../../engine/content/types.ts';
import { toKatakana, toRomaji } from '../../engine/core/kana.ts';
import { CONFUSABLE_KANA_GROUPS } from './curated.ts';
import { findConfusable } from './similarity.ts';
import { getDrawingFileName, readDrawing } from './strokes.ts';
import type { DictionaryWord } from './words.ts';

const BASIC = 'あいうえおかきくけこさしすせそたちつてとなにぬねのはひふへほまみむめもやゆよらりるれろわをん';
const VOICED = 'がぎぐげござじずぜぞだぢづでどばびぶべぼぱぴぷぺぽ';
const GLIDE_STEMS = 'きしちにひみりぎじびぴ';
const WORDS_PER_KANA = 8;

const GROUPS: Record<KanaGroup, string[]> = {
  basic: [...BASIC],
  voiced: [...VOICED],
  combined: [...GLIDE_STEMS].flatMap(stem => ['ゃ', 'ゅ', 'ょ'].map(glide => stem + glide)),
};

function createKana(symbol: string, script: Script, group: KanaGroup): Character {
  return {
    symbol, script, kanaGroup: group,
    romaji: symbol === 'を' || symbol === 'ヲ' ? 'wo' : toRomaji(symbol),
    meanings: [], onReadings: [], kunReadings: [], rareOnReadings: [], rareKunReadings: [],
    strokeCount: 0, similar: findConfusable(symbol, CONFUSABLE_KANA_GROUPS), wordTexts: [],
    level: 5, schoolGrade: 0, frequencyRank: 0, radical: '', components: [], parts: [], phoneticComponent: '',
  };
}

function containsKana(word: string, symbol: string): boolean {
  const position = word.indexOf(symbol);
  const isPartOfCombinedSound = position >= 0 && symbol.length === 1 && /[ゃゅょャュョ]/.test(word[position + 1] ?? '');

  const isParticle = symbol === 'を' || symbol === 'ヲ';

  return position >= 0 && !isPartOfCombinedSound && !isParticle;
}

function estimateDifficulty(word: DictionaryWord): number {
  const isProperName = /^[A-Z]/.test(word.meanings[0]);

  return word.text.length * 4 + word.rarity + (isProperName ? 60 : 0);
}

export function buildKanaContent(drawings: Map<string, string>, kanaWords: DictionaryWord[]): KanaFile {
  const characters: Character[] = [];
  const strokes: Record<string, string[]> = {};
  const usedWords = new Map<string, Word>();

  const byDifficulty = kanaWords.toSorted((first, second) => estimateDifficulty(first) - estimateDifficulty(second));
  const easiestFirst = [...Map.groupBy(byDifficulty, word => word.text).values()].map(([commonestMeaning]) => commonestMeaning);

  for (const script of ['hiragana', 'katakana'] as const) {
    for (const [group, symbols] of Object.entries(GROUPS) as [KanaGroup, string[]][]) {
      for (const hiragana of symbols) {
        const symbol = script === 'katakana' ? toKatakana(hiragana) : hiragana;
        const kana = createKana(symbol, script, group);

        if (symbol.length === 1) {
          const drawing = readDrawing(symbol, drawings.get(getDrawingFileName(symbol))!);
          strokes[symbol] = drawing.strokePaths;
          kana.strokeCount = drawing.strokePaths.length;
        }

        const words = easiestFirst.filter(word => containsKana(word.text, symbol)).slice(0, WORDS_PER_KANA);
        kana.wordTexts = words.map(word => word.text);

        for (const { text, reading, meanings, wordClass } of words) {
          usedWords.set(text, { text, reading, meanings, wordClass, markup: text, kanjiReadings: {}, sentences: [] });
        }

        characters.push(kana);
      }
    }
  }

  return { characters, strokes, words: [...usedWords.values()] };
}
