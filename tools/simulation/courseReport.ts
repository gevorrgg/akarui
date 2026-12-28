/** Present matched runs without rounding individual observations or hiding a poor profile. */
import { readFileSync } from 'node:fs';

interface Observation { profile: string; seed: number; [name: string]: number | string }
function records(name: string): Observation[] {
  return readFileSync(name, 'utf8').trim().split('\n').map(line => JSON.parse(line));
}
const before = records(process.argv[2]);
const after = records(process.argv[3]);
const key = (row: Observation) => row.profile + ' ' + row.seed;
if (before.length !== 27 || new Set(before.map(key)).size !== 27 ||
    before.map(key).sort().join() !== after.map(key).sort().join()) throw new Error('Expected 27 matched runs.');

const measures = {
  met: 'New signs met', remembered: 'New signs remembered', words: 'Words introduced',
  recalled: 'Words remembered', readings: 'On / kun readings remembered', readable: 'Readable spellings',
  questions: 'Questions/day incl. warm-ups', minutes: 'Minutes/day', reviews: 'Spaced review questions',
  retention: 'First-attempt retention (%)', overdue: 'Outstanding course rows', wordQueue: 'Due word rows',
  compounds: 'Compound share (%)', endings: 'Okurigana share (%)', kana: 'Natural kana share (%)',
  firstWord: 'First word (session)', firstKatakanaDay: 'First new katakana (day)', firstKanjiDay: 'First new kanji (day)',
  unfamiliar: 'Words with unmet prerequisites', unshown: 'Questions on unseen topics', flagQuestions: 'Graded prompts on first flagged word',
};

function mean(rows: Observation[], measure: string): number {
  return rows.reduce((sum, row) => sum + Number(row[measure]), 0) / rows.length;
}
console.log('# Matched 90-day runs\n\n[Method, interpretation and limitations](../LEARNING.md#90-day-course-simulation). Means of three seeds. Changes in shares are percentage points.');
for (const profile of new Set(before.map(row => row.profile))) {
  const previous = before.filter(row => row.profile === profile);
  const current = after.filter(row => row.profile === profile);
  console.log('\n## ' + profile + '\n');
  console.log('| Measure | Before | After | Change |\n| --- | ---: | ---: | ---: |');
  for (const [field, label] of Object.entries(measures)) {
    const left = mean(previous, field);
    const right = mean(current, field);
    if (field.startsWith('first') && (!left || !right)) continue;
    const difference = Number((right - left).toFixed(1));
    console.log('| ' + [label, left.toFixed(1), right.toFixed(1), (difference > 0 ? '+' : '') + difference.toFixed(1)].join(' | ') + ' |');
  }
  const retirement = current.map(row => row.retiredDay || 'not cleared');
  console.log('\nFirst sampled flag cleared on day (by seed): ' + retirement.join(', ') + '.');
}
