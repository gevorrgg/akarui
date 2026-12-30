<p align="center">
  <img src="public/icons/icon-512.png" width="128" alt="Akarui icon">
</p>

<h1 align="center">Akarui</h1>

<p align="center">
  <b>Learn Japanese through characters, words and stories.</b><br>
  Start with あいうえお, read いいえ and build up to books in Japanese.<br>
  Offline on iPhone, iPad, Mac, Android, Windows and Linux. No account required.
</p>

<p align="center">
  <img alt="iOS, macOS, Android, Windows and Linux" src="docs/badges/platforms.svg">
  <a href="https://github.com/gevorrgg/akarui/actions/workflows/ci.yml"><img alt="CI" src="https://github.com/gevorrgg/akarui/actions/workflows/ci.yml/badge.svg?branch=main"></a>
  <a href="https://github.com/gevorrgg/akarui/releases/latest"><img alt="Download the latest release" src="docs/badges/download.svg"></a>
  <a href="LICENSE.md"><img alt="License: PolyForm Noncommercial 1.0.0" src="docs/badges/license.svg"></a>
</p>

<p align="center">
  <a href="#download">Download</a> ·
  <a href="#my-path">My Path</a> ·
  <a href="#features">Features</a> ·
  <a href="#flags-and-bookmarks">Flags and bookmarks</a> ·
  <a href="#card-deck-widget">Card Deck widget</a> ·
  <a href="#or-build-it-and-run-it-yourself">Run it yourself</a> ·
  <a href="#how-it-teaches">How it teaches</a> ·
  <a href="#for-developers">For developers</a>
</p>

## My Path

Learn and Lessons share one course. As soon as you know enough
characters to read a word, you can meet it in a lesson. You don't have to finish
an alphabet or a kanji level first.

<p align="center">
  <picture>
    <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/mac-my-path-dark.png">
    <img src="docs/screenshots/mac-my-path.png" width="100%" alt="Akarui on Mac: My Path opens at JLPT N5, with number lessons and their counters followed by Nature">
  </picture>
  <br>
  <sub>Learn 一 to 五, count things with 一つ to 五つ, then move on to 六 to 十.</sub>
</p>

<table>
  <tr>
    <td width="33%" align="center">
      <img src="docs/screenshots/mac-learn-words.png" alt="Learn previews いいえ in the first vocabulary lesson">
      <br><sub>Study words as soon as you know their characters</sub>
    </td>
    <td width="33%" align="center">
      <img src="docs/screenshots/mac-word-lessons.png" alt="First words is the current lesson after the five vowels in My Path">
      <br><sub>See where the lesson fits in My Path</sub>
    </td>
    <td width="33%" align="center">
      <img src="docs/screenshots/mac-word.png" alt="The word card for 美しい with pronunciation, an example, a flag and a bookmark">
      <br><sub>Flag 美しい for practice or save it for later</sub>
    </td>
  </tr>
</table>

## Features

**Learn** starts your next session. **Lessons → My Path** opens at that lesson.
Expand Hiragana, Katakana, JLPT N5 through N1 or Advanced to see the topics in
each stage. Search finds lessons even in collapsed stages. You can open a future
lesson without losing your place.

### Learn words as you meet their characters

Words appear in their usual spelling: ありがとう,
テレビ, 日本 and 美しい. Recognising 美 alone never gives you credit for 美しい.

If you know 学 and 生 but not 校, [your current classroom lesson](docs/screenshots/mac-classroom-current.png)
can introduce [学生](docs/screenshots/mac-classroom-introduction.png) without asking for 学校.
Open **Lessons → Words** to explore [all five words](docs/screenshots/mac-classroom-library.png).
Both places use the same progress for each word.

