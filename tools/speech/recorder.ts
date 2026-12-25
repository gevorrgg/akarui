/**
 * Records one phrase the way a person would want to hear it: said by the engine, listened to, and, when
 * its first sound was swallowed, said again after a lead-in. The clearest take is kept.
 */
import { finishClip, removeHissAfterWord } from './clips.ts';
import type { Impression, Listener } from './listener.ts';
import { settleMelody } from './melody.ts';
import { shapeTone } from './tone.ts';
import { analyzeKana, SILENCE_AFTER_SECONDS, speak } from './voicevox.ts';
import type { AccentPhrase, Mora } from './voicevox.ts';
import type { RecordedVoice } from './voices.ts';
import { cutLeadIn, strengthenConsonant } from './wordStart.ts';

export const SAMPLE_RATE = 24000;

/** After silence the engine hardly says these. */
const EASILY_SWALLOWED = new Set(['b', 'by', 'd', 'dy', 'g', 'gw', 'gy', 'j', 'z']);
const VOWELS = new Set(['a', 'i', 'u', 'e', 'o']);
const LEAD_INS = [['ア'], ['ソ', 'ノ'], ['ン']];
/** A small っ stops the voice right before the word, which gives k, s and t their full force. */
const LEAD_IN_BEFORE_VOICELESS = [['ア', 'ッ']];
/** Where to cut the lead-in, in seconds before the word: the engine's own timing is right to about this much. */
const CUTS_BEFORE_WORD = [0, 0.015, 0.03];

const CLEAR_ENOUGH = 5;
/** For a word that was heard wrongly before, any clear majority will do. */
const CLEAR_ENOUGH_AT_LAST = 2;

/** Another way to say a word whose first sound is not heard: a little slower, less lowered, or with a stronger consonant. */
interface Emphasis {
  /** Shares of the voice's own pace and lowering. */
  pace: number;
  lowering: number;
  /** How many times louder the first consonant is. */
  consonantGain: number;
  usesCrisperStyle: boolean;
}

const NO_EMPHASIS: Emphasis = { pace: 1, lowering: 1, consonantGain: 1, usesCrisperStyle: false };
/** From the least noticeable to the most: the first one that is heard rightly is taken. */
const EMPHASES: Emphasis[] = [
  { ...NO_EMPHASIS, consonantGain: 2.5 },
  { ...NO_EMPHASIS, pace: 0.88 },
  { ...NO_EMPHASIS, lowering: 0.5, consonantGain: 2 },
  { ...NO_EMPHASIS, pace: 0.8, consonantGain: 3 },
  { ...NO_EMPHASIS, pace: 0.85, lowering: 0.5, consonantGain: 3 },
  { ...NO_EMPHASIS, lowering: 0, consonantGain: 3 },
  { ...NO_EMPHASIS, pace: 0.8, lowering: 0, consonantGain: 3.5 },
  { ...NO_EMPHASIS, lowering: 0.5, usesCrisperStyle: true },
  { ...NO_EMPHASIS, pace: 0.85, consonantGain: 2, usesCrisperStyle: true },
];
const PENALTY_FOR_ANOTHER_START = 8;
const PENALTY_FOR_ANOTHER_SOUND = 6;

export interface Take extends Impression {
  clip: Int16Array;
  /** Whether the word is heard to begin as it should, and whether all of it is as it should be. */
  isStartRight: boolean;
  isRight: boolean;
  /** How good the take is, compared with other takes of the phrase. */
  rating: number;
}

/** The engine writes a vowel said without a voice as a capital (kUsa); for the listener it is the same vowel. */
function ignoreVoicelessness(phoneme: string): string {
  return /^[AIUEO]$/.test(phoneme) ? phoneme.toLowerCase() : phoneme;
}

function isVoicelessConsonant(phoneme: string): boolean {
  return /^(k|s|t|c|h|f|p)/.test(phoneme) && phoneme !== 'cl';
}

