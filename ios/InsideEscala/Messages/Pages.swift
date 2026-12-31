import SwiftUI

/// The top of a room's or a person's page: cobalt, with their mark over its edge.
private struct Cover<Acts: View>: View {
    let id: String
    let name: String
    var room = false
    @ViewBuilder var acts: Acts
    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            Color.cobalt.frame(height: 52).overlay(alignment: .bottom) { Ornament().frame(width: 180).foregroundStyle(Color.cobalt200.opacity(0.3)).padding(.leading, 60).offset(y: 1) }.clipped()
                .background(alignment: .bottom) { Color.cobalt.frame(height: 900) }
            HStack(alignment: .bottom, spacing: 10) {
                Avatar(id: id, name: name, room: room, size: 78)
                    .overlay { if room { RoundedRectangle(cornerRadius: 17).strokeBorder(Color.surfaceFlat, lineWidth: 4) } else { Circle().strokeBorder(Color.surfaceFlat, lineWidth: 4) } }
                Spacer(minLength: 0)
                HStack(spacing: 10) { acts }.offset(y: 6)
            }
            .padding(.horizontal, 16).padding(.top, -38)
        }
    }
}

struct Fact: View {
    let icon: String
    let text: String
    var url: URL?
    var body: some View {
        HStack(alignment: .firstTextBaseline, spacing: 14) {
            Image(systemName: icon).font(.system(size: 17)).foregroundStyle(Color.textMuted).frame(width: 24).accessibilityHidden(true)
            if let url { Link(text, destination: url).font(.sans(16)).foregroundStyle(Color.textLink) } else { Text(text).font(.sans(16)).foregroundStyle(Color.textBody) }
            Spacer(minLength: 0)
        }
        .padding(.horizontal, 16).padding(.vertical, 13)
    }
}

struct RoomView: View {
    private enum Asking { case edit, invite }
    @Environment(Model.self) private var model
    let id: String
    @State private var room: RoomPage?
    @State private var failed = false
    @State private var problem = false
    @State private var asking: Asking?
    @State private var leaving = false
    @State private var asked = false
    @State private var busy = false

    private var api: String { "/api/messages/conversations/\(id)" }
    private var talk: Listed? { model.listing?.conversations.first { $0.id == id } }

    var body: some View {
        ScrollView {
            if let room { page(room) } else { Arriving(failed: failed, what: "The room") { await arrive() } }
        }
        .pageBar()
        .task { await arrive() }
        .toolbar {
            if let room, !room.role.isEmpty {
                BarItem(place: .topBarTrailing) {
                    Menu("More", systemImage: "ellipsis") {
                        if room.role == "owner" { Button("Edit room", systemImage: "pencil") { asking = .edit } }
                        Button("Leave room", systemImage: "rectangle.portrait.and.arrow.right", role: .destructive) { leaving = true }
                    }
                }
            }
        }
        .sheet(isPresented: Binding { asking != nil } set: { if !$0 { asking = nil } }) {
            if let room {
                if asking == .edit { EditRoom(room: room) { await arrive(); await model.refreshList() } } else {
                    InviteToRoom(room: room) { asked = true }
                }
            }
        }
        .alert("Leave \(room?.name ?? "")?", isPresented: $leaving) {
            Button("Leave", role: .destructive) { act("leave") { model.forget(talk: id); await model.refreshList() } }
            Button("Stay", role: .cancel) {}
        } message: {
            if let room {
                Text(room.count == 1 && !room.standing ? "You’re the only one in it. If you leave, the room and everything said in it are gone."
                     : room.open ? "You can join again whenever you like." : "You’d need a new invitation to come back.")
            }
        }
    }

    private func arrive() async {
        do { room = try await model.service.get("/api/messages/rooms/\(id)"); failed = false } catch is CancellationError {} catch { failed = true; model.heard(error) }
    }

    private func act(_ what: String, then: @escaping () async -> Void) {
        busy = true
        problem = false
        Task {
            if (try? await model.service.post("\(api)/\(what)")) != nil { await then() } else { problem = true }
            busy = false
        }
    }

