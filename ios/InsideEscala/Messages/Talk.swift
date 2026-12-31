import SwiftUI

/// Something written that the service hasn't said it has.
struct Unsent: Identifiable, Equatable { let id = UUID(); var text: String; var failed = false }

/// One conversation as it is being read and written in. It is kept while the
/// app is open, so going back to it shows it at once.
@MainActor @Observable
final class Talk {
    let id: String
    private(set) var now: Conversation?
    private(set) var failed = false
    private(set) var gone = false
    /// The last message read before this visit, where something came after it.
    private(set) var newAfter: Int?
    var unsent: [Unsent] = []
    var draft = ""
    var stale = false
    /// Goes up when the end should be brought into view.
    private(set) var toEnd = 0
    @ObservationIgnored private unowned let model: Model
    @ObservationIgnored private var sending = false
    @ObservationIgnored private var asked = 0
    /// It has been opened and not yet read. Whichever look lands first marks what is new.
    @ObservationIgnored private var opening = false

    init(id: String, model: Model) { self.id = id; self.model = model }

    private var api: String { "/api/messages/conversations/\(id)" }

    /// Reads it again on opening it, and marks where what is new begins.
    func open() async {
        newAfter = nil
        opening = true
        await refresh()
    }

    func refresh() async {
        asked += 1
        let mine = asked
        do {
            var latest: Conversation = try await model.service.get(api)
            // Earlier pages on the screen are read again too, since something in them may have been deleted.
            if !opening, let oldest = now?.messages.first?.id {
                while latest.more, let first = latest.messages.first?.id, first > oldest {
                    let page: Conversation = try await model.service.get("\(api)?before=\(first)")
                    latest.messages = page.messages + latest.messages
                    latest.more = page.more
                }
                // No more than was there, so what is on the screen stays where it is.
                if latest.messages.contains(where: { $0.id < oldest }) {
                    latest.messages.removeAll { $0.id < oldest }
                    latest.more = true
                }
            }
            // A later look has already said more.
            guard mine == asked else { return }
            let last = now?.messages.last?.id ?? 0
            if opening, latest.messages.contains(where: { $0.kind == "said" && !$0.mine && $0.id > latest.readTo }) { newAfter = latest.readTo }
            if !opening, model.reading == id {
                for said in latest.messages where said.kind == "said" && !said.mine && said.id > last {
                    AccessibilityNotification.Announcement("\(said.byName): \(said.text)").post()
                }
            }
            now = latest
            opening = false
            failed = false
            stale = false
            await read()
        } catch is CancellationError {
        } catch {
            guard mine == asked else { return }
            model.heard(error)
            if (error as? Trouble)?.status == 404 { gone = true } else { failed = true }
        }
    }

    /// What is on the screen has been read.
    private func read() async {
        guard let now, model.reading == id, model.active, let last = now.messages.last?.id, last > now.readTo else { return }
        guard (try? await model.service.post("\(api)/read", ["to": last])) != nil else { return }
        if let readTo = self.now?.readTo, readTo < last { self.now?.readTo = last }
        model.phone.clear(conversation: id)
        await model.refreshList()
    }

    func earlier() async {
        guard let first = now?.messages.first?.id, now?.more == true, let page: Conversation = try? await model.service.get("\(api)?before=\(first)") else { return }
        guard now?.messages.first?.id == first else { return }
        now?.messages.insert(contentsOf: page.messages, at: 0)
        now?.more = page.more
    }

    // MARK: Writing

    func send() {
        guard let text = written(draft) else { return }
        draft = ""
        newAfter = nil
        unsent.append(Unsent(text: text))
        toEnd += 1
        Task { await deliver() }
    }

    func again(_ one: Unsent) {
        guard let at = unsent.firstIndex(where: { $0.id == one.id }) else { return }
        unsent[at].failed = false
        Task { await deliver() }
    }

    /// Sends what is waiting, one at a time and in the order it was written.
    private func deliver() async {
        guard !sending else { return }
        sending = true
        defer { sending = false }
        // The phone lets this finish if the app is put away in the middle of it.
        let hold = UIApplication.shared.beginBackgroundTask()
        defer { UIApplication.shared.endBackgroundTask(hold) }
        while let one = unsent.first(where: { !$0.failed }) {
            let before = now?.messages.last?.id ?? 0
            var went = false
            do {
                try await model.service.post("\(api)/messages", ["text": one.text])
                went = true
            } catch Trouble.unreachable {
                // It may have arrived with only the answer lost, and must not be said twice.
                await refresh()
                went = !failed && now?.messages.contains { $0.id > before && $0.mine && $0.text == one.text } == true
            } catch {
                model.heard(error)
            }
            if went {
                await refresh()
                unsent.removeAll { $0.id == one.id }
                toEnd += 1
                await model.refreshList()
            } else {
                for at in unsent.indices { unsent[at].failed = true }
            }
        }
    }

