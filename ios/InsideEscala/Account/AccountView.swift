import SwiftUI

struct AccountView: View {
    @Environment(Model.self) private var model
    @Environment(\.openURL) private var openURL
    @State private var wants: Wants?
    @State private var showsWords = Model.shared.kept?.showsWords ?? true
    @State private var problem = false
    @State private var deleting = false
    @State private var leaving = false

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 14) {
                HStack(spacing: 16) {
                    Avatar(id: model.me?.id ?? "", name: model.me?.name ?? "", size: 62)
                    VStack(alignment: .leading, spacing: 1) {
                        Text(model.me?.name ?? "").font(.title1).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                        Text(model.me?.messages == true ? "Neighbors can find you" : "Messages is off").font(.small).foregroundStyle(Color.textMuted)
                    }
                }
                Card {
                    NavigationLink { ProfileView().goesBack() } label: { CardRow(title: "Profile", line: "Messages on or off, and what neighbors see of you") }
                    NavigationLink { InviteView().goesBack() } label: { CardRow(title: "Invite a neighbor", line: "Your invitation, ready to send") }
                    NavigationLink { SuggestionBox().goesBack() } label: { CardRow(title: "Suggestion box", line: "What would make living at Escala better?") }
                    Button { openURL(model.service.server.appending(path: "surveys")) } label: { CardRow(title: "Surveys", line: "Opens on the web") }
                }
                .buttonStyle(.plain)
                SectionLabel("Notifications").padding(.top, 8)
                notifications
                if problem { Problem("That didn’t go through. Try again in a moment.") }
                SectionLabel("About Inside Escala").padding(.top, 8)
                Card {
                    ForEach([("About", "about"), ("Terms of use", "terms"), ("Privacy", "privacy"), ("Accessibility", "accessibility")], id: \.1) { name, path in
                        Button { openURL(model.service.server.appending(path: path)) } label: { CardRow(title: name) }
                    }
                }
                .buttonStyle(.plain)
                Card {
                    Button { leaving = true } label: { CardRow(title: "Sign out", goes: false) }
                    Button { deleting = true } label: { CardRow(title: "Delete my account", tone: .critical, goes: false) }
                }
                .buttonStyle(.plain).padding(.top, 8)
                Text("Version \(Bundle.main.object(forInfoDictionaryKey: "CFBundleShortVersionString") as? String ?? "")").font(.meta).foregroundStyle(Color.textMuted).frame(maxWidth: .infinity)
            }
            .padding(16)
        }
        .pageBar("Your account")
        .task { await model.phone.look(); wants = try? await model.service.get("/api/phones/wants"); problem = wants == nil && !Task.isCancelled }
        .deletesAccount($deleting)
        .alert("Sign out?", isPresented: $leaving) { Button("Sign out") { Task { await model.signOut() } }; Button("Cancel", role: .cancel) {} }
    }

    @ViewBuilder private var notifications: some View {
        switch model.phone.allowed {
        case .notDetermined:
            Card { Button { Task { await model.phone.ask() } } label: { CardRow(title: "Turn on notifications", line: "Your phone will ask you to allow them.") }.buttonStyle(.plain) }
        case .denied:
            Card {
                Button { if let url = URL(string: UIApplication.openNotificationSettingsURLString) { openURL(url) } } label: { CardRow(title: "Notifications are off", line: "Turn them on for Inside Escala in your phone’s Settings.") }.buttonStyle(.plain)
            }
        default:
            Card {
                row("Messages", "Private messages, rooms and invitations", \.messages)
                SwitchRow(title: "Show the words when locked", line: "Off, a notification says only who wrote", on: $showsWords)
                    .padding(.horizontal, 16).padding(.vertical, 10).onChange(of: showsWords) { model.kept?.showsWords = showsWords; UserDefaults.standard.set(showsWords, forKey: "showsWords") }
                row("News", "When something new is out", \.news)
                row("Governance", "The day before a meeting, and when its minutes are in", \.governance)
            }
        }
    }

    private func row(_ title: String, _ line: String, _ what: WritableKeyPath<Wants, Bool>) -> some View {
        SwitchRow(title: title, line: line, on: Binding { wants?[keyPath: what] ?? true } set: { on in
            guard let before = wants else { return }
            var now = before
            now[keyPath: what] = on
            wants = now
            Task { problem = (try? await model.service.post("/api/phones/wants", now)) == nil; if problem { wants = before } }
        })
        .disabled(wants == nil).padding(.horizontal, 16).padding(.vertical, 10)
    }
}

