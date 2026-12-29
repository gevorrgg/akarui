/**
 * The reading pack: one SQLite file the apps open read-only. Everything a list, a filter, a search or
 * Quick Reading needs is in small indexed tables; the text itself, its structure and its furigana are
 * in text_content, compressed, and read only when a text is opened.
 *
 * text_content.structure, after raw DEFLATE, is a run of unsigned LEB128 numbers:
 *   1                                  format version
 *   P, then P × (length × 2 + isHeading)        paragraphs, each followed by one "\n" in the body
 *   S, then S × (gap, length)                    sentences; gap from the end of the one before
 *   T, then T × (gap, length, form id + 1)       tokens; 0 for punctuation and spaces
 *   R, then R × (gap, length, confidence)        furigana that is no single word's: the source's own
 *                                                (0) and number compounds (1 dictionary, 2 analyzer)
 * The readings of the R furigana are text_content.readings, joined by U+001F, also compressed.
 * A word's own furigana is its form's (forms.ruby), stored once for every text; a token under one of
 * the R furigana shows only that one. Offsets are UTF-16 code units of the body.
 *
 * text_profiles.kanji and .vocabulary, and the postings of kanji and vocabulary, are varints after
 * raw DEFLATE: N, then N × (id gap from the previous id, count), ids rising.
 */
import { existsSync, mkdirSync, renameSync, rmSync } from 'node:fs';
import { dirname } from 'node:path';
import { DatabaseSync } from 'node:sqlite';
import { deflateRawSync } from 'node:zlib';

export const PACK_FORMAT_VERSION = 1;

