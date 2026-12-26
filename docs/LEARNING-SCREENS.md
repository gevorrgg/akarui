# Visual checks: course, practice and exams

26 December 2026 · Debug builds · isolated test profiles. All images below are captured windows or
simulator screens, not mock-ups. Open any image to see the larger version. Device captures can
show different stages of the same scenario. A score of zero is intentional: several tests give
up to verify the feedback, retry and review paths. Images are scaled for this report.

## Same Mac, before and after

The baseline already had kana families, the course and the four introduction steps. These are
not screenshots of a fresh checkout. They preserve the working tree at the start of this request.

| Page | Before | After |
| --- | --- | --- |
| Learn | [![Before: Learn](checks/learning/before-learn.png)](checks/learning/before-learn.png) | [![After: Learn](checks/learning/mac-learn.png)](checks/learning/mac-learn.png) |
| Cards | [![Before: Cards](checks/learning/before-cards.png)](checks/learning/before-cards.png) | [![After: Cards](checks/learning/mac-cards.png)](checks/learning/mac-cards.png) |
| Lessons | [![Before: Lessons](checks/learning/before-lessons.png)](checks/learning/before-lessons.png) | [![After: Lessons](checks/learning/mac-lessons.png)](checks/learning/mac-lessons.png) |
| Reading | Not published: the previous build exposed local reading history even with a named test profile. | [![After: Reading](checks/learning/mac-reading.png)](checks/learning/mac-reading.png) |
| Exercises | [![Before: Exercises](checks/learning/before-exercises.png)](checks/learning/before-exercises.png) | [![After: Exercises](checks/learning/mac-exercises.png)](checks/learning/mac-exercises.png) |
| Progress | [![Before: Progress](checks/learning/before-progress.png)](checks/learning/before-progress.png) | [![After: Progress](checks/learning/mac-progress.png)](checks/learning/mac-progress.png) |

## Returning learner and personal practice

A generated 80-day backup exercises a returning learner's view. The fresh learner is shown above.
The settings example deliberately has recall at 80% while the recommended value is 50%.

| | |
| --- | --- |
| Returning to kanji | Simulated activity |
| [![Returning to kanji](checks/learning/history-learn.png)](checks/learning/history-learn.png) | [![Simulated activity](checks/learning/history-progress.png)](checks/learning/history-progress.png) |
| Edit shortcuts | Current vs recommended |
| [![Edit shortcuts](checks/learning/mac-edit-pins.png)](checks/learning/mac-edit-pins.png) | [![Current vs recommended](checks/learning/mac-recommended-recall.png)](checks/learning/mac-recommended-recall.png) |
| Alternate palette and compact spacing | Full-width search in Settings |
| [![Alternate palette and compact spacing](checks/learning/mac-main-window-after-the-change.png)](checks/learning/mac-main-window-after-the-change.png) | [![Full-width search in Settings](checks/learning/mac-search.png)](checks/learning/mac-search.png) |

## Lessons and character study

| | |
| --- | --- |
| Katakana families | Ha, Ba and Pa |
| [![Katakana families](checks/learning/mac-katakana-lessons.png)](checks/learning/mac-katakana-lessons.png) | [![Ha, Ba and Pa](checks/learning/mac-ha-ba-pa-lesson.png)](checks/learning/mac-ha-ba-pa-lesson.png) |
| Custom hiragana lesson | Katakana lesson detail |
| [![Custom hiragana lesson](checks/learning/mac-new-hiragana.png)](checks/learning/mac-new-hiragana.png) | [![Katakana lesson detail](checks/learning/iphone-phone-family.png)](checks/learning/iphone-phone-family.png) |
| 1. Meet あ | 2. Guided strokes |
| [![1. Meet あ](checks/learning/mac-card-a.png)](checks/learning/mac-card-a.png) | [![2. Guided strokes](checks/learning/mac-guided-a.png)](checks/learning/mac-guided-a.png) |
| 3. No guides | Before checking the ink |
| [![3. No guides](checks/learning/mac-blank-a.png)](checks/learning/mac-blank-a.png) | [![Before checking the ink](checks/learning/mac-written-a.png)](checks/learning/mac-written-a.png) |
| 4. Four-way sound check | Mixed check after the row |
| [![4. Four-way sound check](checks/learning/mac-check-a.png)](checks/learning/mac-check-a.png) | [![Mixed check after the row](checks/learning/mac-match-row.png)](checks/learning/mac-match-row.png) |
| Two authentic stroke paths during playback | Targeted practice |
| [![Two authentic stroke paths during playback](checks/learning/mac-compare-strokes.png)](checks/learning/mac-compare-strokes.png) | [![Targeted practice](checks/learning/mac-compare-question.png)](checks/learning/mac-compare-question.png) |

## Words, results and Reading

| | |
| --- | --- |
| First word: あい | First meaning question |
| [![First word: あい](checks/learning/mac-word-card.png)](checks/learning/mac-word-card.png) | [![First meaning question](checks/learning/mac-word-question.png)](checks/learning/mac-word-question.png) |
| End of the course session | A relevant unopened text |
| [![End of the course session](checks/learning/mac-summary.png)](checks/learning/mac-summary.png) | [![A relevant unopened text](checks/learning/mac-reading-suggestion.png)](checks/learning/mac-reading-suggestion.png) |
| Read now | Dictionary coverage in the reader |
| [![Read now](checks/learning/mac-reading-now.png)](checks/learning/mac-reading-now.png) | [![Dictionary coverage in the reader](checks/learning/iphone-reader.png)](checks/learning/iphone-reader.png) |

## Cards → Exam

