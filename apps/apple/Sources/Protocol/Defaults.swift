import Foundation

/// A value to use when the engine leaves a field out, so the models read like the engine's types
/// instead of being optional everywhere.
protocol DefaultValue {
    associatedtype Value: Codable & Hashable & Sendable
    static var defaultValue: Value { get }
}

@propertyWrapper
struct Default<Source: DefaultValue>: Codable, Hashable, Sendable {
    var wrappedValue: Source.Value

    init(wrappedValue: Source.Value = Source.defaultValue) {
        self.wrappedValue = wrappedValue
    }

    init(from decoder: Decoder) throws {
        let container = try decoder.singleValueContainer()
        let isMissing = container.decodeNil()

        if isMissing {
            wrappedValue = Source.defaultValue
        } else {
            wrappedValue = try container.decode(Source.Value.self)
        }
    }

    func encode(to encoder: Encoder) throws {
        var container = encoder.singleValueContainer()
        try container.encode(wrappedValue)
    }
}

extension KeyedDecodingContainer {
    /// A field that is absent decodes as its default rather than failing.
    func decode<Source>(_ type: Default<Source>.Type, forKey key: Key) throws -> Default<Source> {
        let presentValue = try decodeIfPresent(type, forKey: key)
        return presentValue ?? Default()
    }
}

enum Defaults {
    enum False: DefaultValue { static var defaultValue: Bool { false } }
    enum True: DefaultValue { static var defaultValue: Bool { true } }
    enum EmptyText: DefaultValue { static var defaultValue: String { "" } }
    enum Zero: DefaultValue { static var defaultValue: Int { 0 } }
    enum ZeroNumber: DefaultValue { static var defaultValue: Double { 0 } }
    enum TextStyle: DefaultValue { static var defaultValue: String { "text" } }
    enum ListLayout: DefaultValue { static var defaultValue: String { "list" } }

    enum EmptyList<Element: Codable & Hashable & Sendable>: DefaultValue {
        static var defaultValue: [Element] { [] }
    }

    enum EmptyMap<Element: Codable & Hashable & Sendable>: DefaultValue {
        static var defaultValue: [String: Element] { [:] }
    }
}

typealias DefaultFalse = Default<Defaults.False>
typealias DefaultTrue = Default<Defaults.True>
typealias DefaultText = Default<Defaults.EmptyText>
typealias DefaultZero = Default<Defaults.Zero>
typealias DefaultZeroNumber = Default<Defaults.ZeroNumber>
typealias DefaultList<Element: Codable & Hashable & Sendable> = Default<Defaults.EmptyList<Element>>
typealias DefaultMap<Element: Codable & Hashable & Sendable> = Default<Defaults.EmptyMap<Element>>
