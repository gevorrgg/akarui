import SwiftUI

/// Which furigana the reader shows.
enum FuriganaMode: String, CaseIterable, Identifiable {
    case all
    /// Only over kanji the learner has not made strong yet.
    case newKanji
    case none

    var id: String { rawValue }

    var label: String {
        switch self {
        case .all: return "All"
        case .newKanji: return "New Kanji"
        case .none: return "None"
        }
    }
}

/// The reading experience: one text, paragraph by paragraph, with furigana over its words. Clicking a
/// word shows what it is and its kanji, each of which can be added to My list or opened. The reader
/// remembers where the learner was, and Mark as Read records the text as finished.
struct Reader: View {
    @Environment(AppState.self) private var state
    @Environment(ReadingState.self) private var reading
    @Environment(\.akarui) private var akarui
    let uid: String
    let openCharacter: (String) -> Void

    @AppStorage("reading.furigana") private var furiganaMode = FuriganaMode.newKanji.rawValue
    @AppStorage("reading.textSize") private var textSize = 20.0
    @State private var document: ReadingDocument?
    @State private var problem: String?
    @State private var visibleParagraph: Int?
    @State private var hasRestoredPosition = false
    @State private var isShowingSource = false

    var body: some View {
        Group {
            if let document {
                page(document)
            } else if let problem {
                ContentUnavailableView("This Text Cannot Be Opened", systemImage: "doc.questionmark", description: Text(problem))
            } else {
                ProgressView().frame(maxWidth: .infinity, maxHeight: .infinity)
            }
        }
        .background(akarui.colors.page)
        .softWindowTop()
        .navigationTitle(document?.summary.title ?? "")
        .toolbar { toolbar }
        #if os(iOS)
        // The text has the whole screen, as in Books.
        .toolbar(.hidden, for: .tabBar)
        #endif
        .task(id: uid) { await load() }
    }

    @ToolbarContentBuilder
    private var toolbar: some ToolbarContent {
        #if os(macOS)
        ToolbarItem(placement: .primaryAction) {
            furiganaPicker
                .pickerStyle(.segmented)
                .help("Furigana over every word, only over kanji you have not learned, or none")
        }

        ToolbarItem(placement: .primaryAction) {
            textSizeButtons
                .help("Text size")
        }
        #else
        // As in Books: the look of the text in one menu.
        ToolbarItem(placement: .primaryAction) {
            Menu {
                textSizeButtons
                    .controlGroupStyle(.compactMenu)
                furiganaPicker
                    .pickerStyle(.inline)
            } label: {
                Label("Text Options", systemImage: "textformat.size")
            }
            .menuActionDismissBehavior(.disabled)
        }
        #endif

        ToolbarItem(placement: .primaryAction) {
            Button { Task { await toggleFinished() } } label: {
                if isFinished {
                    Label("Read", systemImage: "checkmark.circle.fill")
                } else {
                    Label("Mark as Read", systemImage: "checkmark.circle")
                }
            }
            .help(isFinished ? "You finished this text. Click to mark it unread." : "Record this text as read")
            .disabled(document == nil)
        }
    }

    private var furiganaPicker: some View {
        Picker("Furigana", selection: $furiganaMode) {
            ForEach(FuriganaMode.allCases) { mode in Text(mode.label).tag(mode.rawValue) }
        }
    }

    private var textSizeButtons: some View {
        ControlGroup {
            Button { textSize = max(14, textSize - 2) } label: { Label("Smaller Text", systemImage: "textformat.size.smaller") }
                .keyboardShortcut("-", modifiers: .command)
            Button { textSize = min(36, textSize + 2) } label: { Label("Larger Text", systemImage: "textformat.size.larger") }
                .keyboardShortcut("+", modifiers: .command)
        }
    }

    private var isFinished: Bool { reading.entry(uid)?.finishedAt != nil }

    private var mode: FuriganaMode { FuriganaMode(rawValue: furiganaMode) ?? .newKanji }