    @ViewBuilder private func page(_ room: RoomPage) -> some View {
        let isIn = !room.role.isEmpty
        VStack(alignment: .leading, spacing: 16) {
            Cover(id: room.id, name: room.name, room: true) {
                if isIn {
                    Button("Message") { model.jump(.page(.conversation(id))) }.buttonStyle(Pill(small: true))
                    if room.open || room.role == "owner" { Button("Invite") { asked = false; asking = .invite }.buttonStyle(Pill(kind: .outlined, small: true)) }
                } else {
                    Button("Join") { busy = true; Task { problem = !(await model.join(id)); busy = false } }.buttonStyle(Pill(small: true)).disabled(busy)
                    if room.invitedBy != nil {
                        Button("Decline") { act("decline") { await model.refreshList(); model.paths[.messages] = [] } }.buttonStyle(Pill(kind: .outlined, small: true)).disabled(busy)
                    }
                }
            }
            VStack(alignment: .leading, spacing: 16) {
                VStack(alignment: .leading, spacing: 4) {
                    Text(room.name).font(.headline1).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                    if !room.purpose.isEmpty { Text(room.purpose).font(.reading).foregroundStyle(Color.textBody) }
                }
                if problem { Problem("That didn’t work. Try again in a moment.") }
                if asked { Quiet("Invited. They join if they accept.") }
                Card {
                    if isIn, let talk { NotifyRow(talk: talk) }
                    if !isIn, let by = room.invitedBy { Fact(icon: "envelope", text: "\(by) invited you") }
                    Fact(icon: room.open ? "door.left.hand.open" : "door.left.hand.closed",
                         text: room.open ? "Open to any resident. Anyone who joins can read what was said before." : "By invitation. People who join read only what is said after they come in.")
                    if !isIn && room.count > 0 { Fact(icon: "person.2", text: peopleCount(room.count)) }
                }
                if isIn { SectionLabel(peopleCount(room.people.count)).padding(.top, 4) }
            }
            .padding(.horizontal, 16)
            if isIn {
                LazyVStack(spacing: 0) {
                    ForEach(room.people) { one in
                        let me = one.id == model.me?.id
                        Button { model.go(me ? .account : .neighbor(one.id)) } label: {
                            FaceRow(id: one.id, name: one.name, you: me) {
                                if one.role == "owner" { Text("Owner").font(.small).foregroundStyle(Color.textMuted) }
                                Chevron()
                            }
                        }
                        .buttonStyle(Pressed())
                    }
                }
                .padding(.top, -10)
            }
        }
        .padding(.bottom, 24)
    }
}

/// Whether this conversation tells the phone of what is said.
struct NotifyRow: View {
    @Environment(Model.self) private var model
    let talk: Listed
    @State private var problem = false
    var body: some View {
        VStack(spacing: 6) {
            Toggle(isOn: Binding { !talk.muted } set: { on in Task { problem = !(await model.talk(talk.id).mute(!on)) } }) {
                HStack(spacing: 14) {
                    Image(systemName: talk.muted ? "bell.slash" : "bell").font(.system(size: 17)).foregroundStyle(Color.textMuted).frame(width: 24).accessibilityHidden(true)
                    Text("Notifications").font(.sans(17)).foregroundStyle(Color.textStrong)
                }
            }
            .tint(.accentFill)
            if problem { Problem("That didn’t work. Try again in a moment.") }
        }
        .padding(.horizontal, 16).padding(.vertical, 10)
    }
}

private struct EditRoom: View {
    @Environment(Model.self) private var model
    @Environment(\.dismiss) private var dismiss
    let room: RoomPage
    let done: () async -> Void
    @State private var name = ""
    @State private var purpose = ""
    @State private var failed = false
    @State private var busy = false
    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 20) {
                    Entry(label: "Name", hint: "The room’s name", text: $name, most: 60)
                    Entry(label: "What it’s for", text: $purpose, most: 140)
                    if failed { Problem("That didn’t work. Try again in a moment.") }
                }
                .padding(16)
            }
            .pageBar("Edit room")
            .toolbar {
                BarItem(place: .cancellationAction) { Button { dismiss() } label: { Label { Text("Cancel") } icon: { Glyph("x", size: 20) } } }
                BarItem(place: .confirmationAction) { Button("Save") { Task { await save() } }.disabled(busy || written(name) == nil) }
            }
        }
        .onAppear { name = room.name; purpose = room.purpose }
    }
    private func save() async {
        busy = true
        defer { busy = false }
        guard (try? await model.service.post("/api/messages/rooms/\(room.id)", ["name": written(name) ?? "", "purpose": written(purpose) ?? ""])) != nil else { return failed = true }
        await done()
        dismiss()
    }
}

