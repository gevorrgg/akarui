# Reading library sources

What `npm run reading` builds the reading pack from, besides the remote collections it fetches with
`npm run reading:acquire` (Aozora Bunko). How the pack is built and used is in
[docs/READING.md](../../docs/READING.md).

| Path | Holds |
| --- | --- |
| `akarui-originals/` | AKARUI's own graded texts, beginner to N3 |
| `aozora-translations/` | Original Akarui English translations aligned to specific public-domain editions, by work ID. Japanese text and attribution come from the corresponding Aozora edition. |
| `exclusions.json` | Texts to leave out, by uid, with the reason: `{ "aozora:000123": "duplicates another edition" }` |
| `overrides.json` | Corrections by uid: `{ "aozora:000628": { "titleEnglish": "Gon the Fox", "categories": ["childrens", "fiction"], "tags": ["fox"] } }` |

## Adding a collection

A collection is a folder here with a `collection.json` and one or more `.txt` files. Nothing in the
build or in the apps changes: the next `npm run reading` finds it.

```json
{
  "id": "my-collection",
  "name": "The collection's name",
  "url": "https://where.it.comes.from/",
  "origin": "open-licence",
  "licence": "CC BY 4.0",
  "licenceUrl": "https://creativecommons.org/licenses/by/4.0/",
  "attribution": "What every text of it must credit",
  "notes": "Anything a reader of the licence should know",
  "contributors": [{ "name": "Author or editor", "role": "author" }]
}
```

`origin` is `public-domain`, `open-licence`, `original` or `verified-other`. Only add a collection whose
licence allows redistribution inside a paid app on the App Store and Google Play: no "non-commercial"
(NC) or "no derivatives" (ND) terms, no scraped sites, nothing whose licence is unclear.

Each `.txt` file holds texts separated by `===`, each a header, `---`, and the body:

```
===
id: n5-0001                     (unique in the collection; the uid becomes my-collection:n5-0001)
title: わたしの へや
title-en: My room               (optional)
level: 5                        (optional: the level it was written for, 6 kana only … 0 beyond N1)
source-level: N5                (optional: a level the source itself states, kept apart from estimates)
categories: daily-life, family  (optional: see CATEGORIES in tools/reading/pipeline/categories.ts)
tags: room, description         (optional)
author: …                       (optional: else the collection's contributors)
url: …                          (optional: else the collection's url)
translation: …                  (optional)
---
One paragraph per line. An empty line separates groups of paragraphs.
# A line that starts with "# " is a heading.
A reading the source gives can be written {漢字|かんじ}; it is kept as the source's own furigana.
```

A text keeps its uid from build to build, so the learner's reading history follows it; change the
`id` only for a different text. Editing a text changes its content hash, and the build's manifest
(`content-packs/reading/manifest.json`) reports it as changed.

## A new kind of source

A source that comes as an archive or a dump (rather than files written here) needs an adapter in
`tools/reading/sources/`, as `aozoraCatalogue.ts`, `aozoraText.ts` and `aozoraSource.ts` are for
Aozora Bunko: download into `tools/.cache/reading/<source>/` in `acquire.ts`, then turn each work into a
`SourceText` (see `tools/reading/pipeline/types.ts`) with its full provenance, and add it to the
candidates in `build.ts`. Everything after that (validation, duplicates, analysis, furigana,
difficulty, categories, the pack) is shared.
