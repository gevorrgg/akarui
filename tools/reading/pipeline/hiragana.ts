import { toHiragana, toRomaji } from '../../../engine/core/kana.ts';
import type { TextAnalyzer } from './analyzer.ts';
import { readCount } from './counters.ts';
import { estimateReadingMinutes, practiceLevel, type DifficultyEstimate } from './difficulty.ts';
import type { AnalyzedText, ReadingLevel, SourceText } from './types.ts';

export interface HiraganaEdition {
  title: string;
  excerpt: string;
  level: ReadingLevel;
  minutes: number;
  /** Changed visible pieces only. Keys refer to the original UTF-16 body, not the kana output. */
  projection: Record<number, { text: string; romaji: string }>;
}

// Preserve punctuation and the prolonged sound mark. No residual numerals, Roman letters,
// kanji, katakana or iteration marks with unclear readings may slip into a practice edition.
const readable = /^[ぁ-ゖー\p{P}\p{Z}\s]*$/u;

/** Apply only non-overlapping readings to original spans; the intervening kana are okurigana,
 * not part of a kanji-by-kanji expansion. A source ruby can cover several tokenizer words. */
export function projectBody(analysis: AnalyzedText): { text: string; projection: HiraganaEdition['projection'] } | undefined {
  const { body, tokens, ruby } = analysis;
  const projection: HiraganaEdition['projection'] = {};
  const output: string[] = [];
  let cursor = 0;
  let rubyIndex = 0;
  for (let index = 0; index < tokens.length; index++) {
    const token = tokens[index];
    const start = token.start;
    let end = start + token.length;
    const annotations = [];
    while (rubyIndex < ruby.length && ruby[rubyIndex].start < end) {
      const annotation = ruby[rubyIndex++];
      if (annotation.start < start || annotation.confidence === 'analyzer') return;
      annotations.push({ offset: annotation.start - start, length: annotation.length, reading: annotation.reading });
      end = Math.max(end, annotation.start + annotation.length);
      while (index + 1 < tokens.length && tokens[index + 1].start < end) {
        index++;
        end = Math.max(end, tokens[index].start + tokens[index].length);
      }
    }

    const original = body.slice(start, end);
    const count = token.vocabulary?.partOfSpeech === '数詞' ? readCount(original) : undefined;
    if (annotations.length === 0 && token.ruby) {
      if (token.rubyConfidence === 'analyzer' && !count) return;
      annotations.push(...token.ruby);
    }
    let spelling = '';
    let position = 0;
    for (const annotation of annotations) {
      if (annotation.offset < position || !annotation.reading) return;
      spelling += original.slice(position, annotation.offset) + annotation.reading;
      position = annotation.offset + annotation.length;
    }
    const text = toHiragana(count?.pronunciation ?? (spelling + original.slice(position)));
    if (!readable.test(text)) return;
    if (text !== original) projection[start] = { text, romaji: count?.romaji ?? toRomaji(text) };
    output.push(body.slice(cursor, start), text);
    cursor = end;
  }
  output.push(body.slice(cursor));
  const text = output.join('');
  return readable.test(text) ? { text, projection } : undefined;
}

/** No partial conversions. Only material with a supported reading for every target can be offered. */
export function hiraganaEdition(source: SourceText, analysis: AnalyzedText, difficulty: DifficultyEstimate, analyzer: TextAnalyzer): HiraganaEdition | undefined {
  if (analysis.statistics.unreadKanji) return;
  const projected = projectBody(analysis);
  if (!projected) return;
  let title = toHiragana(source.titleReading || source.title);
  if (!readable.test(title)) {
    const titleAnalysis = analyzer.analyze({ ...source, paragraphs: [source.title], headingIndexes: [], sourceRuby: [], alignments: [] });
    const titleReading = projectBody(titleAnalysis);
    if (!titleReading) return;
    title = titleReading.text;
  }
  const level = practiceLevel(difficulty);
  const letters = projected.text.match(/[ぁ-ゖー]/gu)?.length ?? 0;
  if (!letters) return;
  const excerpt = projected.text.replace(/\s+/gu, ' ').trim();
  return {
    title, projection: projected.projection, level, minutes: estimateReadingMinutes(letters, level),
    excerpt: excerpt.length > 120 ? excerpt.slice(0, 120) + '…' : excerpt,
  };
}
