import SwiftUI

/// Choosing the chart's days: common spans on the left, and a month on the right where one click
/// sets the first day and the next click the last (until then the days between follow the pointer).
struct ChartDaysPicker: View {
    @Environment(\.akarui) private var akarui
    let chosenDays: ChartDays?
    let choose: (ChartDays?) -> Void

    /// Any day of the month on screen.
    @State private var shownMonth: Date
    /// The first day clicked, waiting for the last one.
    @State private var firstClickedDay: Date?
    @State private var hoveredDay: Date?

    private let calendar = ChartCalendar.calendar

    init(chosenDays: ChartDays?, choose: @escaping (ChartDays?) -> Void) {
        self.chosenDays = chosenDays
        self.choose = choose
        _shownMonth = State(initialValue: chosenDays?.last ?? Date())
    }

    var body: some View {
        #if os(iOS)
        ScrollView {
            VStack(spacing: 16) {
                month
                CommonSpansList(chosenDays: chosenDays, choose: choose)
            }
            .padding(.vertical, 16)
        }
        .frame(idealWidth: 320, idealHeight: 550)
        #else
        HStack(alignment: .top, spacing: 0) {
            CommonSpansList(chosenDays: chosenDays, choose: choose)
                .frame(width: 150)
                .padding(.vertical, 12)

            Divider()

            month
        }
        .fixedSize()
        #endif
    }

    private var month: some View {
        VStack(alignment: .leading, spacing: 12) {
            MonthHeader(shownMonth: $shownMonth)
            MonthGrid(month: shownMonth, markedDays: markedDays, hoveredDay: $hoveredDay, click: click)
            Divider()
            footer
        }
        .padding(16)
        .frame(width: DayCell.size * 7 + 32)
    }

    /// The days marked now: from the clicked first day to the pointer, or else the chosen days.
    private var markedDays: ChartDays? {
        if let firstClickedDay {
            return ChartDays(firstClickedDay, hoveredDay ?? firstClickedDay)
        }
        return chosenDays
    }

    private var footer: some View {
        VStack(alignment: .leading, spacing: 2) {
            Text(markedDaysText)
                .font(.callout)
                .foregroundStyle(akarui.colors.ink)
                .monospacedDigit()
                .lineLimit(1)

            Text(instruction)
                .font(.caption)
                .foregroundStyle(akarui.colors.muted)
        }
    }

    private var instruction: String {
        #if os(iOS)
        firstClickedDay == nil ? "Tap the first day, then the last." : "Now tap the last day."
        #else
        firstClickedDay == nil ? "Click the first day, then the last." : "Now click the last day."
        #endif
    }

    private var markedDaysText: String {
        guard let markedDays else {
            return "Latest days"
        }
        return "\(markedDays.text) · \(markedDays.dayCount) \(markedDays.dayCount == 1 ? "day" : "days")"
    }

    /// The first click sets the first day; the second sets the last and chooses the days.
    private func click(_ day: Date) {
        if let firstClickedDay {
            choose(ChartDays(firstClickedDay, day))
            self.firstClickedDay = nil
        } else {
            firstClickedDay = day
        }
    }
}

/// Common spans of days, such as "Last 30 Days" or "Last Month", one click each.
private struct CommonSpansList: View {
    let chosenDays: ChartDays?
    let choose: (ChartDays?) -> Void

    var body: some View {
        VStack(alignment: .leading, spacing: 2) {
            ForEach(Self.commonSpans(), id: \.name) { span in
                CommonSpanRow(name: span.name, isChosen: chosenDays == span.days) {
                    choose(span.days)
                }
            }
        }
        .padding(.horizontal, 8)
    }

