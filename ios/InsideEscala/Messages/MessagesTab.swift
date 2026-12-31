import SwiftUI

struct MessagesTab: View {
    @Environment(Model.self) private var model
    @State private var typed = ""
    @State private var found: Found?
    @State private var writing = false

    var body: some View {
        VStack(spacing: 0) {
            ShellHead()
            HStack {
                Text("Messages").font(.serif(30, as: .largeTitle)).foregroundStyle(Color.marble050).accessibilityAddTraits(.isHeader)
                Spacer()
                if model.me?.messages == true {
                    Button { writing = true } label: { Glyph("plus", size: 20).foregroundStyle(Color.cobalt).frame(width: 40, height: 40).background(Color.marble050, in: Circle()).frame(width: 44, height: 44) }
                        .accessibilityLabel("New message")
                }
            }
            .padding(.leading, 20).padding(.trailing, 14).frame(height: 68).background(Color.cobalt)
            if model.me?.messages != true { TurnOn() } else {
                SearchBox(prompt: "Search", text: $typed).padding(.horizontal, 16).padding(.top, 16).padding(.bottom, 8)
                if let listing = model.listing { list(listing) } else {
                    ScrollView { Arriving(failed: model.listFailed, what: "Messages") { await model.refreshList() } }
                }
            }
        }
        .sheet(isPresented: $writing) { NewMessage() }
        .task(id: Looking(typed: typed, count: model.listing?.conversations.count ?? 0)) { await look() }
    }

    private struct Looking: Equatable { var typed: String; var count: Int }

    /// What a search turns up beyond one's own conversations; with nothing typed, the open rooms there are to join.
    private func look() async {
        guard model.me?.messages == true else { return }
        if !typed.isEmpty { try? await Task.sleep(for: .milliseconds(150)) }
        guard !Task.isCancelled else { return }
        let now: Found? = try? await model.service.get("/api/messages/find?q=\((written(typed) ?? "").piece)")
        if !Task.isCancelled { found = now }
    }

    private func list(_ listing: Listing) -> some View {
        let q = (written(typed) ?? "").lowercased()
        let mine = listing.conversations.filter { talk in
            q.isEmpty || talk.title.lowercased().contains(q) || found?.people.contains { $0.id == talk.with?.id } == true
        }
        let people = q.isEmpty ? [] : (found?.people ?? []).filter { one in !listing.conversations.contains { $0.with?.id == one.id } }
        // What was found a moment ago can name a room joined since.
        let rooms = (found?.rooms ?? []).filter { one in !listing.conversations.contains { $0.id == one.id } }
        return ScrollView {
            LazyVStack(alignment: .leading, spacing: 0) {
                if model.listFailed { Problem("Messages can’t be reached right now.").padding(16) }
                if q.isEmpty && !listing.invitations.isEmpty {
                    SectionLabel(listing.invitations.count == 1 ? "Invitation" : "Invitations").padding(.horizontal, 16).padding(.top, 16).padding(.bottom, 10)
                    ForEach(listing.invitations) { InvitationCard(invited: $0).padding(.horizontal, 16).padding(.bottom, 10) }
                }
                ForEach(mine) { talk in
                    Button { model.go(.conversation(talk.id)) } label: { TalkRow(talk: talk) }.buttonStyle(Pressed())
                }
                if q.isEmpty && mine.isEmpty && listing.invitations.isEmpty {
                    Quiet("No conversations yet. Use + to start one.").padding(16)
                }
                if !people.isEmpty {
                    SectionLabel("Neighbors").padding(.horizontal, 16).padding(.top, 20).padding(.bottom, 6)
                    ForEach(people) { one in
                        Button { model.go(.neighbor(one.id)) } label: { FaceRow(id: one.id, name: one.name, line: one.unit.isEmpty ? nil : "Unit \(one.unit)") }.buttonStyle(Pressed())
                    }
                }
                if !rooms.isEmpty {
                    SectionLabel(q.isEmpty ? "Open rooms you could join" : "Open rooms").padding(.horizontal, 16).padding(.top, 20).padding(.bottom, 6)
                    ForEach(rooms) { OpenRoomRow(room: $0) }
                }
                if !q.isEmpty && mine.isEmpty && people.isEmpty && rooms.isEmpty && found != nil {
                    Quiet("No neighbors or rooms match.").padding(16)
                    NotHereYet().padding(.horizontal, 16)
                }
            }
            .padding(.vertical, 6)
        }
        .scrollDismissesKeyboard(.immediately)
        .refreshable { await model.refreshList(); await look() }
    }
}

