import SwiftUI

/// Who a message is to: a neighbor, or a room. All of them are here to look through, and typing narrows them.
struct NewMessage: View {
    @Environment(Model.self) private var model
    @Environment(\.dismiss) private var dismiss
    @State private var typed = ""
    @State private var all: Found?
    @State private var failed = false
    @State private var problem = false

    var body: some View {
        NavigationStack {
            VStack(spacing: 0) {
                SearchBox(prompt: "A neighbor, a unit or a room", text: $typed).padding(.horizontal, 12).padding(.bottom, 12).background(Color.cobalt)
                ScrollView { rows.padding(.vertical, 6) }.scrollDismissesKeyboard(.immediately)
            }
            .pageBar("New message")
            .toolbar { BarItem(place: .cancellationAction) { Button("Close", systemImage: "xmark") { dismiss() } } }
            .task { await arrive() }
        }
    }

    private func arrive() async {
        failed = false
        do { all = try await model.service.get("/api/messages/find?all=true") } catch { failed = true }
    }

    @ViewBuilder private var rows: some View {
        let q = (written(typed) ?? "").lowercased()
        let unit = q.replacing(/^(unit\b|apt\b\.?|#)\s*(?=\S)/, with: "")
        let talks = model.listing?.conversations ?? []
        let mine = talks.filter { $0.isRoom && (q.isEmpty || "\($0.name)\n\($0.purpose)".lowercased().contains(q)) }
        let others = (all?.rooms ?? []).filter { room in (q.isEmpty || "\(room.name)\n\(room.purpose)".lowercased().contains(q)) && !talks.contains { $0.id == room.id } }
        let people = (all?.people ?? []).filter { q.isEmpty || $0.name.lowercased().contains(q) || (!$0.unit.isEmpty && $0.unit.lowercased().hasPrefix(unit)) }
        LazyVStack(alignment: .leading, spacing: 0) {
            if failed { Problem("Your neighbors can’t be reached right now. Try again in a moment.").padding(16) }
            if problem { Problem("That didn’t work. Try again in a moment.").padding(16) }
            if all != nil && !q.isEmpty && mine.isEmpty && others.isEmpty && people.isEmpty { Quiet("No neighbors or rooms match.").padding(16) }
            if q.isEmpty || !(mine.isEmpty && others.isEmpty) || people.isEmpty {
                SectionLabel("Rooms").padding(.horizontal, 16).padding(.top, 12).padding(.bottom, 6)
                ForEach(mine) { room in
                    Button { dismiss(); model.jump(.page(.conversation(room.id))) } label: {
                        FaceRow(id: room.id, name: room.name, line: room.purpose.isEmpty ? peopleCount(room.people) : room.purpose, room: true)
                    }
                    .buttonStyle(Pressed())
                }
                ForEach(others) { OpenRoomRow(room: $0) { dismiss() } }
                NavigationLink { NewRoom { dismiss() }.goesBack() } label: {
                    HStack(spacing: 13) {
                        Image(systemName: "plus").font(.system(size: 19)).foregroundStyle(Color.textLink).frame(width: 46, height: 46).background(Color.surfaceRecessed, in: RoundedRectangle(cornerRadius: 10))
                        VStack(alignment: .leading, spacing: 1) {
                            Text("Start a room").font(.sans(17, .medium)).foregroundStyle(Color.textStrong)
                            Text("Don’t see the one you want?").font(.small).foregroundStyle(Color.textMuted)
                        }
                        Spacer()
                    }
                    .padding(.horizontal, 16).padding(.vertical, 8)
                }
                .buttonStyle(Pressed())
            }
            if all != nil {
                SectionLabel("Neighbors").padding(.horizontal, 16).padding(.top, 20).padding(.bottom, 6)
                ForEach(people) { one in
                    Button { Task { if await model.write(to: one.id) { dismiss() } else { problem = true } } } label: {
                        FaceRow(id: one.id, name: one.name, line: one.unit.isEmpty ? nil : "Unit \(one.unit)")
                    }
                    .buttonStyle(Pressed())
                }
                NotHereYet().padding(.horizontal, 16)
            } else if !failed { ProgressView().frame(maxWidth: .infinity).padding(30) }
        }
    }
}

struct NewRoom: View {
    @Environment(Model.self) private var model
    let started: () -> Void
    @State private var name = ""
    @State private var purpose = ""
    @State private var open = true
    @State private var invite: [Person] = []
    @State private var failed = false
    @State private var busy = false

    private struct Given: Encodable { var name: String; var purpose: String; var open: Bool; var invite: [String] }

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 22) {
                Entry(label: "Name", hint: "Dog owners", text: $name, most: 60)
                Entry(label: "What it’s for (optional)", hint: "Walks, sitters and the dog run", text: $purpose, most: 140)
                VStack(alignment: .leading, spacing: 8) {
                    Text("Who can join").font(.rowStrong).foregroundStyle(Color.textStrong)
                    choice(true, "Any resident", "It can be found by name, and anyone who joins reads what was said before.")
                    choice(false, "By invitation", "Only the people in it know it’s there. You invite them, and they read only what is said after they join.")
                }
                PeoplePicker(label: "Invite neighbors (optional)", chosen: $invite)
                if failed { Problem("The room wasn’t started. Try again.") }
                Button("Start the room") { Task { await start() } }.buttonStyle(Pill(wide: true)).disabled(busy || written(name) == nil)
            }
            .padding(16).padding(.top, 8)
        }
        .scrollDismissesKeyboard(.interactively).pageBar("New room")
    }

    private func choice(_ value: Bool, _ title: String, _ line: String) -> some View {
        Button { open = value } label: {
            HStack(alignment: .top, spacing: 12) {
                Image(systemName: open == value ? "largecircle.fill.circle" : "circle").font(.system(size: 21)).foregroundStyle(open == value ? Color.accentFill : .textMuted)
                VStack(alignment: .leading, spacing: 2) {
                    Text(title).font(.sans(17)).foregroundStyle(Color.textStrong)
                    Text(line).font(.small).foregroundStyle(Color.textMuted)
                }
                Spacer(minLength: 0)
            }
            .multilineTextAlignment(.leading).padding(14).background(Color.surfaceRaised, in: RoundedRectangle(cornerRadius: 12))
            .overlay { RoundedRectangle(cornerRadius: 12).strokeBorder(open == value ? Color.accentFill : .borderDefault) }
        }
        .buttonStyle(.plain).accessibilityAddTraits(open == value ? .isSelected : [])
    }

    private func start() async {
        busy = true
        failed = false
        defer { busy = false }
        guard let room: Started = try? await model.service.ask("/api/messages/rooms", Given(name: name, purpose: purpose, open: open, invite: invite.map(\.id))) else { return failed = true }
        await model.refreshList()
        started()
        model.jump(.page(.conversation(room.id)))
    }
}