    private func page(_ document: ReadingDocument) -> some View {
        ScrollViewReader { proxy in
            ScrollView {
                LazyVStack(alignment: .leading, spacing: textSize * 0.7) {
                    header(document)
                        .padding(.bottom, 12)

                    ForEach(document.paragraphs) { paragraph in
                        ReaderParagraph(paragraph: paragraph, size: textSize, mode: mode, profile: reading.profile, openCharacter: openCharacter)
                            .id(paragraph.id)
                    }

                    footer(document)
                        .padding(.top, 32)
                }
                .scrollTargetLayout()
                .frame(maxWidth: 760, alignment: .leading)
                .padding(.horizontal, 32)
                .padding(.vertical, 24)
                .frame(maxWidth: .infinity)
            }
            .scrollPosition(id: $visibleParagraph, anchor: .top)
            .toolbarHaze()
            .onAppear { restorePosition(proxy) }
            .onChange(of: visibleParagraph) { _, paragraph in
                guard let paragraph, hasRestoredPosition else { return }
                Task { await reading.recordPosition(uid, paragraph: paragraph) }
            }
        }
    }

    private func header(_ document: ReadingDocument) -> some View {
        let summary = document.summary

        return VStack(alignment: .leading, spacing: 8) {
            Text(summary.title)
                .font(akarui.characterFont(size: textSize * 1.6))
                .foregroundStyle(akarui.colors.ink)
                .textSelection(.enabled)

            if let subtitle = summary.subtitle {
                Text(subtitle).font(akarui.characterFont(size: textSize)).foregroundStyle(.secondary)
            }

            HStack(spacing: 10) {
                LevelBadge(level: summary.level)
                Text(([summary.author, summary.titleEnglish, "\(summary.readingMinutes) min", "\(summary.characters.formatted()) characters"] as [String?]).compactMap { $0 }.joined(separator: " · "))
                    .foregroundStyle(.secondary)
            }

            if !document.categories.isEmpty {
                Text(document.categories.compactMap(reading.categoryName).joined(separator: " · "))
                    .font(.callout)
                    .foregroundStyle(.secondary)
            }
        }
    }

    private func footer(_ document: ReadingDocument) -> some View {
        let provenance = document.provenance

        return VStack(alignment: .leading, spacing: 12) {
            HairlineDivider()

            Button {
                Task { await toggleFinished() }
            } label: {
                Label(isFinished ? "Read" : "Mark as Read", systemImage: isFinished ? "checkmark.circle.fill" : "checkmark.circle")
            }
            .prominentAction()
            .controlSize(.large)

            if let translation = document.translation {
                Text("Translation").font(.headline)
                Text(translation).textSelection(.enabled)
            }

            VStack(alignment: .leading, spacing: 4) {
                Text("Source").font(.headline)
                Text(provenance.attribution).textSelection(.enabled)
                Text(provenance.licence).foregroundStyle(.secondary).textSelection(.enabled)

                if let url = URL(string: provenance.textUrl), url.scheme?.hasPrefix("http") == true {
                    Link(provenance.sourceName, destination: url)
                }

                Text(provenance.difficultyNote).foregroundStyle(.secondary)
            }
            .font(.callout)

            DisclosureGroup("Edition and Processing", isExpanded: $isShowingSource) {
                VStack(alignment: .leading, spacing: 6) {
                    ForEach(provenance.publication.sorted(by: { $0.key < $1.key }), id: \.key) { key, value in
                        if key != "colophon" {
                            Text("\(key): \(value)").font(.caption)
                        }
                    }

                    if let colophon = provenance.publication["colophon"] {
                        Text(colophon).font(.caption).textSelection(.enabled)
                    }

                    ForEach(provenance.processingNotes, id: \.self) { note in
                        Text(note).font(.caption).foregroundStyle(.secondary)
                    }

                    Text("Furigana: the source's own readings where it gives them; elsewhere readings from the IPADIC dictionary, checked against JMdict. Personal names and uncertain number readings are left without furigana.")
                        .font(.caption)
                        .foregroundStyle(.secondary)
                }
                .padding(.top, 6)
                .frame(maxWidth: .infinity, alignment: .leading)
            }
            .font(.callout)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }

    private func load() async {
        await reading.open()

        guard let library = reading.library else {
            problem = reading.problem
            return
        }

        do {
            let opened = try await library.document(uid: uid)
            document = opened
            await reading.recordOpening(opened.summary)
        } catch {
            problem = error.localizedDescription
        }
    }

    /// Back where the learner last was, if they had read on.
    private func restorePosition(_ proxy: ScrollViewProxy) {
        let paragraph = reading.entry(uid)?.paragraph ?? 0

        if paragraph > 0 {
            proxy.scrollTo(paragraph, anchor: .top)
        }

        hasRestoredPosition = true
    }

    private func toggleFinished() async {
        await reading.setFinished(uid, !isFinished)
    }
}

/// One paragraph: its words side by side, wrapping like text, each with the furigana the mode allows.
private struct ReaderParagraph: View {
    @Environment(\.akarui) private var akarui
    let paragraph: ReadingParagraph
    let size: CGFloat
    let mode: FuriganaMode
    let profile: ReaderProfile
    let openCharacter: (String) -> Void

