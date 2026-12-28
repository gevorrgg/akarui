# Building the offline word lessons

The [build report](reports/WORD-TOPICS-REPORT.md) covers every published heading, a full sample
lesson from each, and counts and examples for each exclusion. Inspect
`tools/.cache/word-topic-review.json` after a build for the full list of unresolved
spellings, readings, first dictionary meanings and exclusion reasons. They remain in
Cards and can be used independently; no word has been deleted from the dictionary.

Run `npm run decks` after changing the content inputs. The offline generator
[`build.ts`](../tools/data/topics/build.ts) runs after the dictionary index is written.
It does not change user data or need a network connection. To rebuild just the word
lessons from the checked-in dictionary, use `node tools/data/topics/build.ts`.

## Inputs, editorial boundaries and ordering

- The 25 [starter topics](../engine/content/introductoryTopics.ts) retain the original
  49 lesson IDs and their 268 dictionary references in order, including 一つ through 五つ.
- [Everyday themes](../tools/data/topics/themes.txt) and
  [additional themes](../tools/data/topics/moreThemes.txt) assign permanent numeric
  heading IDs, a route subject and a narrower set of semantic families. A numeric
  family is a field from NINJAL's Japanese thesaurus; a named family is an
  [editorial selection](../tools/data/topics/editorial.ts) of actual dictionary IDs.
  A lesson never combines unrelated families just to make up the numbers.
- [Classification](../tools/data/topics/classification.ts) joins the exact spelling
  and kana-normalised reading. Different semantic fields for the same spelling and
  reading are withheld unless the actual bundled sense was explicitly chosen. For
  example 便 is the flight sense, not a convenience or a letter; ドリル means a drill
  bit here and cannot stand for classroom practice. A fingerprint of the reading
  and primary meaning detects a change of dictionary sense. English substrings are
  not classification keys.
- The [generator](../tools/data/topics/generate.ts) keeps semantic neighbours and
  parts of speech together, preferring boundaries between thesaurus paragraphs.
  Within groups it uses the existing frequency-ranked character examples, the
  corpus order of everyday kana, how many writing units the spelling requires and
  when they appear in the course. This is not a JLPT classification of words.
  Explicitly ordered groups, e.g. weekdays, retain their natural order.
- Lessons contain 5–8 words. Very small orphans are withheld rather than padded;
  for nine candidates the lowest-priority one stays on the review list. This
  constraint applies to the editorial catalogue, **not** to the size of a study turn.
  Every published word resolves to a dictionary entry and to teachable spelling
  units, including digraphs and prolonged vowels. The graph is acyclic by
  construction: section → lesson → word; no nested or cross-linked lessons.
- [The checked-in output](../engine/content/topicCatalogue.generated.ts) is both
  compact engine input and the publication registry. IDs derive from a permanent
  family key and a lead spelling, not an index in a sorted array. Refreshes preserve
  existing membership and append newly eligible groups. Removing a referenced word
  or family stops the build for editorial review. Do not delete the registry to
  force a refresh. A new family must have a unique field and a new topic must have
  a stable unused number. Rerun the [catalogue tests](../tests/unit/wordTopics.test.ts)
  after changing either input. Only the static spelling IDs and headings ship with
  the engine, not the build-only thesaurus or its classifications.

## Source and licence of the classification data

国立国語研究所(2004)『分類語彙表増補改訂版データベース』(ver.1.0).
The National Institute for Japanese Language and Linguistics (NINJAL) publishes
the [Word List by Semantic Principles](https://github.com/masayu-a/WLSP/tree/e809cf8203f8ab2ab2adef60d2fd0b2f643ac524)
under [CC BY-NC-SA 3.0 Unported](https://creativecommons.org/licenses/by-nc-sa/3.0/).
The [offline projection](../tools/data/topics/fields.tsv) and the adapted semantic
groupings retain this licence. The [packaged notice](../public/content/word-topic-credits.json)
describes the transformations. These classifications do not replace or relicense
JMdict, the application's code or dictionary definitions.

For a deliberate source update only, download
[`bunruidb.txt`](https://raw.githubusercontent.com/masayu-a/WLSP/e809cf8203f8ab2ab2adef60d2fd0b2f643ac524/bunruidb.txt)
and run `node tools/data/topics/import.ts /path/to/bunruidb.txt` **after** generating
the dictionary index. The importer checks the pinned SHA-256 before decoding Shift
JIS. Each projected row stores a spelling, a reading/meaning fingerprint and one
or more grammatical class + semantic field + paragraph + subgroup references.
Review the diff and ambiguity report; a newer upstream version must be deliberately
audited and pinned, not fetched silently during an app build.
