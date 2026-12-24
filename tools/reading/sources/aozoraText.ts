/**
 * Reads one Aozora Bunko text file (Shift_JIS, ruby in 《》, notes in ［＃…］) into plain text with
 * the author's own readings kept separately. Nothing is guessed: a character the file describes but
 * does not identify by code makes the whole text unusable, rather than being replaced.
 *
 * Offsets are in UTF-16 code units, as JavaScript, NSString and Java count them.
 */
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { unzipSync } from 'fflate';

export interface SourceRuby {
  start: number;
  length: number;
  reading: string;
}

export interface ParsedAozoraText {
  /** Paragraphs as they appear, one per line of the file; an empty string is a blank line. */
  paragraphs: string[];
  /** Indexes of paragraphs that the file marks as headings. */
  headingIndexes: number[];
  /** Readings given by the base edition, offsets into paragraphs.join('\n'). */
  ruby: SourceRuby[];
  /** The base edition, input and proofreading credits, as the file gives them. */
  colophon: string;
  problems: string[];
}

const GAIJI_TABLE: Record<string, string> = JSON.parse(readFileSync(join(import.meta.dirname, '..', 'data', 'jisx0213.json'), 'utf-8'));
const KANJI_LIKE = /[\u3400-\u4dbf\u4e00-\u9fff\uf900-\ufaff々〆〇ヵヶ仝\u{20000}-\u{3134f}]/u;
const HEADING_NOTE = /^「(.+)」は(大|中|小)見出し$/u;
const KANBUN_NOTE = /^(レ|一|二|三|上|中|下|甲|乙|返り点|（.*）)$/u;
const SMALL_KANA: Record<string, string> = { 'ヰ': 'ヰ', 'ヱ': 'ヱ' };

export function readAozoraArchive(path: string): string {
  const archive = unzipSync(readFileSync(path));
  const textFile = Object.entries(archive).find(([name]) => name.toLowerCase().endsWith('.txt'));

  if (!textFile) {
    throw new Error('no .txt file in the archive');
  }

  return new TextDecoder('shift_jis').decode(textFile[1]);
}

/** ※［＃「…」、第3水準1-85-25］ or ※［＃「…」、U+5C5B、…］ as the character itself; null when only described. */
function resolveGaiji(note: string): string | null {
  const unicode = note.match(/U\+([0-9A-Fa-f]{4,5})/u);

  if (unicode) {
    return String.fromCodePoint(parseInt(unicode[1], 16));
  }

  const code = note.match(/、(?:第[34]水準)?([12])-(\d{1,2})-(\d{1,2})(?:、|$)/u);

  if (code) {
    return GAIJI_TABLE[`${code[1]}-${Number(code[2])}-${Number(code[3])}`] ?? null;
  }

  const smallKana = note.match(/^小書き片仮名(.)/u);

  return smallKana ? (SMALL_KANA[smallKana[1]] ?? null) : null;
}

function splitHeaderBodyColophon(source: string): { body: string[]; colophon: string } {
  const lines = source.replace(/\r\n?/gu, '\n').split('\n');
  const legendLines = lines
    .map((line, index) => (/^-{20,}$/u.test(line.trim()) ? index : -1))
    .filter(index => index >= 0);
  // Title and author lines end at the first blank line; a legend between dashed lines may follow.
  let bodyStart = lines.findIndex(line => line.trim() === '');

  if (legendLines.length >= 2 && legendLines[0] < 30) {
    bodyStart = legendLines[1] + 1;
  }

  let bodyEnd = lines.findIndex((line, index) => index > bodyStart && /^底本[：:]/u.test(line));

  if (bodyEnd < 0) {
    bodyEnd = lines.length;
  }

  return { body: lines.slice(bodyStart, bodyEnd), colophon: lines.slice(bodyEnd).join('\n').trim() };
}

interface LineResult {
  text: string;
  ruby: SourceRuby[];
  isHeading: boolean;
}

