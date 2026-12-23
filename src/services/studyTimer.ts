/** Measures the time really spent in the app: visible, and touched within the last two minutes. */
import type { Learner } from '../core/Learner.ts';
import { MINUTE } from '../core/dates.ts';

const TICK = 1000;
const SAVE_EVERY = 15_000;
const LONGEST_PAUSE = 2 * MINUTE;
const ACTIVITY_EVENTS = ['pointerdown', 'pointermove', 'keydown', 'wheel', 'touchstart'];

export function startStudyTimer(learner: Learner): () => void {
  let lastActivityAt = Date.now();
  let lastTickAt = Date.now();
  let unsavedMilliseconds = 0;

  function noteActivity(): void {
    lastActivityAt = Date.now();
  }

  function save(): void {
    if (unsavedMilliseconds > 0) {
      learner.addActiveTime(unsavedMilliseconds, Date.now());
      unsavedMilliseconds = 0;
    }
  }

  function tick(): void {
    const now = Date.now();
    // After the device has slept, one tick can seem hours long.
    const elapsed = Math.min(now - lastTickAt, 2 * TICK);
    const isVisible = document.visibilityState === 'visible';
    const isInUse = now - lastActivityAt < LONGEST_PAUSE;
    lastTickAt = now;

    if (isVisible && isInUse) {
      unsavedMilliseconds += elapsed;
    }

    if (unsavedMilliseconds >= SAVE_EVERY) {
      save();
    }
  }

  function saveWhenHidden(): void {
    if (document.visibilityState === 'hidden') {
      save();
    }
  }

  const interval = window.setInterval(tick, TICK);
  ACTIVITY_EVENTS.forEach(name => window.addEventListener(name, noteActivity, { passive: true }));
  document.addEventListener('visibilitychange', saveWhenHidden);
  window.addEventListener('pagehide', save);

  return () => {
    save();
    window.clearInterval(interval);
    ACTIVITY_EVENTS.forEach(name => window.removeEventListener(name, noteActivity));
    document.removeEventListener('visibilitychange', saveWhenHidden);
    window.removeEventListener('pagehide', save);
  };
}
