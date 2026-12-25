/**
 * The two voices of the app, chosen in Settings → Sound. How each one speaks was settled by ear:
 * calm, low, and without sudden climbs.
 */
import type { ToneCurve } from './tone.ts';

export interface RecordedVoice {
  /** The value of the setting `sound.voice`, and the end of the pack's file names. */
  key: 'female' | 'male';
  /** The style's number in VOICEVOX. */
  id: number;
  /** A style of the same character that speaks more crisply, for words not understood otherwise; null when there is none. */
  crisperStyleId: number | null;
  character: string;
  style: string;
  terms: string;
  /** 1 is the engine's usual pace, 0.5 half as fast. */
  pace: number;
  /** How much of the engine's own rises and falls is kept: 1 is all of it, 0 a single note. */
  melodyRange: number;
  /** How far the whole melody is lowered, as a natural logarithm: 0.06 is about one semitone. */
  lowering: number;
  /** Louder and quieter frequencies; none when the voice is left as it is. */
  tone: ToneCurve | null;
}

/** Less hum at the bottom and more edge where consonants are told apart. */
const SHARP_TONE: ToneCurve = [
  [0, 0], [90, 0], [180, -1], [350, -3], [900, -1], [1800, 2], [2800, 5], [4500, 5], [6500, 3], [9000, 2], [12000, 2],
];

export const VOICES: RecordedVoice[] = [
  {
    key: 'female',
    id: 2,
    crisperStyleId: 6,
    character: '四国めたん',
    style: 'ノーマル',
    terms: 'https://zunko.jp/con_ongen_kiyaku.html',
    pace: 0.88,
    melodyRange: 0.4,
    lowering: 0.19,
    tone: null,
  },
  {
    key: 'male',
    id: 13,
    crisperStyleId: null,
    character: '青山龍星',
    style: 'ノーマル',
    terms: 'https://www.virvoxproject.com/voicevoxの利用規約',
    pace: 0.78,
    melodyRange: 1,
    lowering: 0.12,
    tone: SHARP_TONE,
  },
];
