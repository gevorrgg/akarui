import { existsSync, mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { gunzipSync } from 'node:zlib';
import { unzipSync } from 'fflate';

const DICTIONARY_SERVER = 'http://ftp.edrdg.org/pub/Nihongo/';

const SOURCE_URLS = {
  'kradfile.gz': `${DICTIONARY_SERVER}kradfile.gz`,
  'JMdict_e.gz': `${DICTIONARY_SERVER}JMdict_e.gz`,
  'examples.utf.gz': `${DICTIONARY_SERVER}examples.utf.gz`,
  'kanjidic2.xml.gz': `${DICTIONARY_SERVER}kanjidic2.xml.gz`,
  // Used only for the community assignment of kanji to levels N5 to N1.
  'kanji.json': 'https://raw.githubusercontent.com/davidluzgouveia/kanji-data/master/kanji.json',
  'kanjivg.zip': 'https://codeload.github.com/KanjiVG/kanjivg/zip/refs/heads/master',
} as const;

type SourceName = keyof typeof SOURCE_URLS;

export class SourceFiles {
  private readonly directory: string;

  constructor(directory: string) {
    this.directory = directory;
  }

  /** @param names Only these files. Without it, all of them. */
  async downloadMissingFiles(names = Object.keys(SOURCE_URLS) as SourceName[]): Promise<void> {
    mkdirSync(this.directory, { recursive: true });

    for (const name of names) {
      const url = SOURCE_URLS[name];
      const path = join(this.directory, name);

      if (existsSync(path)) {
        continue;
      }

      console.log(`Downloading ${name}`);
      const response = await fetch(url);

      if (!response.ok) {
        throw new Error(`Could not download ${url}: ${response.status}`);
      }

      const content = await response.arrayBuffer();
      writeFileSync(path, Buffer.from(content));
    }
  }

  readBytes(name: SourceName): Buffer {
    return readFileSync(join(this.directory, name));
  }

  readCompressedText(name: SourceName, encoding = 'utf-8'): string {
    const bytes = gunzipSync(this.readBytes(name));

    return new TextDecoder(encoding).decode(bytes);
  }

  readStrokeDrawings(): Map<string, string> {
    const archive = unzipSync(this.readBytes('kanjivg.zip'), {
      filter: file => file.name.includes('/kanji/'),
    });
    const decoder = new TextDecoder();
    const drawings = new Map<string, string>();

    for (const [path, bytes] of Object.entries(archive)) {
      const fileName = path.slice(path.lastIndexOf('/') + 1);
      drawings.set(fileName, decoder.decode(bytes));
    }

    return drawings;
  }
}

/** All contents of <tag …>…</tag>, for the flat and regular dictionary files. */
export function readTags(xml: string, tag: string): string[] {
  const matches = xml.matchAll(new RegExp(`<${tag}(?: [^>]*)?>([^<]*)</${tag}>`, 'g'));

  return [...matches].map(match => decodeEntities(match[1]));
}

export function decodeEntities(text: string): string {
  return text
    .replaceAll('&lt;', '<')
    .replaceAll('&gt;', '>')
    .replaceAll('&quot;', '"')
    .replaceAll('&apos;', "'")
    .replaceAll('&amp;', '&');
}

export function splitElements(xml: string, tag: string): string[] {
  const matches = xml.matchAll(new RegExp(`<${tag}>([\\s\\S]*?)</${tag}>`, 'g'));

  return [...matches].map(match => match[1]);
}
