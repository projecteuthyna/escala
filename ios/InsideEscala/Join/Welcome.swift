import SwiftUI

/// The first page, for someone not signed in.
struct Welcome: View {
    @Environment(Model.self) private var model
    @State private var signIn = SignIn()
    @State private var problem = ""
    @State private var busy = false
    @State private var creating = false

    var body: some View {
        ScrollView {
            VStack(spacing: 0) {
                Image("wordmark").resizable().scaledToFit().frame(width: 140).padding(.top, 36).accessibilityLabel("Inside Escala")
                Spacer(minLength: 28)
                VStack(spacing: 24) {
                    Ornament().frame(width: 270).foregroundStyle(Color.cobalt200.opacity(0.55))
                    Text("Talk with your neighbors.").font(.serif(40, as: .largeTitle)).multilineTextAlignment(.center).accessibilityAddTraits(.isHeader)
                    Ornament(bottom: true).frame(width: 270).foregroundStyle(Color.cobalt200.opacity(0.55))
                    Text("Swap recommendations, and hear what’s going on in the building.").font(.reading).foregroundStyle(Color.cobalt200).multilineTextAlignment(.center)
                }
                Spacer(minLength: 28)
                VStack(spacing: 14) {
                    if !problem.isEmpty { Text(problem).font(.sans(15)).multilineTextAlignment(.center) }
                    Button("Sign in") { Task { await go(creating: false) } }.buttonStyle(Pill(kind: .inverse, wide: true)).disabled(busy)
                    HStack(spacing: 5) {
                        Text("Have an invitation?").foregroundStyle(Color.cobalt200)
                        Button { creating = true } label: { Text("Create an account").underline().fontWeight(.medium).frame(minHeight: 44) }
                    }
                    .font(.sans(16))
                }
            }
            .padding(.horizontal, 24).padding(.bottom, 16)
            .containerRelativeFrame(.vertical, alignment: .center) { height, _ in height }
            .frame(maxWidth: 480).frame(maxWidth: .infinity)
        }
        .scrollBounceBehavior(.basedOnSize)
        .foregroundStyle(Color.marble050)
        .background(Color.cobalt.ignoresSafeArea())
        .preferredColorScheme(.dark)
        .sheet(isPresented: $creating) {
            Invitation { Task { await go(creating: true) } } signIn: { Task { await go(creating: false) } }
        }
        .onChange(of: model.invitation, initial: true) { if model.invitation != nil { creating = true } }
    }

    private func go(creating: Bool) async {
        busy = true
        problem = ""
        defer { busy = false }
        do {
            await model.signedIn(try await signIn.token(creating: creating, at: Model.server))
        } catch SignIn.Ended.left {
        } catch {
            problem = "Signing in didn’t work just now. Try again in a moment."
        }
    }
}

/// An invitation, before there is an account: its code is checked first, so no one signs up for nothing.
struct Invitation: View {
    @Environment(Model.self) private var model
    @Environment(\.dismiss) private var dismiss
    let create: () -> Void
    let signIn: () -> Void
    @State private var typed = ""
    @State private var problem = ""
    @State private var busy = false
    @State private var by: String?
    @State private var good = false

    var body: some View {
        NavigationStack {
            ScrollView {
                VStack(alignment: .leading, spacing: 20) {
                    Text(good ? "\(by ?? "A neighbor") invited you to Inside Escala." : "Create an account.").font(.headline1).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                    Text(good ? "Get to know your neighbors, swap recommendations, and hear what’s going on in the building."
                              : "Inside Escala is by invitation, from one neighbor to another.").font(.reading).foregroundStyle(Color.textBody)
                    if good {
                        Button("Create an account") { dismiss(); create() }.buttonStyle(Pill(wide: true))
                    } else {
                        InvitationEntry(typed: $typed, problem: problem, busy: busy) { Task { await check(codeIn(typed)) } }
                    }
                    HStack(spacing: 5) {
                        Text("Have an account?").foregroundStyle(Color.textMuted)
                        Button { dismiss(); signIn() } label: { Text("Sign in").fontWeight(.medium).foregroundStyle(Color.textLink).frame(minHeight: 44) }
                    }
                    .font(.sans(16))
                }
                .padding(24)
            }
            .background(Color.surfaceFlat)
            .toolbar { BarItem(place: .cancellationAction) { Button { dismiss() } label: { Label { Text("Close") } icon: { Glyph("x", size: 20) } } } }
        }
        .task { if let code = model.invitation { typed = code; await check(code) } }
    }

    private func check(_ code: String) async {
        guard !code.isEmpty, !busy else { return }
        busy = true
        problem = ""
        defer { busy = false }
        guard let answer: Standing = try? await model.service.get("/api/invitations/\(code)") else { return problem = refused(0) }
        switch answer.standing {
        case "good":
            model.invitation = code
            by = answer.by.flatMap(written)
            good = true
        case "over": problem = refused(410)
        default: problem = refused(400)
        }
    }
}

struct InvitationEntry: View {
    @Binding var typed: String
    let problem: String
    let busy: Bool
    let enter: () -> Void
    var body: some View {
        Entry(label: "Invitation link or code", text: $typed, most: 2000)
            .textInputAutocapitalization(.never).autocorrectionDisabled().submitLabel(.continue).onSubmit(enter)
        if !problem.isEmpty { Problem(problem) }
        Button("Continue", action: enter).buttonStyle(Pill(wide: true)).disabled(busy || codeIn(typed).isEmpty)
    }
}

/// Someone who has an account and hasn't entered an invitation.
struct Uninvited: View {
    @Environment(Model.self) private var model
    @State private var typed = ""
    @State private var problem = ""
    @State private var busy = false
    @State private var deleting = false

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 20) {
                Text("Enter your invitation.").font(.headline1).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                Text("Inside Escala is by invitation, from one neighbor to another.").font(.reading).foregroundStyle(Color.textBody)
                InvitationEntry(typed: $typed, problem: problem, busy: busy) { Task { await enter() } }
                VStack(alignment: .leading, spacing: 4) {
                    if let email = model.me?.email, !email.isEmpty { Quiet("You’re signed in as \(email).") }
                    Button("Sign out") { Task { await model.signOut() } }.foregroundStyle(Color.textLink).frame(minHeight: 44)
                    Button("Delete my account") { deleting = true }.foregroundStyle(Color.critical).frame(minHeight: 44)
                }
                .font(.sans(16))
            }
            .padding(24).padding(.top, 24)
        }
        .underInk()
        .deletesAccount($deleting)
        .task { if let code = model.invitation { typed = code; await enter() } }
        .onChange(of: model.invitation) { if let code = model.invitation { typed = code; Task { await enter() } } }
    }

    private func enter() async {
        let code = codeIn(typed)
        guard !code.isEmpty, !busy else { return }
        busy = true
        problem = ""
        defer { busy = false }
        do {
            try await model.service.post("/api/membership/invitation", ["code": code])
        } catch Trouble.answered(409) {
            // Someone who has entered one already is in.
        } catch {
            model.invitation = nil
            model.heard(error)
            return problem = refused((error as? Trouble)?.status ?? 0)
        }
        model.invitation = nil
        await model.arrive()
    }
}