<table>
  <tr>
    <td width="50%" valign="top">
      <img src="docs/screenshots/mac-words.png" alt="The searchable Words catalogue in Cards, with four progress filters and the books toggle">
      <h3>Find a word</h3>
      Search 28,809 words offline by spelling, reading, romaji or English meaning.
      Try <a href="docs/screenshots/mac-honjitsu-search.png">honjitsu</a>, ほんじつ,
      <a href="docs/screenshots/mac-honjitsu-detail.png">本日</a> or today. Hold a word to peek, release to dismiss,
      or tap for pronunciation, available examples, kanji and progress by skill.
    </td>
    <td width="50%" valign="top">
      <img src="docs/screenshots/mac-word-topics.png" alt="Short word lessons grouped under Greetings and First conversations">
      <h3>Choose a lesson</h3>
      In Lessons → Words, choose from 1,156 lessons covering 6,847 words in 118 topics, or use +
      to build your own. Learn a word in a topic and My Path will recognise it.
      From My Path, + lets you choose kanji, hiragana, katakana or words. Hold a word lesson to preview the words with their translations.
    </td>
  </tr>
</table>

<table>
  <tr>
    <td width="75%" valign="middle"><img src="docs/screenshots/mac-word-peek.png" alt="Previewing a dictionary word without leaving the Mac catalogue"></td>
    <td width="25%" valign="middle"><img src="docs/screenshots/android-word-peek.png" alt="Android word preview while the word is held"></td>
  </tr>
</table>

Hold a word to preview its meaning without leaving the list. Tap the flag or bookmark
beside it to change just that mark.

In **Lessons**, the ring in the toolbar counts completed lessons across the
whole built-in course. Select it for the [exact count out of 1,841 lessons](docs/screenshots/iphone-overall.png).
The thin line below the selector shows the current stage or library, not JLPT exam readiness. Switching shelves or searching
does not change the ring. Hold a lesson to [see its words and meanings](docs/screenshots/mac-lesson-peek.png);
release to return to the same spot.

