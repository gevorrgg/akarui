import { describe, expect, it } from 'vitest';
import type { Character } from '../../engine/content/types.ts';
import { getMainSoundSpeech, getReadingSpeech, nameSpeech } from '../../engine/core/speech.ts';
import { finishClip, removeHissAfterWord } from '../../tools/speech/clips.ts';
import { separateHomophones } from '../../tools/speech/homophones.ts';
import { settleMelody } from '../../tools/speech/melody.ts';
import { shapeTone } from '../../tools/speech/tone.ts';
import type { AccentPhrase } from '../../tools/speech/voicevox.ts';
import { cutLeadIn, strengthenConsonant } from '../../tools/speech/wordStart.ts';

const SAMPLE_RATE = 24000;

/** A phrase as the engine gives it: each beat a consonant, a vowel and a pitch (0 for a beat without a voice). */
function createPhrase(pitches: number[]): AccentPhrase {
  const moras = pitches.map(pitch => ({ text: 'カ', consonant: 'k', consonant_length: 0.05, vowel: 'a', vowel_length: 0.1, pitch }));

  return { moras, accent: 1, pause_mora: null, is_interrogative: false };
}

function getPitches(phrase: AccentPhrase): number[] {
  return phrase.moras.map(mora => mora.pitch);
}

describe('the name of what is said', () => {
  it('tells apart words with one reading', () => {
    expect(nameSpeech('かみ', '神')).toBe('かみ|神');
    expect(nameSpeech('いつも', 'いつも')).toBe('いつも');
  });

  it('names a kun reading as the word it is, and an on reading by its sound', () => {
    expect(getReadingSpeech('食', 'た.べる', 'kun')).toBe('たべる|食べる');
    expect(getReadingSpeech('食', 'ショク', 'on')).toBe('ショク');
  });

  it('names the main sound of a kanji by the reading or the word it is', () => {
    const readings = { symbol: '食', onReadings: ['ショク'], kunReadings: ['た.べる'], rareOnReadings: [], rareKunReadings: [] };
    const character = readings as unknown as Character;

    expect(getMainSoundSpeech(character, 'たべる')).toBe('たべる|食べる');
    expect(getMainSoundSpeech(character, 'ショク')).toBe('ショク');
    expect(getMainSoundSpeech(character, 'しょく')).toBe('しょく|食');
  });
});

describe('the recordings of words read alike', () => {
  const accents = { byWord: new Map([['紙|かみ', 2], ['神|かみ', 1], ['髪|かみ', 0]]), byReading: new Map() };

  it('gives a word its own recording only when it is heard differently', () => {
    const phrases = [{ name: 'かみ', reading: 'かみ', writtenForms: ['紙', '神', '髪'] }];

    expect(separateHomophones(phrases, accents).map(phrase => phrase.name)).toEqual(['かみ', 'かみ|神']);
  });
});

describe('the melody of a recorded voice', () => {
  it('is lower and has smaller rises and falls, in the same places', () => {
    const [phrase] = settleMelody([createPhrase([5.6, 6, 5.8])], { melodyRange: 0.5, lowering: 0.1 });
    const [first, second, third] = getPitches(phrase);

    expect([first, second, third]).toEqual([5.6, 5.8, 5.7].map(pitch => expect.closeTo(pitch, 5)));
  });

  it('leaves beats without a voice as they are', () => {
    const [phrase] = settleMelody([createPhrase([0, 5.8, 5.9])], { melodyRange: 0.5, lowering: 0.1 });

    expect(getPitches(phrase)[0]).toBe(0);
  });
});

/** A hum of the given loudness for each stretch of 50 ms. */
function createHum(loudnesses: number[], frequency = 200): Float64Array {
  const stretch = SAMPLE_RATE * 0.05;

  return Float64Array.from({ length: loudnesses.length * stretch }, (_, index) => {
    return loudnesses[Math.floor(index / stretch)] * Math.sin((2 * Math.PI * frequency * index) / SAMPLE_RATE);
  });
}