    var body: some View {
        if paragraph.isBlank {
            Color.clear.frame(height: size * 0.4)
        } else {
            let readings = paragraph.pieces.map(shownReadings)

            WrappingRow(spacing: 0, lineSpacing: size * 0.25, isLeading: true) {
                ForEach(Self.unbreakableGroups(paragraph.pieces), id: \.first) { group in
                    // Pieces that may not be parted at a line end stay on one line together.
                    HStack(alignment: .bottom, spacing: 0) {
                        ForEach(group, id: \.self) { index in
                            ReaderPiece(
                                piece: paragraph.pieces[index],
                                size: paragraph.isHeading ? size * 1.25 : size,
                                readings: readings[index],
                                hasRubyBefore: index > 0 && Self.endsWithRuby(paragraph.pieces[index - 1], readings[index - 1]),
                                hasRubyAfter: index + 1 < paragraph.pieces.count && Self.startsWithRuby(readings[index + 1]),
                                openCharacter: openCharacter
                            )
                        }
                    }
                }
            }
            .padding(.top, paragraph.isHeading ? size * 0.8 : 0)
        }
    }

    /// Japanese line breaking (kinsoku): closing punctuation and brackets never begin a line, and
    /// opening brackets never end one, so each is kept with the piece it belongs to. The groups hold
    /// the indexes of their pieces.
    static func unbreakableGroups(_ pieces: [ReadingPiece]) -> [[Int]] {
        var groups: [[Int]] = []
        var joinsNext = false

        for (index, piece) in pieces.enumerated() {
            let first = piece.text.first.map(String.init) ?? ""
            if let last = groups.indices.last, joinsNext || notAtLineStart.contains(first) {
                groups[last].append(index)
            } else {
                groups.append([index])
            }
            joinsNext = piece.text.last.map { notAtLineEnd.contains(String($0)) } ?? false
        }

        return groups
    }

    private static let notAtLineStart: Set<String> = Set("、。，．,.・：；？！?!ー〜」』）］｝〕〉》】ゝゞヽヾぁぃぅぇぉっゃゅょゎァィゥェォッャュョヮ…‥".map(String.init))
    private static let notAtLineEnd: Set<String> = Set("「『（［｛〔〈《【".map(String.init))

    private static func startsWithRuby(_ readings: [(offset: Int, length: Int, reading: String)]) -> Bool {
        readings.contains { $0.offset == 0 }
    }

    private static func endsWithRuby(_ piece: ReadingPiece, _ readings: [(offset: Int, length: Int, reading: String)]) -> Bool {
        let length = piece.text.utf16.count
        return readings.contains { $0.offset + $0.length == length }
    }

