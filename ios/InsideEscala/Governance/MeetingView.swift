import EventKitUI
import SwiftUI

/// A Board meeting, the annual meeting, or the day nominations for the Board
/// close, as the page under Governance's band: what it is and when, where it
/// is and how to join, and what is on the agenda, or what was decided, or how
/// to nominate.
struct MeetingPage: View {
    @Environment(Model.self) private var model
    @Environment(\.openURL) private var openURL
    let held: Held
    let list: [Held]
    @State private var meeting: Meeting?
    @State private var papers: [Paper] = []
    @State private var failed = false
    @State private var adding = false
    @State private var opened: Opened?

    private var day: String { held.date }

    var body: some View {
        let stage = held.stage(), past = stage == .over
        let (title, under) = held.headline()
        let hour = held.time.map(Day.hour)
        PageUnder {
            Opening(when: past ? nil : ([stage == .today ? nil : Day.name(day), hour] as [String?]).compactMap(\.self).joined(separator: ", "), title: title, say: under) {
                if past { upcoming } else { acts(today: stage == .today) }
            }
            if let meeting {
                if held.closes {
                    if !past { place(title: "Where the form goes", [("By email", meeting.email), ("In person", meeting.place)]) }
                } else if !past { places(meeting, hour) }
                rest(meeting, past: past)
            } else if failed {
                VStack(alignment: .leading, spacing: 12) {
                    Problem("The rest of this date didn’t open just now.")
                    Button("Try again") { Task { await arrive() } }.buttonStyle(Pill(kind: .outlined, small: true))
                }
            } else { ProgressView().frame(maxWidth: .infinity) }
        }
        .task { await arrive() }
        .opens($opened)
        .sheet(isPresented: $adding) { AddToCalendar(held: held, meeting: meeting, page: model.service.server.appending(path: "governance/meetings/\(day)")).ignoresSafeArea() }
    }

    private func arrive() async {
        do {
            meeting = try await model.service.get("/api/governance/meetings/\(day)")
            failed = false
            if let kept: [Paper] = try? await model.service.get("/api/governance/archive") { papers = Paper.of(kept, held) }
        } catch is CancellationError {} catch { failed = meeting == nil; model.heard(error) }
    }

    /// The way on from a date that is over, to the next there is.
    @ViewBuilder private var upcoming: some View {
        if let next = Held.next(list), next.date > day {
            Button("Go to \(Day.long(next.date))") { model.governing = .date(next.date) }.buttonStyle(Pill())
        }
    }

    /// One button is filled: the calendar until the day, then Zoom, and the form while nominations are open.
    @ViewBuilder private func acts(today: Bool) -> some View {
        let zoom = meeting?.zoom.flatMap { URL(string: $0.link) }
        ViewThatFits(in: .horizontal) {
            HStack(spacing: 12) { both(zoom, today) }
            VStack(alignment: .leading, spacing: 12) { both(zoom, today) }
        }
    }

    @ViewBuilder private func both(_ zoom: URL?, _ today: Bool) -> some View {
        let calendar = Button { adding = true } label: { HStack(spacing: 8) { Glyph("calendar", size: 18); Text("Add to calendar") } }
        if meeting?.form == true {
            Button("Open the form") { opened = Opened(path: "/api/governance/meetings/\(day)/form", title: "Nomination form") }.buttonStyle(Pill())
            calendar.buttonStyle(Pill(kind: .outlined))
        } else if today, let zoom {
            Button("Join on Zoom") { openURL(zoom) }.buttonStyle(Pill())
            calendar.buttonStyle(Pill(kind: .outlined))
        } else {
            calendar.buttonStyle(Pill(kind: meeting == nil ? .outlined : .filled))
            if let zoom { Button("Join on Zoom") { openURL(zoom) }.buttonStyle(Pill(kind: .outlined)) }
        }
    }

    private func places(_ meeting: Meeting, _ hour: String?) -> some View {
        let zoom = meeting.zoom.map { zoom in
            let lines = ([zoom.number.isEmpty ? nil : "Meeting ID \(zoom.number)", zoom.passcode.isEmpty ? nil : "Passcode \(zoom.passcode)"] as [String?]).compactMap(\.self)
            return lines.isEmpty ? "Opens in the Zoom app" : lines.joined(separator: "\n")
        }
        let phone = meeting.zoom.flatMap { $0.phone.isEmpty ? nil : $0.phone + ($0.number.isEmpty ? "" : ", then the meeting ID") }
        return place(title: "Where", [
            ("In person", meeting.place.map { ([$0, hour] as [String?]).compactMap(\.self).joined(separator: ", ") } ?? (hour == nil ? "The time and place aren’t out yet." : "The place isn’t out yet.")),
            ("On Zoom", zoom ?? "The link isn’t out yet."), ("By phone", phone), ("Earlier that day", meeting.earlier),
        ])
    }

    /// The one thing beside the opening: where it is, each way of being there under its name.
    private func place(title: String, _ facts: [(String, String?)]) -> some View {
        Sheet(title: title) {
            VStack(alignment: .leading, spacing: 16) {
                ForEach(facts.filter { $0.1 != nil }, id: \.0) { name, value in
                    VStack(alignment: .leading, spacing: 2) {
                        Text(name).font(.rowStrong).foregroundStyle(Color.textStrong)
                        Text(Words.linked(value ?? "")).font(.row).foregroundStyle(Color.textBody).textSelection(.enabled)
                    }
                }
            }
        }
    }

