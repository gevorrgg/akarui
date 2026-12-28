/** JSON bridge timings for My Path. Uses fresh, in-memory learners; never reads an application database.
 * Run after npm run engine, from the repository root: node tools/simulation/pathPerformance.ts
 */
import { readFileSync } from 'node:fs';
import { ALL_LEVELS, ContentLibrary } from '../../engine/content/ContentLibrary.ts';
import { createGeneralData, type WordProgress } from '../../engine/core/learnerData.ts';
import { placementAfter } from '../../engine/training/coursePlacement.ts';
import { listSpellingSymbols } from '../../engine/training/wordSymbols.ts';
import { loadEngineBundle } from '../engineHarness.ts';
import { createLearner, loadEngine } from './studyDays.ts';

const now = new Date(2026, 0, 5, 18).getTime();
const course = await loadEngine('.');
const library: ContentLibrary = course.library;
await library.loadLevels(ALL_LEVELS);
const { AkaruiEngine } = loadEngineBundle();
const kanji = ALL_LEVELS.flatMap(level => library.getSymbolsOfLevel(level));
const kana = [...library.getKana('hiragana'), ...library.getKana('katakana')].map(card => card.symbol);

/** Each sampled spelling has all its prerequisites and occurs once, in a five-word cohort. */
function fixture(known: number, wordCount: number) {
  if (!known) return {};
  const learner = createLearner(course, { script: 'kanji', levels: ALL_LEVELS });
  const signs = new Set([...kana, ...kanji.slice(0, known)]);
  const characters = [...signs].map(symbol => {
    learner.markMissingSkillsAsKnown(symbol, library.getSkills(library.get(symbol)), now - 86400000);
    return learner.getProgress(symbol);
  });
  const words: WordProgress[] = [];
  if (wordCount) {
    for (const { text } of library.getAllWords()) {
      if (!listSpellingSymbols(library, text).every(sign => signs.has(sign))) continue;
      learner.markWordAsKnown(text, now - 3600000);
      words.push(learner.getWordProgress(text));
      if (words.length === wordCount) break;
    }
  }
  const wordCourse = [];
  for (let index = 0; index < words.length; index += 5) {
    const texts = words.slice(index, index + 5).map(word => word.text);
    wordCourse.push({ id: 'course-' + texts.join('-'), texts, createdAt: now - 3600000 + index,
      afterSymbol: placementAfter(library, texts) });
  }
  return { characters, words, general: { ...createGeneralData(), settings: learner.settings, wordCourse } };
}

function measure(request: (iteration: number) => unknown) {
  const samples = Array.from({ length: 21 }, (_, iteration) => {
    const start = performance.now();
    request(iteration);
    return Math.round((performance.now() - start) * 100) / 100;
  });
  const cold = samples.shift();
  samples.sort((first, second) => first - second);
  return { cold, median: Number(((samples[9] + samples[10]) / 2).toFixed(2)), p95: samples[18] };
}

function run(known: number, wordCount: number) {
  const hostReads: string[] = [];
  const app = AkaruiEngine.create({
    readContent(name: string) {
      hostReads.push(name);
      return readFileSync('public/content/' + name, 'utf8');
    },
    readReviews: () => '[]',
  });
  function request(command: string, fields: object) {
    const raw = app.handle(JSON.stringify({ command, now, ...fields }));
    const response = JSON.parse(raw);
    if (!response.ok) throw Error(response.error.message);
    if (command === 'decks' && response.changes.length) throw Error('Browsing wrote progress');
    return raw;
  }

  const progress = fixture(known, wordCount);
  request('open', { ...progress, hasAudio: true });
  hostReads.length = 0;
  const path = { script: 'path' };
  const load = () => request('decks', path);
  const route = measure(load);
  const firstReads = hostReads.splice(0);
  const size = Buffer.byteLength(load());
  request('marks.set', { id: 'character:あ', field: 'saved', value: true });
  const bookmark = measure(load);
  const search = measure(index => request('decks', { ...path, search: ['Count 1', 'Grass', 'キャ', 'lesson'][index % 4] }));
  const repeatReads = hostReads.splice(0);
  const topics = measure(() => request('decks', { script: 'words' }));
  return { known, wordCount: progress.words?.length ?? 0, size, firstReads, repeatReads, route, bookmark, search, topics };
}

for (const known of [0, 50, 500, 2000, 5000]) console.log(JSON.stringify(run(known, known === 5000 ? 3000 : 0)));