[How the vocabulary course works](docs/WORDS.md) · [Lesson order in My Path](docs/WORDS.md#lesson-order-in-my-path) · [90-day comparison](docs/reports/course.md)

### Characters, practice and reading

<table>
  <tr>
    <td width="50%" valign="top">
      <img src="docs/screenshots/mac-hiragana-lessons.png" alt="Hiragana lessons with related rows such as Ka + Ga grouped together">
      <h3>Start with あいうえお</h3>
      Learn hiragana, then katakana, then kanji. Related sounds share a lesson: first
      かきくけこ, then がぎぐげご. Each alphabet has its own progress. Already know one?
      Confirm it on Learn to move on.
    </td>
    <td width="50%" valign="top">
      <img src="docs/screenshots/mac-lessons.png" alt="The Kanji shelf groups lessons and their progress under expandable levels">
      <h3>Choose a lesson yourself</h3>
      Explore 5,000 kanji from JLPT N5 to Advanced. Start with small themes like
      “Count 1 to 5”, review a difficult lesson or create your own in any script.
      Opening a lesson leaves your regular course in place.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <img src="docs/screenshots/mac-guided.png" alt="A flagged and bookmarked あ with the first stroke drawn on the guided writing pad">
      <h3>Trace, then write from memory</h3>
      Hear the new character, trace it, then write it on a grid without a model.
      You hear it again after a successful drawing. Each step moves the counter,
      including the silent four-choice check and final matching board.
    </td>
    <td width="50%" valign="top">
      <img src="docs/screenshots/mac-session.png" alt="Introducing 美しい with its reading, pronunciation control, meaning and the kanji 美">
      <h3>Read words from your first lesson</h3>
      See the actual spelling, not a kana substitute for unfamiliar kanji. Hear each new
      word and see what it means before practising it. Knowing 日 and 本 does not
      mean you can read 日本 yet. Mark a kanji as known to skip extra drills,
      while still learning compounds like 九九 and words with endings like 美しい.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <img src="docs/screenshots/mac-quick-grid.png" alt="The four Quick Practice tiles in the editor on macOS">
      <h3>Keep four exercises close</h3>
      Characters, Words, Handwriting and Listening are on Learn by default.
      Choose Edit, then <a href="docs/screenshots/mac-quick-chooser.png">pick a replacement from the tile’s menu</a> or drag a tile into place. On Mac, use Option and an arrow key to <a href="docs/screenshots/mac-quick-focus.png">move the focused tile</a>. Done saves the grid; Cancel discards your changes. Quick Practice starts immediately,
      without a timer. Change your regular session in Profile → Exercises → Exercise Settings.
    </td>
    <td width="50%" valign="top">
      <img src="docs/screenshots/mac-saved-words.png" alt="Saved Words in Cards with a flag and bookmark for each dictionary entry">
      <h3>See only your bookmarks</h3>
      The books button in Cards filters the current list without losing your search.
      <a href="docs/screenshots/mac-cards.png">Start Exam</a> uses that same selection, even if it spans several pages. You can
      practise mistakes afterwards without changing your regular course.
    </td>
  </tr>
  <tr>
    <td width="50%" valign="top">
      <img src="docs/screenshots/mac-profile.png" alt="Profile showing study days, retention, study time and readable words">
      <h3>See what you remember in Profile</h3>
      Track study days, retention and accuracy by skill. Compare the number of words
      you can read with the number you have recalled. Last exam stays on Cards.
    </td>
    <td width="50%" valign="top">
      <img src="docs/screenshots/mac-reader.png" alt="Akutagawa Ryūnosuke’s 蜘蛛の糸 with furigana over unfamiliar kanji">
      <h3>Read real Japanese</h3>
      Browse <a href="docs/screenshots/mac-reading.png">3,204 texts</a>, from kana dialogues to stories by Akutagawa and
      Miyazawa Kenji. Quick Reading remembers its suggestion. Practise long stories in hiragana with word-level readings in place of kanji.
      <a href="docs/screenshots/iphone-shopping.png">Tap a word in context</a> for its pronunciation or <a href="docs/screenshots/iphone-passage.png">select a passage</a> for an offline translation where available.
    </td>
  </tr>
</table>

- **New in 3.8.0:** Keep learning after your daily goal. **Continue Learning** mixes recent
  and older material, adapts the next batch to your recall and helps you tell similar kana
  like ウ and ク apart. Set **New characters a day** to zero to pause introductions.
- **Library controls:** Choose a lesson shelf or filter [Cards on iPhone](docs/screenshots/iphone-cards.png)
  with compact menus. On [iPad](docs/screenshots/ipad-cards.png), the choices appear side by side
  where they fit. On narrow screens, [Start Exam moves beside the filters](docs/screenshots/iphone-search-exam.png)
  as you type, so you can practise the matching cards without clearing your search.
- **Learn on mobile:** See the next lesson and Quick Practice on [iPhone](docs/screenshots/iphone-learn.png)
  and [Android](docs/screenshots/android-learn.png). On a wide [iPad](docs/screenshots/ipad-library.png),
  browse the library beside Quick Reading. Collapse **Scripts and JLPT levels** in Profile on any platform.
- **Offline dictionary:** Save, flag or practise 17,773 more dictionary words without changing
  your automatic course. “I already know” skips the item for the rest of an exercise.
- **Five main pages:** Learn, Lessons, Reading, Cards and Profile.
  Profile brings together your calendar, progress, backups and [Exercises](docs/screenshots/mac-exercises.png).
  See Profile on iPhone in [light](docs/screenshots/iphone-profile.png) or
  [dark](docs/screenshots/iphone-profile-dark.png) mode and on
  [Android](docs/screenshots/android-profile.png). On iPad, open Profile from the
  [sidebar](docs/screenshots/ipad-sidebar.png) or the [tab bar](docs/screenshots/ipad-profile.png).
  Use the Profile gear for general settings, or Akarui → Settings (⌘,) on Mac.
- **A local profile, not an account.** Akarui gives you a name and one of 20 original
  illustrations. Select your name or picture to edit it, try another suggestion or use a photo.
  Removing your photo reveals the illustration again.
- **Offline and private.** No account or tracking. In **Profile → Data**, back up to a file or
  sync through a folder you already share with Syncthing, iCloud Drive, Dropbox or Nextcloud.
  These files include your display name and, if chosen, a small copy of your photo.
- **Japanese pronunciation.** Type **yon** for 四 and hear よん, not し. In **Settings → Sound → Voice**,
  choose one of [two offline voices](docs/screenshots/mac-settings-sound.png) with 12,287 clips each
  or an installed Japanese voice. For words without a recording, Akarui uses the system's
  Japanese voice when available. See the voice menu on [iPhone](docs/screenshots/iphone-voices.png),
  [iPad](docs/screenshots/ipad-voices.png), [Android phones](docs/screenshots/android-voices.png)
  and [Android tablets](docs/screenshots/android-tablet-voices.png).
- **Your next lesson.** Reaching today's goal doesn't end the course. Choose **Continue Learning**
  to practise recent and older material or meet new characters as your recall improves.
  Learn previews what comes next. When it shows [a new row](docs/screenshots/android-row-ready.png),
  the button opens [its first card](docs/screenshots/android-row-start.png). Each session ends
  with a chance to stop. The [daily plan](docs/LEARNING.md#a-day) explains how pacing works.
- **Your study streak.** Tap the flame at the top of Learn on a phone or tablet to open
  the full calendar in Profile. Learn keeps just the daily goal below your shortcuts.
- **Native controls.** Use a pen, finger, mouse or keyboard. Choose a light or [dark appearance](docs/screenshots/mac-profile-dark.png)
  and one of eight accent colours. On Mac, the [sidebar hides in narrow windows](docs/screenshots/mac-narrow-saved-words.png);
  [open it by hand](docs/screenshots/mac-narrow-sidebar-words.png) and it stays open while you navigate.

### Flags and bookmarks

Tap the **flag** during practice to mark the current word or character as difficult. Tap the
**bookmark** to save it without changing review dates. You can use both. Flagging 美しい
does not flag 美. Match keeps the checked pairs on screen without repeating them as a second list.

<table>
  <tr>
    <td width="25%" align="center">
      <img src="docs/screenshots/iphone-word.png" alt="The dictionary entry for 美しい on iPhone with both marks and all five skills">
      <br><sub>Save and practise 美しい</sub>
    </td>
    <td width="25%" align="center">
      <img src="docs/screenshots/iphone-marks-question.png" alt="A word exercise on iPhone with both Difficult and Saved selected">
      <br><sub>Flag it mid-answer</sub>
    </td>
    <td width="25%" align="center">
      <img src="docs/screenshots/android-saved-words.png" alt="Android filter capsules with 美しい both saved and marked difficult">
      <br><sub>Filter Words to your bookmarks</sub>
    </td>
    <td width="25%" align="center">
      <img src="docs/screenshots/android-matching.png" alt="A checked matching board on Android with the result and Continue">
      <br><sub>Review the pairs together</sub>
    </td>
  </tr>
</table>

Choose **Cards → Words** or a writing system and press **Show Saved** to see your bookmarks.
A Difficult flag can clear after sustained success across several days. A bookmark stays.
In **Profile → Exercises → Difficult Cards**, your flags are separate from repeated misses and
pairs you often confuse. Pin a collection in **Quick Practice → Edit**, or choose it in
the Card Deck widget where personal decks are supported.
[How a Difficult flag clears after practice](docs/WORDS.md#flags-history-and-migration).

### Card Deck widget

Keep **one card at a time** on your Home Screen or Mac desktop. Choose a lesson from
**My Lessons**, follow saved or difficult words and characters, or browse an alphabet or JLPT level.
Tap きゅ to reveal *kyu*, or 山 to see *mountain* with **On** サン and **Kun** やま.
Tap again to hide the answer.

<table>
  <tr>
    <td width="25%"><img src="docs/screenshots/iphone-widget.png" alt="The small iPhone widget showing 山 with its meaning and two readings"></td>
    <td width="25%"><img src="docs/screenshots/android-widget.png" alt="A small kanji widget with separate On and Kun readings and a larger vocabulary card"></td>
    <td width="25%"><img src="docs/screenshots/android-widget-config.png" alt="The Android Card Deck source picker with four saved and three difficult words"></td>
    <td width="25%"><img src="docs/screenshots/android-widget-words.png" alt="Two Android widgets: ようこそ in Saved Words and 美しい in Difficult Words"></td>
  </tr>
  <tr>
    <td align="center"><sub>iPhone · On and Kun readings</sub></td>
    <td align="center"><sub>Android · Swipe vertically or use the arrows</sub></td>
    <td colspan="2" align="center"><sub>Android · Choose Saved Words or Difficult Words</sub></td>
  </tr>
</table>

Tap **‹** and **›** at the sides without opening Akarui. Reveal a kanji to see its meaning and available **On** and **Kun** readings. Each widget keeps its own place. Turn cards
by hand or let the system advance them periodically. Browsing works offline and never
counts as a review or changes your study schedule.

**Available on Android, iPhone, iPad and Mac.** The [Mac download](#download) offers
built-in decks only. On Apple devices, personal decks require the app and widget to be
[signed with the same App Group](docs/BUILDING.md#apple). If you sideload the iPhone
or iPad app, make sure your signing tool keeps and signs the widget extension.

[Add and configure a widget](docs/WIDGETS.md#add-a-deck) · [Available decks](docs/WIDGETS.md#what-is-on-a-card) · [Gestures and timing](docs/WIDGETS.md#gestures-timing-and-storage)

### On phones, tablets and Linux

<table>
  <tr>
    <td width="25%">
      <picture>
        <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/iphone-my-path-dark.png">
        <img src="docs/screenshots/iphone-my-path.png" alt="My Path on iPhone after both alphabets, with the first two number lessons and their counters">
      </picture>
    </td>
    <td width="25%">
      <picture>
        <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/iphone-cards-dark.png">
        <img src="docs/screenshots/iphone-cards.png" alt="Cards on iPhone with the Kanji, N5 and All menus, Saved and Start Exam">
      </picture>
    </td>
    <td width="25%"><img src="docs/screenshots/android-learn-words.png" alt="Learn offers いいえ in the first automatic vocabulary lesson on Android"></td>
    <td width="25%"><img src="docs/screenshots/android-classroom-peek.png" alt="Holding the current classroom lesson on Android shows 学生 and its meaning"></td>
  </tr>
  <tr>
    <td colspan="2" align="center"><sub>iPhone · My Path and Cards</sub></td>
    <td colspan="2" align="center"><sub>Android · Your first words and a lesson preview</sub></td>
  </tr>
</table>

<details>
  <summary>iPad, Android tablet and Linux screenshots</summary>
  <table>
    <tr>
      <td width="50%" align="center">
        <picture>
          <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/ipad-my-path-dark.png">
          <img src="docs/screenshots/ipad-my-path.png" alt="My Path on iPad with both alphabets known and JLPT N5 expanded">
        </picture>
        <br><sub>iPad · The first kanji stage</sub>
      </td>
      <td width="50%" align="center">
        <picture>
          <source media="(prefers-color-scheme: dark)" srcset="docs/screenshots/ipad-cards-dark.png">
          <img src="docs/screenshots/ipad-cards.png" alt="Cards on iPad with script, level and progress filters">
        </picture>
        <br><sub>iPad · Filter the cards for an exam</sub>
      </td>
    </tr>
    <tr>
      <td align="center"><img src="docs/screenshots/android-topics-tablet.png" alt="The themed word library in a wide Android window"><br><sub>Android tablet · Word lessons</sub></td>
      <td align="center"><img src="docs/screenshots/linux-my-path.png" alt="My Path on Linux: counters follow the digits used to write them"><br><sub>Linux · My Path</sub></td>
    </tr>
  </table>
  <img src="docs/screenshots/linux-reading.png" alt="The reading library on Linux with GTK 4 and libadwaita" width="100%">
  <p><a href="docs/screenshots/iphone-learn.png">Learn on iPhone</a> ·
  <a href="docs/screenshots/iphone-writing.png">Guided writing on iPhone</a> ·
  <a href="docs/screenshots/ipad-profile-dark.png">Profile on iPad in dark mode</a> ·
  <a href="docs/screenshots/iphone-topics.png">Word lessons on iPhone</a> ·
  <a href="docs/screenshots/android-my-path.png">My Path on Android</a> ·
  <a href="docs/screenshots/android-guided.png">Guided writing</a> ·
  <a href="docs/screenshots/android-tablet.png">Saved words on Android tablet</a></p>
</details>

<sub>Screenshots use test profiles, including an 80-day simulation. The numbers illustrate the screens, not an expected learning pace.</sub>

## Download

| Platform | File | How to install |
| --- | --- | --- |
| **Android** 8.0 or later | [Akarui-android.apk](https://github.com/gevorrgg/akarui/releases/latest/download/Akarui-android.apk) | Open the file on your phone and allow installing from this source when Android asks. |
| **Mac** (macOS 15 or later, Apple silicon and Intel) | [Akarui-macOS.pkg](https://github.com/gevorrgg/akarui/releases/latest/download/Akarui-macOS.pkg) | Open the package and follow Installer. Launch Akarui from Applications. |
| **Windows** 10 (build 19041+) or 11, Intel and AMD | [Setup EXE](https://github.com/gevorrgg/akarui/releases/latest/download/Akarui-windows-x64-setup.exe) · [MSI](https://github.com/gevorrgg/akarui/releases/latest/download/Akarui-windows-x64.msi) | Choose one x64 installer, then open Akarui from Start. |
| **Windows** on Arm | [Setup EXE](https://github.com/gevorrgg/akarui/releases/latest/download/Akarui-windows-arm64-setup.exe) · [MSI](https://github.com/gevorrgg/akarui/releases/latest/download/Akarui-windows-arm64.msi) | Choose one Arm64 installer, then open Akarui from Start. |
| **Ubuntu 24.04+ and Debian 13+** (x86-64) | [Akarui-linux-amd64.deb](https://github.com/gevorrgg/akarui/releases/latest/download/Akarui-linux-amd64.deb) | Open in your software installer or run `sudo apt install ./Akarui-linux-amd64.deb`. |
| **Other Linux** x86-64 (GTK 4.14+ and libadwaita 1.5+) | [Portable AppImage](https://github.com/gevorrgg/akarui/releases/latest/download/Akarui-linux-x86_64.AppImage) | Make the file executable and run it. |
| **iPhone and iPad** (iOS 18 or later) | [Akarui-iOS-unsigned.ipa](https://github.com/gevorrgg/akarui/releases/latest/download/Akarui-iOS-unsigned.ipa) | Not in the App Store yet. Install with a sideloading tool such as AltStore or Sideloadly, which signs the app with your Apple ID, or [build it with Xcode](docs/BUILDING.md#apple). |

**Windows:** Setup EXE is the simplest choice for most people. MSI supports Windows Installer
repair and silent installation. Both install for your account and share the portable app's profile.
Close Akarui and use the same installer format to update. To switch formats, uninstall Akarui
in **Settings → Apps** first. This keeps your progress and settings.

If an older Setup keeps asking you to close Akarui even when it is closed, download the
current **Setup EXE** and run it over the existing installation. This replaces the uninstaller
too. You do not need to remove the old copy first.

The Windows and Mac installers are unsigned, so the system may warn about the publisher.
The Mac build is not notarized.

Every download includes 5,000 kanji, both kana alphabets, the word catalogue and the reading library.
Starting with 3.5.1, phones and tablets also include both recorded voices. Keep a Japanese system
voice installed for missing readings and longer sentences. See [all releases](https://github.com/gevorrgg/akarui/releases).

### Or build it and run it yourself

One script builds any of the apps from this repository and starts it. It installs the packages,
builds the learning engine, downloads the library and both voices once, and says exactly what
to install when a tool is missing.

| On | Command | Starts |
| --- | --- | --- |
| Windows | double-click `scripts\run.cmd`, or `.\scripts\run` | the Windows app |
| Windows | `.\scripts\run linux` | the Linux app in WSL, its window on the Windows desktop |
| Mac | `scripts/run.sh` | the Mac app |
| Mac | `scripts/run.sh ios` | the iPhone app in the simulator |
| Linux | `scripts/run.sh` | the Linux app |
| any of them | `scripts/run.sh android` (`.\scripts\run android` on Windows) | the Android app on a connected phone, or else on an emulator, which it creates the first time |

It needs Node.js, plus the platform's own tools: the .NET 10 SDK for Windows and Linux, Xcode and
XcodeGen on a Mac, the Android SDK or Android Studio for Android. The steps are in `scripts/`.

## How it teaches

1. **Meet a few characters.** Learn previews the next lesson, new characters, reviews and
   estimated time. Kana come one row at a time. A longer lesson can span several sessions.
2. **Try each one straight away.** A missed first check brings the card back. These easy checks
   do not count towards review accuracy or move a review date.
3. **Recall it later.** FSRS-5 schedules reviews by skill. If you can recognise a character
   but struggle to write it, the two skills need not come back at the same time.
4. **Put it to use.** Practise vocabulary and read with furigana over unfamiliar kanji.
   The course covers 11,036 words, including 300 everyday words written in kana.
   You can practise additional words from the [offline dictionary](docs/WORDS.md)
   or add them to your own lessons without changing the course.

For a separate test, filter **Cards** by category, kanji level, progress, Saved or search, then choose
**Start Exam**. Pick a mode and a question count, or **All**. There are no hints or automatic
retries. Review mistakes, practise just those words or characters, or retake the exam in a new order.

See [the learning rules](docs/LEARNING.md), [90-day simulations and their limits](docs/LEARNING.md#90-day-course-simulation)
and [how the reading library works](docs/READING.md).

## For developers

Akarui is one learning engine in TypeScript (`engine/`) with a native app per platform. The apps only
show what the engine returns and save the changes it reports.

| Platform | Interface | Engine runs in | Folder |
| --- | --- | --- | --- |
| iPhone, iPad, Mac | SwiftUI | JavaScriptCore | `apps/apple` |
| Android | Jetpack Compose, Material 3 | QuickJS | `apps/android` |
| Windows | WinUI 3 (Windows App SDK) | Jint | `apps/dotnet/Akarui.Windows` |
| Linux | GTK 4 and libadwaita (Gir.Core) | Jint | `apps/dotnet/Akarui.Linux` |

### Build and run

    npm ci
    npm run engine     builds engine-dist/akarui-engine.js, which every app loads
    npm run packs      downloads the voices and the reading library (about 190 MB), which are not in git

For the updated reader and long stories, [rebuild the reading pack](docs/READING.md#building-it)
from source until the next reading asset is published. The download alone provides the older library.

`scripts/run.sh` and `scripts\run.cmd` do these steps themselves before they build and start an app
(see [Or build it and run it yourself](#or-build-it-and-run-it-yourself)). The apps also build without the packs: they then speak with the device's voice and have no reading
library. Details per platform are in [docs/BUILDING.md](docs/BUILDING.md); making a release is in
[docs/RELEASING.md](docs/RELEASING.md).

### Where things are

| Folder | Holds |
| --- | --- |
| `engine/core/` | Memory model (FSRS-5), settings, statistics, stroke comparison. No interface, no browser. |
| `engine/content/` | Types and lookup for the study material |
| `engine/exercises/`, `engine/questions/`, `engine/training/` | Exercises, judging answers, choosing the next question, sessions |
| `engine/interface/` | What the native apps talk to: one JSON command interface over the code above |
| `public/content/` | Generated study material, loaded level by level. Separate from progress. |
| `content-sources/reading/` | Akarui's own reading texts and the reading library's exclusions and corrections |
| `content-packs/` | The reading library and the two voices (built or downloaded, not kept in git), with their manifests |
| `apps/` | The native apps, and the font they share |
| `spec/` | The engine protocol, the shared design tokens, and test vectors every platform checks |
| `packaging/` | Windows Setup, macOS Installer and Debian packages, plus AppImage, Flatpak and MSIX |
| `scripts/` | Builds and starts each app |
| `tools/` | Builds the content, the font, the voices, the engine test vectors; `tools/reading/` the reading library; `tools/simulation/` 90 days of a simulated learner; `tools/screenshots/` the README's screenshots |
| `tests/` | Unit tests of the logic and the engine |

How the pieces fit together is in [docs/ARCHITECTURE.md](docs/ARCHITECTURE.md); what works, what has
been verified and what is still open is in [docs/PROGRESS.md](docs/PROGRESS.md).

### Check it

    npm run typecheck
    npm test                     logic, content and the built engine
    (cd apps/dotnet && dotnet test --project Akarui.Shared.Tests)

### Take the screenshots

    tools/screenshots/mac.sh <folder>            all Mac sample screenshots
    tools/screenshots/mac.sh <folder> reader     only the ones named

The script builds the Mac app, restores simulated study history into scratch storage and
captures only the sample process's windows. It selects the theme and Sound pane for the
sample and sizes the images for [the gallery](docs/screenshots/).
See [release screenshots](docs/RELEASING.md#screenshots) for capture and verification steps.

### Rebuild the content

    npm run data              downloads the datasets once, about 50 MB, and builds content, lessons, dictionary and parts
    npm run data:dictionary   rebuilds the extra JMdict entries against the current course index
    npm run data:everyday     rebuilds only the everyday words written in kana
    npm run decks             rebuilds the lessons and the widget's offline card catalogue
    npm run breakdowns        rebuilds only the parts of each kanji and their sentences
    npm run pictures          rebuilds only the pictures of simple kanji
    npm run font              cuts the font down to the characters in use
    npm run vectors           regenerates spec/vectors after the engine or content changed
    npm run reading:acquire   downloads the Aozora Bunko texts once, about 100 MB
    npm run reading           builds content-packs/reading/akarui-reading.sqlite, about 3 minutes
    npm run speech            records both voices into content-packs/speech, a few hours; needs VOICEVOX running

Hand-made content is in `tools/data/`: corrections such as which reading to teach first (`curated.ts`),
the lessons of N5 to N2 (`curatedLessons.ts`), the sentences about the parts of kanji (`kanjiStories.ts`)
and the pictures (`pictures.ts`, `picturesOfThings.ts`).

## Licence

Akarui's code and its own content are under the [PolyForm Noncommercial License 1.0.0](LICENSE.md):
free to use, study, change and share for any noncommercial purpose, by individuals and by
noncommercial organizations such as schools and charities. Commercial use needs the author's
permission. The data and voices below keep their own licences and terms.

## Data and licences

| Source | Used for | Licence |
| --- | --- | --- |
| KanjiVG | Strokes and components | CC BY-SA 3.0 |
| Akarui | Pictures of kanji and sentences about their parts (`tools/data/pictures.ts`, `kanjiStories.ts`) | Part of this project; the strokes on them are from KanjiVG |
| NINJAL, Word List by Semantic Principles (2004), ver. 1.0 | [Adapted semantic classification](docs/WORD-TOPICS.md) | CC BY-NC-SA 3.0 |
| KANJIDIC2, [JMdict](https://www.edrdg.org/wiki/index.php/JMdict-EDICT_Dictionary_Project), KRADFILE (EDRDG) | Readings, meanings, adapted offline dictionary entries and parts | [CC BY-SA 4.0](https://creativecommons.org/licenses/by-sa/4.0/) |
| Tatoeba / Tanaka Corpus | Sentences | CC BY |
| kanji-data (David Luz Gouveia) | Assignment of kanji to JLPT levels | Not yet confirmed: check the repository before distributing |
| Klee One | Character font | SIL OFL, `apps/shared/fonts/OFL.txt` |
| Aozora Bunko (青空文庫) | 3,111 reading texts | Public domain: every author and translator died by 1945. Credits kept per text |
| kuromoji with IPADIC | Word analysis and readings while building the reading library (not shipped) | Apache-2.0; IPADIC licence |
| VOICEVOX, voice 四国めたん | The female voice for kana, readings and words | [Terms of the voice](https://zunko.jp/con_ongen_kiyaku.html): free, also commercially, with the credit "VOICEVOX:四国めたん" where users find it easily; some uses are forbidden |
| VOICEVOX, voice 青山龍星 | The male voice for kana, readings and words | [Terms of the voice](https://www.virvoxproject.com/voicevoxの利用規約): with the credit "VOICEVOX:青山龍星" |
| Kanjium | Pitch accents of the recorded words | CC BY-SA 4.0 |

JLPT levels are community estimates; there is no official list. Keep the credits shown in Settings when
you distribute the app, and share the derived data under the same terms.
