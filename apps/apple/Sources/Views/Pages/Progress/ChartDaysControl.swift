import SwiftUI

/// The menu choosing which year the study-day squares show, or the past year, as a pull-down
/// button like the app's other filters.
struct StudyDaysYearMenu: View {
    let years: [Int]
    @Binding var year: Int?

    var body: some View {
        Menu {
            Picker("Period", selection: $year) {
                Text("Past Year").tag(Int?.none)
                Divider()
                ForEach(years, id: \.self) { year in
                    Text(String(year)).tag(Int?.some(year))
                }
            }
            .pickerStyle(.inline)
            .labelsHidden()
        } label: {
            Text(year.map(String.init) ?? "Past Year")
        }
        .menuStyle(.button)
        .buttonStyle(.bordered)
        .fixedSize()
        .accessibilityLabel("Period of the study days")
    }
}

/// Which days the activity chart shows: the latest ones, or a first and last day chosen on a
/// calendar, with arrows moving the chosen days back or forward by their own length.
struct ChartDaysControl: View {
    /// The latest period shown while no days are chosen: "week", "month" or "year".
    let period: String
    @Binding var chosenDays: ChartDays?
    @State private var isCalendarOpen = false

    private var latestPeriodName: String {
        switch period {
        case "month": "Last 30 Days"
        case "year": "Last 12 Months"
        default: "Last 7 Days"
        }
    }

    var body: some View {
        #if os(iOS)
        VStack(alignment: .leading, spacing: 8) {
            openCalendarButton
            if let chosenDays {
                HStack {
                    Button("Latest") { self.chosenDays = nil }
                    EarlierLaterButtons(days: chosenDays) { self.chosenDays = $0 }
                }
            }
        }
        #else
        HStack(spacing: 8) {
            if let chosenDays {
                Button("Latest") { self.chosenDays = nil }
                    .buttonStyle(.borderless)
                    .help("Show the latest days")

                EarlierLaterButtons(days: chosenDays) { self.chosenDays = $0 }
            }

            openCalendarButton
        }
        .fixedSize()
        #endif
    }

    private var openCalendarButton: some View {
        Button {
            isCalendarOpen = true
        } label: {
            Label(chosenDays?.text ?? latestPeriodName, systemImage: "calendar")
                .monospacedDigit()
        }
        .buttonStyle(.bordered)
        .help("Choose the first and last day")
        .popover(isPresented: $isCalendarOpen, arrowEdge: .bottom) {
            ChartDaysPicker(chosenDays: chosenDays) { picked in
                chosenDays = picked
                isCalendarOpen = false
            }
            #if os(iOS)
            .presentationDetents([.medium, .large])
            #endif
        }
        #if DEBUG
        // `-AkaruiOpenChartCalendar YES` opens the calendar at launch, so that it can be looked at in checks.
        .task {
            if UserDefaults.standard.bool(forKey: "AkaruiOpenChartCalendar") {
                try? await Task.sleep(for: .seconds(2.5))
                #if os(macOS)
                NSApp.activate()
                #endif
                isCalendarOpen = true
            }
        }
        #endif
    }
}

/// Two arrows moving the chosen days back or forward by their own length.
private struct EarlierLaterButtons: View {
    let days: ChartDays
    let move: (ChartDays) -> Void

    var body: some View {
        ControlGroup {
            Button {
                move(days.moved(byLengths: -1))
            } label: {
                Label("Earlier", systemImage: "chevron.left")
            }
            .help("The same number of days before")

            Button {
                move(days.moved(byLengths: 1))
            } label: {
                Label("Later", systemImage: "chevron.right")
            }
            .disabled(days.endsToday)
            .help("The same number of days after")
        }
        .controlGroupStyle(.navigation)
        .labelStyle(.iconOnly)
        .fixedSize()
    }
}