| | |
| --- | --- |
| Category from Cards | Exam question |
| [![Category from Cards](checks/learning/mac-exam-setup.png)](checks/learning/mac-exam-setup.png) | [![Exam question](checks/learning/mac-exam-question.png)](checks/learning/mac-exam-question.png) |
| Review actual mistakes | Same shelf after completion |
| [![Review actual mistakes](checks/learning/mac-exam-complete.png)](checks/learning/mac-exam-complete.png) | [![Same shelf after completion](checks/learning/mac-cards-last-exam.png)](checks/learning/mac-cards-last-exam.png) |
| Progress after restart | Android history |
| [![Progress after restart](checks/learning/mac-progress-exams.png)](checks/learning/mac-progress-exams.png) | [![Android history](checks/learning/android-exam-history.png)](checks/learning/android-exam-history.png) |

## iPhone and iPad

| | |
| --- | --- |
| Compact phone | Landscape: Start above tabs |
| [![Compact phone](checks/learning/iphone-home-upright.png)](checks/learning/iphone-home-upright.png) | [![Landscape: Start above tabs](checks/learning/iphone-home-landscape.png)](checks/learning/iphone-home-landscape.png) |
| Editing pins | Compact exam sheet |
| [![Editing pins](checks/learning/iphone-practice-editor.png)](checks/learning/iphone-practice-editor.png) | [![Compact exam sheet](checks/learning/iphone-exam-setup.png)](checks/learning/iphone-exam-setup.png) |
| Direction and tools | Matching board |
| [![Direction and tools](checks/learning/iphone-writing-pad.png)](checks/learning/iphone-writing-pad.png) | [![Matching board](checks/learning/iphone-hiragana-board.png)](checks/learning/iphone-hiragana-board.png) |
| Unseen material, no hints | One-question exam |
| [![Unseen material, no hints](checks/learning/iphone-exam-question.png)](checks/learning/iphone-exam-question.png) | [![One-question exam](checks/learning/iphone-exam-complete.png)](checks/learning/iphone-exam-complete.png) |
| Category-specific score | Score on iPad |
| [![Category-specific score](checks/learning/iphone-last-exam.png)](checks/learning/iphone-last-exam.png) | [![Score on iPad](checks/learning/ipad-last-exam.png)](checks/learning/ipad-last-exam.png) |
| iPad mini | Landscape |
| [![iPad mini](checks/learning/ipad-home-upright.png)](checks/learning/ipad-home-upright.png) | [![Landscape](checks/learning/ipad-home-landscape.png)](checks/learning/ipad-home-landscape.png) |
| iPad editor | Exam result |
| [![iPad editor](checks/learning/ipad-practice-editor.png)](checks/learning/ipad-practice-editor.png) | [![Exam result](checks/learning/ipad-exam-complete.png)](checks/learning/ipad-exam-complete.png) |

| Large iPhone, landscape | Custom count with the keyboard open |
| --- | --- |
| [![Large iPhone](checks/learning/large-home-landscape.png)](checks/learning/large-home-landscape.png) | [![Custom exam](checks/learning/large-exam-custom.png)](checks/learning/large-exam-custom.png) |

## Android and fold layouts

The two fold pictures exercise synthetic display features. They do not establish physical hinge
or stylus behaviour.

| | |
| --- | --- |
| Phone | After study |
| [![Phone](checks/learning/android-learn.png)](checks/learning/android-learn.png) | [![After study](checks/learning/android-returning.png)](checks/learning/android-returning.png) |
| Reorder pins | Custom lesson |
| [![Reorder pins](checks/learning/android-pins.png)](checks/learning/android-pins.png) | [![Custom lesson](checks/learning/android-custom-hiragana.png)](checks/learning/android-custom-hiragana.png) |
| Word introduction | Guided writing |
| [![Word introduction](checks/learning/android-word.png)](checks/learning/android-word.png) | [![Guided writing](checks/learning/android-guided.png)](checks/learning/android-guided.png) |
| Choice | Compare |
| [![Choice](checks/learning/android-choice.png)](checks/learning/android-choice.png) | [![Compare](checks/learning/android-compare.png)](checks/learning/android-compare.png) |
| Exam controls | Results |
| [![Exam controls](checks/learning/android-exam-setup.png)](checks/learning/android-exam-setup.png) | [![Results](checks/learning/android-exam-results.png)](checks/learning/android-exam-results.png) |
| Book fold | Tabletop fold |
| [![Book fold](checks/learning/tablet-fold-book.png)](checks/learning/tablet-fold-book.png) | [![Tabletop fold](checks/learning/tablet-fold-tabletop.png)](checks/learning/tablet-fold-tabletop.png) |
| Tablet matching | Linux matching |
| [![Tablet matching](checks/learning/tablet-matching.png)](checks/learning/tablet-matching.png) | [![Linux matching](checks/learning/gtk-match.png)](checks/learning/gtk-match.png) |

## GTK under Xvfb

| | |
| --- | --- |
| Wide window | Narrow, dark, long pins |
| [![Wide window](checks/learning/gtk-learn.png)](checks/learning/gtk-learn.png) | [![Narrow, dark, long pins](checks/learning/gtk-narrow-dark.png)](checks/learning/gtk-narrow-dark.png) |
| Stroke comparison | Mistaken matches |
| [![Stroke comparison](checks/learning/gtk-compare.png)](checks/learning/gtk-compare.png) | [![Mistaken matches](checks/learning/gtk-mistakes.png)](checks/learning/gtk-mistakes.png) |

No WinUI screenshots were created: the Windows-only XAML build could not be run here.
See [delivery notes](LEARNING-DELIVERY.md) and [desktop checks](DESKTOP-CHECKS.md).
