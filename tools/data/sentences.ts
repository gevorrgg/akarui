import type { ExampleSentence, Character } from '../../engine/content/types.ts';
import { isKanji, toHiragana } from '../../engine/core/kana.ts';
import { alignInflectedForm, toMarkup } from './furigana.ts';
import type { SourceFiles } from './sources.ts';
import { UNSUITABLE_TOPIC, type DictionaryWord } from './words.ts';

const SENTENCES_PER_WORD = 2;
const IDEAL_LENGTH = 15;
const GRIM_TOPIC = /\b(kill|murder|died?|dead|damn|hell)\b/i;

/** One word of the corpus index: "思う[01]{思った}~" is headword, sense, form in the sentence, checked mark. */
const INDEXED_WORD = /^(?<headword>[^([{~]+)(?:\((?<reading>[^)]*)\))?(?:\[\d+\])?(?:\{(?<form>[^}]*)\})?(?<checked>~)?/;

interface SentenceToken {
  text: string;
  headword: string | null;
  reading: string | null;
  isChecked: boolean;
}

interface RankedSentence extends ExampleSentence {
  penalty: number;
}

/** Matches the index line to the sentence, keeping the text in between. */
function tokenize(japanese: string, indexLine: string): SentenceToken[] | null {
  const tokens: SentenceToken[] = [];
  let position = 0;

  function addPlainText(end: number) {
    if (end > position) {
      tokens.push({ text: japanese.slice(position, end), headword: null, reading: null, isChecked: false });
    }
  }

  for (const indexedWord of indexLine.split(/\s+/).filter(Boolean)) {
    const groups = indexedWord.match(INDEXED_WORD)?.groups;

    if (!groups) {
      return null;
    }

    const form = groups.form ?? groups.headword;
    const start = japanese.indexOf(form, position);

    if (start < 0) {
      return null;
    }

    addPlainText(start);
    const isEntryNumber = groups.reading?.startsWith('#');
    const reading = isEntryNumber ? null : groups.reading ?? null;
    tokens.push({ text: form, headword: groups.headword, reading, isChecked: Boolean(groups.checked) });
    position = start + form.length;
  }

  addPlainText(japanese.length);

  return tokens;
}

function renderToken(token: SentenceToken, words: Map<string, DictionaryWord>): string | null {
  const hasKanji = [...token.text].some(isKanji);

  if (!hasKanji) {
    return token.text;
  }

  const word = token.headword ? words.get(token.headword) : undefined;

  if (!word) {
    return null;
  }

  const hasDifferentReading = token.reading !== null && toHiragana(token.reading) !== toHiragana(word.reading);

  if (hasDifferentReading) {
    return null;
  }

  const isDictionaryForm = token.text === token.headword;
  const segments = isDictionaryForm ? word.segments : alignInflectedForm(word.segments, token.text);

  return segments && toMarkup(segments);
}

function isSuitable(japanese: string, translation: string): boolean {
  const hasGoodLength = japanese.length >= 7 && japanese.length <= 30 && translation.length <= 95;
  const hasSafeTopic = !UNSUITABLE_TOPIC.test(translation) && !GRIM_TOPIC.test(translation);

  return hasGoodLength && hasSafeTopic;
}

/** Levels run from 5 (easiest) to 0, so the hardest kanji has the lowest level. */
function getHardestLevel(text: string, kanji: Map<string, Character>): number {
  const levels = [...text].flatMap(letter => kanji.get(letter)?.level ?? []);

  return levels.length > 0 ? Math.min(...levels) : 5;
}

export function findSentences(sources: SourceFiles, words: Map<string, DictionaryWord>, kanji: Map<string, Character>): Map<string, ExampleSentence[]> {
  const lines = sources.readCompressedText('examples.utf.gz').split('\n');
  const candidates = new Map<string, RankedSentence[]>();

  for (let lineIndex = 0; lineIndex + 1 < lines.length; lineIndex += 2) {
    const [japanese, translation] = lines[lineIndex].replace(/^A: /, '').split('#ID=')[0].split('\t');

    if (!translation || !isSuitable(japanese, translation)) {
      continue;
    }

    const tokens = tokenize(japanese, lines[lineIndex + 1].replace(/^B: /, ''));
    const renderedTokens = tokens?.map(token => renderToken(token, words));
    const isFullyReadable = renderedTokens?.every(token => token !== null);

    if (!tokens || !renderedTokens || !isFullyReadable) {
      continue;
    }

    const sentenceLevel = getHardestLevel(japanese, kanji);

    tokens.forEach((token, tokenIndex) => {
      const isKanjiWord = token.headword !== null && words.has(token.headword) && renderedTokens[tokenIndex] !== token.text;

      if (!isKanjiWord) {
        return;
      }

      const markup = renderedTokens.map((rendered, index) => (index === tokenIndex ? `[${rendered}]` : rendered)).join('');
      const extraDifficulty = Math.max(0, getHardestLevel(token.headword!, kanji) - sentenceLevel);
      const checkedBonus = token.isChecked ? 3 : 0;
      const lengthPenalty = Math.abs(japanese.length - IDEAL_LENGTH) / 6;
      const penalty = extraDifficulty * 2 + lengthPenalty - checkedBonus;

      const sentences = candidates.get(token.headword!) ?? [];
      sentences.push({ markup, translation, penalty });
      candidates.set(token.headword!, sentences);
    });
  }

  const bestSentences = new Map<string, ExampleSentence[]>();

  for (const [word, sentences] of candidates) {
    const best = sentences.sort((first, second) => first.penalty - second.penalty).slice(0, SENTENCES_PER_WORD);
    bestSentences.set(word, best.map(({ markup, translation }) => ({ markup, translation })));
  }

  return bestSentences;
}