extension View {
    func deletesAccount(_ asking: Binding<Bool>) -> some View { modifier(DeletesAccount(asking: asking)) }
}

private struct DeletesAccount: ViewModifier {
    @Environment(Model.self) private var model
    @Binding var asking: Bool
    @State private var failed = false
    func body(content: Content) -> some View {
        content
            .alert("Delete your account?", isPresented: $asking) {
                Button("Delete my account", role: .destructive) { Task { await delete() } }
                Button("Keep my account", role: .cancel) {}
            } message: {
                Text("This deletes your Inside Escala account for good and signs you out. Your profile and everything you’ve written in Messages go with it.\n\nYour private conversations are deleted for the other person too.\n\nSurvey answers and suggestions stay. They’re kept without your name, so we can’t tell which were yours.\n\nIf you’ve used Sign in with Apple, Apple keeps Inside Escala on its list until you remove it. In your phone’s Settings, tap your name, then Sign in with Apple.")
            }
            .alert("The account wasn’t deleted. Try again in a moment.", isPresented: $failed) { Button("OK") {} }
    }
    private func delete() async {
        do { try await model.service.post("/api/me/delete") } catch Trouble.answered(401) {} catch { return failed = true }
        model.leave()
    }
}

struct ProfileView: View {
    @Environment(Model.self) private var model
    @State private var kept: Profile?
    @State private var words = Profile()
    @State private var failed = false
    @State private var problem = ""
    @State private var stuck = false
    @State private var busy = false

    var body: some View {
        ScrollView {
            if kept != nil {
                VStack(alignment: .leading, spacing: 20) {
                    HStack { Spacer(); Avatar(id: model.me?.id ?? "", name: words.name, size: 86); Spacer() }
                    let on = model.me?.messages == true
                    Card {
                        SwitchRow(title: "Messages", line: on ? "Neighbors can find you, see your profile and write to you." : "Neighbors can’t find you, see your profile or write to you. Your rooms and conversations are kept for when you turn it on.",
                                  on: Binding { on } set: { next in Task { await turn(next) } }).padding(.horizontal, 16).padding(.vertical, 10).disabled(busy)
                    }
                    if stuck { Problem("That didn’t go through. Try again in a moment.") }
                    Entry(label: "Name", hint: "Your name", text: $words.name).textContentType(.name)
                    Entry(label: "About you", hint: "A line about you", text: $words.about)
                    Entry(label: "Unit", hint: "Unit number", text: $words.unit, most: 20)
                    Entry(label: "Email", hint: "Email", text: $words.email, most: 254).textContentType(.emailAddress).keyboardType(.emailAddress).textInputAutocapitalization(.never).autocorrectionDisabled()
                    Entry(label: "Phone", hint: "Phone", text: $words.phone, most: 30).textContentType(.telephoneNumber).keyboardType(.phonePad)
                    Quiet("Neighbors see whatever you fill in here while Messages is on.")
                    if !problem.isEmpty { Problem(problem) }
                }
                .padding(16)
            } else { Arriving(failed: failed, what: "Your profile") { await arrive() } }
        }
        .scrollDismissesKeyboard(.interactively).pageBar("Profile")
        .toolbar { BarItem(place: .confirmationAction) { Button("Save") { Task { await save() } }.disabled(busy || kept == nil || words == kept || written(words.name) == nil) } }
        .task { await arrive() }
    }

    private func arrive() async {
        guard kept == nil else { return }
        do { let now: Profile = try await model.service.get("/api/membership/profile"); (kept, words) = (now, now) } catch is CancellationError {} catch { failed = true }
    }
    private func turn(_ on: Bool) async {
        busy = true
        stuck = (try? await model.service.post("/api/membership/messages", ["on": on])) == nil
        busy = false
        if !stuck { await model.arrive() }
    }
    private func save() async {
        busy = true
        problem = ""
        defer { busy = false }
        do {
            try await model.service.post("/api/membership/profile", words)
            let now: Profile = try await model.service.get("/api/membership/profile")
            (kept, words) = (now, now)
            await model.arrive()
        } catch { problem = (error as? Trouble)?.status == 400 ? "Check the email address and try again." : "Your changes weren’t saved. Try again in a moment." }
    }
}

struct InviteView: View {
    @Environment(Model.self) private var model
    @State private var link: SignUpLink?
    @State private var failed = false
    @State private var problem = false
    @State private var copied = false
    @State private var replacing = false
    @State private var busy = false

