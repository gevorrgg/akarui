# Card Deck

Keep one card on the Home Screen or Mac desktop. Tap the character or word to show or hide its
answer. Use **‹** and **›** to go back and forward, wrapping at the ends. A new card starts
with the answer hidden unless you enable answers by default. A one-card deck has no arrows.
This is for looking things up, **not** a study session or a way to grade yourself.

You can use **Saved Words** for bookmarks and **Difficult Words** for flags and recurring
mistakes. A word belongs to both lists if it meets both conditions. Removing a flag never
removes a bookmark. A personal word lesson is also a deck: its ordered entries are whole
dictionary words, not strings to split into characters. A confirmed flag change, including
[automatic recovery](WORDS.md#flags-history-and-migration), updates the next snapshot.
Flipping, revealing or refreshing a widget supplies no recovery evidence. See the [two lists in Pixel Launcher](checks/marks/README.md#pixel-launcher-and-large-text).

## Add a deck

- **iPhone / iPad:** Open Akarui once. Hold an empty part of the Home Screen, choose
  **Edit → Add Widget**, search for Akarui and add **Card Deck** in either size. Hold the
  widget and edit it. Choose **Deck**, a lesson or collection, and optionally turn on
  **Show answer immediately** or change **Auto-advance**.
- **Mac:** Open the signed app once. Control-click the desktop, choose **Edit Widgets**,
  find Akarui and add the small or medium deck. Control-click the widget and choose its
  edit command to pick the deck. Personal collections need a shared App Group; see below.
- **Android:** Hold the Home Screen, open **Widgets**, find **Akarui → Card deck**, and
  place it. Select a deck and save. Tap the heading to change the deck, initial answer
  visibility or interval. You can also use the launcher's edit action where available.

Choose a deck **separately for each widget**. Different picks can point at the very same
lesson without sharing a bookmark. WidgetKit supplies a configuration rather than an
installation ID: if a system copy duplicates the exact configuration, reselect the deck on
the copy to give it a new bookmark. No selection means setup, never a random card.

## What is on a card?

- **My Lessons** uses the lessons created in Lessons, labelled by script. The widget
  follows the lesson ID through renames and reorders. If the current card disappears it
  tries the next surviving symbol in the old order. A deleted lesson asks for another
  selection. An empty collection stays empty until there is material.
- **Saved Characters**, **Saved Words**, **Difficult Characters** (formerly Difficult Cards),
  **Difficult Words**, **My List**, **Often Confused** and **Recently Learned** come from the same
  learner as the app. A new profile can legitimately have empty lists. A vocabulary card shows
  one whole word, its dictionary reading and meaning, never a same-spelled character's answer.
  [Learning rules](LEARNING.md#looking-at-a-widget-is-not-practice) explain the distinction.
- **Hiragana**, **Katakana**, their separate lesson families, **JLPT N5–N1** and
  **Advanced** use the bundled course. A sound such as きゃ or キャ is one card.
  Kana show the course's romanisation. Kanji show the dictionary meaning and, when
  present, separate **On** (katakana) and **Kun** (hiragana with okurigana) readings.
  Smaller cards favour one of each. The offline build orders the readings once.
  Older character catalogues can fall back to their single pronunciation. Neither a
  missing reading nor a hidden answer gets a placeholder or a spoken hint.

The small arrows are centered vertically on the widget edges, not on the changing
answer. Their hit areas are larger than the chevrons. Reveal the answer by tapping
the middle of the card; its heading and position stay centered.

## Gestures, timing and storage

Apple's [interactive widgets](https://developer.apple.com/documentation/widgetkit/adding-interactivity-to-widgets-and-live-activities)
use App Intent buttons, not arbitrary swipe handlers. The extension handles a tap without
opening the app. WidgetKit controls [timeline updates](https://developer.apple.com/documentation/widgetkit/keeping-a-widget-up-to-date/).
With manual paging there is no periodic timeline. An optional interval requests a refresh;
a late refresh turns one page, not all the pages missed while asleep.

Android gives vertical paging to the launcher's native
[collection widget](https://developer.android.com/develop/ui/views/appwidgets/collections).
Horizontal swipes still belong to the Home Screen. Launchers can restrict gestures.
The launcher, not the provider, owns the visible position after a swipe. A tap on a card
or an arrow sends the visible card to the provider and saves the position. A launcher
restart or refresh before that tap can return to the last saved card. For long lists on
Android 12+, swipe pages are bounded to keep the system transaction small; use the arrows
to reach any card. Optional changes use an inexact, non-waking alarm. Neither platform
uses a running timer or promises a precise refresh time.

There are two inputs: the bundled answer table and an offline
[`widget.snapshot`](../spec/ENGINE-PROTOCOL.md) with changing memberships and answers only for words in personal collections and personal lessons. No review log,
word progress, notes or database copy is sent to the widget. Widget cursors and the
snapshot are device-local. The actual Saved and Difficult marks are in backups and folder sync. Changes are published
after successful saves and on reopening Akarui; time-dependent collections reflect the
last refresh from the app. The system can delay drawing the new view.

## Packaging and verification

See [system screenshots and test notes](checks/widget/README.md) for SpringBoard and Pixel Launcher.

See [Building](BUILDING.md#apple) for bundle IDs and signing. The app and extension must
agree on their [App Group](https://developer.apple.com/documentation/xcode/configuring-app-groups).
An ad-hoc Mac build with no development team deliberately has no shared container and
offers only the built-in sources. It does not try to locate the learner database outside
the sandbox. For a signed build, inspect both products with `codesign -d --entitlements -`
and verify the nested extension with `codesign --verify --deep --strict`. The extension
must contain the compact catalogue, not the engine, reading library or audio packs.

Use a **disposable simulator or launcher profile**, not an existing desktop:

1. Create a kana lesson with three sounds and mark two introduced cards for extra review.
   Add a small widget for the lesson and a second one for Difficult Characters.
2. Terminate the study app. Turn both ways, reveal, hide and wrap. Check the other
   widget stays put and the app stays closed. On Android also swipe vertically, then
   tap the visible page. Verify saved positions after a restart.
3. Rename and reorder the lesson, remove the visible card, reduce it to one card and
   delete it. Clear the marks. Check the empty states and restore the selection.
4. Compare the study records before and after browsing. Check both sizes, dark mode,
   large text, screen-reader labels and reduced animation on target devices.

## Windows and Linux

Neither desktop build installs a widget. Windows 11 supports a **Widgets board** via a
[registered widget provider](https://learn.microsoft.com/en-us/windows/apps/develop/widgets/widget-provider-manifest);
the existing WinUI executable and optional MSIX do not register that provider. It would
not provide a Windows 10 or free-floating desktop widget. GTK/libadwaita has no
cross-desktop widget surface: [Plasma widgets](https://develop.kde.org/docs/plasma/widget/setup/)
and [GNOME Shell extensions](https://gjs.guide/extensions/overview/anatomy.html) are
separate shell-specific packages, not interchangeable GTK views. Akarui does not
substitute an always-on-top window.