export const SCHEMA = `
PRAGMA page_size = 4096;
CREATE TABLE meta (key TEXT PRIMARY KEY, value TEXT NOT NULL);
CREATE TABLE sources (
  id TEXT PRIMARY KEY, name TEXT NOT NULL, url TEXT NOT NULL, licence TEXT NOT NULL, licence_url TEXT,
  attribution TEXT NOT NULL, notes TEXT, text_count INTEGER NOT NULL
);
CREATE TABLE categories (id TEXT PRIMARY KEY, name TEXT NOT NULL, text_count INTEGER NOT NULL);
CREATE TABLE texts (
  id INTEGER PRIMARY KEY,
  uid TEXT NOT NULL UNIQUE,
  source_id TEXT NOT NULL REFERENCES sources (id),
  source_reference TEXT NOT NULL,
  source_url TEXT NOT NULL,
  source_revision TEXT,
  title TEXT NOT NULL,
  title_reading TEXT,
  subtitle TEXT,
  title_english TEXT,
  author TEXT NOT NULL,
  author_reading TEXT,
  contributors TEXT NOT NULL,
  origin TEXT NOT NULL,
  licence TEXT NOT NULL,
  attribution TEXT NOT NULL,
  publication TEXT NOT NULL,
  processing_notes TEXT NOT NULL,
  imported_at TEXT NOT NULL,
  content_hash TEXT NOT NULL,
  source_level TEXT,
  assigned_level INTEGER,
  estimated_level INTEGER NOT NULL,
  difficulty REAL NOT NULL,
  difficulty_version INTEGER NOT NULL,
  difficulty_features TEXT NOT NULL,
  kanji_needed INTEGER NOT NULL,
  characters INTEGER NOT NULL,
  kanji_characters INTEGER NOT NULL,
  unique_kanji INTEGER NOT NULL,
  unique_words INTEGER NOT NULL,
  content_words INTEGER NOT NULL,
  sentence_count INTEGER NOT NULL,
  paragraph_count INTEGER NOT NULL,
  average_sentence_length REAL NOT NULL,
  kana_share REAL NOT NULL,
  reading_minutes INTEGER NOT NULL,
  primary_category TEXT,
  keywords TEXT NOT NULL,
  excerpt TEXT NOT NULL,
  furigana_counts TEXT NOT NULL,
  -- Texts with no kanji: 'hiragana' when they have no katakana either, else 'kana'. Null otherwise.
  script TEXT
);
CREATE INDEX texts_by_level ON texts (estimated_level, difficulty);
CREATE INDEX texts_by_difficulty ON texts (difficulty);
CREATE INDEX texts_by_length ON texts (characters);
CREATE INDEX texts_by_author ON texts (author);
CREATE TABLE text_categories (
  category TEXT NOT NULL, text_id INTEGER NOT NULL, evidence TEXT NOT NULL, PRIMARY KEY (category, text_id)
) WITHOUT ROWID;
CREATE INDEX categories_of_text ON text_categories (text_id);
CREATE TABLE text_tags (tag TEXT NOT NULL, text_id INTEGER NOT NULL, PRIMARY KEY (tag, text_id)) WITHOUT ROWID;
CREATE TABLE kanji (
  id INTEGER PRIMARY KEY, symbol TEXT NOT NULL UNIQUE, akarui_level INTEGER, text_count INTEGER NOT NULL,
  occurrences INTEGER NOT NULL
);
CREATE TABLE vocabulary (
  id INTEGER PRIMARY KEY,
  lemma TEXT NOT NULL,
  reading TEXT,
  part_of_speech TEXT NOT NULL,
  is_content_word INTEGER NOT NULL,
  is_kana_only INTEGER NOT NULL,
  is_katakana INTEGER NOT NULL,
  is_akarui_word INTEGER NOT NULL,
  kanji TEXT NOT NULL,
  kanji_step INTEGER NOT NULL,
  is_common INTEGER NOT NULL,
  rarity INTEGER NOT NULL,
  gloss TEXT,
  text_count INTEGER NOT NULL,
  occurrences INTEGER NOT NULL
);
CREATE INDEX vocabulary_by_lemma ON vocabulary (lemma);
CREATE INDEX vocabulary_by_reading ON vocabulary (reading);
CREATE TABLE forms (
  id INTEGER PRIMARY KEY, vocabulary_id INTEGER, surface TEXT NOT NULL,
  ruby TEXT, confidence INTEGER, pronunciation TEXT, romaji TEXT, meaning TEXT
);
CREATE INDEX forms_by_surface ON forms (surface);
-- Display-only editions keyed to existing texts. Do not load the offset map in a catalogue query.
CREATE TABLE hiragana_readings (
  text_id INTEGER PRIMARY KEY REFERENCES texts (id),
  level INTEGER NOT NULL, minutes INTEGER NOT NULL,
  title TEXT NOT NULL, excerpt TEXT NOT NULL, projection TEXT NOT NULL
);
CREATE INDEX hiragana_by_level_duration ON hiragana_readings (level, minutes);
CREATE TABLE text_profiles (text_id INTEGER PRIMARY KEY, kanji BLOB NOT NULL, vocabulary BLOB NOT NULL);
CREATE TABLE kanji_postings (kanji_id INTEGER PRIMARY KEY, texts BLOB NOT NULL);
CREATE TABLE vocabulary_postings (vocabulary_id INTEGER PRIMARY KEY, texts BLOB NOT NULL);
CREATE TABLE text_content (
  text_id INTEGER PRIMARY KEY,
  body BLOB NOT NULL,
  body_bytes INTEGER NOT NULL,
  structure BLOB NOT NULL,
  structure_bytes INTEGER NOT NULL,
  readings BLOB NOT NULL,
  readings_bytes INTEGER NOT NULL,
  translation TEXT,
  alignments TEXT
);
`;

export class VarintWriter {
  private bytes: number[] = [];

  write(value: number): void {
    if (!Number.isInteger(value) || value < 0) {
      throw new Error(`A varint must be a whole number of at least 0, not ${value}`);
    }

    let rest = value;

    while (rest >= 0x80) {
      this.bytes.push((rest & 0x7f) | 0x80);
      rest = Math.floor(rest / 128);
    }

    this.bytes.push(rest);
  }

  toBuffer(): Buffer {
    return Buffer.from(this.bytes);
  }
}

export function compress(bytes: Buffer): Buffer {
  return deflateRawSync(bytes, { level: 9 });
}

/** Writes into a new file and moves it into place at the end, so a failed build leaves the old pack. */
export function createPack(path: string): { database: DatabaseSync; finish: () => void } {
  const temporaryPath = `${path}.building`;
  mkdirSync(dirname(path), { recursive: true });

  if (existsSync(temporaryPath)) {
    rmSync(temporaryPath);
  }

  const database = new DatabaseSync(temporaryPath);
  database.exec('PRAGMA journal_mode = OFF; PRAGMA synchronous = OFF;');
  database.exec(SCHEMA);
  database.exec('BEGIN');

  return {
    database,
    finish: () => {
      database.exec('COMMIT');
      database.exec('ANALYZE');
      database.exec('VACUUM');
      database.close();
      renameSync(temporaryPath, path);
    },
  };
}
