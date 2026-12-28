/** Shared by the app's private snapshot and the bundled, learner-independent answers. */
export interface WidgetSource {
  id: string;
  name: string;
  /** One element per card, including two-letter sounds such as きゃ. */
  symbols: string[];
  /** For vocabulary sources each entry is a whole dictionary spelling. */
  words?: boolean;
}

/** A complete replacement, not a patch: missing sources were removed, empty ones still exist. */
export interface WidgetSnapshot {
  version: 1;
  sources: WidgetSource[];
  /** Only personal vocabulary. Never resolve a spelling against a same-named character. */
  wordCards?: Record<string, { reading: string; meaning: string }>;
}

/** One answer per symbol, regardless of the number of lessons or installed widgets. */
export interface WidgetCatalog extends WidgetSnapshot {
  cards: Record<string, { reading: string; meaning: string; on?: string[]; kun?: string[] }>;
}
