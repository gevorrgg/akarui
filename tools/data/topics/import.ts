/**
 * Refresh separately from normal offline builds. See docs/WORD-TOPICS.md for the pinned file and licence.
 * Only carry the subset of WLSP classifications relevant to this dictionary, never a second lexicon.
 */
import { createHash } from 'node:crypto';
import { readFileSync, writeFileSync } from 'node:fs';
import { toHiragana } from '../../../engine/core/kana.ts';
import { dictionaryKey } from './semanticFields.ts';

const source = readFileSync(process.argv[2]);
const digest = createHash('sha256').update(source).digest('hex');
if (digest !== '87ed2e8293e832feaf49da40878be27e338f8a8d8aff1e36cf3b5a44f6ce95fe') {
  throw new Error('Unexpected WLSP revision; review changes before updating the projection.');
}

const entries: [string, string, string][] = JSON.parse(readFileSync('public/content/word-index.json', 'utf8'));
const wanted = new Set(entries.map(([text, reading]) => text + '/' + toHiragana(reading)));
const classifications = new Map<string, Map<string, string>>();

for (const line of new TextDecoder('shift_jis').decode(source).split(/\r?\n/)) {
  if (!line) continue;
  const fields = line.split(',');
  if (fields.length !== 15) throw new Error('Unexpected WLSP record: ' + fields[0]);
  const [, , , , , , , code, paragraph, group, , , text, reading] = fields;
  const word = text + '/' + toHiragana(reading);
  if (!wanted.has(word)) continue;
  // 1…3 share a semantic numbering system across nominals, verbs and modifiers.
  // 4 (discourse formulas) reuses some of the same numbers with unrelated meanings.
  const label = code.startsWith('4.') ? 'other' : code.slice(2);
  const candidates = classifications.get(word) ?? new Map();
  if (!candidates.has(label)) candidates.set(label, code[0] + label + paragraph + group);
  classifications.set(word, candidates);
}

const rows = entries.flatMap(([text, reading, meaning]) => {
  const matches = classifications.get(text + '/' + toHiragana(reading));
  return matches ? [[text, dictionaryKey(reading, meaning), ...matches.values()].join('\t')] : [];
});
const notice = '# NINJAL WLSP (2004), adapted. CC BY-NC-SA 3.0. See public/content/word-topic-credits.json.';
writeFileSync(new URL('fields.tsv', import.meta.url), [notice, ...rows.sort(), ''].join('\n'));
