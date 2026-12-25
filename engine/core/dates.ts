export const MINUTE = 60_000;
export const DAY = 24 * 60 * MINUTE;

/** The local calendar day as "2026-12-23". */
export function toDayKey(timestamp: number): string {
  const date = new Date(timestamp);
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');

  return `${date.getFullYear()}-${month}-${day}`;
}

/** Noon avoids the hour that disappears or repeats when clocks change. */
export function getDaysBefore(timestamp: number, dayCount: number): Date {
  const date = new Date(timestamp);
  date.setHours(12, 0, 0, 0);
  date.setDate(date.getDate() - dayCount);

  return date;
}

/** Midnight at the start of the local day this many days later, whatever the time was. */
export function getStartOfDayAfter(timestamp: number, dayCount: number): number {
  const date = new Date(timestamp);
  date.setHours(0, 0, 0, 0);
  date.setDate(date.getDate() + dayCount);

  return date.getTime();
}

/** The last days, oldest first, ending today. */
export function listRecentDays(timestamp: number, dayCount: number): Date[] {
  return Array.from({ length: dayCount }, (_, index) => getDaysBefore(timestamp, dayCount - 1 - index));
}

export function formatDuration(milliseconds: number): string {
  const totalMinutes = Math.round(milliseconds / MINUTE);
  const hours = Math.floor(totalMinutes / 60);
  const minutes = totalMinutes % 60;

  if (hours === 0) {
    return `${minutes} min`;
  }

  return minutes === 0 ? `${hours} h` : `${hours} h ${minutes} min`;
}

export function formatInterval(milliseconds: number): string {
  const days = milliseconds / DAY;

  if (days < 1) {
    return 'later today';
  }

  if (days < 1.5) {
    return 'tomorrow';
  }

  if (days < 45) {
    return `in ${Math.round(days)} days`;
  }

  if (days < 365) {
    return `in ${Math.round(days / 30)} months`;
  }

  return `in ${(days / 365).toFixed(1)} years`;
}