    @ViewBuilder private func rest(_ meeting: Meeting, past: Bool) -> some View {
        let parts = !past || held.kind == "board" ? meeting.parts : []
        let agenda = meeting.decided == nil && !meeting.agenda.isEmpty && !(past && meeting.usual)
        let package = meeting.package && !papers.contains { $0.title.localizedCaseInsensitiveContains("package") }
        if meeting.decided != nil || meeting.raised != nil || !parts.isEmpty || !papers.isEmpty || package || agenda {
            VStack(alignment: .leading, spacing: 40) {
                if let decided = meeting.decided { part("What was decided") { Matters(items: decided, past: true) } }
                if let raised = meeting.raised { part("What owners raised") { Text(raised).font(.reading).lineSpacing(3).foregroundStyle(Color.textBody) } }
                ForEach(parts.indices, id: \.self) { at in
                    part(parts[at].title) {
                        if let text = parts[at].text { Text(text).font(.reading).lineSpacing(3).foregroundStyle(Color.textBody) }
                        if let items = parts[at].items { Matters(items: items, past: past) }
                    }
                }
                if !papers.isEmpty { part("Documents") { if papers.contains(where: { $0.blocked == true }) { BlockedNote() }; Papers(papers: papers) } }
                if package {
                    Button("Open the Board package") { opened = Opened(path: "/api/governance/meetings/\(day)/package", title: "Board package") }.buttonStyle(Pill(kind: .outlined))
                }
                if agenda {
                    part(past ? "What was on the agenda" : "On the agenda") {
                        if meeting.usual { Text("The usual agenda. This meeting’s isn’t out yet.").font(.row).foregroundStyle(Color.textMuted) }
                        Matters(items: meeting.agenda, past: past)
                    }
                }
            }
        }
    }

    private func part(_ title: String, @ViewBuilder _ content: () -> some View) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            PartTitle(title)
            content()
        }
    }
}

private struct Matters: View {
    let items: [Matter]
    let past: Bool
    var body: some View {
        VStack(spacing: 0) {
            ForEach(items.indices, id: \.self) { at in
                let item = items[at]
                Divider().overlay(Color.borderDefault)
                HStack(alignment: .firstTextBaseline, spacing: 12) {
                    VStack(alignment: .leading, spacing: 2) {
                        Text(item.title).font(.rowStrong).foregroundStyle(Color.textStrong)
                        if let note = item.note { Text(note).font(.row).foregroundStyle(Color.textBody) }
                    }
                    Spacer(minLength: 0)
                    if let end = item.outcome ?? (item.speak == true && !past ? "You can speak" : nil) { Text(end).font(.sans(15, .medium)).foregroundStyle(Color.textLink).multilineTextAlignment(.trailing).frame(maxWidth: 120, alignment: .trailing) }
                }
                .padding(.vertical, 12).accessibilityElement(children: .combine)
            }
            Divider().overlay(Color.borderDefault)
        }
    }
}

/// The phone's own page for adding something to a calendar. It asks for nothing, since the person adds it themself.
private struct AddToCalendar: UIViewControllerRepresentable {
    @Environment(\.dismiss) private var dismiss
    let held: Held
    let meeting: Meeting?
    let page: URL

    func makeUIViewController(context: Context) -> EKEventEditViewController {
        let store = EKEventStore()
        let event = EKEvent(eventStore: store)
        event.title = held.closes ? "Escala Board nominations close" + (held.time.map { " at \(Day.hour($0))" } ?? "") : held.kind == "annual" ? "Escala annual meeting" : "Escala Board meeting"
        if let time = held.time, !held.closes {
            event.timeZone = Day.seattle.timeZone
            event.startDate = Day.moment(held.date, time)
            event.endDate = event.startDate.addingTimeInterval(3600)
        } else {
            let part = held.date.split(separator: "-").compactMap { Int($0) }
            event.isAllDay = true
            event.startDate = Calendar.current.date(from: DateComponents(year: part[0], month: part[1], day: part[2]))
            event.endDate = event.startDate
            event.availability = .free
        }
        event.location = meeting?.place.map { "\($0), Escala" }
        event.url = page
        event.notes = meeting?.zoom.map { zoom in
            ["Join on Zoom: \(zoom.link)", zoom.number.isEmpty ? "" : "Meeting ID: \(zoom.number)", zoom.passcode.isEmpty ? "" : "Passcode: \(zoom.passcode)", zoom.phone.isEmpty ? "" : "By phone: \(zoom.phone)"].filter { !$0.isEmpty }.joined(separator: "\n")
        }
        let editor = EKEventEditViewController()
        editor.eventStore = store
        editor.event = event
        editor.editViewDelegate = context.coordinator
        return editor
    }
    func updateUIViewController(_ editor: EKEventEditViewController, context: Context) {}
    func makeCoordinator() -> Ends { Ends { dismiss() } }

    final class Ends: NSObject, EKEventEditViewDelegate {
        let end: () -> Void
        init(_ end: @escaping () -> Void) { self.end = end }
        func eventEditViewController(_ controller: EKEventEditViewController, didCompleteWith action: EKEventEditViewAction) { end() }
    }
}
