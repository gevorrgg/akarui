/**
 * Collections kept as plain files in content-sources/reading/<collection>/: a collection.json that
 * states the source and its licence once, and .txt files holding the texts. A new collection needs
 * only a new folder; nothing in the build or the apps changes. See content-sources/reading/README.md.
 *
 * A text in a .txt file:
 *
 *   ===
 *   id: n5-0001
 *   title: わたしの へや
 *   title-en: My room
 *   level: 5                       (optional: the level it was written or graded for)
 *   source-level: N5               (optional: a level the source itself states)
 *   categories: daily-life, family
 *   tags: room, description
 *   author: …                      (optional: else the collection's)
 *   url: …                         (optional: else the collection's)
 *   translation: …                 (optional)
 *   ---
 *   The body. One paragraph per line; an empty line between groups of paragraphs.
 *   # A line starting with "# " is a heading.
 *   Readings the source gives can be written {漢字|かんじ}.
 */
import { existsSync, readdirSync, readFileSync, statSync } from 'node:fs';
import { join } from 'node:path';
import { translatedPassages } from './translationSource.ts';
import { normalizeLine } from './aozoraText.ts';
import type { ContentOrigin, Contributor, ReadingLevel, SourceText } from '../pipeline/types.ts';

export interface CollectionManifest {
  id: string;
  name: string;
  url: string;
  origin: ContentOrigin;
  licence: string;
  licenceUrl?: string;
  attribution: string;
  notes?: string;
  contributors: Contributor[];
}

export interface LoadedCollection {
  manifest: CollectionManifest;
  texts: SourceText[];
  problems: string[];
}

function parseHeader(lines: string[]): Record<string, string> {
  const header: Record<string, string> = {};

  for (const line of lines) {
    const separator = line.indexOf(':');

    if (separator > 0) {
      header[line.slice(0, separator).trim().toLowerCase()] = line.slice(separator + 1).trim();
    }
  }

  return header;
}

function parseBody(lines: string[]): Pick<SourceText, 'paragraphs' | 'headingIndexes' | 'sourceRuby'> {
  const paragraphs: string[] = [];
  const headingIndexes: number[] = [];
  const sourceRuby: SourceText['sourceRuby'] = [];
  let offset = 0;

  for (const rawLine of lines) {
    const isHeading = rawLine.startsWith('# ');
    const withRuby = isHeading ? rawLine.slice(2) : rawLine;
    let text = '';
    const lineRuby: SourceText['sourceRuby'] = [];

    for (const part of withRuby.split(/(\{[^{}|]+\|[^{}|]+\})/u)) {
      const ruby = part.match(/^\{([^{}|]+)\|([^{}|]+)\}$/u);

      if (ruby) {
        lineRuby.push({ start: text.length, length: ruby[1].length, reading: ruby[2] });
        text += ruby[1];
      } else {
        text += part;
      }
    }

    const { text: normalized, removedPrefix } = normalizeLine(text);
    const previousIsBlank = paragraphs.length === 0 || paragraphs.at(-1) === '';

    if (normalized === '' && previousIsBlank) {
      continue;
    }

    if (isHeading && normalized) {
      headingIndexes.push(paragraphs.length);
    }

    for (const ruby of lineRuby) {
      sourceRuby.push({ ...ruby, start: offset + ruby.start - removedPrefix });
    }

    paragraphs.push(normalized);
    offset += normalized.length + 1;
  }

  while (paragraphs.at(-1) === '') {
    paragraphs.pop();
  }

  return { paragraphs, headingIndexes, sourceRuby };
}

function toLevel(value: string | undefined): ReadingLevel | undefined {
  if (value === undefined || value === '') {
    return undefined;
  }

  const level = Number(value);

  return [0, 1, 2, 3, 4, 5, 6].includes(level) ? (level as ReadingLevel) : undefined;
}

function list(value: string | undefined): string[] {
  return (value ?? '').split(',').map(item => item.trim()).filter(Boolean);
}

export function loadCollection(directory: string, importDate: string): LoadedCollection {
  const manifest = JSON.parse(readFileSync(join(directory, 'collection.json'), 'utf-8')) as CollectionManifest;
  const texts: SourceText[] = [];
  const problems: string[] = [];
  const files = readdirSync(directory).filter(name => name.endsWith('.txt')).sort();

  for (const fileName of files) {
    const content = readFileSync(join(directory, fileName), 'utf-8').replace(/\r\n?/gu, '\n');
    const revision = statSync(join(directory, fileName)).mtime.toISOString().slice(0, 10);

    for (const block of content.split(/^===\s*$/mu).map(part => part.trim()).filter(Boolean)) {
      const [headerPart, ...bodyParts] = block.split(/^---\s*$/mu);
      const header = parseHeader(headerPart.split('\n'));

      if (!header.id || !header.title || bodyParts.length === 0) {
        problems.push(`${fileName}: a text without id, title or body`);
        continue;
      }

      const author = header.author ? [{ name: header.author, role: 'author' as const }] : manifest.contributors;

      const body = parseBody(bodyParts.join('---').trim().split('\n'));
      texts.push({
        uid: `${manifest.id}:${header.id}`,
        sourceId: manifest.id,
        sourceReference: header.id,
        sourceUrl: header.url ?? manifest.url,
        title: header.title,
        titleEnglish: header['title-en'],
        contributors: author,
        origin: manifest.origin,
        licence: manifest.licence,
        licenceUrl: manifest.licenceUrl,
        attribution: manifest.attribution,
        publication: { collection: manifest.name, file: fileName },
        processingNotes: [`Imported ${importDate} from content-sources/reading/${manifest.id}/${fileName}.`, ...(manifest.notes ? [manifest.notes] : [])],
        ...body,
        sourceLevel: header['source-level'],
        assignedLevel: toLevel(header.level),
        statedCategories: list(header.categories),
        tags: list(header.tags),
        translation: header.translation,
        ...translatedPassages(join(directory, 'translations'), header.id, body.paragraphs),
        sourceRevision: revision,
      });
    }
  }

  return { manifest, texts, problems };
}

export function loadAllCollections(sourcesDirectory: string, importDate: string): LoadedCollection[] {
  if (!existsSync(sourcesDirectory)) {
    return [];
  }

  return readdirSync(sourcesDirectory)
    .filter(name => existsSync(join(sourcesDirectory, name, 'collection.json')))
    .sort()
    .map(name => loadCollection(join(sourcesDirectory, name), importDate));
}