struct Pressed: ButtonStyle {
    func makeBody(configuration: Configuration) -> some View { configuration.label.contentShape(Rectangle()).background(configuration.isPressed ? Color.surfaceRecessed : .clear) }
}

private struct TalkRow: View {
    let talk: Listed
    var body: some View {
        HStack(spacing: 13) {
            Avatar(id: talk.face, name: talk.title, room: talk.isRoom, size: 48)
            VStack(alignment: .leading, spacing: 2) {
                HStack(alignment: .firstTextBaseline) {
                    Text(talk.title).font(.name).foregroundStyle(Color.textStrong).lineLimit(1)
                    Spacer(minLength: 8)
                    Text(Laid.listWhen(talk.lastAt)).font(.meta).foregroundStyle(Color.textMuted)
                }
                HStack(spacing: 8) {
                    Text(talk.line).font(.sans(15)).foregroundStyle(talk.unread > 0 ? Color.textStrong : .textMuted).lineLimit(1)
                    Spacer(minLength: 0)
                    if talk.muted { Image(systemName: "bell.slash").font(.system(size: 13)).foregroundStyle(Color.textMuted).accessibilityLabel("Muted") }
                    if talk.unread > 0 {
                        Text(talk.unread > 99 ? "99+" : "\(talk.unread)").font(.sans(12, .medium, as: .caption)).foregroundStyle(Color.highlightOn)
                            .padding(.horizontal, 6).frame(minWidth: 20, minHeight: 20).background(Color.highlight, in: Capsule()).accessibilityLabel("\(talk.unread) new")
                    }
                }
            }
        }
        .padding(.horizontal, 16).padding(.vertical, 9).accessibilityElement(children: .combine)
    }
}

struct FaceRow<End: View>: View {
    let id: String
    let name: String
    var line: String?
    var room = false
    var you = false
    @ViewBuilder var end: End
    var body: some View {
        HStack(spacing: 13) {
            Avatar(id: id, name: name, room: room)
            VStack(alignment: .leading, spacing: 1) {
                Text(you ? "\(name) (you)" : name).font(.name).foregroundStyle(Color.textStrong)
                if let line { Text(line).font(.small).foregroundStyle(Color.textMuted) }
            }
            .multilineTextAlignment(.leading)
            Spacer(minLength: 8)
            end
        }
        .padding(.horizontal, 16).padding(.vertical, 8)
    }
}
extension FaceRow where End == EmptyView {
    init(id: String, name: String, line: String? = nil, room: Bool = false) { self.init(id: id, name: name, line: line, room: room) { EmptyView() } }
}

private struct InvitationCard: View {
    @Environment(Model.self) private var model
    let invited: Invited
    @State private var busy = false
    @State private var problem = false
    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Button { model.go(.room(invited.id)) } label: {
                HStack(spacing: 13) {
                    Avatar(id: invited.id, name: invited.name, room: true, size: 48)
                    VStack(alignment: .leading, spacing: 1) {
                        Text(invited.name).font(.name).foregroundStyle(Color.textStrong)
                        Text("\(invited.invitedBy) invited you").font(.small).foregroundStyle(Color.textMuted)
                    }
                    Spacer(minLength: 0)
                }
                .multilineTextAlignment(.leading)
            }
            .buttonStyle(.plain)
            HStack(spacing: 10) {
                Button("Join") { act { await model.join(invited.id) } }.buttonStyle(Pill(small: true))
                Button("Decline") {
                    act {
                        let went = (try? await model.service.post("/api/messages/conversations/\(invited.id)/decline")) != nil
                        await model.refreshList()
                        return went
                    }
                }
                .buttonStyle(Pill(kind: .outlined, small: true))
            }
            .disabled(busy)
            if problem { Problem("That didn’t work. Try again in a moment.") }
        }
        .padding(14).background(Color.surfaceRaised, in: RoundedRectangle(cornerRadius: 14)).overlay { RoundedRectangle(cornerRadius: 14).strokeBorder(Color.borderFaint) }
    }
    private func act(_ what: @escaping () async -> Bool) {
        busy = true
        Task { problem = !(await what()); busy = false }
    }
}

