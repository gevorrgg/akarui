const ICON_PATHS = {
  learn: 'M4 5.5c3-1 5.5-.8 8 1 2.500-1.800 5-2 8-1V18c-3-1-5.500-.800-8 1-2.500-1.800-5-2-8-1zM12 6.500V19',
  cards: 'M7 4h10a2 2 0 0 1 2 2v12a2 2 0 0 1-2 2H7a2 2 0 0 1-2-2V6a2 2 0 0 1 2-2zM9 9h6M12 7.500V9M9.500 15.500c2.500-1.500 3-4 3-6.500M10 12.500c1.500 1 3 2 5 3',
  exercises: 'M4 7h9M17 7h3M4 17h3M11 17h9M15 4.500a2.500 2.500 0 1 0 0 5 2.500 2.500 0 0 0 0-5zM9 14.500a2.500 2.500 0 1 0 0 5 2.500 2.500 0 0 0 0-5z',
  progress: 'M5 20v-6M12 20V5M19 20v-9',
  settings: 'M12 9a3 3 0 1 0 0 6 3 3 0 0 0 0-6zM12 3v2.500M12 18.500V21M3 12h2.500M18.500 12H21M5.600 5.600l1.800 1.800M16.600 16.600l1.800 1.800M18.400 5.600l-1.800 1.800M7.400 16.600l-1.800 1.800',
  speaker: 'M4 9.500v5h3.500L12 18.500v-13L7.500 9.500zM15.500 9a4 4 0 0 1 0 6M18 6.500a8 8 0 0 1 0 11',
  close: 'M6 6l12 12M18 6L6 18',
  play: 'M8 5.500v13l11-6.500z',
  back: 'M14.500 5l-7 7 7 7',
  forward: 'M9.500 5l7 7-7 7',
  undo: 'M8 5L4 9l4 4M4 9h9.500a5.500 5.500 0 0 1 0 11H9',
  clear: 'M5 7h14M10 7V4.500h4V7M7 7l1 13h8l1-13',
  hint: 'M12 3a6 6 0 0 0-3.500 10.900V16h7v-2.100A6 6 0 0 0 12 3zM9.500 19.500h5',
  check: 'M5 12.500l4.500 4.500L19 7.500',
  search: 'M11 4a7 7 0 1 0 0 14 7 7 0 0 0 0-14zM16 16l4.500 4.500',
  plus: 'M12 5v14M5 12h14',
} as const;

export type IconName = keyof typeof ICON_PATHS;

export function Icon({ name }: { name: IconName }) {
  return (
    <svg className="icon" viewBox="0 0 24 24" aria-hidden="true">
      <path d={ICON_PATHS[name]} />
    </svg>
  );
}
