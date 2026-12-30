# Progress

What exists, what has been checked, and what is still open. Update this file with every change that
moves a platform forward.

## Akarui 3.8.0 — Continue Learning after the daily goal (30 December 2026)

- Learn and the session summary use the same **Continue Learning** action on
  Apple, Android, Linux and Windows. Reaching the goal does not start another
  session or switch the learner to a different exercise profile.
- The [course planner](LEARNING.md#a-day) uses recent first attempts to space
  new characters between reviews. Similar kana from different rows can appear
  on the same day, with a comparison such as ウ versus ク. Zero new characters
  still pauses introductions. Explicit drills retain their own scope.
- One optional [practice record](../spec/ENGINE-PROTOCOL.md#the-learners-data)
  travels with progress. It does not replace or reschedule FSRS memories.
  Android regression coverage includes a learner at the daily goal and a
  custom profile with no eligible material.
- In a one-hour scripted check, all 12 original profiles ran out of automatic
  work after 7–18 minutes. With continued learning, 49 runs across hiragana,
  katakana and kanji completed the hour (1,199 sessions, 496 restarts).
  No completed session ended short of its last displayed total. At simulated
  first-answer success rates of 100%, 82%, 68% and 48%, learners met 29–35,
  23–30, 17–19 and 10 new signs respectively. These are pacing checks,
  not estimates of long-term retention.
- Checked the goal and the next start on an Android emulator, and a full
  session and both alphabet transitions on an iPhone simulator. The macOS
  and Linux builds passed. Windows managed code compiled separately; a full
  WinUI build still needs the Windows XAML compiler.

### Android Learn spacing

- Learn keeps Today 22 dp above the navigation bar or safe edge (14 dp in
  compact layouts). The lesson title and Quick Practice are anchored to the
  viewport, not the number of available actions. When text grows, the page
  scrolls and the progress track can move below its labels.
- Empty custom practice now previews the learner's actual course position in
  Learn and My Path without enabling a session or changing the selection.
  An empty symbol no longer matches the first kanji lesson.
- Compared 3.7.0 and the updated build on the same 1080 × 2340 Android emulator
  and word lesson: the gap fell from 51 to 22 dp. Checked eight phone and
  tablet layouts, both orientations, gesture and three-button navigation,
  and 180% and 200% text. A focused UI test covers the first lesson, a word
  lesson and no available practice.

## Akarui 3.7.0 — iPhone and iPad library controls (30 December 2026)

- Lessons and Cards use drop-down menus on iPhone in either orientation and in
  compact iPad windows. Wider iPad layouts show segments when the entire group
  fits, including the Saved button. On iOS 26, **Start Exam** moves beside the
  filters when a search takes over the compact toolbar. The learner can start
  an exam on the results without clearing the query.
- Lesson descriptions retain the 13 pt default with more space under each title.
  Supporting counts share a Dynamic Type scale across Learn, Lessons, Cards and
  Profile. The filter bar no longer blurs the large Lessons title. Reading keeps
  its existing layout and controls.

## Akarui 3.6.2 — mobile layouts and course reset (30 December 2026)

- Learn puts the next lesson and Quick Practice together on Android, iPhone and iPad.
  The five main pages on iPhone and iPad use native headers and grouped content.
  Wider iPad windows can show Quick Reading alongside the library and arrange
  whole kana families in columns.
- Erase all progress restarts the automatic Hiragana → Katakana → Kanji course
  even after reaching kanji or choosing a manual script. Other preferences stay intact.
- Profile's **Scripts and JLPT levels** disclosure starts open on every platform.
  Folding the breakdown does not request new statistics or alter learning progress.
- Mobile launch artwork follows the saved appearance where the platform permits.
  On Android 12+ the system learns the per-app choice when the updated app first
  opens. On iOS the initial system snapshot still follows the device.

## Akarui 3.6.1 — offline word search and practice fixes (30 December 2026)

Cards → Words and the custom lesson editor now search 17,773 additional common
JMdict spellings alongside the course. For example, `honjitsu` finds 本日 (ほんじつ).
These words support marks, manual practice, custom lessons and reviews without
expanding the 11,036-word automatic course or changing existing word IDs.

“I already know” retires the selected target for the rest of the exercise.
Marking the last one finishes the session without inventing an answer.
The つ counters now distinguish counting things from reciting numbers.
New profiles start with normal speech speed. Existing preferences are preserved.

Mac navigation keeps page state on return. Reader popovers have room for
their definitions and word hover pauses during scrolling. The gallery below
the [README introduction](../README.md#my-path) shows the new navigation.

## Akarui 3.6.0 — Profile, navigation and offline reading (29 December 2026)

Every installer uses the [reading-2 library](READING.md#building-it). Quick Reading
remembers suggestions and respects explicit lengths. Of the 3,204 texts, 105 have
complete hiragana editions and 19 have aligned English translations. The reader
shows contextual forms, pronunciation and counter readings.

The refreshed palettes include purple and retain saved Yuzu preferences. On
iPhone and iPad the glass controls and page change theme together. Android
keeps filters visible in portrait and hides them on scroll in landscape.

Learn still opens first. Reading is in the middle of the five tabs. Profile sits above
the study links in the Mac and iPad sidebars and at the bottom on Windows and Linux.
Its calendar is the destination of the streak shortcut. Progress and Data are inline;
Exercises opens as a separate destination with its own settings. The general settings
gear is absent on Mac, where the application menu and Command–comma still apply.
The exercise library uses accent-coloured circular icons and separators. Quick Practice
uses the same symbols without a second background.

The engine gives new and existing learners a persistent offline name and one of 20
original illustrations. A cropped photo can replace the illustration without losing it.
The optional [identity record](../spec/ENGINE-PROTOCOL.md#learner-identity) travels
with backup and sync. Name and photo edits merge independently. Older backups without
an identity remain readable. No changes to scheduling, answers, training profiles or
exam storage; Cards still shows the last exam, but Profile omits exam history.

Regression coverage includes old saves, independent edits on two devices, cancelled
drafts, photo removal, navigation and returning to the same place in Profile.
The shared engine, Android and .NET suites and macOS unit tests passed. Native UI
checks used isolated macOS and GTK windows and mobile simulators/emulators.
The Windows managed sources compiled on Linux; the full WinUI XAML build and visual
verification still require Windows. No physical mobile device was used.

## Akarui 3.5.3 — Available lessons, session counts and sound (28 December 2026)

Learn and My Path distinguish an upcoming row from due reviews and explicit extra practice.
The counter budgets real targets and introduction steps. In the five-vowel regression,
the first two sessions end at 36/36 and 13/13, the next row waits a local day, and
voluntary practice is separate. No FSRS migration or new profile setting is needed.

New cards speak once after 500 ms on screen. Listening drawings do not replay on grading.
Both recorded voices now cover the starter readings and all primary dictionary readings
(12,287 clips each). Match no longer repeats the board as a mark editor. Android uses
scroll-aware filter capsules, with menus for longer choices. The installers retain the
Windows Setup window check and per-user MSI support.

## Akarui 3.5.2 — Windows Installer packages (28 December 2026)

Windows now offers a per-user MSI alongside the existing Setup EXE on x64 and
Arm64. Both use the same WinUI application files, including the resource index
required at startup. Only one installer can own the files at a time. Updating
with the same format keeps the existing installation; switching formats requires
removing the old one first. Neither uninstaller removes the learner profile.

On Windows Server 2025 x64 and Windows 11 Arm64, the installer checks upgraded
the 3.5.1 EXE, verified that conflicting installations were blocked, then installed
the MSI, launched Learn twice, repaired a missing resource index and uninstalled.
The test profile marker and an unrelated file survived. No changes to learning,
preferences, backups or sync.

The refreshed 3.5.2 Setup EXE also replaces the previous uninstaller in place.
Both used to interpret any failed write probe on the launcher as a running app.
They now verify the window's executable path, ask before closing the installed
copy and report file access errors separately. MSI and the app files are unchanged.

## Desktop installers

The [release process](RELEASING.md#3-build-the-installers) packages the existing
desktop builds without moving the learner profile. Windows Setup installs for the
current account and adds Start menu and uninstall entries. macOS Installer updates
`/Applications/Akarui.app` as one bundle. Debian and Ubuntu install the same files
as the portable AppImage, with a system launcher and desktop entry.

For 3.4.0 and 3.5.1 the installer payloads were compared with the original releases.
An isolated Ubuntu 24.04 environment installed 3.4.0, upgraded to 3.5.1, opened the
GTK window and removed the package without removing the test profile. On Mac,
Installer's selection, destination and expanded app signatures were checked without
installing over a local copy.

## Akarui 3.5.1 — recorded voices on phones and tablets (28 December 2026)

iPhone, iPad and Android ship the same two offline voices as desktop. Choose **Natural, female**,
**Natural, male** or an installed Japanese voice in **Settings → Sound → Voice**. Missing clips
use Japanese system speech without replacing the saved choice. The existing `voices-1` recordings,
voice identifiers, learning settings and progress format are unchanged.

Both indexes contain 12,276 clips. The engine's pronunciation keys for all 208 kana cards and
the primary readings of 11,026 of the 11,036 word entries have recordings. The other ten,
including 日本 (にほん), need an installed Japanese system voice. These counts are coverage
of the current catalogue, not a guarantee for every alternate reading or sentence.

Checked on isolated [iPhone](screenshots/iphone-voices.png) and [iPad](screenshots/ipad-voices.png)
simulators: playback completion for both voices, Japanese system synthesis for missing text and
an explicit device voice, menu selection and relaunch. On an Android 17 emulator in
[phone](screenshots/android-voices.png) and [tablet](screenshots/android-tablet-voices.png) layouts,
both recordings advanced the playback head even without a Japanese system voice. After installing
one, all eight checks passed in both layouts, including non-silent synthesized audio for an
unrecorded sentence. The signed APK also updated 3.4.0 in place and opened Learn.
Physical devices and listening quality were not evaluated.

## Akarui 3.5.0 — My Path and words alongside the three scripts (28 December 2026)

Lessons opens on **My Path**, ahead of Kanji, Hiragana, Katakana and Words.
Its eight collapsible stages are Hiragana, Katakana, JLPT N5 through N1 and
Advanced. Static topic headings group nearby lessons without changing character
order or adding a filter. Stage totals count signs only. Marking a partially
studied alphabet known fills in missing progress without erasing actual practice.
See [lesson order in My Path](WORDS.md#lesson-order-in-my-path).

A single ring in the leading toolbar counts completed built-in lessons across
all five views. The local bar below the selector stays separate. Word lessons
use the same row as character lessons with one intact spelling and dictionary
glosses. Hold a lesson for multiple word–translation pairs; release to dismiss.
The ring is derived from the existing achievements, not from a second progress file.

Apple tabs use system template tint during a drag. The editor opens with Learn's four
tiles and uses a native dropdown on the pressed tile. Keyboard focus follows the same
outline as the tile, including after a replacement. Only Done commits the draft.
A held word, character or lesson previews in place. Release immediately starts a
non-interactive fade of the card, its shadow and backdrop; reduced motion skips it. Card Deck places the arrows halfway
up each side and separates on and kun readings for kanji.

Cards retains four categories. The books toggle narrows the current Cards
query to Saved instead of opening Collections. Hold a word for an in-place preview,
tap it for details or use the two spaced mark buttons independently. The word
catalogue pages through 11,036 offline entries; spelling coverage is a course and
statistics measure, not a filter. Learn, Lessons and Cards come first on every shell.

Smart sessions interleave vocabulary with new rows and reviews. Complete word
lessons follow their final spelling prerequisites. Learn can offer a smaller
group sooner: the current path row opens just those words, while Words still
opens the full lesson. The [stage regressions](../tests/unit/courseStages.test.ts)
cover placement, scoped practice, restart and sync. A single-kanji dictionary word
remains available for reading practice without a second automatic character lesson.
The 1,156 shared lessons under 118 topic headings and ordered custom lessons use
the same dictionary entries, independent skill memories and marks. Word
exams use the complete filter and leave FSRS untouched. A manual difficulty flag
can retire after spaced, stable practice; a bookmark never does. Historic kana
practice remains in backups without granting knowledge of a replacement kanji.

See [word history and migration](WORDS.md#flags-history-and-migration), the
[topic catalogue](WORD-TOPICS.md) and the [90-day study](LEARNING.md#90-day-course-simulation)
for coverage, results and trade-offs.

## Akarui 3.4.0 — flags and bookmarks in practice (27 December 2026)

The session header, character and word details, and matching Reading entries now have two
independent actions. Saved is just a bookmark. Difficult preserves the old character flags and
adds a separate word flag, with at least 95% target retention on that word's skills. Neither
action records an answer. Boards expose one set of controls per target after grading; exam
questions reveal no marks in advance. Older backups still open, and sync merges edits and
removals independently for each mark.

Saved and Difficult collections became available in Quick Practice and Card Deck.
The four Quick Practice slots preserve the previous settings. In 3.5.0 the Saved
filter in Cards replaced the Collections dialog.

## Akarui 3.3.0 — Learn, handwriting and speech (27 December 2026)

The full calendar is now in Progress, not on Learn. The mobile streak button opens Study Days.
The first lesson and today's goal fit together on the tested phone screens. Large type and
short windows can still scroll. Typing has a gap above Check. The freehand pad keeps its
square shape and neutral grid without showing the answer; Hint is opt-in and absent in exams.

The session counter advances from the first card, without recording introduction steps as
reviews. With autoplay on, a new character speaks at first sight and after successful independent
writing, not during tracing, choice or matching. Alternative readings such as よん for 四 are
shown and spoken together. Known kanji are no longer filler for automatic drills. Compounds
and words with kana endings take priority, with independent word memories.

Android Back follows the navigation trail. iOS uses native back gestures for pushed
cards. Mobile builds used system speech alone from 3.3.0 until 3.5.1.

## System Card Deck widget (27 December 2026)

The [Card Deck widget](WIDGETS.md) uses one card at a time. The shared engine exports
personal lessons, Difficult Cards, My List, Often Confused and Recently Learned without
writing progress. The generated offline catalogue holds 5,208 short answers and 42 fixed
sources. WidgetKit uses App Intent buttons; Android adds vertical StackView paging.
Each selection has a local bookmark.

## Compact Mac windows (27 December 2026)

The native sidebar hides when the window opens or shrinks below 800 pt. It returns
at 832 pt only if the app hid it. The 32 pt gap prevents repeated toggles near the
boundary. Reopening it by hand keeps it visible until the next wide-to-narrow
crossing. Temporary collapses do not replace AppKit's saved choice. A study session
defers layout changes until the learner returns to the pages.

See the narrow window [with the sidebar hidden](screenshots/mac-narrow-saved-words.png)
and [after manual reveal](screenshots/mac-narrow-sidebar-words.png).

## Earlier course and library changes (December 2026)

- New learners start with hiragana, then katakana and kanji. Browsing a shelf does
  not select a different route. Marking an alphabet known advances the course;
  choosing a later script manually grants no credit.
- Kana lessons group related families. Combined sounds stay intact. Character
  introductions include guided and independent writing before the first check.
  [The learning guide](LEARNING.md) covers review scheduling and exam isolation.
- Custom lessons preserve order and script across edits, backups and sync. Older
  lessons without an explicit script remain kanji. The four practice slots and
  exercise preferences are separate from the course.
- Tests cover restoring older backups, rejecting damaged progress without losing a
  running session, recovering from SQLite failures, and merging offline edits and
  removals. Forecasts cover midnight and daylight-saving changes.

## Reading

Reading is implemented on iPhone, iPad, Mac, Android, Windows and Linux. The offline library has
3,204 texts (3,111 from Aozora Bunko and 93 Akarui originals), including three long stories
written entirely in hiragana. Hiragana Only also works on existing texts with verified inline
readings, without changing their identity, original spelling or study profile. The reader displays the tapped form and
pronunciation separately
from the dictionary headword used for practice and marks. Selection uses exact, edition-specific
translations where available. Quick Reading uses the engine's `reading.profile`, remembers
the suggestion while reading and never silently widens an explicit filter.

Read badges and recommendations use the entire reading history, not just recent texts. The history
and resume positions stay local to each device, separate from Akarui's progress backups and sync.
Apple, Android and .NET have regression tests for explicit filters and history beyond 200 texts.
These tests work without the full pack; the iOS and Android UI checks that open the reader require it.
See [READING.md](READING.md) for the pack, selection rules, tests and limitations.

## Verification limits and open checks

- **Mobile:** Tests used simulators and emulators. Physical pens, speakers, hinges,
  the unfolded iPhone Duo layout and Android 8–11 launch fallback still need device
  checks. Playback callbacks and non-silent samples do not verify pronunciation by ear.
- **Desktop:** Windows x64 and Arm64 builds passed on GitHub. Interactive verification
  of the latest WinUI screens still needs Windows. Flatpak and MSIX packaging and
  Mac Study menu shortcuts remain unverified.
- **Accessibility and motion:** Full VoiceOver and TalkBack coverage across palettes
  and text sizes, physical input latency, frame timing and GPU profiling remain open.
- **Widgets:** SpringBoard and Pixel Launcher were tested with disposable profiles.
  Personal Apple decks need matching signed App Groups. Full iPad and Mac desktop
  checks, system tinting and real-time refresh delivery are still pending.
  See [widget checks](WIDGETS.md#packaging-and-verification).
- **Sync:** Local merge tests do not verify live cloud delivery. A file caught
  mid-copy is skipped and merged on the next sync. Apple external URL handoff
  still needs a device check.
- **Content:** JLPT levels are community estimates. Confirm the source licence
  before redistribution; see [data and licences](../README.md#data-and-licences).

## The rename from Fude

Done everywhere in code, ids and packaging (`app.akarui.Akarui`, `app.akarui.android`). Kept on
purpose for existing progress: restoring backups that say `"app": "fude"`. The desktop apps move a `Fude` data folder to `Akarui` on first start. App ids
changed, so an Android or Apple build installs as a new app; no build had been distributed under the
old ids.