    private static func commonSpans() -> [(name: String, days: ChartDays)] {
        let calendar = ChartCalendar.calendar
        let today = ChartCalendar.today
        let tomorrow = ChartCalendar.day(today, plus: 1)
        let startOfThisMonth = calendar.dateInterval(of: .month, for: today)!.start
        let startOfLastMonth = calendar.date(byAdding: .month, value: -1, to: startOfThisMonth)!
        let startOfThisYear = calendar.dateInterval(of: .year, for: today)!.start
        let startOfLastYear = calendar.date(byAdding: .year, value: -1, to: startOfThisYear)!
        return [
            ("Last 7 Days", ChartDays(ChartCalendar.day(today, plus: -6), today)),
            ("Last 30 Days", ChartDays(ChartCalendar.day(today, plus: -29), today)),
            ("This Month", ChartDays(startOfThisMonth, today)),
            ("Last Month", ChartDays(startOfLastMonth, ChartCalendar.day(startOfThisMonth, plus: -1))),
            ("Last 3 Months", ChartDays(calendar.date(byAdding: .month, value: -3, to: tomorrow)!, today)),
            ("This Year", ChartDays(startOfThisYear, today)),
            ("Last Year", ChartDays(startOfLastYear, ChartCalendar.day(startOfThisYear, plus: -1))),
            ("Last 12 Months", ChartDays(calendar.date(byAdding: .year, value: -1, to: tomorrow)!, today)),
        ]
    }
}

/// A common span in the list, highlighted when it is the one chosen.
private struct CommonSpanRow: View {
    @Environment(\.akarui) private var akarui
    let name: String
    let isChosen: Bool
    let action: () -> Void
    @State private var isHovered = false

    private var background: Color {
        if isChosen {
            return akarui.colors.accentFill
        }
        return isHovered ? akarui.colors.surface : .clear
    }

    var body: some View {
        Button(action: action) {
            Text(name)
                .font(.callout)
                .foregroundStyle(isChosen ? akarui.colors.onAccent : akarui.colors.ink)
                .frame(maxWidth: .infinity, alignment: .leading)
                .padding(.horizontal, 10)
                .padding(.vertical, 6)
                .background(RoundedRectangle(cornerRadius: 8, style: .continuous).fill(background))
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .onHover { isHovered = $0 }
    }
}

/// The month's name, and arrows to the month before and after (never past this month).
private struct MonthHeader: View {
    @Environment(\.akarui) private var akarui
    @Binding var shownMonth: Date

    private let calendar = ChartCalendar.calendar

    private var isThisMonthOrLater: Bool {
        calendar.compare(shownMonth, to: Date(), toGranularity: .month) != .orderedAscending
    }

    var body: some View {
        HStack {
            Text(shownMonth.formatted(.dateTime.month(.wide).year()))
                .font(.headline)
                .foregroundStyle(akarui.colors.ink)

            Spacer()

            ControlGroup {
                Button {
                    showMonth(movedBy: -1)
                } label: {
                    Label("Previous Month", systemImage: "chevron.left")
                }

                Button {
                    showMonth(movedBy: 1)
                } label: {
                    Label("Next Month", systemImage: "chevron.right")
                }
                .disabled(isThisMonthOrLater)
            }
            .controlGroupStyle(.navigation)
            .labelStyle(.iconOnly)
            .fixedSize()
        }
    }

    private func showMonth(movedBy months: Int) {
        if let movedMonth = calendar.date(byAdding: .month, value: months, to: shownMonth) {
            shownMonth = movedMonth
        }
    }
}

/// The days of one month in weeks, Monday first, under the names of the weekdays.
private struct MonthGrid: View {
    @Environment(\.akarui) private var akarui
    let month: Date
    let markedDays: ChartDays?
    @Binding var hoveredDay: Date?
    let click: (Date) -> Void

    private let calendar = ChartCalendar.calendar
    private let columns = Array(repeating: GridItem(.fixed(DayCell.size), spacing: 0), count: 7)

    var body: some View {
        VStack(spacing: 4) {
            LazyVGrid(columns: columns, spacing: 0) {
                ForEach(Array(weekdayNames.enumerated()), id: \.offset) { _, weekdayName in
                    Text(weekdayName)
                        .font(.caption)
                        .foregroundStyle(akarui.colors.muted)
                        .frame(height: 20)
                }
            }

            LazyVGrid(columns: columns, spacing: 4) {
                ForEach(Array(daysInWeekColumns.enumerated()), id: \.offset) { index, day in
                    if let day {
                        DayCell(day: day, weekdayColumn: index % 7, markedDays: markedDays, hoveredDay: $hoveredDay, click: click)
                    } else {
                        Color.clear.frame(height: DayCell.size)
                    }
                }
            }
        }
    }

