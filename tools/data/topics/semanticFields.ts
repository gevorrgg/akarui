import { createHash } from 'node:crypto';
import { readFileSync } from 'node:fs';
import { DECK_TOPICS } from '../../../engine/content/deckTopics.ts';

export interface Theme {
  level: number;
  pathTopic: string;
  name: string;
  families: Family[];
}

export interface Family {
  key: string;
  title: string;
  fields: string[];
}

/** Invalidate stale semantic annotations if the primary dictionary sense or reading changes. */
export function dictionaryKey(reading: string, meaning: string): string {
  return createHash('sha256').update(reading + '\t' + meaning).digest('hex').slice(0, 12);
}

function readLines(file: string): string[] {
  return readFileSync(new URL(file, import.meta.url), 'utf8').split(/\r?\n/).filter(line => line && !line.startsWith('#'));
}

/** The only permitted links are from a heading to flat lessons to dictionary entries. */
export function readThemes(): Theme[] {
  const themes: Theme[] = [];
  const pathTopics = new Set(['numbers', ...DECK_TOPICS.map(topic => topic.id)]);
  const seen = new Set<string>();
  for (const line of [...readLines('themes.txt'), ...readLines('moreThemes.txt')]) {
    const [identifier, ...words] = line.split(' ');
    if (/^\d{3}$/.test(identifier)) {
      const [pathTopic, ...heading] = words;
      if (!pathTopics.has(pathTopic) || heading.length === 0) throw new Error('Invalid topic: ' + line);
      themes.push({ level: Number(identifier), pathTopic, name: heading.join(' '), families: [] });
      continue;
    }
    const fields = identifier.split(',');
    for (const field of fields) {
      if (seen.has(field)) throw new Error('Overlapping semantic fields: ' + line);
      seen.add(field);
    }
    themes.at(-1)!.families.push({ key: fields[0], fields, title: words.join(' ') });
  }
  return themes;
}

export function readClassifications() {
  return new Map(readLines('fields.tsv').map(line => {
    const [text, sense, ...matches] = line.split('\t');
    return [text, { sense, matches }];
  }));
}
