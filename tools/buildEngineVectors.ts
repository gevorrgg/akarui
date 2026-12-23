/**
 * Records spec/vectors/study-scenario.json: every request of a scripted study scenario with the
 * response the reference engine gave. Each native app replays the requests through its own
 * JavaScript engine and must get the same responses. Run it after changing the engine:
 *
 *   npm run vectors
 *
 * Times are interpreted in UTC, so the native test runners must use UTC as well.
 */
import { mkdirSync, writeFileSync } from 'node:fs';
import { HarnessApp } from './engineHarness.ts';
import { runStandardScenario, SCENARIO_START } from './studyScenario.ts';

export const VECTORS_PATH = 'spec/vectors/study-scenario.json';

export function recordStandardScenario(): string {
  const app = new HarnessApp(SCENARIO_START);
  runStandardScenario(app);

  const vectors = {
    description: 'Replay each request in order and compare the response. Numbers may differ by 1e-9 relative. Run in UTC.',
    contentVersion: 'public/content as built by npm run data',
    exchanges: app.exchanges,
  };

  return `${JSON.stringify(vectors, null, 1)}\n`;
}

function main(): void {
  process.env.TZ = 'UTC';
  mkdirSync('spec/vectors', { recursive: true });
  const text = recordStandardScenario();
  writeFileSync(VECTORS_PATH, text);
  console.log(`Wrote ${VECTORS_PATH} (${Math.round(text.length / 1024)} KB)`);
}

const isRunDirectly = process.argv[1]?.replaceAll('\\', '/').endsWith('tools/buildEngineVectors.ts');

if (isRunDirectly) {
  main();
}
