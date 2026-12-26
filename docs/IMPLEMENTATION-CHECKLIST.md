# Learning, practice and assessment — implementation checklist

Each number tracks the corresponding section of the brief. “Checked” requires evidence, not just code.
Record platform-specific exceptions separately. Keep personal data out of screenshots and tests.

- [x] 0. Read AGENTS, architecture, learning, progress, protocol and reading; inventory pending work. Preserve native clients and one learning engine.
- [x] 1. Learn: remove script switcher; real current glyph, lesson, preview, progress, new/review/time estimate; Start/Continue, session settings and both confirmed course advances. Manual lessons never select the route.
- [x] 2. Instant Quick Practice: Characters, Words, Handwriting, Listening. Equal responsive native tiles. Edit pins independently of likes: add any available exercise or difficult cards, unpin, drag, reset, persist. No duration controls.
- [x] 3. Word-only practice: early, script-safe dictionary selection, due/weak/recent words, card with speech/example/translation and kanji where available. Four-choice meaning, reverse, reading, typing, listening, matching, reconstruction, writing. Separate FSRS evidence.
- [x] 4. Lessons: next/started/completed/due/untouched, fraction, remaining and progress, context-sensitive actions and difficult subset. Retain families, separate scripts, search, custom CRUD and sync.
- [x] 5. Difficult Cards: marked, frequently missed, repeated recent confusions, count, compare two real cards and sounds, targeted four-option drills, combined practice and pin.
- [x] 6. Keep card → guided → blank → choice, mixed board and retries. Diagnose weak katakana 29→14 before tuning. Avoid redundant traces, preserve explicit practice and graded skill scheduling.
- [x] 7. Drawing: direction and next stroke, feedback and smooth ink without changing raw judgement; blank unaided mode, reference comparison after, undo, clear, retry and playback.
- [x] 8. Exercises: audit sizing, alignment, keyboard, long text, four choices, equal expanding matching tiles and feedback.
- [x] 9. Current/best streak, active local days, goal from settings, real achievements only. No punitive mechanics.
- [x] 10. Summary: new signs/words, first-attempt accuracy, duration, newly readable words, missed material, review, continue and done. Compact practice results.
- [x] 11. Offline Reading: relevant unread recommendation after study, text familiarity and counts in progress/finished. Explore selected text word practice/saving and difficult signs without loading library in engine.
- [x] 12. Progress: per-script, JLPT, known vs readable words, retention/time/answers, skills with training shortcuts, exam history.
- [x] 13. Recommended: per-slider return to default without touching unrelated settings.
- [ ] 14. Measure before/after: tabs, library switches, search, cards, lessons, sessions, questions, drawing, settings, progress, reader. Remove avoidable loads, main-thread work, stale requests and layout jumps.
- [ ] 15. Native visual review: consistent hierarchy, spacing, palettes, hover, responsive cards and typography.
- [ ] 16. Check compact/large phones, tablets, foldables and resizable desktops; keyboard, dynamic text, orientation, themes, palettes and reduced motion.
- [x] 17. Keep learning logic in engine, documented interfaces and small named native components. Validate old backups, settings, progress, sync, custom lessons and reading history.
- [ ] 18. Typecheck, tests, vectors; .NET tests and Linux/Windows builds; Android unit/build and isolated instrumented tests; xcodegen, both Apple builds, unit/UI tests and manual scenarios.
- [x] 19. Baseline and final 90-day runs, 3 seeds × 4 profiles × 3 scripts at equal time; compare learning, retention, backlog, exercise balance, discuss limitations.
- [x] 20. Inspect before/after screenshots: fresh/returning Learn, pins/editor, both kana libraries, custom lessons, word/character introductions, pads, choices, matching, Compare, completion, Progress, Reading, settings, transitions and exams.
- [x] 21. Audit → baseline → performance → Learn/Quick → words/lessons/errors → tuning → drawing/exercises → results/Reading/Progress → visual/platform checks → simulations → docs and report.
- [x] 22. Isolated test profiles, coordinate CPU-intensive work, no destructive changes, commits or pushes.
- [x] 23. Report implementation, evidence, limitations, simulation and performance deltas, screenshots; open current Mac build.
- [x] 24. Cards Exam: current category/filter only, last score alongside Start Exam. Compact setup: supported modes, 10/20/50/All/custom, remember preferences. Mixed balanced coverage, no pre-answer hints, automatic retries, introductions, daily limits or FSRS/route effects. Separate results with elapsed time, per-skill, previous comparison, clickable mistakes, actual and correct answers, focused practice, shuffled retake and done. Persist history; remove Exercises level launch. Test isolation, counts, results and restart.

## Verification log

- Preserved six baseline Mac screens, paired engine timings and 36 baseline runs before the changes. See [the full paired study](LEARNING-COMPARISON.md).
- Reviewed Mac course advances, pins and restart, recommended recall/reset, both custom kana lessons, matching rows and unaided drawing. Inspected Mac, iPhone, iPad, Android and GTK runs; see [native screenshots](LEARNING-SCREENS.md).
- Engine regression coverage includes focused training, words, course isolation, matching, scoped exams, import and merge. Found and corrected a stale preview on progress replacement.

- Sections 14–16 and 18 remain partially verified. [Delivery notes](LEARNING-DELIVERY.md) contain actual timing pairs, all test counts, platform evidence and limitations. The native XAML compiler cannot run in this environment. No visual WinUI result is implied by the C# check. Physical pen and hinge testing, exhaustive themes/scales and GPU profiling remain open.
- Section 20 covers the requested scenarios in the [gallery](LEARNING-SCREENS.md), not every possible device × scenario combination. The earlier Reading capture is withheld because this check exposed a test-history isolation bug. The repaired reader was tested with separate history.
- Section 11 includes investigation, not a new personal word collection: eligible word practice is supported and the existing My List still holds kanji.