    /// The month's days, after empty places for the weekdays before the first day.
    private var daysInWeekColumns: [Date?] {
        guard let monthInterval = calendar.dateInterval(of: .month, for: month),
              let dayCount = calendar.range(of: .day, in: .month, for: month)?.count else {
            return []
        }

        let emptyPlacesBefore = (calendar.component(.weekday, from: monthInterval.start) - calendar.firstWeekday + 7) % 7
        let days = (0..<dayCount).compactMap { calendar.date(byAdding: .day, value: $0, to: monthInterval.start) }
        return Array(repeating: nil, count: emptyPlacesBefore) + days.map(Optional.some)
    }

    /// One-letter weekday names, starting with the calendar's first weekday.
    private var weekdayNames: [String] {
        let names = calendar.veryShortStandaloneWeekdaySymbols
        let firstIndex = calendar.firstWeekday - 1
        return Array(names[firstIndex...] + names[..<firstIndex])
    }
}

/// One day in the month grid. The first and last marked day are filled circles; the days between
/// lie on a soft band, rounded where it starts and ends on each week's row.
private struct DayCell: View {
    static let size: CGFloat = 34

    @Environment(\.akarui) private var akarui
    let day: Date
    /// 0 for Monday to 6 for Sunday.
    let weekdayColumn: Int
    let markedDays: ChartDays?
    @Binding var hoveredDay: Date?
    let click: (Date) -> Void

    private let calendar = ChartCalendar.calendar

    private var isMarked: Bool { markedDays?.contains(day) ?? false }
    private var isFirstMarked: Bool { markedDays.map { calendar.isDate(day, inSameDayAs: $0.first) } ?? false }
    private var isLastMarked: Bool { markedDays.map { calendar.isDate(day, inSameDayAs: $0.last) } ?? false }
    private var isFirstOrLastMarked: Bool { isFirstMarked || isLastMarked }
    private var isToday: Bool { calendar.isDateInToday(day) }
    private var isFuture: Bool { day > ChartCalendar.today }
    private var isLastDayOfMonth: Bool { calendar.range(of: .day, in: .month, for: day)?.count == calendar.component(.day, from: day) }
    private var bandStartsHere: Bool { isFirstMarked || weekdayColumn == 0 || calendar.component(.day, from: day) == 1 }
    private var bandEndsHere: Bool { isLastMarked || weekdayColumn == 6 || isLastDayOfMonth }

    private var numberColor: Color {
        if isFirstOrLastMarked { return akarui.colors.onAccent }
        if isToday { return akarui.colors.accent }
        if isFuture { return akarui.colors.muted.opacity(0.5) }
        return akarui.colors.ink
    }

    var body: some View {
        Button {
            click(day)
        } label: {
            Text(day.formatted(.dateTime.day()))
                .font(.system(size: 13, weight: isFirstOrLastMarked || isToday ? .semibold : .regular))
                .monospacedDigit()
                .foregroundStyle(numberColor)
                .frame(width: Self.size, height: Self.size)
                // The first and last day lie over the band of the days between.
                .background { firstOrLastDayCircle }
                .background { markedBand }
                .contentShape(Rectangle())
        }
        .buttonStyle(.plain)
        .disabled(isFuture)
        .onHover(perform: updateHoveredDay)
        .accessibilityLabel(day.formatted(date: .complete, time: .omitted))
        .accessibilityAddTraits(isFirstOrLastMarked ? .isSelected : [])
    }

    @ViewBuilder
    private var firstOrLastDayCircle: some View {
        if isFirstOrLastMarked {
            Circle().fill(akarui.colors.accentFill).padding(2)
        }
    }

    @ViewBuilder
    private var markedBand: some View {
        if isMarked {
            let radius = Self.size / 2
            UnevenRoundedRectangle(
                topLeadingRadius: bandStartsHere ? radius : 0,
                bottomLeadingRadius: bandStartsHere ? radius : 0,
                bottomTrailingRadius: bandEndsHere ? radius : 0,
                topTrailingRadius: bandEndsHere ? radius : 0
            )
            .fill(akarui.colors.accentSoft)
        }
    }

    private func updateHoveredDay(isPointerInside: Bool) {
        if isPointerInside, !isFuture {
            hoveredDay = day
        } else if hoveredDay.map({ calendar.isDate($0, inSameDayAs: day) }) == true {
            hoveredDay = nil
        }
    }
}
