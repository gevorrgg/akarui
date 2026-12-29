# Akarui — engineering rules

## CRITICAL — Git authorship and release attribution

**Never credit Codex as an author, co-author, committer or tagger.**
Use the user's existing Git identity for new commits and tags. Never add a
`Co-authored-by` trailer for Codex or credit it in commit messages, tag annotations,
release notes or other attribution metadata. Verify the identity and message
before pushing or publishing.

## Project overview

Akarui teaches kanji, hiragana and katakana. One learning engine, written in TypeScript (`engine/`), runs
inside every native app: SwiftUI for iPhone, iPad and Mac (`apps/apple`), Jetpack Compose for Android
(`apps/android`), GTK for Linux and WinUI for Windows (`apps/dotnet`). How the pieces fit is in
`docs/ARCHITECTURE.md`; how to build each app is in `docs/BUILDING.md`.

## PEEK MODAL

**A PEEK MODAL OPENS ON LONG PRESS AND CLOSES IMMEDIATELY ON RELEASE.**

## Where logic belongs
- Learning logic (scheduling, exercises, judging, statistics, settings rules) lives once, in the engine.
  The apps only show what the engine returns and save the changes it reports.
- A rule that would otherwise be written in Swift, Kotlin and C# alike belongs in the engine.
- Each app follows its own platform's conventions and the shared design tokens (`spec/design-tokens.json`).
- Linux and Windows views are parallel files (GTK and WinUI). Keep their names and structure the same,
  so a change in one is easy to find in the other.

## Code readability rules
Readability for future maintainers is the top priority. Code should be understandable even to a reader
who does not know the programming language: the names and the structure should tell the story.

1. **Names** — descriptive and intention-revealing; no cryptic abbreviations or generic names
   (`data`, `info`, `item`, `tmp`, `x`, `handle`, `do`, `put`, `keep`). Prefer a longer explicit name
   over a short one that needs interpretation: `WindowShadowCache`, not `Rim`.
2. **Meaningful abstractions** — high-level functions read as a workflow of well-named steps;
   group hard-to-read low-level operations into a helper named after their intent.
3. **Named interface pieces** — a screen is assembled from named parts (`Sidebar`, `BackButton`,
   `GlassPanel`, `LessonCard`), not one long chain of layout code. Each part lives in its own type
   when it has a purpose of its own or is used more than once.
4. **Consistent abstraction levels** — don't mix layout, engine requests, storage, formatting and
   platform calls in one function. Extract complex conditions into named functions or properties.
   But don't add wrappers or layers for trivial operations: every abstraction must make code easier to read.
5. **Hide complexity behind clear interfaces** — engine communication, database access, speech,
   sync files, pixel work and platform workarounds.
6. **Documentation comments** in each language's own format, so the editor shows them:
   `///` with `- Parameter:` / `- Returns:` in Swift, KDoc in Kotlin, XML `<summary>` in C#,
   JSDoc in TypeScript. Write them for types, public interfaces, important functions, business rules,
   non-obvious algorithms and platform workarounds. Explain intent, assumptions and non-obvious
   behavior; never restate the obvious.
7. **Readability over cleverness** — no clever one-liners, early returns over deep nesting,
   explicit error paths, small focused functions, visible dependencies and side effects.
8. **One topic per file** — a file over roughly 400 lines usually holds several topics; split it.

Comments and documentation are written in English.

## Checking a change
- Small change: build the affected app and run one targeted check, no full test runs.
- Large change (refactoring, engine changes): run every check below.

      npm run typecheck && npm test
      (cd apps/dotnet && dotnet test --project Akarui.Shared.Tests)
      dotnet build apps/dotnet/Akarui.Linux
      dotnet build apps/dotnet/Akarui.Windows      (compiles only; cannot run on a Mac)
      cd apps/android && ./gradlew testDebugUnitTest assembleDebug
      cd apps/apple && xcodegen && xcodebuild … (macOS and iOS)

- After adding or removing a Swift file, run `xcodegen` again: the Xcode project is generated.