struct OpenRoomRow: View {
    @Environment(Model.self) private var model
    let room: FoundRoom
    var joined: () -> Void = {}
    @State private var busy = false
    var body: some View {
        HStack(spacing: 0) {
            Button { joined(); model.go(.room(room.id)) } label: { FaceRow(id: room.id, name: room.name, line: room.purpose.isEmpty ? peopleCount(room.people) : room.purpose, room: true) }.buttonStyle(Pressed())
            Button("Join") { busy = true; Task { if await model.join(room.id) { joined() }; busy = false } }
                .buttonStyle(Pill(kind: .outlined, small: true)).disabled(busy).padding(.trailing, 16).accessibilityLabel("Join \(room.name)")
        }
    }
}

/// The last row where neighbors are looked for: an invitation for one who isn't here yet.
struct NotHereYet: View {
    @Environment(Model.self) private var model
    @State private var link: SignUpLink?
    @State private var failed = false
    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            if let link {
                ShareLink(item: InviteView.address(link), message: Text(InviteView.says)) { row("Send your invitation", "Once they’ve joined and turned on Messages, you can write to them.") }
            } else {
                Button { Task { link = try? await model.service.get("/api/membership/link"); failed = link == nil } } label: {
                    row("Don’t see them?", "They may not have joined, or may have Messages off. Invite a neighbor.")
                }
            }
            if failed { Problem("Your invitation didn’t open just now. Try again in a minute.") }
        }
        .buttonStyle(.plain)
    }
    private func row(_ title: String, _ line: String) -> some View {
        HStack(spacing: 13) {
            Glyph("mail", size: 20).foregroundStyle(Color.cobalt700).frame(width: 46, height: 46).background(Color.glyphGround, in: Circle())
            VStack(alignment: .leading, spacing: 1) {
                Text(title).font(.sans(17, .medium)).foregroundStyle(Color.textStrong)
                Text(line).font(.small).foregroundStyle(Color.textMuted)
            }
            .multilineTextAlignment(.leading)
            Spacer(minLength: 0)
        }
        .padding(.vertical, 8).contentShape(Rectangle())
    }
}

/// For a member who hasn't turned Messages on.
struct TurnOn: View {
    @Environment(Model.self) private var model
    @State private var profile = Profile()
    @State private var notify = true
    @State private var arrived = false
    @State private var busy = false
    @State private var failed = false

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 20) {
                VStack(alignment: .leading, spacing: 4) {
                    Text("Talk with your neighbors").font(.headline1).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                    Text("Message a neighbor, or join a room.").font(.reading).foregroundStyle(Color.textBody)
                }
                Entry(label: "Name", text: $profile.name).textContentType(.name)
                Entry(label: "Unit (optional)", text: $profile.unit, most: 20)
                Quiet("When Messages is on, neighbors can find you by name, or by unit if you add it. They can see your profile and write to you.")
                SwitchRow(title: "Notify me when a neighbor writes", line: "Your phone will ask you to allow it.", on: $notify)
                if failed { Problem("That didn’t go through. Try again in a moment.") }
                Button("Turn on Messages") { Task { await turnOn() } }.buttonStyle(Pill(wide: true)).disabled(busy || !arrived || written(profile.name) == nil)
            }
            .padding(16).padding(.top, 10)
        }
        .scrollDismissesKeyboard(.interactively)
        .task { await arrive() }
    }

    private func arrive() async {
        guard !arrived else { return }
        do { profile = try await model.service.get("/api/membership/profile"); arrived = true } catch is CancellationError {} catch { failed = true }
    }

    private func turnOn() async {
        busy = true
        failed = false
        defer { busy = false }
        do {
            try await model.service.post("/api/membership/profile", profile)
            try await model.service.post("/api/membership/messages", ["on": true])
        } catch { return failed = true }
        if notify { await model.phone.ask() }
        await model.arrive()
    }
}