function parseLine(line: string, problems: Set<string>): LineResult {
  const ruby: SourceRuby[] = [];
  let text = '';
  let isHeading = false;
  let explicitRubyStart: number | null = null;
  let position = 0;

  function findRubyBaseStart(): number {
    if (explicitRubyStart !== null) {
      return explicitRubyStart;
    }

    let start = text.length;

    while (start > 0) {
      const previous = text.codePointAt(start - 1)! >= 0xdc00 && text.codePointAt(start - 1)! <= 0xdfff && start >= 2 ? text.slice(start - 2, start) : text[start - 1];

      if (!KANJI_LIKE.test(previous)) {
        break;
      }

      start -= previous.length;
    }

    return start;
  }

  while (position < line.length) {
    const character = line[position];

    if (character === '※' && line.startsWith('［＃', position + 1)) {
      const close = line.indexOf('］', position);
      const note = line.slice(position + 3, close < 0 ? line.length : close);
      const resolved = resolveGaiji(note);

      if (resolved === null) {
        problems.add('a character described without a code');
      } else {
        text += resolved;
      }

      position = close < 0 ? line.length : close + 1;
      continue;
    }

    if (character === '［' && line[position + 1] === '＃') {
      const close = line.indexOf('］', position);
      const note = line.slice(position + 2, close < 0 ? line.length : close);
      position = close < 0 ? line.length : close + 1;

      if (HEADING_NOTE.test(note) || /^(大|中|小)見出し$/u.test(note)) {
        isHeading = true;
      } else if (KANBUN_NOTE.test(note)) {
        problems.add('kanbun reading marks');
      } else if (/(挿絵|入る|図）)/u.test(note)) {
        problems.add('an image in the text');
      }

      continue;
    }

    if (character === '｜') {
      explicitRubyStart = text.length;
      position += 1;
      continue;
    }

    if (character === '《') {
      const close = line.indexOf('》', position);
      const reading = line.slice(position + 1, close < 0 ? line.length : close).replace(/［＃[^］]*］/gu, '');
      const start = findRubyBaseStart();
      const hasBase = start < text.length;

      if (hasBase && reading) {
        ruby.push({ start, length: text.length - start, reading });
      }

      explicitRubyStart = null;
      position = close < 0 ? line.length : close + 1;
      continue;
    }

    // Vertical-writing repetition marks, written in two halves in the files.
    if (line.startsWith('／″＼', position)) {
      text += '〴〵';
      position += 3;
      continue;
    }

    if (line.startsWith('／＼', position)) {
      text += '〳〵';
      position += 2;
      continue;
    }

    text += character;
    position += 1;
  }

  return { text, ruby, isHeading };
}

/** Half-width katakana and odd spaces to their usual forms; paragraph indents are dropped. */
export function normalizeLine(text: string): { text: string; removedPrefix: number } {
  const withKana = text.replace(/[\uff61-\uff9f]+/gu, match => match.normalize('NFKC'));
  const trimmedStart = withKana.replace(/^[\s\u3000]+/u, '');
  const removedPrefix = withKana.length - trimmedStart.length;

  return { text: trimmedStart.replace(/[\s\u3000]+$/u, '').normalize('NFC'), removedPrefix };
}

export function parseAozoraText(source: string): ParsedAozoraText {
  const { body, colophon } = splitHeaderBodyColophon(source);
  const problems = new Set<string>();
  const paragraphs: string[] = [];
  const headingIndexes: number[] = [];
  const ruby: SourceRuby[] = [];
  let offset = 0;

  for (const line of body) {
    const parsed = parseLine(line, problems);
    const { text, removedPrefix } = normalizeLine(parsed.text);
    const isBlank = text === '';
    const previousIsBlank = paragraphs.length === 0 || paragraphs.at(-1) === '';

    if (isBlank && previousIsBlank) {
      continue;
    }

    if (parsed.isHeading && !isBlank) {
      headingIndexes.push(paragraphs.length);
    }

    for (const annotation of parsed.ruby) {
      const start = annotation.start - removedPrefix;
      // NFC never changes the Japanese text itself, so offsets stay valid; a reading over a dropped indent is dropped.
      if (start >= 0 && start + annotation.length <= text.length) {
        ruby.push({ start: offset + start, length: annotation.length, reading: annotation.reading });
      }
    }

    paragraphs.push(text);
    offset += text.length + 1;
  }

  while (paragraphs.at(-1) === '') {
    paragraphs.pop();
  }

  return { paragraphs, headingIndexes, ruby, colophon, problems: [...problems] };
}