function listPhonemes(phrases: AccentPhrase[]): string[] {
  return phrases
    .flatMap(phrase => phrase.moras)
    .flatMap(mora => mora.consonant === null ? [mora.vowel] : [mora.consonant, mora.vowel])
    .map(ignoreVoicelessness);
}

/** The phonemes with long vowels as short ones: how long a vowel is, the listener often mistakes. */
function shortenVowels(phonemes: string[]): string[] {
  return phonemes.filter((phoneme, index) => phoneme !== phonemes[index - 1]);
}

function measureDuration(phrases: AccentPhrase[]): number {
  const beats = phrases.flatMap(phrase => phrase.pause_mora === null ? phrase.moras : [...phrase.moras, phrase.pause_mora]);

  return beats.reduce((sum, beat) => sum + (beat.consonant_length ?? 0) + beat.vowel_length, 0);
}

async function say(phrases: AccentPhrase[], voice: RecordedVoice): Promise<Float64Array> {
  const spoken = Float64Array.from(await speak(phrases, { voice: voice.id, sampleRate: SAMPLE_RATE, pace: voice.pace }));
  const recording = removeHissAfterWord(spoken, SILENCE_AFTER_SECONDS / voice.pace, SAMPLE_RATE);

  return voice.tone === null ? recording : shapeTone(recording, voice.tone, SAMPLE_RATE);
}

/** The lead-in as a phrase of its own, on the pitch the word begins with, so that the voice does not jump into the word. */
async function createLeadIn(moras: string[], word: AccentPhrase[], voice: RecordedVoice): Promise<AccentPhrase> {
  const [leadIn] = await analyzeKana(moras, moras.length, voice.id);
  const firstPitch = word.flatMap(phrase => phrase.moras).find(mora => mora.pitch > 0)?.pitch ?? 0;
  const onFirstPitch = (mora: Mora): Mora => ({ ...mora, pitch: mora.pitch > 0 ? firstPitch : 0 });

  return { ...leadIn, moras: leadIn.moras.map(onFirstPitch) };
}

async function judgeTake(recording: Float64Array, phonemes: string[], listener: Listener): Promise<Take | null> {
  const clip = finishClip(recording, SAMPLE_RATE);

  if (clip === null) {
    return null;
  }

  const impression = await listener.listen(clip, SAMPLE_RATE, phonemes);
  const heard = shortenVowels(impression.heard.map(ignoreVoicelessness));
  const wanted = shortenVowels(phonemes);
  // After a first vowel the listener often adds a glide (いう as i y u), so there the vowel alone counts.
  const start = wanted.slice(0, VOWELS.has(wanted[0]) ? 1 : 2);
  const isStartRight = start.every((phoneme, index) => heard[index] === phoneme);
  const isRight = heard.join(' ') === wanted.join(' ');
  const rating = impression.clarity
    - (isStartRight ? 0 : PENALTY_FOR_ANOTHER_START)
    - (isRight ? 0 : PENALTY_FOR_ANOTHER_SOUND);

  return { ...impression, clip, isStartRight, isRight, rating };
}

/** Where the word and its first vowel begin, in seconds, by the engine's own timing. */
function findWordStart(recording: Float64Array, word: AccentPhrase[], pace: number): { wordStart: number; vowelStart: number } {
  const wordStart = recording.length / SAMPLE_RATE - (measureDuration(word) + SILENCE_AFTER_SECONDS) / pace;

  return { wordStart, vowelStart: wordStart + (word[0].moras[0].consonant_length ?? 0) / pace };
}

/** The phrase said by itself, as the engine does it best when nothing is swallowed. */
async function takeWhole(word: AccentPhrase[], phonemes: string[], voice: RecordedVoice, listener: Listener, consonantGain = 1): Promise<Take | null> {
  const recording = await say(word, voice);
  const { wordStart, vowelStart } = findWordStart(recording, word, voice.pace);

  return judgeTake(consonantGain === 1 ? recording : strengthenConsonant(recording, wordStart, vowelStart, consonantGain, SAMPLE_RATE), phonemes, listener);
}

