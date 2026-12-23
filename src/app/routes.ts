import { useSyncExternalStore } from 'react';

export type Route =
  | { page: 'learn' | 'cards' | 'exercises' | 'advanced' | 'progress' | 'settings' }
  | { page: 'session'; symbols?: string[] }
  | { page: 'trial'; exerciseId: string };

const SIMPLE_PAGES = ['learn', 'cards', 'exercises', 'advanced', 'progress', 'settings'] as const;

function parseRoute(hash: string): Route {
  const [page, parameter] = decodeURIComponent(hash.replace(/^#\/?/, '')).split('/');

  if (page === 'session') {
    return { page, symbols: parameter ? parameter.split(',') : undefined };
  }

  if (page === 'trial' && parameter) {
    return { page, exerciseId: parameter };
  }

  const simplePage = SIMPLE_PAGES.find(name => name === page);

  return { page: simplePage ?? 'learn' };
}

function subscribeToHash(listener: () => void): () => void {
  window.addEventListener('hashchange', listener);

  return () => window.removeEventListener('hashchange', listener);
}

export function useRoute(): Route {
  const hash = useSyncExternalStore(subscribeToHash, () => window.location.hash);

  return parseRoute(hash);
}

export function goTo(address: string): void {
  window.location.hash = `#/${address}`;
}

export function practiseOnly(symbols: string[]): void {
  goTo(`session/${encodeURIComponent(symbols.join(','))}`);
}
