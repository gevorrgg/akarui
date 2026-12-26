#if os(macOS)
import SwiftUI

/// AppKit owns first responder status inside a window toolbar. Focus the actual
/// editor once it joins the window, not a SwiftUI view from the previous layout.
struct ToolbarSearchEditor: NSViewRepresentable {
    @Binding var text: String
    let prompt: String
    let placeholder: String
    let isOpen: Bool
    let focusRequest: Int
    let cancel: () -> Void

    func makeNSView(context: Context) -> Editor {
        let editor = Editor()
        editor.isBordered = false
        editor.drawsBackground = false
        editor.focusRingType = .none
        editor.usesSingleLineMode = true
        editor.cell?.isScrollable = true
        editor.font = .preferredFont(forTextStyle: .body)
        editor.setContentCompressionResistancePriority(.defaultLow, for: .horizontal)
        editor.delegate = editor
        return editor
    }

    func updateNSView(_ editor: Editor, context: Context) {
        editor.onChange = { text = $0 }
        editor.cancel = cancel
        editor.setAccessibilityLabel(prompt)
        editor.placeholderString = placeholder
        // Do not replace the field editor's text or selection on each resize or IME update.
        if editor.stringValue != text { editor.stringValue = text }
        editor.updateFocus(isOpen: isOpen, request: focusRequest)
    }

    /// Width comes from the header, never from the query or the placeholder.
    final class Editor: NSTextField, NSTextFieldDelegate {
        var onChange: ((String) -> Void)?
        var cancel: (() -> Void)?
        private var lastRequest: Int?

        override var intrinsicContentSize: NSSize {
            NSSize(width: NSView.noIntrinsicMetric, height: super.intrinsicContentSize.height)
        }

        func updateFocus(isOpen: Bool, request: Int) {
            isEnabled = isOpen
            guard isOpen else {
                lastRequest = nil
                if currentEditor() != nil { window?.makeFirstResponder(nil) }
                return
            }
            guard lastRequest != request else { return }
            lastRequest = request
            focusWhenAttached()
        }

        override func viewDidMoveToWindow() {
            super.viewDidMoveToWindow()
            if window != nil { focusWhenAttached() }
        }

        private func focusWhenAttached() {
            DispatchQueue.main.async { [weak self] in
                guard let self, self.isEnabled, self.currentEditor() == nil else { return }
                guard self.window?.makeFirstResponder(self) == true else { return }
                // A replacement editor on the second line selects the entire query
                // by default. The next keystroke should extend it, not replace it.
                let end = self.stringValue.utf16.count
                self.currentEditor()?.selectedRange = NSRange(location: end, length: 0)
            }
        }

        func controlTextDidChange(_ notification: Notification) {
            onChange?(stringValue)
        }

        func control(_ control: NSControl, textView: NSTextView, doCommandBy commandSelector: Selector) -> Bool {
            guard commandSelector == #selector(NSResponder.cancelOperation(_:)) else { return false }
            cancel?()
            return true
        }
    }
}
#endif
