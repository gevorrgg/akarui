/**
 * Run with node tools/measureInteractions.ts from the project root. Measure the engine bridge,
 * not native rendering. The sequence and profile are fixed; caches carry across commands.
 */
import { readFileSync } from 'node:fs';
import { Engine } from '../engine/interface/Engine.ts';
import type { EngineResponse } from '../engine/interface/protocol.ts';

const engine = new Engine({
  readContent: fileName => readFileSync('public/content/' + fileName, 'utf8'),
  readReviews: () => '[]',
});

function send(command: string, parameters: Record<string, unknown> = {}) {
  const request = JSON.stringify({ now: 1780300000000, command, ...parameters });
  const response: EngineResponse = JSON.parse(engine.handle(request));
  if (!response.ok) throw new Error(response.error.message);
}

send('open', { hasAudio: true });
send('kana.mark-known', { script: 'hiragana' });
send('kana.mark-known', { script: 'katakana' });

const requests: [string, Record<string, unknown>?][] = [
  ['home'],
  ['browse', { script: 'hiragana' }],
  ['browse', { script: 'kanji', level: 5 }],
  ['decks', { script: 'kanji' }],
  ['decks', { script: 'katakana' }],
  ['deck', { id: 'kana-katakana-ka' }],
  ['character', { symbol: '水' }],
  ['browse', { search: 'water' }],
  ['reading.profile'],
  ['statistics'],
  ['settings'],
  ['exercises'],
  ['session.start', { seed: 13 }],
  ['drawing.start', { symbol: 'ぬ' }],
];

// Report first call, then median and nearest-rank p95 of 25 more calls, in milliseconds.
for (const [command, parameters] of requests) {
  const durations: number[] = [];
  for (let sample = 0; sample < 26; sample++) {
    const start = performance.now();
    send(command, parameters);
    durations.push(performance.now() - start);
  }
  const [first, ...repeated] = durations;
  repeated.sort((earlier, later) => earlier - later);
  const timings = [first, repeated[12], repeated[23]].map(duration => duration.toFixed(2));
  console.log(command, JSON.stringify(parameters ?? {}), ...timings);
}
