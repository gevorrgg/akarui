/** The engine's own melody, lowered and evened out for one of the app's voices. */
import type { AccentPhrase, Mora } from './voicevox.ts';

/** Beats without a voice (the し of した) carry no pitch. */
function isVoiced(mora: Mora): boolean {
  return mora.pitch > 0;
}

export interface MelodySettings {
  melodyRange: number;
  lowering: number;
}

/** Every beat moves towards the phrase's middle pitch, and all of them down, so the accent keeps its shape. */
export function settleMelody(phrases: AccentPhrase[], { melodyRange, lowering }: MelodySettings): AccentPhrase[] {
  const pitches = phrases.flatMap(phrase => phrase.moras).filter(isVoiced).map(mora => mora.pitch);

  if (pitches.length === 0) {
    return phrases;
  }

  const middle = pitches.reduce((sum, pitch) => sum + pitch, 0) / pitches.length;

  function settleBeat(mora: Mora): Mora {
    return isVoiced(mora) ? { ...mora, pitch: middle + melodyRange * (mora.pitch - middle) - lowering } : mora;
  }

  return phrases.map(phrase => ({ ...phrase, moras: phrase.moras.map(settleBeat) }));
}
