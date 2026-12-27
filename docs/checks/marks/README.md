# Flags and bookmarks — native checks

These are captures from running apps with disposable learner profiles. The spelling 美しい is
the word under test. Its first kanji 美 is not the target, even when it is the only selected tile.

## iPhone 17e simulator

Searched for *utsukushii*, bookmarked 美しい, then started practice with just that word.
After placing 美, tapped the flag. The tile stayed in place and the counter stayed at 1/2.
Finished the word, returned to Saved, terminated the app and relaunched the same test learner.
Clearing Difficult removed the word from that list while leaving it in Saved.

| During the question | After checking | Saved Words | Difficult after relaunch |
| --- | --- | --- | --- |
| ![First tile and two active marks](iphone-question.png) | ![The full answer with both marks](iphone-feedback.png) | ![Bookmarked word in Cards](iphone-saved-words.png) | ![The same word in Difficult after restarting](iphone-after-relaunch.png) |

## Android phone emulator · API 37

Typed **h**, touched the flag, then typed **i** without refocusing the field. In the exam,
the matching board had no mark controls until checking. Marking one sign did not mark the others.
The third capture shows the word detail after reopening the test database and engine.

| Typing in dark mode | Exam feedback | Reopened word |
| --- | --- | --- |
| ![Input and marks on the same question](android-typing.png) | ![Four independent targets after grading](android-matching.png) | ![美しい with both marks](android-reopened.png) |

### Pixel Launcher and large text

In a separate run, used the regular app and its keyboard to find 美しい and 美術館 by
romaji. Saved both and flagged only 美しい. Added Saved Words and Difficult Words to the
disposable Home Screen through Pixel Launcher's widget picker. Revealing 美しい and moving
to 美術館 cleared the answer. At 150% font scale, removed the flag during practice and
checked that Saved Words still showed card 2/2. Reapplying the flag repopulated Difficult
Words without moving the first deck. These are real launcher captures, not previews.

| Dictionary search | Unflagged in practice | Saved after reopening |
| --- | --- | --- |
| ![Romanized search with active marks](android-search.png) | ![Bookmark alone during the exercise](android-unflag.png) | ![Both words are still saved](android-saved.png) |

| System configuration | After removing the flag | After reapplying it and revealing the answer |
| --- | --- | --- |
| ![Four personal sources and their counts](android-widget-picker.png) | ![Only Difficult Words is empty](android-widget-empty.png) | ![Two independent one-word views](android-widget-words.png) |

## macOS

Bookmarked あ on its introduction and drew the first guided stroke. Flagging it left the
pad frame, stroke, Undo availability and 1/41 counter unchanged. Then removed the bookmark,
used Undo and removed the flag.

| Marked mid-stroke sequence | Both controls cleared, stroke undone |
| --- | --- |
| ![First stroke remains visible](mac-guided.png) | ![Same question after Undo](mac-cleared.png) |

## Linux · GTK and libadwaita

Ran the native app under Xvfb. Checked the two marks through an introduction, drawing, a
partially built word and feedback. Removed the flag in a narrow window. The same word was
still bookmarked. In exam feedback only the chosen pair was bookmarked.

| Saved Words | Checked matching board |
| --- | --- |
| ![One saved word, no pagination](linux-saved.png) | ![Individual controls for each sign](linux-matching.png) |

| Difficult Words at 390 px | After removing the last flag |
| --- | --- |
| ![Narrow window with both controls](linux-difficult.png) | ![No substitute material](linux-empty.png) |

## Scope

No personal profile or Home Screen was used. These checks do not cover physical phones, iPad,
manual screen reader operation, a live Apple widget with vocabulary, or a Windows session.
Backup and sync checks used independent local test learners, not a live cloud folder.
