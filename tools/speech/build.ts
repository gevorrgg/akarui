/**
 * Builds the speech pack, content-packs/speech: one recording of every phrase the app says that is
 * known in advance (tools/speech/phrases.ts), spoken by the VOICEVOX voice 四国めたん, so that the app
 * speaks with the same natural voice everywhere, with nothing to download.
 *
 *   akarui-speech.caf          every clip one after another, in Opus
 *   akarui-speech-index.json   where each phrase's clip starts and how long it is, in samples
 *   manifest.json              the voice, its terms, and what the pack holds (kept in git)
 *
 *   npm run speech     needs VOICEVOX running (https://voicevox.hiroshiba.jp/) and the .NET SDK
 *
 * The clips already spoken are kept in tools/.cache/speech, so a build that stops goes on where it was,
 * and a second build only speaks phrases that are new or said differently. Other phrases (sentences,
 * the reading library's texts) are spoken by the device's own voice.
 */
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { existsSync, mkdirSync, readFileSync, renameSync, statSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { listSpokenPhrases } from './phrases.ts';
import type { SpokenPhrase } from './phrases.ts';
import { findListedAccent, loadAccents, pronounce } from './pronunciation.ts';
import type { AccentList } from './pronunciation.ts';
import { readEngineVersion, speak } from './voicevox.ts';

const CACHE = 'tools/.cache/speech';
const CLIPS = join(CACHE, 'voicevox-clips');
const PACK = 'content-packs/speech';
const VOICE = { id: 2, character: '四国めたん', style: 'ノーマル' };
const SAMPLE_RATE = 24000;
const BITRATE = 32000;

/** Quiet left at each end of a clip, so that it starts softly and never takes in its neighbour. */
const EDGE_SAMPLES = SAMPLE_RATE * 0.05;
const SILENCE_LEVEL = 0.01 * 32768;
const PEAK = 0.89 * 32767;

/** The clip without the silence around it, as loud as every other clip. */
function trimAndLevel(samples: Int16Array): Int16Array | null {
  const isLoud = (sample: number): boolean => Math.abs(sample) > SILENCE_LEVEL;
  const firstLoud = samples.findIndex(isLoud);
  const lastLoud = samples.findLastIndex(isLoud);

  if (firstLoud === -1) {
    return null;
  }

  const clip = samples.slice(Math.max(0, firstLoud - EDGE_SAMPLES), lastLoud + EDGE_SAMPLES);
  const loudest = clip.reduce((peak, sample) => Math.max(peak, Math.abs(sample)), 0);

  return clip.map(sample => Math.round(sample * PEAK / loudest));
}

function readClip(file: string): Int16Array {
  const bytes = readFileSync(file);

  return new Int16Array(bytes.buffer.slice(bytes.byteOffset, bytes.byteOffset + bytes.length));
}

/** The phrase's clip, from the cache when it was spoken before; null when the voice cannot say it. */
async function recordPhrase(phrase: SpokenPhrase, accents: AccentList): Promise<Int16Array | null> {
  const listedAccent = findListedAccent(phrase, accents) ?? null;
  const identity = JSON.stringify([VOICE.id, SAMPLE_RATE, phrase, listedAccent]);
  const clipFile = join(CLIPS, `${createHash('sha1').update(identity).digest('hex')}.pcm`);

  if (existsSync(clipFile)) {
    return readClip(clipFile);
  }

  const pronunciation = await pronounce(phrase, accents, VOICE.id);
  const clip = trimAndLevel(await speak(pronunciation, VOICE.id, SAMPLE_RATE));

  if (clip !== null) {
    // Written under another name first, so that a build stopped here leaves no half clip.
    writeFileSync(`${clipFile}.partial`, new Uint8Array(clip.buffer));
    renameSync(`${clipFile}.partial`, clipFile);
  }

  return clip;
}

async function main(): Promise<void> {
  const engineVersion = await readEngineVersion();
  mkdirSync(CLIPS, { recursive: true });
  mkdirSync(PACK, { recursive: true });

  const phrases = listSpokenPhrases();
  const accents = await loadAccents(join(CACHE, 'kanjium-accents.txt'));
  console.log(`${phrases.length} phrases`);

  const recording: Uint8Array[] = [];
  const clips: Record<string, [start: number, length: number]> = {};
  const skipped: string[] = [];
  let position = 0;

  for (const [index, phrase] of phrases.entries()) {
    const clip = await recordPhrase(phrase, accents);

    if (clip === null) {
      skipped.push(phrase.text);
      continue;
    }

    clips[phrase.text] = [position, clip.length];
    recording.push(new Uint8Array(clip.buffer));
    position += clip.length;

    if ((index + 1) % 500 === 0) {
      console.log(`${index + 1} / ${phrases.length}`);
    }
  }

  const recordingFile = join(CACHE, 'all.pcm');
  const packFile = join(PACK, 'akarui-speech.caf');
  const indexFile = join(PACK, 'akarui-speech-index.json');
  writeFileSync(recordingFile, Buffer.concat(recording));
  execFileSync(
    'dotnet',
    ['run', '--project', 'tools/speech/encoder', '-c', 'Release', '--', recordingFile, packFile, String(SAMPLE_RATE), String(BITRATE)],
    { stdio: 'inherit' },
  );
  writeFileSync(indexFile, JSON.stringify({ sampleRate: SAMPLE_RATE, clips, skipped }));

  const manifest = {
    builtAt: new Date().toISOString(),
    voice: {
      engine: `VOICEVOX ${engineVersion}`,
      source: 'https://voicevox.hiroshiba.jp/',
      name: `${VOICE.character} (${VOICE.style})`,
      terms: 'https://zunko.jp/con_ongen_kiyaku.html',
      attribution: `VOICEVOX:${VOICE.character}`,
    },
    pronunciation: 'Pitch accents from Kanjium (CC BY-SA 4.0), otherwise from the engine; see tools/speech/pronunciation.ts.',
    encoding: `Opus, ${BITRATE / 1000} kbit/s, mono, ${SAMPLE_RATE} Hz`,
    phrases: phrases.length,
    clips: Object.keys(clips).length,
    skipped,
    minutes: Math.round(position / SAMPLE_RATE / 6) / 10,
    packBytes: statSync(packFile).size,
    indexBytes: statSync(indexFile).size,
  };
  writeFileSync(join(PACK, 'manifest.json'), `${JSON.stringify(manifest, null, 1)}\n`);
  console.log(`${manifest.clips} clips, ${manifest.minutes} minutes, ${(manifest.packBytes / 1e6).toFixed(1)} MB`);
}

await main();