    static let says = "Come join me on Inside Escala. It’s a place for neighbors to get to know each other, swap recommendations, and hear what’s going on in the building. Here’s your invitation:"
    static func address(_ link: SignUpLink) -> URL { Model.server.appending(path: "join/\(link.code)") }

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 18) {
                Text("Who should be here?").font(.headline1).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                Text("Inside Escala grows by invitation, one neighbor to another. Send yours to anyone in the building you’d like to see here.").font(.reading).foregroundStyle(Color.textBody)
                if let link { yours(link) } else { Arriving(failed: failed, what: "Your invitation") { await arrive() } }
            }
            .padding(16)
        }
        .pageBar("Invite a neighbor")
        .task { await arrive() }
        .alert("Make a new link?", isPresented: $replacing) {
            Button("Make a new link") { Task { if let new: SignUpLink = try? await model.service.ask("/api/membership/link/new") { link = new; copied = false } else { problem = true } } }
            Button("Keep this one", role: .cancel) {}
        } message: { Text("The link you have now stops working for everyone you’ve sent it to. Neighbors who have already joined stay.") }
    }

    private func arrive() async { do { link = try await model.service.get("/api/membership/link") } catch is CancellationError {} catch { failed = true } }

    @ViewBuilder private func yours(_ link: SignUpLink) -> some View {
        let address = Self.address(link)
        VStack(alignment: .leading, spacing: 14) {
            let shown = Text(address.absoluteString.replacing(#/^https?:///#, with: "")).foregroundStyle(Color.textLink)
            Text("\(Self.says) \(shown)").font(.sans(16)).foregroundStyle(Color.textBody)
            ShareLink(item: address, message: Text(Self.says)) { Text("Share") }.buttonStyle(Pill(wide: true))
            Button(copied ? "Copied" : "Copy link only") { UIPasteboard.general.url = address; copied = true }.buttonStyle(Pill(kind: .outlined, wide: true))
        }
        .padding(16).background(Color.surfaceRaised, in: RoundedRectangle(cornerRadius: 16)).overlay { RoundedRectangle(cornerRadius: 16).strokeBorder(Color.borderFaint) }
        if !link.name.isEmpty {
            SwitchRow(title: "Show my name", line: link.named ? "Anyone with your link will see that it’s from \(link.name)." : "It will say it’s from a neighbor.", on: Binding { link.named } set: { on in Task { await name(on) } }).disabled(busy)
        }
        if problem { Problem("That didn’t go through. Try again in a moment.") }
        if link.joined > 0 { Quiet(link.joined == 1 ? "One neighbor has joined with your invitation." : "\(link.joined) neighbors have joined with your invitation.") }
        VStack(alignment: .leading, spacing: 0) {
            Quiet("Sent it to the wrong person? Make a new link and this one stops working.")
            Button("Make a new link") { replacing = true }.font(.rowStrong).frame(minHeight: 44)
        }
    }

    private func name(_ on: Bool) async {
        busy = true
        problem = (try? await model.service.post("/api/membership/link/named", ["on": on])) == nil
        if !problem { link?.named = on }
        busy = false
    }
}

struct SuggestionBox: View {
    @Environment(Model.self) private var model
    @State private var note = ""
    @State private var sent = false
    @State private var problem = ""
    @State private var busy = false
    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                Text("What would make living at Escala better?").font(.headline1).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                TextField("", text: $note, prompt: Text("Write a note.").foregroundStyle(Color.textMuted), axis: .vertical).font(.reading).lineLimit(6...16).padding(14).background(Color.surfaceRaised, in: RoundedRectangle(cornerRadius: 16))
                    .overlay { RoundedRectangle(cornerRadius: 16).strokeBorder(Color.borderStrong) }.onChange(of: note) { if note.count > 4000 { note = String(note.prefix(4000)) }; if !note.isEmpty { sent = false; problem = "" } }
                if sent { Text("Your note is in.").font(.rowStrong).foregroundStyle(Color.secondaryStrong) } else { Quiet("We don’t keep your name with your note. To stay anonymous, leave out your name and unit.") }
                if !problem.isEmpty { Problem(problem) }
                Button("Send") { Task { await send() } }.buttonStyle(Pill(wide: true)).disabled(busy || written(note) == nil)
            }
            .padding(16)
        }
        .scrollDismissesKeyboard(.interactively).pageBar("Suggestion box")
    }
    private func send() async {
        busy = true
        defer { busy = false }
        do { try await model.service.post("/api/notes", ["note": note]); note = ""; sent = true } catch {
            problem = (error as? Trouble)?.status == 429 ? "The box has had a lot from here today. Try again tomorrow." : "Your note didn’t go through. Try again in a moment."
        }
    }
}
