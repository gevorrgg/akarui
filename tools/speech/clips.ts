/** A recorded clip made ready for the pack: cut to the voice, as loud as the others, with quiet around it. */

const FRAME_SECONDS = 0.01;
/** Frames this far below the loudest one are silence: low enough to keep the breath of a final す or ふ. */
const SILENCE_BELOW_LOUDEST = 0.004;
/** Frames this far below the loudest one do not count as voice when the loudness is measured. */
const VOICE_BELOW_LOUDEST = 0.1;
/** Loudspeakers that were asleep swallow the first moment of a sound: let it be silence. */
const QUIET_BEFORE_SECONDS = 0.15;
const QUIET_AFTER_SECONDS = 0.12;
/** The fades lie in the quiet before and after the voice, never on the voice itself. */
const FADE_IN_SECONDS = 0.01;
const FADE_OUT_SECONDS = 0.05;

/** The loudness of the voice, about −18 dB, and where the loudest peaks begin to be rounded off. */
const VOICE_LOUDNESS = 0.125 * 32768;
const ROUNDING_START = 0.7 * 32768;
const HIGHEST_PEAK = 0.95 * 32768;

function measureFrames(samples: Float64Array, frameLength: number): number[] {
  const loudnesses: number[] = [];

  for (let start = 0; start < samples.length; start += frameLength) {
    const frame = samples.subarray(start, start + frameLength);
    const energy = frame.reduce((sum, sample) => sum + sample * sample, 0);
    loudnesses.push(Math.sqrt(energy / frame.length));
  }

  return loudnesses;
}

/** Peaks above the start of the rounding are bent down smoothly instead of being cut. */
function roundPeak(sample: number): number {
  const size = Math.abs(sample);

  if (size <= ROUNDING_START) {
    return sample;
  }

  const room = HIGHEST_PEAK - ROUNDING_START;

  return Math.sign(sample) * (ROUNDING_START + room * Math.tanh((size - ROUNDING_START) / room));
}

/** By this long after a word's last beat the voice itself has died away. */
const VOICE_DIES_AWAY_SECONDS = 0.1;
const HISS_FADE_SECONDS = 0.15;

/**
 * After a word the engine goes on with a faint hiss that stops at once, which makes the word itself seem
 * cut off. The hiss is faded out; the voice is over before that and is left as it is.
 *
 * @param silenceAfterWord How long before the end of the recording the word's last beat ends, in seconds.
 */
export function removeHissAfterWord(samples: Float64Array, silenceAfterWord: number, sampleRate: number): Float64Array {
  const fadeStart = samples.length - (silenceAfterWord - VOICE_DIES_AWAY_SECONDS) * sampleRate;

  return samples.map((sample, index) => {
    const progress = Math.min(1, Math.max(0, (index - fadeStart) / (HISS_FADE_SECONDS * sampleRate)));

    return sample * (0.5 + 0.5 * Math.cos(Math.PI * progress));
  });
}

/** Null when there is nothing but silence. */
export function finishClip(samples: Float64Array, sampleRate: number): Int16Array | null {
  const frameLength = Math.round(sampleRate * FRAME_SECONDS);
  const loudnesses = measureFrames(samples, frameLength);
  const loudest = Math.max(...loudnesses);

  if (loudest < 1) {
    return null;
  }

  const isHeard = (loudness: number): boolean => loudness > loudest * SILENCE_BELOW_LOUDEST;
  const firstHeard = loudnesses.findIndex(isHeard) * frameLength;
  const lastHeard = (loudnesses.findLastIndex(isHeard) + 1) * frameLength;
  const quietBefore = Math.round(sampleRate * QUIET_BEFORE_SECONDS);
  const clipLength = quietBefore + lastHeard - firstHeard + Math.round(sampleRate * QUIET_AFTER_SECONDS);

  const voicedFrames = loudnesses.filter(loudness => loudness > loudest * VOICE_BELOW_LOUDEST);
  const voiceEnergy = voicedFrames.reduce((sum, loudness) => sum + loudness * loudness, 0) / voicedFrames.length;
  const gain = VOICE_LOUDNESS / Math.sqrt(voiceEnergy);

  return Int16Array.from({ length: clipLength }, (_, index) => {
    const sample = samples[firstHeard - quietBefore + index] ?? 0;
    const fadeIn = Math.min(1, index / (sampleRate * FADE_IN_SECONDS));
    const fadeOut = Math.min(1, (clipLength - 1 - index) / (sampleRate * FADE_OUT_SECONDS));

    return Math.round(roundPeak(sample * gain) * fadeIn * fadeOut);
  });
}
