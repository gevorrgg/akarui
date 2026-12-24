import { join, resolve } from 'node:path';

export const PROJECT_DIRECTORY = resolve(import.meta.dirname, '..', '..');
/** Downloaded source data and per-text analysis, never committed. */
export const CACHE_DIRECTORY = join(PROJECT_DIRECTORY, 'tools', '.cache', 'reading');
/** Collections kept in the repository: AKARUI's own texts, exclusions and corrections. */
export const SOURCES_DIRECTORY = join(PROJECT_DIRECTORY, 'content-sources', 'reading');
/** What the apps load. */
export const PACK_DIRECTORY = join(PROJECT_DIRECTORY, 'content-packs', 'reading');
export const PACK_FILE = join(PACK_DIRECTORY, 'akarui-reading.sqlite');
export const AKARUI_CONTENT_DIRECTORY = join(PROJECT_DIRECTORY, 'public', 'content');