/// Finds neighbors by name or unit, and keeps the ones chosen.
struct PeoplePicker: View {
    @Environment(Model.self) private var model
    let label: String
    @Binding var chosen: [Person]
    var without: [String] = []
    @State private var typed = ""
    @State private var found: [FoundPerson]?

    var body: some View {
        VStack(alignment: .leading, spacing: 10) {
            Entry(label: label, hint: "Name or unit", text: $typed).autocorrectionDisabled()
            ForEach(chosen) { one in
                HStack(spacing: 10) {
                    Avatar(id: one.id, name: one.name, size: 30)
                    Text(one.name).font(.sans(16)).foregroundStyle(Color.textStrong)
                    Spacer()
                    Button { chosen.removeAll { $0.id == one.id } } label: { Image(systemName: "xmark").font(.system(size: 13, weight: .medium)).frame(width: 44, height: 44) }
                        .foregroundStyle(Color.textMuted).accessibilityLabel("Remove \(one.name)")
                }
                .padding(.leading, 8).background(Color.cobalt050, in: Capsule())
            }
            if let offered {
                if offered.isEmpty { Quiet("No neighbors match.") }
                ForEach(offered) { one in
                    Button { chosen.append(Person(id: one.id, name: one.name)); typed = "" } label: { FaceRow(id: one.id, name: one.name, line: one.unit.isEmpty ? nil : "Unit \(one.unit)").padding(.horizontal, -16) }.buttonStyle(Pressed())
                }
            }
        }
        .task(id: typed) {
            guard let q = written(typed) else { return found = nil }
            try? await Task.sleep(for: .milliseconds(150))
            guard !Task.isCancelled, let now: Found = try? await model.service.get("/api/messages/find?q=\(q.piece)"), !Task.isCancelled else { return }
            found = now.people
        }
    }

    private var offered: [FoundPerson]? {
        written(typed) == nil ? nil : found?.filter { one in !without.contains(one.id) && !chosen.contains { $0.id == one.id } }
    }
}
