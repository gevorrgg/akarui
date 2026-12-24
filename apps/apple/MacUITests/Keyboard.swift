import Carbon
import XCTest

extension XCUIApplication {
    /// Presses ⌘ and a key by its place on the keyboard, as a person does, whatever the keyboard
    /// layout: typing the letter "w" finds no key on a Russian layout, but ⌘ and that key is ⌘W.
    func pressCommand(withKeyCode keyCode: UInt16) {
        typeKey(Self.character(forKeyCode: keyCode), modifierFlags: .command)
    }

    static func character(forKeyCode keyCode: UInt16) -> String {
        guard
            let source = TISCopyCurrentKeyboardLayoutInputSource()?.takeRetainedValue(),
            let layoutData = TISGetInputSourceProperty(source, kTISPropertyUnicodeKeyLayoutData)
        else {
            return ""
        }

        let data = Unmanaged<CFData>.fromOpaque(layoutData).takeUnretainedValue() as Data
        var deadKeyState: UInt32 = 0
        var length = 0
        var characters = [UniChar](repeating: 0, count: 4)

        data.withUnsafeBytes { bytes in
            guard let layout = bytes.bindMemory(to: UCKeyboardLayout.self).baseAddress else {
                return
            }

            _ = UCKeyTranslate(
                layout, keyCode, UInt16(kUCKeyActionDown), 0, UInt32(LMGetKbdType()),
                OptionBits(kUCKeyTranslateNoDeadKeysBit), &deadKeyState, characters.count, &length, &characters
            )
        }

        return String(utf16CodeUnits: characters, count: length)
    }

    /// Chooses a pane in the sidebar, as in System Settings.
}
