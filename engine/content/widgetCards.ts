/** Shared by the app's private snapshot and the bundled, learner-independent answers. */
export interface WidgetSource {
  id: string;
  name: string;
  /** One element per card, including two-letter sounds such as きゃ. */
  symbols: string[];
}

/** A complete replacement, not a patch: missing sources were removed, empty ones still exist. */
export interface WidgetSnapshot {
  version: 1;
  sources: WidgetSource[];
}

/** One answer per symbol, regardless of the number of lessons or installed widgets. */
export interface WidgetCatalog extends WidgetSnapshot {
  cards: Record<string, { reading: string; meaning: string }>;
}
