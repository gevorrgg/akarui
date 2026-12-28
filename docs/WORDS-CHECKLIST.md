# Words and library work — verification checklist

The baseline is 79d5fd1 (3.4.0 with the updated gallery). Keep checks on disposable profiles;
never replace a learner's store. Checked items describe implemented paths. Test results, screenshots and remaining platform checks are listed in [the verification report](checks/words/README.md). For the subsequent thematic catalogue, native dropdown, motion and widget changes, see the [navigation checks](checks/navigation/README.md). A code review is not a device check.

- [x] 0. Read project rules, architecture, learning, progress, protocol, Reading and widgets. Preserve the working tree and before screenshots.
- [x] 1. Learn → Lessons → Cards everywhere, compact tabs, stable selection, back and resize.
- [x] 2. Inline book toggle, no Collections modal; search, level and strength intersections, empty state and aligned controls.
- [x] 3. Independent bookmark and flag; four practice shortcuts, Difficult Cards and in-session controls.
- [x] 4. Spaced, skill-specific evidence after flagging; no retirement by tracing, previews, exams or same-day repeats.
- [x] 5. Widget snapshots for personal decks and marks, removal, empty deck, independent cursors.
- [x] 6. Paged vocabulary browser, reading, meaning, progress, marks, multilingual search; no Readable filter.
- [x] 7. Dictionary detail, speech, real examples, kanji links, skill status, practice and adding to lessons.
- [x] 8. Automatic word lessons in [My Path](checks/navigation/README.md), direct topic sections and custom word lessons with ordered dictionary references, editing and launching.
- [x] 9. Audit kana and JMdict; preserve historical progress without inventing new reading credit.
- [x] 10. Early natural kana, katakana and kanji vocabulary alongside the three-stage route.
- [x] 11. Frequency, recent and familiar signs, due skills and index performance at 0/50/500/2000/5000.
- [x] 12. Previously known kanji unlock words but grant no word credit or compulsory backlog.
- [x] 13. Learn preview matches launch, adaptive cadence, daily workload and reviews across stages.
- [x] 14. Word card → silent ungraded check → reminder on error → mixed check → practice, counters and sound.
- [x] 15. Word question types, unambiguous choices, mixed boards, typing, writing and listening.
- [x] 16. One shared FSRS row per word with independent skill evidence in all practice paths.
- [x] 17. Scoped word exams, eligibility, All, retakes, mistakes, history, last result, no FSRS changes.
- [x] 18. Press-and-hold word Peek; distinct, spaced mark actions. Size, dismissal, focus and back behavior for auxiliary windows; preserve drafts.
- [x] 19. Old imports, restart, merge, independent word memories, custom decks, automatic lessons and tombstones.
- [x] 20. Audit performance, search, narrow/wide and light/dark. Accessibility and motion checks were limited to code, layout, keyboard and automation; see limitations.
- [x] 21. Same 90 days, nine profiles, matched seeds, analysis of workload, retention and trade-offs.
- [x] 22. Add engine, platform and navigation regressions for these paths.
- [ ] 23. Sequential checks ran. TypeScript, vectors, .NET, Linux, Android and Apple passed as detailed in the report. Windows C# passed; full WinUI build and runtime check require a Windows host.
- [x] 24. Inspect running apps and actual before/after screenshots. Document unavailable checks; there is no WinUI runtime capture.
- [x] 25. Update README gallery, architecture, learning, progress, protocol, sync, Reading and widget documentation.
- [x] 26. Keep this checklist and measurement artifacts current.
- [x] 27. Keep data isolated, stop scratch devices, no commits, pushes, releases or mobile voice packs.
- [x] 28. Report verified outcomes and limitations; launch the fresh Mac build with an isolated learner.
