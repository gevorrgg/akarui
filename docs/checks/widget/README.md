# Card Deck — system checks

These are captures of disposable Home Screens using synthetic learner profiles. They are not
SwiftUI previews or drawings of widgets. The original desktop and progress files are not used.

## iPhone 17e simulator · iOS 27.2 · SpringBoard

| WidgetKit source picker | Auto-advance and initial answer | Small and medium widgets |
| --- | --- | --- |
| ![User lessons and engine collections](ios-picker.png) | ![Difficult Cards configured](ios-configured.png) | ![Two revealed cards](ios-both-visible.png) |

| Dark, accessibility text size | Same lesson, independent positions | Empty and deleted |
| --- | --- | --- |
| ![Large text after quick changes](ios-both-fast.png) | ![Card four and card two](ios-same-source.png) | ![An empty list and a removed lesson](ios-empty-deleted.png) |

Installed the extension via its containing app, added widgets from the app icon and system
gallery, and used the system editor. The app was terminated for taps. The small widget
retained きゅ on a rename and reorder from Morning (2/3) to Sounds (2/4). For these edits,
the same simulated learner's engine-generated records were loaded into the isolated app's
SQLite store between launches, **not** into the widget archive. The app published the changes.
A second pick of Sounds showed 4/4 without moving the first instance. The SQLite dump was
unchanged across navigation, reconfiguration and reveal. The 30-minute timeline request
was verified; delivery timing is not guaranteed.

Two issues only appeared on the Home Screen. A geometry-based button label exposed the
right accessibility frame but opened the app on a tap. A medium widget could display the
previous face even when the new value had reached accessibility. After replacing that
label and updating the page as one visual unit, both directions, wrapping, repeated taps,
answer visibility, light/dark changes and separate bookmarks were checked again.

## Android 17 · API 37 · Pixel Launcher

| Choose a real lesson | App closed | Vertical swipe | Tap the new face |
| --- | --- | --- | --- |
| ![Choose Morning](android-custom-choice.png) | ![First card, kya](android-custom-first.png) | ![Second card, kyu](android-custom-swipe.png) | ![Reading revealed](android-answer.png) |

| After removing the current card and renaming the lesson | Independent Difficult Cards widget | Compact and regular, dark |
| --- | --- | --- |
| ![Practice now starts on the surviving kyu](android-custom-adjusted.png) | ![One card per widget](android-both.png) | ![Two sizes in dark mode](android-dark.png) |

The launcher stayed in front for page turns and reveal, including a cold provider process.
Swiping both ways, the arrows, rapid taps and wraparound were exercised. Saving the edited
lesson in the app refreshed the first widget. The second widget had its own position, answers
visible by default and a one-hour alarm. The schedule was inspected, not timed for an hour.