/** The phrase said after each lead-in, cut at a few moments. */
async function* takeWithLeadIns(leadIns: string[][], word: AccentPhrase[], phonemes: string[], voice: RecordedVoice, listener: Listener): AsyncGenerator<Take | null> {
  for (const moras of leadIns) {
    const recording = await say([await createLeadIn(moras, word, voice), ...word], voice);
    const { wordStart, vowelStart } = findWordStart(recording, word, voice.pace);

    for (const cutBeforeWord of CUTS_BEFORE_WORD) {
      yield await judgeTake(cutLeadIn(recording, wordStart - cutBeforeWord, vowelStart, SAMPLE_RATE), phonemes, listener);
    }
  }
}

/** Every way to say the phrase, from the most natural to the most emphatic. */
async function* listTakes(phrases: AccentPhrase[], voice: RecordedVoice, listener: Listener): AsyncGenerator<{ take: Take | null; isEmphatic: boolean }> {
  const word = settleMelody(phrases, voice);
  const phonemes = listPhonemes(word);
  const isEasilySwallowed = EASILY_SWALLOWED.has(phonemes[0]);

  if (!isEasilySwallowed) {
    yield { take: await takeWhole(word, phonemes, voice, listener), isEmphatic: false };
  }

  for await (const take of takeWithLeadIns(LEAD_INS, word, phonemes, voice, listener)) {
    yield { take, isEmphatic: false };
  }

  for (const emphasis of EMPHASES) {
    const crisperStyle = emphasis.usesCrisperStyle ? voice.crisperStyleId : voice.id;
    const changesNothingHere = isEasilySwallowed && emphasis.pace === 1 && emphasis.lowering === 1;

    if (crisperStyle === null || changesNothingHere) {
      continue;
    }

    const emphaticVoice = { ...voice, id: crisperStyle, pace: voice.pace * emphasis.pace, lowering: voice.lowering * emphasis.lowering };
    const emphaticWord = settleMelody(phrases, emphaticVoice);
    const consonantGain = isVoicelessConsonant(phonemes[0]) ? emphasis.consonantGain : 1;
    yield { take: await takeWhole(emphaticWord, phonemes, emphaticVoice, listener, consonantGain), isEmphatic: true };

    const leadIns = isVoicelessConsonant(phonemes[0]) ? LEAD_IN_BEFORE_VOICELESS : LEAD_INS;

    for await (const take of takeWithLeadIns(leadIns, emphaticWord, phonemes, emphaticVoice, listener)) {
      yield { take, isEmphatic: true };
    }
  }
}

/**
 * The first take that is heard rightly, else the clearest one; null when the voice cannot say the phrase.
 * Emphasis that does not help is not worth its less natural sound: then the clearest usual take is kept.
 */
export async function recordClearly(phrases: AccentPhrase[], voice: RecordedVoice, listener: Listener): Promise<Take | null> {
  const isEasilySwallowed = EASILY_SWALLOWED.has(listPhonemes(phrases)[0]);
  let best: Take | null = null;
  let bestWithoutEmphasis: Take | null = null;

  for await (const { take, isEmphatic } of listTakes(phrases, voice, listener)) {
    if (best !== null && best.isStartRight && isEmphatic) {
      return best;
    }

    if (take === null) {
      continue;
    }

    best = best === null || take.rating > best.rating ? take : best;
    bestWithoutEmphasis = isEmphatic ? bestWithoutEmphasis : best;
    const isWholeAndRight = !isEasilySwallowed && !isEmphatic && take.isStartRight;
    const isClear = take.isRight && take.rating >= (isEmphatic ? CLEAR_ENOUGH_AT_LAST : CLEAR_ENOUGH);

    if (isWholeAndRight || isClear) {
      return take;
    }
  }

  return best?.isStartRight ? best : bestWithoutEmphasis ?? best;
}
