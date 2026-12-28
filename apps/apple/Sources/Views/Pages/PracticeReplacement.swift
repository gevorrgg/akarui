import SwiftUI

/// A tile is itself the menu anchor. No secondary destination, toolbar or edit transaction.
struct PracticeReplacement: View {
    let pin: PracticePin
    let choices: [PracticePin]
    let highlighted: Bool
    let choose: @MainActor @Sendable (PracticePin) -> Void

    @State private var dropdown = PracticeDropdown()

    var body: some View {
        // Opening on touch-down (SwiftUI Menu) competes with the drag recognizer.
        // Only a committed tap or keyboard activation should start menu tracking.
        Button {
            dropdown.show(choices: choices, selected: pin, choose: choose)
        } label: {
            PracticeTile(pin: pin, editable: true, highlighted: highlighted)
        }
        .background(MenuAnchor(dropdown: dropdown).allowsHitTesting(false).accessibilityHidden(true))
    }
}

#if os(macOS)
/// AppKit positions the native menu within the screen's visible frame and handles
/// tracking, type-ahead, scrolling, Escape and VoiceOver. No window inspection.
@MainActor
private final class PracticeDropdown: NSObject {
    weak var anchor: NSView?
    private var selection: PracticePin?

    func show(choices: [PracticePin], selected: PracticePin, choose: (PracticePin) -> Void) {
        guard let anchor, anchor.window != nil else { return }
        let menu = NSMenu(title: "Exercise")
        menu.minimumWidth = anchor.bounds.width
        for choice in choices {
            let entry = NSMenuItem(title: choice.name, action: #selector(selectExercise(_:)), keyEquivalent: "")
            entry.target = self
            entry.representedObject = choice
            entry.state = choice.id == selected.id ? .on : .off
            menu.addItem(entry)
        }
        selection = nil
        let bottom = anchor.isFlipped ? anchor.bounds.maxY : anchor.bounds.minY
        menu.popUp(positioning: nil, at: NSPoint(x: anchor.bounds.minX, y: bottom), in: anchor)
        if let selection { choose(selection) }
    }

    @objc private func selectExercise(_ entry: NSMenuItem) {
        selection = entry.representedObject as? PracticePin
    }
}

private struct MenuAnchor: NSViewRepresentable {
    let dropdown: PracticeDropdown

    func makeNSView(context: Context) -> NSView {
        let anchor = NSView()
        dropdown.anchor = anchor
        return anchor
    }

    func updateNSView(_ anchor: NSView, context: Context) {
        dropdown.anchor = anchor
    }
}
#else
/// UIKit presents the checkmarked menu relative to the tile, including on iPad.
/// The outer button owns VoiceOver activation and the draggable surface.
@MainActor
private final class PracticeDropdown {
    weak var anchor: UIButton?

    func show(choices: [PracticePin], selected: PracticePin,
              choose: @escaping @MainActor @Sendable (PracticePin) -> Void) {
        guard let anchor, anchor.window != nil else { return }
        let actions = choices.map { choice in
            UIAction(title: choice.name, state: choice.id == selected.id ? .on : .off) { _ in
                choose(choice)
            }
        }
        anchor.menu = UIMenu(options: .singleSelection, children: actions)
        anchor.performPrimaryAction()
    }
}

private struct MenuAnchor: UIViewRepresentable {
    let dropdown: PracticeDropdown

    func makeUIView(context: Context) -> UIButton {
        let button = UIButton(type: .custom)
        button.showsMenuAsPrimaryAction = true
        button.preferredMenuElementOrder = .fixed
        button.isAccessibilityElement = false
        dropdown.anchor = button
        return button
    }

    func updateUIView(_ button: UIButton, context: Context) {
        dropdown.anchor = button
    }
}
#endif
