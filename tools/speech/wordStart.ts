/**
 * The beginning of a word. The engine hardly says a b, d, g or z that comes right after silence: べんきょう
 * is heard as "henkyō". So such a word is spoken after a short lead-in (ア, ソノ, ン), where the consonant
 * is said in full, and the lead-in is cut off here without leaving a trace of itself.
 */
const FRAME_SECONDS = 0.005;
/** How far from the asked moment the quietest place to cut is looked for. */
const CUT_SEARCH_SECONDS = 0.006;
const FADE_IN_SECONDS = 0.02;

function measureLoudness(samples: Float64Array, start: number, end: number): number {
  const frame = samples.subarray(Math.max(0, start), Math.max(1, end));
  const energy = frame.reduce((sum, sample) => sum + sample * sample, 0);

  return Math.sqrt(energy / Math.max(1, frame.length)) + 1e-9;
}

function findQuietestPlace(samples: Float64Array, around: number, sampleRate: number): number {
  const reach = Math.round(CUT_SEARCH_SECONDS * sampleRate);
  const frameLength = Math.round(FRAME_SECONDS * sampleRate);
  let quietest = Math.max(0, around - reach);

  for (let place = quietest; place <= around + reach; place += Math.round(frameLength / 2)) {
    const isQuieter = measureLoudness(samples, place, place + frameLength) < measureLoudness(samples, quietest, quietest + frameLength);
    quietest = isQuieter ? place : quietest;
  }

  return quietest;
}

/**
 * Up to the consonant's quietest moment the loudness may only grow, as it does when a person begins to
 * speak. A rest of the lead-in, louder than that, would sound like a word cut in half.
 */
function removeLeadInRest(samples: Float64Array, vowelStart: number, sampleRate: number): void {
  const frameLength = Math.round(FRAME_SECONDS * sampleRate);
  const frameCount = Math.max(1, Math.floor(vowelStart / frameLength));
  const loudnesses = Array.from({ length: frameCount }, (_, frame) => {
    return measureLoudness(samples, (frame - 1) * frameLength, (frame + 2) * frameLength);
  });
  const quietest = Math.min(...loudnesses);
  const quietestFrame = loudnesses.indexOf(quietest);

  for (let index = 0; index < quietestFrame * frameLength; index++) {
    const place = Math.max(0, index / frameLength - 0.5);
    const frame = Math.floor(place);
    const gain = quietest / loudnesses[frame];
    const nextGain = quietest / loudnesses[Math.min(quietestFrame, frame + 1)];
    samples[index] *= gain + (nextGain - gain) * (place - frame);
  }
}

/**
 * The recording from the given moment on, its voice coming in smoothly out of silence.
 *
 * @param cutAt Where to cut, in seconds: at the beginning of the word's consonant or a little before it.
 * @param vowelStart Where the word's first vowel begins, in seconds.
 */
export function cutLeadIn(samples: Float64Array, cutAt: number, vowelStart: number, sampleRate: number): Float64Array {
  const cut = findQuietestPlace(samples, Math.round(cutAt * sampleRate), sampleRate);
  const word = samples.slice(cut);
  removeLeadInRest(word, vowelStart * sampleRate - cut, sampleRate);
  const fadeLength = Math.round(FADE_IN_SECONDS * sampleRate);

  for (let index = 0; index < fadeLength; index++) {
    word[index] *= 0.5 - 0.5 * Math.cos((Math.PI * index) / fadeLength);
  }

  return word;
}

/** How long the consonant takes to grow louder and to fall back, so that no click is heard. */
const STRENGTHENING_RISE_SECONDS = 0.005;

/**
 * Makes the first consonant of a word louder, without a step at either end.
 *
 * @param start Where the consonant begins, in seconds.
 * @param vowelStart Where the vowel after it begins, in seconds.
 * @param gain How many times louder the consonant becomes.
 */
export function strengthenConsonant(samples: Float64Array, start: number, vowelStart: number, gain: number, sampleRate: number): Float64Array {
  const rise = STRENGTHENING_RISE_SECONDS * sampleRate;

  return samples.map((sample, index) => {
    const riseAfterStart = (index - start * sampleRate) / rise;
    const fallBeforeVowel = (vowelStart * sampleRate - index) / rise;
    const share = Math.max(0, Math.min(1, riseAfterStart, fallBeforeVowel));

    return sample * (1 + (gain - 1) * share);
  });
}