    func delete(_ said: Said) async -> Bool {
        do { try await model.service.post("\(api)/messages/\(said.id)/delete") } catch Trouble.answered(404) {} catch { return false }
        now?.messages.removeAll { $0.id == said.id }
        await model.refreshList()
        return true
    }

    func report(_ said: Said) async -> Bool { (try? await model.service.post("\(api)/messages/\(said.id)/report")) != nil }

    func mute(_ on: Bool) async -> Bool {
        guard (try? await model.service.post("\(api)/mute", ["on": on])) != nil else { return false }
        now?.muted = on
        await model.refreshList()
        return true
    }
}

/// A conversation as it is laid out to be read.
enum Laid: Identifiable, Equatable {
    case day(Int, String)
    case new
    case joined(Int, String)
    case group([Said])

    var id: String {
        switch self {
        case .day(let id, _): "d\(id)"
        case .new: "new"
        case .joined(let id, _): "j\(id)"
        case .group(let said): "g\(said[0].id)"
        }
    }

    /// A mark at each new day, one where what is new begins, the people who
    /// joined one after another told in one line, and what one person said in
    /// a run gathered under their name.
    static func out(_ messages: [Said], newAfter: Int?, now: Date = .now, calendar: Calendar = .current) -> [Laid] {
        var laid: [Laid] = []
        var day: Date?
        var marked = false
        var joining: [String] = []
        for said in messages where said.kind == "said" || said.kind == "joined" {
            var broke = false
            let its = calendar.startOfDay(for: said.at)
            if its != day {
                day = its
                laid.append(.day(said.id, dayLabel(said.at, now: now, calendar: calendar)))
                broke = true
            }
            if !marked, let newAfter, said.id > newAfter, said.kind == "said", !said.mine {
                marked = true
                laid.append(.new)
                broke = true
            }
            if said.kind == "joined" {
                if !broke, !joining.isEmpty, said.invitedBy == nil, case .joined(let id, _)? = laid.last {
                    joining.append(said.byName)
                    laid[laid.count - 1] = .joined(id, joinedText(joining))
                } else {
                    joining = said.invitedBy == nil ? [said.byName] : []
                    laid.append(.joined(said.id, joinedText([said.byName], invitedBy: said.invitedBy)))
                }
                continue
            }
            joining = []
            if !broke, case .group(let run)? = laid.last, run[0].by == said.by, said.at.timeIntervalSince(run.last!.at) < 5 * 60 {
                laid[laid.count - 1] = .group(run + [said])
            } else {
                laid.append(.group([said]))
            }
        }
        return laid
    }

    static func joinedText(_ names: [String], invitedBy: String? = nil) -> String {
        let who = names.count == 1 ? names[0] : names.count == 2 ? "\(names[0]) and \(names[1])" : "\(names[0]) and \(names.count - 1) others"
        return "\(who) joined" + (names.count == 1 ? invitedBy.map { ", invited by \($0)" } ?? "" : "")
    }

    static func dayLabel(_ at: Date, now: Date = .now, calendar: Calendar = .current) -> String {
        if calendar.isDate(at, inSameDayAs: now) { return "Today" }
        if let before = calendar.date(byAdding: .day, value: -1, to: now), calendar.isDate(at, inSameDayAs: before) { return "Yesterday" }
        return at.formatted(.dateTime.weekday(.wide).month(.wide).day())
    }

    /// When a conversation was last spoken in, as short as it can be said.
    static func listWhen(_ at: Date, now: Date = .now, calendar: Calendar = .current) -> String {
        if calendar.isDate(at, inSameDayAs: now) { return at.formatted(date: .omitted, time: .shortened) }
        if let before = calendar.date(byAdding: .day, value: -1, to: now), calendar.isDate(at, inSameDayAs: before) { return "Yesterday" }
        if let week = calendar.date(byAdding: .day, value: -6, to: calendar.startOfDay(for: now)), at >= week { return at.formatted(.dateTime.weekday(.abbreviated)) }
        return at.formatted(.dateTime.month(.abbreviated).day())
    }
}
