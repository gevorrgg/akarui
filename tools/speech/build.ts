/**
 * Builds the speech packs, content-packs/speech: for each of the app's voices (tools/speech/voices.ts) one
 * recording of every phrase the app says that is known in advance (tools/speech/phrases.ts), so that the
 * app speaks naturally everywhere, with nothing to download.
 *
 *   akarui-speech-<voice>.caf          every clip one after another, in Opus
 *   akarui-speech-<voice>-index.json   where each phrase's clip starts and how long it is, in samples
 *   manifest.json                      the voices, their terms, and what the packs hold (kept in git)
 *
 *   npm run speech     needs VOICEVOX running (https://voicevox.hiroshiba.jp/), the .NET SDK, and Python
 *                      with what tools/speech/listener.py names (AKARUI_PYTHON says which Python)
 *
 *   npm run speech -- --again     also records again the phrases whose first sound was heard wrongly
 *
 * The clips already spoken are kept in tools/.cache/speech, so a build that stops goes on where it was,
 * and a second build only speaks phrases that are new or said differently. Other phrases (sentences,
 * the reading library's texts) are spoken by the device's own voice.
 */
import { execFileSync } from 'node:child_process';
import { createHash } from 'node:crypto';
import { appendFileSync, existsSync, mkdirSync, readFileSync, renameSync, statSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { separateHomophones } from './homophones.ts';
import { Listener } from './listener.ts';
import { listSpokenPhrases } from './phrases.ts';
import type { SpokenPhrase } from './phrases.ts';
import { findListedAccent, loadAccents, pronounce } from './pronunciation.ts';
import type { AccentList } from './pronunciation.ts';
import { recordClearly, SAMPLE_RATE } from './recorder.ts';
import type { Take } from './recorder.ts';
import { readEngineVersion, timePhrases } from './voicevox.ts';
import { VOICES } from './voices.ts';
import type { RecordedVoice } from './voices.ts';

const CACHE = 'tools/.cache/speech';
const CLIPS = join(CACHE, 'voicevox-clips');
/** What was heard in each new clip, a line each: where to look for words said unclearly. */
const IMPRESSIONS = join(CACHE, 'impressions.jsonl');
const PACK = 'content-packs/speech';
const BITRATE = 32000;

/** Raise it when the way phrases are said is changed in this folder: every clip is then recorded again. */
const RECORDING_RULES = 5;
/** Set when phrases whose first sound was heard wrongly should be tried once more. */
const TRIES_AGAIN = process.argv.includes('--again');
/** Phrases recorded at the same time, each with a listener of its own. */
const RECORDERS = 6;

function readClip(file: string): Int16Array {
  const bytes = readFileSync(file);

  return new Int16Array(bytes.buffer.slice(bytes.byteOffset, bytes.byteOffset + bytes.length));
}

interface SavedImpression {
  voice: string;
  name: string;
  heard: string;
  clarity: number;
  isStartRight: boolean;
  isRight: boolean;
}

function nameImpression(voice: string, phraseName: string): string {
  return `${voice} ${phraseName}`;
}

/** The phrases whose recording, by the last impression of it, begins with another sound. */
function listMisheardPhrases(): Set<string> {
  if (!TRIES_AGAIN || !existsSync(IMPRESSIONS)) {
    return new Set();
  }

  const lines = readFileSync(IMPRESSIONS, 'utf8').split('\n').filter(line => line !== '');
  const impressions = lines.map(line => JSON.parse(line) as SavedImpression);
  const lastImpressions = new Map(impressions.map(impression => [nameImpression(impression.voice, impression.name), impression]));

  return new Set([...lastImpressions].filter(([, impression]) => !impression.isStartRight).map(([name]) => name));
}

function saveImpression(voice: RecordedVoice, phrase: SpokenPhrase, { heard, clarity, isStartRight, isRight }: Take): void {
  const impression: SavedImpression = { voice: voice.key, name: phrase.name, heard: heard.join(' '), clarity, isStartRight, isRight };
  appendFileSync(IMPRESSIONS, `${JSON.stringify(impression)}\n`);
}

const misheardPhrases = listMisheardPhrases();

/** The phrase's clip, from the cache when it was spoken before; null when the voice cannot say it. */
async function recordPhrase(phrase: SpokenPhrase, voice: RecordedVoice, accents: AccentList, listener: Listener): Promise<Int16Array | null> {
  const listedAccent = findListedAccent(phrase, accents) ?? null;
  const { crisperStyleId: _, ...usualVoice } = voice;
  const identity = JSON.stringify([RECORDING_RULES, usualVoice, SAMPLE_RATE, phrase, listedAccent]);
  const clipFile = join(CLIPS, `${createHash('sha1').update(identity).digest('hex')}.pcm`);

  if (existsSync(clipFile) && !misheardPhrases.has(nameImpression(voice.key, phrase.name))) {
    return readClip(clipFile);
  }

  const pronunciation = await pronounce(phrase, accents, voice.id);
  const take = await recordClearly(await timePhrases(pronunciation, voice.id), voice, listener);

  if (take === null) {
    return null;
  }

  const { clip } = take;
  saveImpression(voice, phrase, take);
  // Written under another name first, so that a build stopped here leaves no half clip.
  writeFileSync(`${clipFile}.partial`, new Uint8Array(clip.buffer));
  renameSync(`${clipFile}.partial`, clipFile);

  return clip;
}

/** The clips of all phrases, in their order; several are recorded at the same time. */
async function recordPhrases(phrases: SpokenPhrase[], voice: RecordedVoice, accents: AccentList, listeners: Listener[]): Promise<(Int16Array | null)[]> {
  const clips: (Int16Array | null)[] = [];
  let nextIndex = 0;

  async function recordNextPhrases(listener: Listener): Promise<void> {
    while (nextIndex < phrases.length) {
      const index = nextIndex;
      nextIndex += 1;
      clips[index] = await recordPhrase(phrases[index], voice, accents, listener);

      if (nextIndex % 500 === 0) {
        console.log(`${voice.key}: ${nextIndex} / ${phrases.length}`);
      }
    }
  }

  await Promise.all(listeners.map(recordNextPhrases));

  return clips;
}

function encodePack(recording: Uint8Array[], packFile: string): void {
  const recordingFile = join(CACHE, 'all.pcm');
  writeFileSync(recordingFile, Buffer.concat(recording));
  execFileSync(
    'dotnet',
    ['run', '--project', 'tools/speech/encoder', '-c', 'Release', '--', recordingFile, packFile, String(SAMPLE_RATE), String(BITRATE)],
    { stdio: 'inherit' },
  );
}

/** Writes the voice's pack and its index, and returns what the manifest says about them. */
function writePack(voice: RecordedVoice, phrases: SpokenPhrase[], phraseClips: (Int16Array | null)[]): object {
  const recording: Uint8Array[] = [];
  const clips: Record<string, [start: number, length: number]> = {};
  const skipped: string[] = [];
  let position = 0;

  for (const [index, clip] of phraseClips.entries()) {
    const { name } = phrases[index];

    if (clip === null) {
      skipped.push(name);
      continue;
    }

    clips[name] = [position, clip.length];
    recording.push(new Uint8Array(clip.buffer));
    position += clip.length;
  }

  const packFile = join(PACK, `akarui-speech-${voice.key}.caf`);
  const indexFile = join(PACK, `akarui-speech-${voice.key}-index.json`);
  encodePack(recording, packFile);
  writeFileSync(indexFile, JSON.stringify({ sampleRate: SAMPLE_RATE, clips, skipped }));

  return {
    key: voice.key,
    name: `${voice.character} (${voice.style})`,
    terms: voice.terms,
    attribution: `VOICEVOX:${voice.character}`,
    clips: Object.keys(clips).length,
    skipped,
    minutes: Math.round(position / SAMPLE_RATE / 6) / 10,
    packBytes: statSync(packFile).size,
    indexBytes: statSync(indexFile).size,
  };
}

async function main(): Promise<void> {
  const engineVersion = await readEngineVersion();
  mkdirSync(CLIPS, { recursive: true });
  mkdirSync(PACK, { recursive: true });

  const accents = await loadAccents(join(CACHE, 'kanjium-accents.txt'));
  const phrases = separateHomophones(listSpokenPhrases(), accents);
  console.log(`${phrases.length} phrases`);

  const listeners = Array.from({ length: RECORDERS }, () => new Listener());
  const voices: object[] = [];

  for (const voice of VOICES) {
    voices.push(writePack(voice, phrases, await recordPhrases(phrases, voice, accents, listeners)));
  }

  listeners.forEach(listener => listener.close());

  const manifest = {
    builtAt: new Date().toISOString(),
    engine: `VOICEVOX ${engineVersion}`,
    source: 'https://voicevox.hiroshiba.jp/',
    pronunciation: 'Pitch accents from Kanjium (CC BY-SA 4.0), otherwise from the engine; see tools/speech/pronunciation.ts.',
    encoding: `Opus, ${BITRATE / 1000} kbit/s, mono, ${SAMPLE_RATE} Hz`,
    phrases: phrases.length,
    voices,
  };
  writeFileSync(join(PACK, 'manifest.json'), `${JSON.stringify(manifest, null, 1)}\n`);
  console.log(JSON.stringify(voices, null, 1));
}

await main();
