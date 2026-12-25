/** The local interface of the VOICEVOX engine, which the VOICEVOX app also opens while it runs. */

const ENGINE_ADDRESS = process.env.VOICEVOX_URL ?? 'http://127.0.0.1:50021';

/** One beat of Japanese: き, きょ, ん, or the small っ. */
export interface Mora {
  text: string;
  consonant: string | null;
  /** In seconds, at the engine's usual pace. */
  consonant_length: number | null;
  vowel: string;
  vowel_length: number;
  /** The logarithm of the frequency; 0 for a beat without a voice. */
  pitch: number;
  [property: string]: unknown;
}

export interface AccentPhrase {
  moras: Mora[];
  /** The mora after which the pitch falls, counted from 1; the last one when it does not fall. */
  accent: number;
  pause_mora: Mora | null;
  is_interrogative: boolean;
}

async function request(path: string, body?: unknown): Promise<Response> {
  const response = await fetch(ENGINE_ADDRESS + path, {
    method: 'POST',
    headers: { 'content-type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });

  if (!response.ok) {
    throw new Error(`VOICEVOX refused ${path}: ${response.status} ${await response.text()}`);
  }

  return response;
}

export async function readEngineVersion(): Promise<string> {
  try {
    const response = await fetch(`${ENGINE_ADDRESS}/version`);

    return await response.json() as string;
  } catch {
    throw new Error(`VOICEVOX does not answer at ${ENGINE_ADDRESS}. Start the VOICEVOX app or its engine (https://voicevox.hiroshiba.jp/) first.`);
  }
}

/** How the engine reads a text: its moras and accents. */
export async function analyzeText(text: string, voice: number): Promise<AccentPhrase[]> {
  const response = await request(`/accent_phrases?speaker=${voice}&text=${encodeURIComponent(text)}`);

  return await response.json() as AccentPhrase[];
}

/** The moras of katakana exactly as written, with the accent on the given mora. */
export async function analyzeKana(moras: string[], accent: number, voice: number): Promise<AccentPhrase[]> {
  const notation = moras.map((mora, index) => index + 1 === accent ? `${mora}'` : mora).join('');
  const response = await request(`/accent_phrases?speaker=${voice}&is_kana=true&text=${encodeURIComponent(notation)}`);

  return await response.json() as AccentPhrase[];
}

/** The phrases with the lengths and pitches of their beats worked out again, for when their accents were changed. */
export async function timePhrases(phrases: AccentPhrase[], voice: number): Promise<AccentPhrase[]> {
  const response = await request(`/mora_data?speaker=${voice}`, phrases);

  return await response.json() as AccentPhrase[];
}

/** Left after the voice, so that the last sound dies away by itself. Slower paces stretch it too. */
export const SILENCE_AFTER_SECONDS = 0.35;

export interface SpeechSettings {
  voice: number;
  sampleRate: number;
  /** 1 is the engine's usual pace, 0.5 half as fast. */
  pace: number;
}

/** Speaks the phrases: 16-bit mono samples. */
export async function speak(phrases: AccentPhrase[], { voice, sampleRate, pace }: SpeechSettings): Promise<Int16Array> {
  const query = {
    accent_phrases: phrases,
    speedScale: pace,
    pitchScale: 0,
    intonationScale: 1,
    volumeScale: 1,
    prePhonemeLength: 0.1,
    postPhonemeLength: SILENCE_AFTER_SECONDS,
    outputSamplingRate: sampleRate,
    outputStereo: false,
  };
  const wav = Buffer.from(await (await request(`/synthesis?speaker=${voice}`, query)).arrayBuffer());
  const dataChunk = wav.indexOf('data', 12, 'latin1');
  const samples = wav.subarray(dataChunk + 8);

  return new Int16Array(samples.buffer.slice(samples.byteOffset, samples.byteOffset + samples.length - samples.length % 2));
}
