# Card Deck: native Home Screen checks

A disposable iPhone 17e simulator running iOS 27.2 hosted the real extension in
SpringBoard. The test launched a scratch app once, terminated it and verified at
the end of the sequence that it had not reopened. These are **not** SwiftUI previews.
The system editor resized the same N5 instance. Captures below are downsampled
from full Home Screen screenshots; coordinates are points from the accessibility
hierarchy, not pixels measured on those reduced images.

| Size | Before: hidden / revealed | After: hidden / revealed |
| --- | --- | --- |
| Small | [Front](iphone-before-small-hidden.png) · [Answer](iphone-before-small-answer.png) | [Front](iphone-after-small-hidden.png) · [Answer](iphone-after-small-answer.png) |
| Medium | [Front](iphone-before-medium-hidden.png) · [Answer](iphone-before-medium-answer.png) | [Front](iphone-after-medium-hidden.png) · [Answer](iphone-after-medium-answer.png) |

The widget surface spans y = 263…425, excluding the label below it. Its midpoint
is 344. The old 29 pt buttons began at 381 (centre **395.5**, 51.5 pt too low).
The new 44 pt buttons start at 322 (**344**), both hidden and revealed. Their
horizontal centres are 46/164 in the 162 pt widget and 46/344 in the 342 pt
widget. Each is 22 pt from its edge. The first small capture was taken during
a size change (less than one point of horizontal interpolation). Revealing the
answer changed the available glyph height, not the button position.

Three successive forward taps went from 一 to [四](iphone-medium-forward.png)
with the answer hidden. Three back taps returned to 一. Twelve forward taps
in the small widget reached [山](iphone-small-mountain.png), whose answer shows
mountain, On サン and Kun やま. [Accessibility text in dark mode](iphone-small-large-text.png)
retained both reading groups, the same vertical centres and a 74 pt central target.
The medium answer for 一 shows additional dictionary readings. Hidden answers were
absent in the accessibility dump; a screen reader was not used to assess pronunciation.

See [Android verification](Android.md) for real Pixel Launcher sizes, swipe behaviour
and independent word/kanji sources. The Apple run above covers one system instance,
not a fresh App Group provisioning, tinted mode, iPad, macOS desktop, physical hardware,
or visual testing of a singleton or long word on SpringBoard. The Apple model tests
exercise independent instances, wraparound, removal, old data, word and singleton decks.
