# Catalogue bridge benchmark

Values in milliseconds from the [path performance harness](../../../tools/simulation/pathPerformance.ts).
Each number compares the archived working copy with the final topic catalogue, course ring and dictionary captions on the same Mac, Node 24.14.0. Cold is one first request, warm is the median of 20 more, after JSON parsing. These are not SwiftUI or Android rendering times. The largest case also has 600 existing personal cohorts.

| Known kanji / words | First My Path | Warm My Path | Warm p95 | After bookmark | Search median | Words median | Payload (KiB) |
| --- | --- | --- | --- | --- | --- | --- | --- |
| 0 / 0 | 5.53 → 19.8 | 0.64 → 3.35 | 0.72 → 3.64 | 0.63 → 3.37 | 0.43 → 3.71 | 0.1 → 3.45 | 264 → 735 |
| 50 / 0 | 10.18 → 20.18 | 0.61 → 3.53 | 0.67 → 7.73 | 0.61 → 3.29 | 0.41 → 3.66 | 0.12 → 3.4 | 265 → 736 |
| 500 / 0 | 10.76 → 31.33 | 0.61 → 3.99 | 0.65 → 4.61 | 0.61 → 3.7 | 0.29 → 3.19 | 0.1 → 2.88 | 265 → 738 |
| 2000 / 0 | 21.28 → 30.87 | 0.63 → 3.42 | 0.76 → 3.93 | 0.61 → 3.48 | 0.29 → 3.77 | 0.1 → 2.88 | 267 → 745 |
| 5000 / 3000 | 40.7 → 107.31 | 1.25 → 4.88 | 1.45 → 6.8 | 1.21 → 4.62 | 0.85 → 4.47 | 0.69 → 7.08 | 515 → 1009 |

The larger path costs more to encode: it now includes the future vocabulary lessons. A bookmark reuses the course projection; serialization is still measured. The first search can load the compact word index, but no per-row dictionary or SQLite round trips occur. Native caches avoid this bridge cost on warm visits.

Peak RSS of the **entire five-fixture Node process**, including dictionary loading and synthetic learner construction, was 504 → 532 MiB (macOS time -l). This is not the memory cost of a single screen. See [Apple](Apple.md) for native measurements.

Raw observations: [original baseline](latency-before.jsonl), [archived replay](latency-replay.jsonl), [after](latency-after.jsonl).
