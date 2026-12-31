import EventKitUI
import SwiftUI

struct MeetingView: View {
    @Environment(Model.self) private var model
    @Environment(\.openURL) private var openURL
    let day: String
    @State private var held: Held?
    @State private var meeting: Meeting?
    @State private var papers: [Paper] = []
    @State private var failed = false
    @State private var adding = false
    @State private var opened: Opened?

    var body: some View {
        ScrollView {
            if let held, let meeting { page(held, meeting).padding(16) } else { Arriving(failed: failed, what: "This date") { await arrive() } }
        }
        .pageBar()
        .toolbar { BarItem(place: .topBarTrailing) { ShareLink(item: model.service.server.appending(path: "governance/meetings/\(day)")) } }
        .refreshable { await arrive() }
        .task { await arrive() }
        .opens($opened)
        .sheet(isPresented: $adding) { if let held { AddToCalendar(held: held, meeting: meeting, page: model.service.server.appending(path: "governance/meetings/\(day)")).ignoresSafeArea() } }
    }

    private func arrive() async {
        do {
            async let all: [Held] = model.service.get("/api/governance/meetings")
            async let one: Meeting = model.service.get("/api/governance/meetings/\(day)")
            (held, meeting) = try await (all.first { $0.date == day }, one)
            failed = held == nil
            if let held, let kept: [Paper] = try? await model.service.get("/api/governance/archive") { papers = Paper.of(kept, held) }
        } catch is CancellationError {} catch { failed = true; model.heard(error) }
    }

    @ViewBuilder private func page(_ held: Held, _ meeting: Meeting) -> some View {
        let stage = held.stage(), past = stage == .over
        let (title, under) = held.headline()
        let hour = held.time.map(Day.hour)
        VStack(alignment: .leading, spacing: 16) {
            VStack(alignment: .leading, spacing: 4) {
                let when = past ? "" : ([stage == .today ? nil : Day.name(day), hour] as [String?]).compactMap(\.self).joined(separator: ", ")
                if !when.isEmpty { Text(when).font(.rowStrong).foregroundStyle(Color.textLink) }
                Text(title).font(.headline1).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                if let under { Text(under).font(.reading).foregroundStyle(Color.textBody) }
            }
            if !past { acts(held, meeting, today: stage == .today) }
            if held.closes { if !past { where_(["By email": meeting.email, "In person": meeting.place], order: ["By email", "In person"]) } } else if !past { places(meeting, hour) }
            if let decided = meeting.decided { part("What was decided") { Matters(items: decided, past: true) } }
            if let raised = meeting.raised { part("What owners raised") { Text(raised).font(.reading).foregroundStyle(Color.textBody) } }
            if !past || held.kind == "board" {
                ForEach(meeting.parts.indices, id: \.self) { at in
                    part(meeting.parts[at].title) {
                        if let text = meeting.parts[at].text { Text(text).font(.reading).foregroundStyle(Color.textBody) }
                        if let items = meeting.parts[at].items { Matters(items: items, past: past) }
                    }
                }
            }
            if !papers.isEmpty { part("Documents") { if papers.contains(where: { $0.blocked == true }) { BlockedNote() }; Papers(papers: papers) } }
            if meeting.package && !papers.contains(where: { $0.title.localizedCaseInsensitiveContains("package") }) {
                Button("Open the Board package") { opened = Opened(path: "/api/governance/meetings/\(day)/package", title: "Board package") }.buttonStyle(Pill(kind: .outlined))
            }
            if meeting.decided == nil && !meeting.agenda.isEmpty && !(past && meeting.usual) {
                part(past ? "What was on the agenda" : "On the agenda") {
                    if meeting.usual { Quiet("The usual agenda. This meeting’s isn’t out yet.") }
                    Matters(items: meeting.agenda, past: past)
                }
            }
        }
    }

    @ViewBuilder private func acts(_ held: Held, _ meeting: Meeting, today: Bool) -> some View {
        let zoom = meeting.zoom.flatMap { URL(string: $0.link) }
        let calendar = Button { adding = true } label: { Label("Add to calendar", systemImage: "calendar") }
        ViewThatFits(in: .horizontal) {
            HStack(spacing: 10) { both(meeting, zoom, calendar, today) }
            VStack(alignment: .leading, spacing: 10) { both(meeting, zoom, calendar, today) }
        }
    }

    @ViewBuilder private func both(_ meeting: Meeting, _ zoom: URL?, _ calendar: Button<Label<Text, Image>>, _ today: Bool) -> some View {
        if meeting.form {
            Button("Open the form") { opened = Opened(path: "/api/governance/meetings/\(day)/form", title: "Nomination form") }.buttonStyle(Pill())
            calendar.buttonStyle(Pill(kind: .outlined))
        } else if today, let zoom {
            Button("Join on Zoom") { openURL(zoom) }.buttonStyle(Pill())
            calendar.buttonStyle(Pill(kind: .outlined))
        } else {
            calendar.buttonStyle(Pill())
            if let zoom { Button("Join on Zoom") { openURL(zoom) }.buttonStyle(Pill(kind: .outlined)) }
        }
    }

    private func places(_ meeting: Meeting, _ hour: String?) -> some View {
        let zoom = meeting.zoom.map { zoom in
            let lines = ([zoom.number.isEmpty ? nil : "Meeting ID \(zoom.number)", zoom.passcode.isEmpty ? nil : "Passcode \(zoom.passcode)"] as [String?]).compactMap(\.self)
            return lines.isEmpty ? "Opens in the Zoom app" : lines.joined(separator: "\n")
        }
        let phone = meeting.zoom.flatMap { $0.phone.isEmpty ? nil : $0.phone + ($0.number.isEmpty ? "" : ", then the meeting ID") }
        return where_([
            "In person": meeting.place.map { ([$0, hour] as [String?]).compactMap(\.self).joined(separator: ", ") } ?? (hour == nil ? "The time and place aren’t out yet." : "The place isn’t out yet."),
            "On Zoom": zoom ?? "The link isn’t out yet.", "By phone": phone, "Earlier": meeting.earlier,
        ], order: ["In person", "On Zoom", "By phone", "Earlier"])
    }

    private func where_(_ facts: [String: String?], order: [String]) -> some View {
        Card {
            ForEach(order.filter { facts[$0].flatMap(\.self) != nil }, id: \.self) { name in
                HStack(alignment: .firstTextBaseline, spacing: 16) {
                    Text(name).font(.small).foregroundStyle(Color.textMuted).frame(width: 78, alignment: .leading)
                    Text(Words.linked(facts[name].flatMap(\.self) ?? "")).font(.sans(16)).foregroundStyle(Color.textStrong).textSelection(.enabled)
                    Spacer(minLength: 0)
                }
                .padding(.horizontal, 16).padding(.vertical, 11)
            }
        }
    }

    private func part(_ title: String, @ViewBuilder _ content: () -> some View) -> some View {
        VStack(alignment: .leading, spacing: 8) {
            Text(title).font(.title1).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
            content()
        }
        .padding(.top, 10)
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
                        Text(item.title).font(.name).foregroundStyle(Color.textStrong)
                        if let note = item.note { Text(note).font(.sans(15)).foregroundStyle(Color.textMuted) }
                    }
                    Spacer(minLength: 0)
                    if let end = item.outcome ?? (item.speak == true && !past ? "You can speak" : nil) { Text(end).font(.sans(14, .medium)).foregroundStyle(Color.secondaryStrong).multilineTextAlignment(.trailing).frame(maxWidth: 120, alignment: .trailing) }
                }
                .padding(.vertical, 11).accessibilityElement(children: .combine)
            }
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
