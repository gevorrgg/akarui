/** Makes some frequencies of a recording louder and others quieter, without touching pitch or length. */

/** Points of frequency (Hz) and gain (dB), from 0 Hz to half the sample rate. */
export type ToneCurve = [frequency: number, gain: number][];

/** Long enough to shape frequencies as low as 100 Hz; odd, so that the sound is not shifted. */
const FILTER_LENGTH = 1025;
const FREQUENCY_STEPS = 1024;

function readGain(curve: ToneCurve, frequency: number): number {
  const next = curve.findIndex(([pointFrequency]) => pointFrequency >= frequency);

  if (next <= 0) {
    return 10 ** ((next === 0 ? curve[0] : curve[curve.length - 1])[1] / 20);
  }

  const [lowerFrequency, lowerGain] = curve[next - 1];
  const [upperFrequency, upperGain] = curve[next];
  const share = (frequency - lowerFrequency) / (upperFrequency - lowerFrequency);

  return 10 ** ((lowerGain + share * (upperGain - lowerGain)) / 20);
}

/** A symmetric filter with the curve's gains: the sum of its frequencies, under a Hamming window. */
function designFilter(curve: ToneCurve, sampleRate: number): Float64Array {
  const middle = (FILTER_LENGTH - 1) / 2;
  const gains = Array.from({ length: FREQUENCY_STEPS + 1 }, (_, step) => readGain(curve, (step / FREQUENCY_STEPS) * (sampleRate / 2)));

  return Float64Array.from({ length: FILTER_LENGTH }, (_, position) => {
    const distance = position - middle;
    const window = 0.54 - 0.46 * Math.cos((2 * Math.PI * position) / (FILTER_LENGTH - 1));
    let sum = (gains[0] + gains[FREQUENCY_STEPS] * Math.cos(Math.PI * distance)) / 2;

    for (let step = 1; step < FREQUENCY_STEPS; step++) {
      sum += gains[step] * Math.cos((Math.PI * step * distance) / FREQUENCY_STEPS);
    }

    return (sum / FREQUENCY_STEPS) * window;
  });
}

const filters = new Map<ToneCurve, Float64Array>();

/** The recording with the curve's tone. Values may pass 16 bits, so they are kept as fractions. */
export function shapeTone(samples: Float64Array, curve: ToneCurve, sampleRate: number): Float64Array {
  const filter = filters.get(curve) ?? designFilter(curve, sampleRate);
  filters.set(curve, filter);
  const middle = (FILTER_LENGTH - 1) / 2;
  const shaped = new Float64Array(samples.length);

  for (let index = 0; index < samples.length; index++) {
    const first = Math.max(0, index + middle - samples.length + 1);
    const last = Math.min(FILTER_LENGTH - 1, index + middle);
    let sum = 0;

    for (let position = first; position <= last; position++) {
      sum += filter[position] * samples[index + middle - position];
    }

    shaped[index] = sum;
  }

  return shaped;
}
