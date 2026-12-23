import type { Trap } from './types.ts';

/** Mistakes that many learners make, and what helps against them. */
export const TRAP_EXPLANATIONS: Record<Trap, { name: string; advice: string }> = {
  'long-vowel': { name: 'Long vowels', advice: 'Watch the length: a long vowel lasts two beats.' },
  voicing: { name: 'Voiced consonants', advice: 'Mind the dakuten: か and が are different sounds.' },
  'double-consonant': { name: 'Small っ', advice: 'A small っ is a beat of silence before the next consonant.' },
  glide: { name: 'Small ゃ ゅ ょ', advice: 'A small ゃ, ゅ or ょ joins the kana before it into one beat.' },
  'look-alike': { name: 'Look-alikes', advice: 'These look alike. Compare them stroke by stroke.' },
  'on-kun': { name: 'On and kun readings', advice: 'That reading belongs to this kanji, but not here.' },
  'stroke-order': { name: 'Stroke order', advice: 'Check the stroke order: usually top to bottom, left to right.' },
  'stroke-direction': { name: 'Stroke direction', advice: 'One stroke went the wrong way.' },
  okurigana: { name: 'Okurigana', advice: 'The kana tail is the part that changes when the word is inflected.' },
};