    private func shownReadings(_ piece: ReadingPiece) -> [(offset: Int, length: Int, reading: String)] {
        switch mode {
        case .none:
            return []
        case .all:
            return piece.ruby.map { ($0.offset, $0.length, $0.reading) }
        case .newKanji:
            let units = Array(piece.text.utf16)
            return piece.ruby.filter { ruby in
                let end = min(units.count, ruby.offset + ruby.length)
                guard ruby.offset < end else { return false }
                let base = String(decoding: units[ruby.offset..<end], as: UTF16.self)
                return base.unicodeScalars.contains { ReaderProfile.isKanji($0) && !profile.isStrong(String($0)) }
            }.map { ($0.offset, $0.length, $0.reading) }
        }
    }
}

/// A word with its furigana. Words with kanji, or known to the dictionary, open a popover when clicked.
private struct ReaderPiece: View {
    @Environment(\.akarui) private var akarui
    let piece: ReadingPiece
    let size: CGFloat
    let readings: [(offset: Int, length: Int, reading: String)]
    /// Whether the text just before or after this piece has furigana, which this piece's furigana
    /// then may not run over.
    let hasRubyBefore: Bool
    let hasRubyAfter: Bool
    let openCharacter: (String) -> Void
    @State private var isShowingDetails = false
    @State private var isHovered = false

    var body: some View {
        if isInteractive {
            Button { isShowingDetails = true } label: { segments }
                .buttonStyle(.plain)
                .background(RoundedRectangle(cornerRadius: 4).fill(isHovered || isShowingDetails ? akarui.colors.accentSoft : .clear))
                .onHover { isHovered = $0 }
                .popover(isPresented: $isShowingDetails, arrowEdge: .bottom) {
                    WordDetails(piece: piece, openCharacter: { symbol in
                        isShowingDetails = false
                        openCharacter(symbol)
                    })
                    // On iPhone the popover becomes a sheet: half the screen, which can be pulled up.
                    .presentationDetents([.medium, .large])
                    .presentationDragIndicator(.visible)
                }
                .accessibilityLabel(accessibilityText)
                .accessibilityHint("Shows the word and its kanji")
        } else {
            segments
        }
    }

    private var isInteractive: Bool { piece.vocabularyId != nil || !piece.kanji.isEmpty }

    private var accessibilityText: String {
        readings.isEmpty ? piece.text : "\(piece.text), \(readings.map(\.reading).joined())"
    }

    /// The word cut where its furigana start and end, each part with its reading above it.
    private var segments: some View {
        let units = Array(piece.text.utf16)
        var parts: [(text: String, reading: String?)] = []
        var position = 0

        for ruby in readings.sorted(by: { $0.offset < $1.offset }) where ruby.offset >= position && ruby.offset + ruby.length <= units.count {
            if ruby.offset > position {
                parts.append((String(decoding: units[position..<ruby.offset], as: UTF16.self), nil))
            }

            parts.append((String(decoding: units[ruby.offset..<(ruby.offset + ruby.length)], as: UTF16.self), ruby.reading))
            position = ruby.offset + ruby.length
        }

        if position < units.count {
            parts.append((String(decoding: units[position...], as: UTF16.self), nil))
        }

        let rubySize = size * 0.48

        return HStack(alignment: .bottom, spacing: 0) {
            ForEach(Array(parts.enumerated()), id: \.offset) { index, part in
                let room = RubyRoom(
                    before: index == 0 ? !hasRubyBefore : parts[index - 1].reading == nil,
                    after: index == parts.count - 1 ? !hasRubyAfter : parts[index + 1].reading == nil,
                    size: size
                )
                let layout = rubyLayout(base: part.text, reading: part.reading, rubySize: rubySize, room: room)

                VStack(spacing: 0) {
                    Text(part.reading ?? " ")
                        .font(akarui.characterFont(size: rubySize))
                        .foregroundStyle(akarui.colors.muted)
                        .lineLimit(1)
                        .fixedSize()
                        .offset(x: layout?.shift ?? 0)
                        .frame(width: layout?.width)
                    Text(part.text)
                        .font(akarui.characterFont(size: size))
                        .foregroundStyle(akarui.colors.ink)
                        .fixedSize()
                }
            }
        }
    }

