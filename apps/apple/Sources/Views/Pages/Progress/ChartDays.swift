import Foundation

/// A calendar day as the engine names it, "2026-12-23", in the learner's time zone.
enum DayKey {
    static func make(_ date: Date) -> String {
        let parts = Calendar.current.dateComponents([.year, .month, .day], from: date)
        return String(format: "%04d-%02d-%02d", parts.year ?? 0, parts.month ?? 0, parts.day ?? 0)
    }

    /// The day the key names, at noon; nil when the key is not "year-month-day".
    static func date(_ key: String) -> Date? {
        let parts = key.split(separator: "-").compactMap { Int($0) }
        guard parts.count == 3 else {
            return nil
        }
        return Calendar.current.date(from: DateComponents(year: parts[0], month: parts[1], day: parts[2], hour: 12))
    }
}

/// The first and the last day chosen for the activity chart, always in order.
struct ChartDays: Hashable {
    let first: Date
    let last: Date

    /// The two days may be given in either order.
    init(_ oneDay: Date, _ otherDay: Date) {
        first = min(oneDay, otherDay)
        last = max(oneDay, otherDay)
    }

    /// How many days there are from the first to the last, both included.
    var dayCount: Int {
        let calendar = ChartCalendar.calendar
        let daysBetween = calendar.dateComponents([.day], from: calendar.startOfDay(for: first), to: calendar.startOfDay(for: last)).day ?? 0
        return daysBetween + 1
    }

    /// The days as a short text: "17–23 Dec 2026", "24 Nov – 23 Dec 2026",
    /// "29 Dec 2025 – 4 Jan 2026", or for one day "Thu 10 Dec 2026".
    var text: String {
        let calendar = ChartCalendar.calendar
        let lastDayText = last.formatted(.dateTime.day().month(.abbreviated).year())

        if calendar.isDate(first, inSameDayAs: last) {
            return last.formatted(.dateTime.weekday(.abbreviated).day().month(.abbreviated).year())
        }
        if calendar.isDate(first, equalTo: last, toGranularity: .month) {
            return "\(first.formatted(.dateTime.day()))–\(lastDayText)"
        }

        let isSameYear = calendar.isDate(first, equalTo: last, toGranularity: .year)
        let firstDayFormat: Date.FormatStyle = isSameYear ? .dateTime.day().month(.abbreviated) : .dateTime.day().month(.abbreviated).year()
        return "\(first.formatted(firstDayFormat)) – \(lastDayText)"
    }

    func contains(_ day: Date) -> Bool {
        let calendar = ChartCalendar.calendar
        let shownDay = calendar.startOfDay(for: day)
        return shownDay >= calendar.startOfDay(for: first) && shownDay <= calendar.startOfDay(for: last)
    }

    /// The same number of days, moved back (negative) or forward by their own length, but never
    /// past today.
    func moved(byLengths steps: Int) -> ChartDays {
        let distance = dayCount * steps
        var movedFirst = ChartCalendar.day(first, plus: distance)
        var movedLast = ChartCalendar.day(last, plus: distance)
        let today = ChartCalendar.today

        if movedLast > today {
            let daysPastToday = ChartCalendar.calendar.dateComponents([.day], from: today, to: movedLast).day ?? 0
            movedFirst = ChartCalendar.day(movedFirst, plus: -daysPastToday)
            movedLast = today
        }
        return ChartDays(movedFirst, movedLast)
    }

    /// Whether the last day is today or later, so the days cannot move forward.
    var endsToday: Bool {
        ChartCalendar.calendar.isDate(last, inSameDayAs: Date()) || last > Date()
    }
}

/// The calendar the chart counts in: weeks start on Monday, as the engine counts them.
enum ChartCalendar {
    static let calendar: Calendar = {
        var calendar = Calendar.current
        calendar.firstWeekday = 2
        return calendar
    }()

    static func day(_ date: Date, plus count: Int) -> Date {
        calendar.date(byAdding: .day, value: count, to: date) ?? date
    }

    static var today: Date { calendar.startOfDay(for: Date()) }
}
