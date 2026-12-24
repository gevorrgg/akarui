/**
 * Builds the speech pack, content-packs/speech: one recording of every phrase the app says that is
 * known in advance (tools/speech/phrases.ts), spoken by the neural voice Kokoro-82M, so that the app
 * speaks with a natural voice from the moment it is installed, with nothing to download.
 *
 *   akarui-speech.caf          every clip one after another, Opus at 24 kbit/s
 *   akarui-speech-index.json   where each phrase's clip starts and how long it is, in samples
 *   manifest.json              the voice, its licence, and what the pack holds (kept in git)
 *
 *   npm run speech     needs uv (https://docs.astral.sh/uv/) and macOS (afconvert)
 *
 * The Python environment and the clips already spoken are kept in tools/.cache/speech, so a second
 * build only speaks phrases that are new. The pack is used by the Mac app; other phrases (sentences,
 * the reading library's texts) are spoken by the device's own voice.
 */
import { execFileSync, spawn } from 'node:child_process';
import { availableParallelism } from 'node:os';
import { closeSync, existsSync, mkdirSync, openSync, readFileSync, statSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { listSpokenPhrases } from './phrases.ts';

const CACHE = 'tools/.cache/speech';
const ENVIRONMENT = join(CACHE, 'env');
const PYTHON = join(ENVIRONMENT, 'bin/python');
const PACK = 'content-packs/speech';
const VOICE = 'jf_alpha';
const BITRATE = 24000;
// The versions the pack was made and listened to with: another version may read kana differently.
const PYTHON_PACKAGES = ['kokoro==0.9.4', 'misaki[ja]==0.9.4', 'unidic-lite==1.0.8', 'soundfile==0.14.0', 'jaconv==0.5.0'];

function run(command: string, args: string[]): void {
  execFileSync(command, args, { stdio: 'inherit' });
}

function prepareEnvironment(): void {
  if (existsSync(PYTHON)) {
    return;
  }

  run('uv', ['venv', '--quiet', '--python', '3.11', ENVIRONMENT]);
  run('uv', ['pip', 'install', '--quiet', '--python', PYTHON, ...PYTHON_PACKAGES]);
  // misaki brings the full unidic, whose dictionary (about 800 MB) is a separate download, and the
  // tagger prefers it to unidic-lite when it is installed; unidic-lite reads kana words as well.
  run('uv', ['pip', 'uninstall', '--quiet', '--python', PYTHON, 'unidic']);
}

const WORKER_ATTEMPTS = 4;

/** One process's share of the phrases. A process that stops early is started again on the CPU (the
 * clips it spoke are kept), and what it wrote to stderr is in tools/.cache/speech/worker-N.log. */
async function speakShare(args: string[], worker: number, workers: number): Promise<void> {
  for (let attempt = 1; ; attempt += 1) {
    const log = openSync(join(CACHE, `worker-${worker}.log`), 'a');
    const code = await new Promise<number | null>(resolve => {
      const child = spawn(PYTHON, ['-I', 'tools/speech/synthesize.py', ...args, String(worker), String(workers)], {
        stdio: ['ignore', 'inherit', log],
        env: { ...process.env, PYTORCH_ENABLE_MPS_FALLBACK: '1', ...(attempt > 1 ? { AKARUI_SPEECH_CPU: '1' } : {}) },
      });
      child.on('exit', (exitCode, signal) => resolve(signal ? null : exitCode));
    });
    closeSync(log);

    if (code === 0) {
      return;
    }
    if (attempt === WORKER_ATTEMPTS) {
      throw new Error(`worker ${worker} stopped (${code ?? 'killed'}) ${attempt} times; see ${CACHE}/worker-${worker}.log`);
    }
    console.log(`worker ${worker} stopped (${code ?? 'killed'}); starting it again on the CPU`);
  }
}

/** Speaks the phrases into the cache with several processes at once: one on the GPU, two on the CPU. */
async function speakInParallel(args: string[]): Promise<void> {
  const workers = Math.min(3, Math.max(1, Math.floor(availableParallelism() / 2)));
  console.log(`speaking with ${workers} processes`);
  await Promise.all(Array.from({ length: workers }, (_, worker) => speakShare(args, worker, workers)));
}

async function main(): Promise<void> {
  mkdirSync(CACHE, { recursive: true });
  mkdirSync(PACK, { recursive: true });

  const phrases = listSpokenPhrases();
  const phrasesFile = join(CACHE, 'phrases.json');
  writeFileSync(phrasesFile, JSON.stringify(phrases));
  console.log(`${phrases.length} phrases`);

  prepareEnvironment();

  const joinedRecording = join(CACHE, 'all.wav');
  const indexFile = join(PACK, 'akarui-speech-index.json');
  const synthesis = [phrasesFile, join(CACHE, 'clips'), joinedRecording, indexFile, VOICE];
  await speakInParallel(synthesis);
  run(PYTHON, ['-I', 'tools/speech/synthesize.py', ...synthesis]);

  const packFile = join(PACK, 'akarui-speech.caf');
  run('afconvert', ['-f', 'caff', '-d', 'opus', '-b', String(BITRATE), '-c', '1', joinedRecording, packFile]);

  const index = JSON.parse(readFileSync(indexFile, 'utf8')) as { sampleRate: number; clips: Record<string, [number, number]>; skipped: string[] };
  const clips = Object.values(index.clips);
  const seconds = clips.reduce((total, [, length]) => total + length, 0) / index.sampleRate;

  const manifest = {
    builtAt: new Date().toISOString(),
    voice: {
      model: 'Kokoro-82M',
      source: 'https://huggingface.co/hexgrad/Kokoro-82M',
      name: VOICE,
      licence: 'Apache-2.0',
      attribution: 'Speech generated with Kokoro-82M by hexgrad (Apache License 2.0).',
    },
    pronunciation: 'Phonemes from misaki (lang ja) with unidic-lite, made from each phrase in kana; see tools/speech/synthesize.py.',
    encoding: `Opus, ${BITRATE / 1000} kbit/s, mono, ${index.sampleRate} Hz`,
    phrases: phrases.length,
    clips: clips.length,
    skipped: index.skipped,
    minutes: Math.round(seconds / 6) / 10,
    packBytes: statSync(packFile).size,
    indexBytes: statSync(indexFile).size,
  };
  writeFileSync(join(PACK, 'manifest.json'), `${JSON.stringify(manifest, null, 1)}\n`);
  console.log(`${clips.length} clips, ${manifest.minutes} minutes, ${(manifest.packBytes / 1e6).toFixed(1)} MB`);
}

await main();