    /// How far furigana may run over the text beside them: a quarter of a character on each side
    /// where that text has no furigana of its own, as Japanese typesetting lets ruby run over kana.
    private struct RubyRoom {
        let before: CGFloat
        let after: CGFloat

        init(before: Bool, after: Bool, size: CGFloat) {
            self.before = before ? size * 0.25 : 0
            self.after = after ? size * 0.25 : 0
        }
    }

    /// The width a part takes, and how far its furigana move sideways: the part keeps its own width,
    /// widened for a long reading only beyond the room the furigana may run over, so that furigana do
    /// not open gaps between words nor cover each other. Nil leaves the width to the text. Japanese
    /// characters are full-width, so widths are counted in characters.
    private func rubyLayout(base: String, reading: String?, rubySize: CGFloat, room: RubyRoom) -> (width: CGFloat, shift: CGFloat)? {
        guard let reading else { return nil }
        let baseWidth = CGFloat(base.count) * size
        let readingWidth = CGFloat(reading.count) * rubySize
        let width = max(baseWidth, readingWidth - room.before - room.after)

        // Centred, the furigana would stick out by half the overflow on each side; give each side its
        // share of the room instead.
        let overflow = max(0, readingWidth - width)
        guard overflow > 0, room.before + room.after > 0 else { return (width, 0) }
        let overBefore = overflow * room.before / (room.before + room.after)
        return (width, overflow / 2 - overBefore)
    }
}

/// What a clicked word is: its dictionary form, reading, part of speech and meaning, and each of its
/// kanji with its meaning, how well the learner knows it, and Add to My List.
private struct WordDetails: View {
    @Environment(AppState.self) private var state
    @Environment(ReadingState.self) private var reading
    @Environment(\.akarui) private var akarui
    let piece: ReadingPiece
    let openCharacter: (String) -> Void
    @State private var word: ReadingVocabulary?
    @State private var kanji: [String: CharacterDetail] = [:]
    @State private var notTaught: Set<String> = []

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack(alignment: .firstTextBaseline, spacing: 10) {
                Text(word?.lemma ?? piece.text)
                    .font(akarui.characterFont(size: 28))
                    .foregroundStyle(akarui.colors.ink)
                    .textSelection(.enabled)

                if let reading = word?.reading, reading != word?.lemma {
                    Text(reading).font(akarui.characterFont(size: 16)).foregroundStyle(.secondary)
                }

                Spacer()

                if state.speech.isAvailable {
                    Button { state.speak(piece.text) } label: { Image(systemName: "speaker.wave.2") }
                        .buttonStyle(.borderless)
                        .help("Say it")
                        .accessibilityLabel("Say \(piece.text)")
                }
            }

            if let word {
                VStack(alignment: .leading, spacing: 3) {
                    Text(Self.partOfSpeechName(word.partOfSpeech) + (word.lemma != piece.text ? " · written here as \(piece.text)" : ""))
                        .font(.callout)
                        .foregroundStyle(.secondary)

                    if let gloss = word.gloss {
                        Text(gloss).foregroundStyle(akarui.colors.ink)
                    }

                    if word.isAkaruiWord {
                        Label("One of AKARUI's study words", systemImage: "graduationcap")
                            .font(.callout)
                            .foregroundStyle(.secondary)
                    }
                }
            }

            ForEach(piece.kanji, id: \.self) { symbol in
                kanjiRow(symbol)
            }

            let studyable = piece.kanji.filter { kanji[$0] != nil }

