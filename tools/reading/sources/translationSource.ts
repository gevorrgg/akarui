import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import type { SourceText } from '../pipeline/types.ts';

type AlignedSentence = [source: string, translation: string, phrases?: [string, string][]];

/** Ordered source quotes must account for the entire edition, including repeated dialogue. The
 * resulting half-open ranges use the same UTF-16 coordinates as ruby, never visual line numbers. */
export function alignTranslation(body: string, sentences: AlignedSentence[]): Pick<SourceText, 'translation' | 'alignments'> {
  const alignments: NonNullable<SourceText['alignments']> = [];
  let cursor = 0;

  function align(source: string, start: number, translation: string, sentence: boolean) {
    const content = source.replace(/^[\s\p{P}]+|[\s\p{P}]+$/gu, '');
    if (!content || !translation?.trim()) throw new Error('Empty translation or passage: ' + source);
    const offset = start + source.indexOf(content);
    alignments.push({ start: offset, end: offset + content.length, translation, sentence });
  }

  for (const [source, translation, phrases] of sentences) {
    while (/\s/u.test(body[cursor] ?? '')) cursor++;
    if (!body.startsWith(source, cursor)) throw new Error('Missing or out-of-order translation at ' + cursor + ': ' + source);
    align(source, cursor, translation, true);
    for (const [phrase, english] of phrases ?? []) {
      const position = source.indexOf(phrase);
      if (position < 0 || position !== source.lastIndexOf(phrase)) throw new Error('Missing or ambiguous phrase: ' + phrase);
      align(phrase, cursor + position, english, false);
    }
    cursor += source.length;
  }
  if (body.slice(cursor).trim()) throw new Error('Translation ends before the text: ' + body.slice(cursor, cursor + 40));
  return { translation: sentences.map(([, english]) => english).join(' '), alignments };
}

export function translatedPassages(directory: string, id: string, paragraphs: string[]): Pick<SourceText, 'translation' | 'alignments'> {
  if (!/^[a-zA-Z0-9_-]+$/u.test(id)) return {};
  const path = join(directory, id + '.json');
  if (!existsSync(path)) return {};
  return alignTranslation(paragraphs.join('\n'), JSON.parse(readFileSync(path, 'utf8')));
}
