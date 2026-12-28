/**
 * Builds the speech pack, content-packs/speech: one recording of every phrase the app says that is
 * known in advance (tools/speech/phrases.ts), for each of the app's two natural voices (the VOICEVOX
 * voices 四国めたん and 青山龍星), so that the app speaks with the same natural voice everywhere.
 * The learner chooses between them in Settings › Sound › Voice (RECORDED_VOICES in the engine).
 *
 *   akarui-speech-<voice>.caf          every clip one after another, in Opus
 *   akarui-speech-<voice>-index.json   where each phrase's clip starts and how long it is, in samples
 *   manifest.json                      the voices, their terms, and what the pack holds (kept in git)
 *
 *   npm run speech             both voices; needs VOICEVOX running (https://voicevox.hiroshiba.jp/) and the .NET SDK
 *   npm run speech -- male     one voice
 *   npm run speech -- --starter-only   reproduce the small addendum to the voices-1 release
 *   npm run packs              downloads the finished voices from the GitHub release instead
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
const starterOnly = process.argv.includes('--starter-only');
const PACK = starterOnly ? 'tools/speech/starter' : 'content-packs/speech';
interface RecordedVoice {
  /** The voice's value in the settings, and the middle of its file names. */
  name: string;
  /** The VOICEVOX speaker id. */
  id: number;
  character: string;
  style: string;
  terms: string;
}

const VOICES: RecordedVoice[] = [
  { name: 'female', id: 2, character: '四国めたん', style: 'ノーマル', terms: 'https://zunko.jp/con_ongen_kiyaku.html' },
  { name: 'male', id: 13, character: '青山龍星', style: 'ノーマル', terms: 'https://www.virvoxproject.com/voicevoxの利用規約' },
];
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
async function recordPhrase(phrase: SpokenPhrase, accents: AccentList, voice: RecordedVoice): Promise<Int16Array | null> {
  const listedAccent = findListedAccent(phrase, accents) ?? null;
  const identity = JSON.stringify([voice.id, SAMPLE_RATE, phrase, listedAccent]);
  const clipFile = join(CLIPS, `${createHash('sha1').update(identity).digest('hex')}.pcm`);

  if (existsSync(clipFile)) {
    return readClip(clipFile);
  }

  const pronunciation = await pronounce(phrase, accents, voice.id);
  const clip = trimAndLevel(await speak(pronunciation, voice.id, SAMPLE_RATE));

  if (clip !== null) {
    // Written under another name first, so that a build stopped here leaves no half clip.
    writeFileSync(`${clipFile}.partial`, new Uint8Array(clip.buffer));
    renameSync(`${clipFile}.partial`, clipFile);
  }

  return clip;
}

/** Records one voice and writes its two pack files; returns what the manifest says about it. */
async function buildVoice(voice: RecordedVoice, phrases: SpokenPhrase[], accents: AccentList, engineVersion: string): Promise<object> {
  console.log(`${voice.name}: ${voice.character}`);
  const recording: Uint8Array[] = [];
  const clips: Record<string, [start: number, length: number]> = {};
  const skipped: string[] = [];
  // Leave six Opus packets before the first new clip, so seeking across the
  // boundary never decodes the last syllable of the original voice.
  let position = starterOnly ? SAMPLE_RATE * 0.12 : 0;
  if (position) recording.push(new Uint8Array(position * 2));

  for (const [index, phrase] of phrases.entries()) {
    const clip = await recordPhrase(phrase, accents, voice);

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

  const recordingFile = join(CACHE, `${voice.name}.pcm`);
  const packFile = join(PACK, `akarui-speech-${voice.name}.caf`);
  const indexFile = join(PACK, `akarui-speech-${voice.name}-index.json`);
  writeFileSync(recordingFile, Buffer.concat(recording));
  execFileSync(
    'dotnet',
    ['run', '--project', 'tools/speech/encoder', '-c', 'Release', '--', recordingFile, packFile, String(SAMPLE_RATE), String(BITRATE)],
    { stdio: 'inherit' },
  );
  writeFileSync(indexFile, JSON.stringify({ sampleRate: SAMPLE_RATE, clips, skipped }));

  const minutes = Math.round(position / SAMPLE_RATE / 6) / 10;
  const packBytes = statSync(packFile).size;
  console.log(`${voice.name}: ${Object.keys(clips).length} clips, ${minutes} minutes, ${(packBytes / 1e6).toFixed(1)} MB`);

  return {
    engine: `VOICEVOX ${engineVersion}`,
    source: 'https://voicevox.hiroshiba.jp/',
    name: `${voice.character} (${voice.style})`,
    terms: voice.terms,
    attribution: `VOICEVOX:${voice.character}`,
    clips: Object.keys(clips).length,
    skipped,
    minutes,
    packBytes,
    indexBytes: statSync(indexFile).size,
  };
}

/** The manifest written before, so that building one voice keeps what it says about the other. */
function readManifest(file: string): { voices?: Record<string, object> } {
  return existsSync(file) ? JSON.parse(readFileSync(file, 'utf8')) : {};
}

async function main(): Promise<void> {
  const requestedNames = process.argv.slice(2).filter(argument => argument !== '--starter-only');
  const voices = requestedNames.length === 0 ? VOICES : VOICES.filter(voice => requestedNames.includes(voice.name));

  if (voices.length === 0) {
    throw new Error(`No such voice. The voices are: ${VOICES.map(voice => voice.name).join(', ')}.`);
  }

  const engineVersion = await readEngineVersion();
  mkdirSync(CLIPS, { recursive: true });
  mkdirSync(PACK, { recursive: true });

  let phrases = listSpokenPhrases();
  if (starterOnly) {
    const originalKeys = new Set(listSpokenPhrases(false).map(phrase => phrase.text));
    phrases = phrases.filter(phrase => !originalKeys.has(phrase.text));
  }
  const accents = await loadAccents(join(CACHE, 'kanjium-accents.txt'));
  console.log(`${phrases.length} phrases`);

  const manifestFile = join(PACK, 'manifest.json');
  const builtVoices: Record<string, object> = { ...readManifest(manifestFile).voices };

  for (const voice of voices) {
    builtVoices[voice.name] = await buildVoice(voice, phrases, accents, engineVersion);
  }

  if (starterOnly) return;
  const manifest = {
    builtAt: new Date().toISOString(),
    pronunciation: 'Pitch accents from Kanjium (CC BY-SA 4.0), otherwise from the engine; see tools/speech/pronunciation.ts.',
    encoding: `Opus, ${BITRATE / 1000} kbit/s, mono, ${SAMPLE_RATE} Hz`,
    phrases: phrases.length,
    voices: builtVoices,
  };
  writeFileSync(manifestFile, `${JSON.stringify(manifest, null, 1)}\n`);
}

await main();
