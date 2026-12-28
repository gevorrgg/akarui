# Vocabulary performance

Measured on Apple silicon, in Node, using the same local JSON bridge, content files
and isolated learner fixture for each revision. All six levels are loaded. Values in
milliseconds include serialisation, handling, parsing, and up to 60 rows delivered to
the caller. No network, native layout, animation or on-device storage time is included.
The previous search is the **All words** query from Collections, not the old kanji search.
Queries rotate through 美, utsukushii, ニホン and beautiful. The old query finds fewer
forms; time alone does not establish equivalent coverage.

Cold is the first request after open. Search, detail and lessons follow opening the list.
Warm times are the median and 95th percentile of 20 more requests. There was no
vocabulary lesson page in the baseline. Details now include kanji and five skills.
For the first new catalogue request the engine reads the compact search file; later
queries reuse the index. Its first request can cost more than the old one, especially on
an empty profile. Resizing is not an argument to a query.

| Known kanji | Request | Cold before / after | Median before / after | p95 before / after |
| ---: | --- | ---: | ---: | ---: |
| 0 | home | 10.24 / 1.24 | 1.14 / 1.21 | 2.1 / 1.3 |
| 0 | catalogue | 7.92 / 15.45 | 6.61 / 0.4 | 7.11 / 1.71 |
| 0 | search | 19.09 / 1.22 | 15.43 / 0.88 | 17.93 / 1.25 |
| 0 | detail | 0.45 / 0.58 | 0.02 / 0.02 | 0.03 / 0.05 |
| 0 | lessons | — / 0.85 | — / 0.06 | — / 0.1 |
| 50 | home | 1.11 / 1.78 | 0.99 / 1.09 | 1.11 / 1.21 |
| 50 | catalogue | 7.09 / 8.08 | 6.35 / 0.29 | 6.61 / 0.51 |
| 50 | search | 17.45 / 0.64 | 15.81 / 0.87 | 16.74 / 1.14 |
| 50 | detail | 0.07 / 0.08 | 0.01 / 0.02 | 0.02 / 0.02 |
| 50 | lessons | — / 0.41 | — / 0.06 | — / 0.08 |
| 500 | home | 2 / 2.36 | 1.64 / 1.66 | 7.33 / 2.07 |
| 500 | catalogue | 6.76 / 7.85 | 6.3 / 0.29 | 6.48 / 0.5 |
| 500 | search | 16.97 / 0.65 | 16.17 / 0.85 | 18.41 / 1.14 |
| 500 | detail | 0.07 / 0.08 | 0.01 / 0.02 | 0.02 / 0.02 |
| 500 | lessons | — / 0.33 | — / 0.07 | — / 0.09 |
| 2000 | home | 10.55 / 4.18 | 3.7 / 3.63 | 4.44 / 4.19 |
| 2000 | catalogue | 6.68 / 7.49 | 6.39 / 0.29 | 6.58 / 0.31 |
| 2000 | search | 16.23 / 0.64 | 16.15 / 0.88 | 26.55 / 1.13 |
| 2000 | detail | 0.07 / 0.1 | 0.01 / 0.01 | 0.01 / 0.02 |
| 2000 | lessons | — / 0.65 | — / 0.1 | — / 0.11 |
| 5000 | home | 9.25 / 9.03 | 7.96 / 7.63 | 8.87 / 8.58 |
| 5000 | catalogue | 6.95 / 7.6 | 6.41 / 0.29 | 6.73 / 0.31 |
| 5000 | search | 17.47 / 0.61 | 15.62 / 0.84 | 16.72 / 1.1 |
| 5000 | detail | 0.08 / 0.08 | 0.01 / 0.01 | 0.01 / 0.02 |
| 5000 | lessons | — / 0.75 | — / 0.16 | — / 0.2 |

[Before](latency-before.jsonl) · [After](latency-after.jsonl) · [Runner](../../../tools/simulation/libraryPerformance.ts)

## Exam setup

The first all-words eligibility computation is a more expensive operation than opening
a page. With all 11,036 cards, the bundled engine took about 221 ms to configure and
another 163 ms to start in one sample before reusing eligibility. After caching one
bank, a fresh run took 200 ms for the first lookup, 2.36 and 2.01 ms for the next two
lookups and 53 ms to start Mixed / All (6,912 prompts including boards, seed 929).
These are individual samples, not a UI frame-rate measurement or a guarantee.
The scope is resolved at each request: a changed voice or a changed member invalidates
the bank even if the category, search and list length have not changed.