            if studyable.count > 1 {
                Button {
                    Task { await addAll(studyable) }
                } label: {
                    Label("Add All to My List", systemImage: "plus.circle")
                }
                .disabled(studyable.allSatisfy { kanji[$0]?.isListed == true })
            }
        }
        #if os(macOS)
        .padding(16)
        .frame(width: 360, alignment: .leading)
        #else
        // A popover on iPad and the open iPhone Duo; a sheet as wide as the screen on iPhone.
        .padding(20)
        .frame(minWidth: 320, maxWidth: .infinity, maxHeight: .infinity, alignment: .topLeading)
        #endif
        .task { await load() }
    }

    @ViewBuilder
    private func kanjiRow(_ symbol: String) -> some View {
        HStack(alignment: .center, spacing: 12) {
            Text(symbol)
                .font(akarui.characterFont(size: 30))
                .foregroundStyle(akarui.colors.ink)
                .frame(width: 40)

            VStack(alignment: .leading, spacing: 2) {
                if let detail = kanji[symbol] {
                    Text(detail.card.meaning).foregroundStyle(akarui.colors.ink).lineLimit(2)
                    Text(detail.card.readings.map { $0.stem + $0.okurigana }.joined(separator: "、")).font(.callout).foregroundStyle(.secondary).lineLimit(1)
                    Text(knowledge(symbol)).font(.caption).foregroundStyle(.secondary)
                } else if notTaught.contains(symbol) {
                    Text("Not among AKARUI's kanji").foregroundStyle(.secondary)
                } else {
                    ProgressView().controlSize(.small)
                }
            }
            .frame(maxWidth: .infinity, alignment: .leading)

            if let detail = kanji[symbol] {
                Button {
                    Task { await toggleList(symbol) }
                } label: {
                    Image(systemName: detail.isListed ? "checkmark.circle.fill" : "plus.circle")
                }
                .buttonStyle(.borderless)
                .help(detail.isListed ? "In My list. Click to take it out." : "Add to My list, the kanji you collect to study")
                .accessibilityLabel(detail.isListed ? "Remove \(symbol) from My list" : "Add \(symbol) to My list")

                Button { openCharacter(symbol) } label: { Image(systemName: "arrow.right.circle") }
                    .buttonStyle(.borderless)
                    .help("Open \(symbol)")
                    .accessibilityLabel("Open \(symbol)")
            }
        }
    }

    private func knowledge(_ symbol: String) -> String {
        guard let strength = reading.profile.strengths[symbol] else {
            return "New to you"
        }

        return reading.profile.isStrong(symbol) ? "Learned" : "Learning · \(Int(strength * 100))%"
    }

    private func load() async {
        if let id = piece.vocabularyId, let library = reading.library {
            word = try? await library.vocabulary(id: id)
        }

        for symbol in piece.kanji {
            let isTaught = (try? await reading.library?.isAkaruiKanji(symbol)) ?? false

            guard isTaught else {
                notTaught.insert(symbol)
                continue
            }

            if let detail = try? await state.engine.send("character", ["symbol": .string(symbol)], as: CharacterDetail.self) {
                kanji[symbol] = detail
            } else {
                notTaught.insert(symbol)
            }
        }
    }

    /// My list is the existing study list: the same engine command as the character page uses.
    private func toggleList(_ symbol: String) async {
        let changed = await state.attempt("Changing My list") {
            try await state.engine.send("character.toggle-list", ["symbol": .string(symbol)], as: CharacterDetail.self)
        }

        if let changed {
            kanji[symbol] = changed
            state.sessionTypesChanged()
        }
    }

    private func addAll(_ symbols: [String]) async {
        for symbol in symbols where kanji[symbol]?.isListed == false {
            await toggleList(symbol)
        }
    }

    static func partOfSpeechName(_ name: String) -> String {
        switch name {
        case "名詞": return "Noun"
        case "動詞": return "Verb"
        case "形容詞": return "Adjective"
        case "副詞": return "Adverb"
        case "助詞": return "Particle"
        case "助動詞": return "Auxiliary"
        case "連体詞": return "Pre-noun adjectival"
        case "接続詞": return "Conjunction"
        case "感動詞": return "Interjection"
        case "接頭詞": return "Prefix"
        case "フィラー": return "Filler"
        default: return name
        }
    }
}
