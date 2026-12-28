/** Repeated JSON round trips on an isolated learner, including parsing on both sides of the bridge. */
import { readFileSync, existsSync } from 'node:fs';
import { pathToFileURL } from 'node:url';
import { createLearner, loadEngine } from './studyDays.ts';

const root = process.argv[2] ?? '.';
const modern = existsSync(root + '/engine/interface/commands/wordBrowser.ts');
const { Engine } = await import(pathToFileURL(root + '/engine/interface/Engine.ts').href);
const engine = await loadEngine(root);
const levels = [5, 4, 3, 2, 1, 0];
await engine.library.loadLevels(levels);
const kanji = levels.flatMap(level => engine.library.getSymbolsOfLevel(level));
const now = new Date(2026, 0, 5, 18).getTime();

function benchmark(count: number) {
  const learner = createLearner(engine, { script: 'kanji', levels });
  const characters = kanji.slice(0, count).map(symbol => {
    learner.markMissingSkillsAsKnown(symbol, engine.library.getSkills(engine.library.get(symbol)), now - 86_400_000);
    return learner.getProgress(symbol);
  });
  const app = new Engine({
    readContent: (name: string) => readFileSync(root + '/public/content/' + name, 'utf8'),
    readReviews: () => '[]',
  });
  function call(command: string, request: object = {}) {
    const response = JSON.parse(app.handle(JSON.stringify({ command, now, ...request })));
    if (!response.ok) throw new Error(command + ': ' + JSON.stringify(response.error));
    return response.result;
  }
  call('open', { characters, hasAudio: true, general: { ...engine.createGeneralData(), settings: learner.settings } });
  const search = (query: string) => modern
    ? call('browse', { script: 'words', search: query, limit: 60 })
    : call('collections', { kind: 'word', filter: 'all', search: query, limit: 60 });

  function measure(run: (index: number) => unknown) {
    const times = Array.from({ length: 21 }, (_, index) => {
      const start = performance.now();
      run(index);
      return Math.round((performance.now() - start) * 100) / 100;
    });
    const cold = times.shift();
    times.sort((first, second) => first - second);
    return { cold, median: times[9], p95: times[18] };
  }
  return { known: characters.length,
    home: measure(() => call('home')),
    catalogue: measure(() => search('')),
    search: measure(index => search(['美', 'utsukushii', 'ニホン', 'beautiful'][index % 4])),
    detail: measure(() => call('word.detail', { id: 'word:美しい' })),
    lessons: modern ? measure(() => call('decks', { script: 'words' })) : null };
}

for (const known of [0, 50, 500, 2000, 5000]) console.log(JSON.stringify(benchmark(known)));