function measureSize(samples: Float64Array | Int16Array): number {
  return Math.sqrt([...samples].reduce((sum, sample) => sum + sample * sample, 0) / samples.length);
}

describe('a word cut out after a lead-in', () => {
  /** A loud lead-in, the quiet of a closing consonant, and the word's vowel. */
  const recording = createHum([8000, 8000, 400, 8000, 8000, 8000]);

  it('keeps no scrap of the lead-in, even when it is cut too early', () => {
    const word = cutLeadIn(recording, 0.06, 0.15, SAMPLE_RATE);
    const beforeVowel = word.slice(0, SAMPLE_RATE * 0.07);
    const peak = beforeVowel.reduce((highest, sample) => Math.max(highest, Math.abs(sample)), 0);

    expect(peak).toBeLessThan(900);
  });

  it('begins in silence and keeps the vowel as loud as it was', () => {
    const word = cutLeadIn(recording, 0.1, 0.15, SAMPLE_RATE);

    expect(Math.abs(word[0])).toBe(0);
    expect(word.slice(-2400)).toEqual(recording.slice(-2400));
  });
});

describe('a strengthened consonant', () => {
  it('is louder, while the sound around it and the joins stay as they were', () => {
    const steady = new Float64Array(SAMPLE_RATE).fill(100);
    const strengthened = strengthenConsonant(steady, 0.2, 0.3, 3, SAMPLE_RATE);

    expect(strengthened[SAMPLE_RATE * 0.25]).toBeCloseTo(300);
    expect(strengthened[SAMPLE_RATE * 0.2]).toBeCloseTo(100);
    expect(strengthened[SAMPLE_RATE * 0.3]).toBeCloseTo(100);
    expect(strengthened[SAMPLE_RATE * 0.5]).toBe(100);
  });
});

describe('the tone of a recording', () => {
  const curve: [number, number][] = [[0, 0], [1000, 0], [3000, 6], [12000, 6]];

  it('makes the wanted frequencies louder and leaves the others', () => {
    const low = createHum(Array(10).fill(1000), 400);
    const high = createHum(Array(10).fill(1000), 5000);

    expect(measureSize(shapeTone(low, curve, SAMPLE_RATE)) / measureSize(low)).toBeCloseTo(1, 1);
    expect(measureSize(shapeTone(high, curve, SAMPLE_RATE)) / measureSize(high)).toBeCloseTo(2, 1);
  });
});

describe('a finished clip', () => {
  function createTone(size: number): Float64Array {
    return Float64Array.from({ length: SAMPLE_RATE }, (_, index) => {
      const isSpeaking = index > SAMPLE_RATE * 0.3 && index < SAMPLE_RATE * 0.6;

      return isSpeaking ? size * Math.sin(index / 10) : 0;
    });
  }

  function findPeak(clip: Int16Array): number {
    return clip.reduce((peak, sample) => Math.max(peak, Math.abs(sample)), 0);
  }

  it('is as loud as the others, is cut to the voice and ends in silence', () => {
    const quiet = finishClip(createTone(1000), SAMPLE_RATE)!;
    const loud = finishClip(createTone(20000), SAMPLE_RATE)!;

    expect(findPeak(quiet) / findPeak(loud)).toBeCloseTo(1, 1);
    expect(quiet.length).toBeLessThan(SAMPLE_RATE * 0.6);
    expect(quiet[0]).toBe(0);
    expect(quiet.at(-1)).toBe(0);
  });

  it('is nothing for silence', () => {
    expect(finishClip(new Float64Array(SAMPLE_RATE), SAMPLE_RATE)).toBeNull();
  });
  it('has the hiss after the word faded out, and the word untouched', () => {
    const recording = createHum([8000, 8000, 60, 60, 60, 60, 60, 60, 60]);
    const quietened = removeHissAfterWord(recording, 0.35, SAMPLE_RATE);

    expect(quietened.slice(0, SAMPLE_RATE * 0.19)).toEqual(recording.slice(0, SAMPLE_RATE * 0.19));
    expect(measureSize(quietened.slice(-SAMPLE_RATE * 0.05))).toBeCloseTo(0, 5);
  });
});