private struct InviteToRoom: View {
    @Environment(Model.self) private var model
    @Environment(\.dismiss) private var dismiss
    let room: RoomPage
    let done: () -> Void
    @State private var chosen: [Person] = []
    @State private var failed = false
    @State private var busy = false
    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 20) {
                    PeoplePicker(label: "Invite neighbors", chosen: $chosen, without: room.people.map(\.id))
                    if failed { Problem("That didn’t work. Try again in a moment.") }
                    Button(chosen.count > 1 ? "Send \(chosen.count) invitations" : "Send the invitation") { Task { await send() } }.buttonStyle(Pill(wide: true)).disabled(busy || chosen.isEmpty)
                }
                .padding(16)
            }
            .pageBar(room.name)
            .toolbar { BarItem(place: .cancellationAction) { Button { dismiss() } label: { Label { Text("Cancel") } icon: { Glyph("x", size: 20) } } } }
        }
    }
    private func send() async {
        busy = true
        defer { busy = false }
        guard (try? await model.service.post("/api/messages/conversations/\(room.id)/invite", ["people": chosen.map(\.id)])) != nil else { return failed = true }
        done()
        dismiss()
    }
}

struct NeighborView: View {
    @Environment(Model.self) private var model
    let id: String
    @State private var card: Neighbor?
    @State private var failed = false
    @State private var problem = false
    @State private var blocking = false

    var body: some View {
        ScrollView {
            if let card { page(card) } else { Arriving(failed: failed, what: "Their profile") { await arrive() } }
        }
        .pageBar()
        .task { await arrive() }
        .toolbar {
            if let card, !card.blocked {
                BarItem(place: .topBarTrailing) {
                    Menu("More", systemImage: "ellipsis") { Button("Block \(firstName(card.name))", systemImage: "hand.raised", role: .destructive) { blocking = true } }
                }
            }
        }
        .alert("Block \(firstName(card?.name ?? ""))?", isPresented: $blocking) {
            Button("Block", role: .destructive) { Task { await block(true) } }
            Button("Cancel", role: .cancel) {}
        } message: { Text("You won’t see what they write. They aren’t told.") }
    }

    private func arrive() async {
        do { card = try await model.service.get("/api/messages/people/\(id)"); failed = false } catch is CancellationError {} catch { failed = true; model.heard(error) }
    }
    private func block(_ on: Bool) async {
        problem = (try? await model.service.post("/api/messages/people/\(id)/\(on ? "block" : "unblock")")) == nil
        await arrive()
        await model.refreshList()
    }

    private func page(_ card: Neighbor) -> some View {
        VStack(alignment: .leading, spacing: 16) {
            Cover(id: card.id, name: card.name) {
                if card.blocked { Button("Unblock") { Task { await block(false) } }.buttonStyle(Pill(kind: .outlined, small: true)) } else {
                    Button("Message") { Task { problem = !(await model.write(to: id)) } }.buttonStyle(Pill(small: true))
                }
            }
            VStack(alignment: .leading, spacing: 16) {
                VStack(alignment: .leading, spacing: 4) {
                    Text(card.name).font(.headline1).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                    if !card.about.isEmpty { Text(card.about).font(.reading).foregroundStyle(Color.textBody) }
                    if card.blocked { Quiet("You’ve blocked \(firstName(card.name)). You don’t see what they write, and they aren’t told.") }
                }
                if problem { Problem("That didn’t work. Try again in a moment.") }
                let talk = model.listing?.conversations.first { $0.with?.id == id }
                if talk != nil || !card.unit.isEmpty || !card.email.isEmpty || !card.phone.isEmpty {
                    Card {
                        if let talk, !card.blocked { NotifyRow(talk: talk) }
                        if !card.unit.isEmpty { Fact(icon: "door.left.hand.closed", text: "Unit \(card.unit)") }
                        if !card.email.isEmpty { Fact(icon: "envelope", text: card.email, url: URL(string: "mailto:\(card.email)")) }
                        if !card.phone.isEmpty { Fact(icon: "phone", text: card.phone, url: URL(string: "tel:\(card.phone.filter { $0.isNumber || $0 == "+" })")) }
                    }
                }
                if !card.rooms.isEmpty { SectionLabel("Rooms you’re both in").padding(.top, 4) }
            }
            .padding(.horizontal, 16)
            VStack(spacing: 0) {
                ForEach(card.rooms) { room in
                    Button { model.go(.conversation(room.id)) } label: { FaceRow(id: room.id, name: room.name, line: room.purpose.isEmpty ? nil : room.purpose, room: true) { Chevron() } }.buttonStyle(Pressed())
                }
            }
            .padding(.top, -10)
        }
        .padding(.bottom, 24)
    }
}
