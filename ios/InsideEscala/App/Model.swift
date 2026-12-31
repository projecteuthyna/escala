import SwiftUI
import UserNotifications

/// Who is here, where they are in the app, and what every page shares.
@MainActor @Observable
final class Model {
    enum Where { case out, arriving, unreached, uninvited, here, outdated }

    static let shared = Model()

    private(set) var standing = Where.arriving
    private(set) var me: Me?
    private(set) var service: Service
    var tab = Tab.home
    var governing = Showing.date(nil)
    var paths: [Tab: [Route]] = [:]
    /// An invitation someone followed a link to, until it is entered.
    var invitation: String?
    var listing: Listing?
    /// Whether the last look at the list failed.
    private(set) var listFailed = false
    var newsIsNew = false
    private(set) var talks: [String: Talk] = [:]
    /// The conversation on the screen.
    private(set) var reading: String?
    var active = true { didSet { if active != oldValue { activeChanged() } } }

    let phone = Phone()
    @ObservationIgnored private var live: Task<Void, Never>?

    var kept: Kept? {
        didSet {
            service = Service(server: kept?.server ?? Self.server, token: kept?.token)
            if let kept { kept.keep() } else { Kept.forget() }
        }
    }

    /// The site, which a build for a developer's machine can be told is elsewhere.
    static let server: URL = {
        #if DEBUG
        if let other = UserDefaults.standard.string(forKey: "server"), let url = URL(string: other) { return url }
        #endif
        return URL(string: Bundle.main.object(forInfoDictionaryKey: "ESSite") as? String ?? "https://insideescala.com")!
    }()

    private init() {
        // The keychain outlasts the app, and a sign-in shouldn't.
        if !UserDefaults.standard.bool(forKey: "opened") {
            Kept.forget()
            UserDefaults.standard.set(true, forKey: "opened")
        }
        #if DEBUG
        if let token = UserDefaults.standard.string(forKey: "token") {
            Kept(token: token, server: Self.server).keep()
        }
        #endif
        let found = Kept.read()
        kept = found
        service = Service(server: found?.server ?? Self.server, token: found?.token)
        standing = found == nil ? .out : .arriving
    }

    // MARK: Coming and going

    func arrive() async {
        guard kept != nil else { return standing = .out }
        do {
            let now: Me = try await service.get("/api/me")
            me = now
            newsIsNew = now.news ?? false
            standing = now.member ? .here : .uninvited
            guard now.member else { return }
            phone.arrived(self)
            if now.messages {
                await refreshList()
                listen()
            } else {
                stopListening()
                listing = nil
            }
        } catch {
            heard(error)
            if standing == .arriving { standing = .unreached }
        }
    }

    func signedIn(_ token: String) async {
        // Whoever hid the words on this phone finds them still hidden on coming back.
        kept = Kept(token: token, server: Self.server, showsWords: UserDefaults.standard.object(forKey: "showsWords") as? Bool ?? true)
        standing = .arriving
        await arrive()
    }

    func signOut() async {
        await phone.forget(self)
        _ = try? await service.post("/api/app/signout")
        leave()
    }

    /// Forgets everything of whoever was here.
    func leave() {
        stopListening()
        kept = nil
        me = nil
        listing = nil
        talks = [:]
        paths = [:]
        reading = nil
        newsIsNew = false
        tab = .home
        governing = .date(nil)
        standing = .out
        phone.left()
    }

    /// What any answer may say about the sign-in itself.
    func heard(_ error: Error) {
        switch (error as? Trouble)?.status {
        case 401 where kept != nil: leave()
        case 426: standing = .outdated
        default: break
        }
    }

    private func activeChanged() {
        if active {
            Task { await arrive(); if let reading { await talks[reading]?.refresh() } }
        } else {
            stopListening()
        }
    }

    // MARK: Going to a page

    func go(_ route: Route) {
        let tab = route.tab ?? self.tab
        self.tab = tab
        if paths[tab, default: []].last != route { paths[tab, default: []].append(route) }
    }

    /// Goes to a page from outside the app, with only its tab behind it.
    func jump(_ destination: Destination) {
        switch destination {
        case .tab(let tab): self.tab = tab; paths[tab] = []
        case .page(let route): tab = route.tab ?? tab; paths[tab] = [route]
        case .governance(let what): tab = .governance; paths[.governance] = []; governing = what
        case .invitation(let code): if me?.member != true { invitation = code }
        }
    }

    /// Whether the app has a page for an address, which it then opens.
    func open(_ url: URL) -> Bool {
        guard let destination = Destination(url, site: service.server) else { return false }
        if case .page(let route) = destination { go(route) } else { jump(destination) }
        return true
    }

    func path(_ tab: Tab) -> Binding<[Route]> {
        Binding { self.paths[tab, default: []] } set: { self.paths[tab] = $0 }
    }

    // MARK: Messages

    var unread: Int { listing.map { $0.conversations.reduce(0) { $0 + $1.unread } + $0.invitations.count } ?? 0 }

    func refreshList() async {
        do {
            listing = try await service.get("/api/messages")
            listFailed = false
            phone.show(unread)
        } catch is CancellationError {
        } catch {
            listFailed = true
            heard(error)
        }
    }

    func talk(_ id: String) -> Talk {
        if let talk = talks[id] { return talk }
        let talk = Talk(id: id, model: self)
        talks[id] = talk
        return talk
    }

    func opened(_ id: String) { reading = id; phone.clear(conversation: id) }
    func closed(_ id: String) { if reading == id { reading = nil } }
    func forget(talk id: String) {
        talks[id] = nil
        paths[.messages] = []
    }

    /// Writes to a neighbor, in the conversation there is with them or a new one.
    func write(to person: String) async -> Bool {
        guard let started: Started = try? await service.ask("/api/messages/direct", ["person": person]) else { return false }
        await refreshList()
        jump(.page(.conversation(started.id)))
        return true
    }

    func join(_ room: String) async -> Bool {
        do {
            try await service.post("/api/messages/conversations/\(room)/join")
            await refreshList()
            jump(.page(.conversation(room)))
            return true
        } catch {
            await refreshList()
            return false
        }
    }

    // MARK: Hearing of changes as they happen

    private func listen() {
        guard live == nil, active else { return }
        live = Task { [weak self] in
            var wait = 1.0
            while !Task.isCancelled {
                guard let self else { return }
                let began = Date.now
                await self.hear()
                if Task.isCancelled { return }
                wait = Date.now.timeIntervalSince(began) > 30 ? 1 : min(wait * 2, 30)
                try? await Task.sleep(for: .seconds(wait))
                if Task.isCancelled { return }
                // What was said while no one was listening.
                await self.refreshList()
                if let reading = self.reading { await self.talks[reading]?.refresh() }
            }
        }
    }

    private func stopListening() {
        live?.cancel()
        live = nil
    }

    private func hear() async {
        var request = service.request("/api/messages/events")
        request.setValue("text/event-stream", forHTTPHeaderField: "Accept")
        // The service says something at least this often, if only that it is there.
        request.timeoutInterval = 90
        guard let (lines, response) = try? await URLSession.shared.bytes(for: request), (response as? HTTPURLResponse)?.statusCode == 200 else { return }
        do {
            for try await line in lines.lines {
                guard line.hasPrefix("data: ") else { continue }
                let what = String(line.dropFirst(6))
                await refreshList()
                if let talk = talks[what] { if what == reading { await talk.refresh() } else { talk.stale = true } }
            }
        } catch {}
    }
}
