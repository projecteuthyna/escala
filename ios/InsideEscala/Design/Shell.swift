import SwiftUI

/// The frame around the apps, as the site has it on a phone: a charcoal head
/// with the word mark and whoever is here, the open app, and the apps along
/// the bottom.
struct Shell: View {
    @Environment(Model.self) private var model
    /// The apps that have been opened, which stay as they were left.
    @State private var seen: Set<Tab> = []
    @State private var typing = false

    var body: some View {
        VStack(spacing: 0) {
            ZStack {
                ForEach(Tab.allCases, id: \.self) { tab in
                    if tab == model.tab || seen.contains(tab) {
                        Pages(tab: tab).opacity(tab == model.tab ? 1 : 0).allowsHitTesting(tab == model.tab).accessibilityHidden(tab != model.tab)
                    }
                }
            }
            // A conversation has the whole screen, and so does whatever is being typed.
            if !typing && model.reading == nil { AppsBar() }
        }
        .background(Color.surfaceInk.ignoresSafeArea())
        .onChange(of: model.tab, initial: true) { seen.insert(model.tab) }
        .onReceive(NotificationCenter.default.publisher(for: UIResponder.keyboardWillShowNotification)) { _ in typing = true }
        .onReceive(NotificationCenter.default.publisher(for: UIResponder.keyboardWillHideNotification)) { _ in typing = false }
    }
}

/// One app: its first page, and whatever has been opened from it.
private struct Pages: View {
    @Environment(Model.self) private var model
    let tab: Tab

    var body: some View {
        NavigationStack(path: model.path(tab)) {
            first.toolbar(.hidden, for: .navigationBar).background(Color.surfaceFlat)
                .navigationDestination(for: Route.self) { route in
                    Group {
                        switch route {
                        case .conversation(let id): ConversationPage(talk: model.talk(id)).id(id)
                        case .room(let id): RoomView(id: id)
                        case .neighbor(let id): NeighborView(id: id)
                        case .story(let slug): StoryView(slug: slug)
                        case .role(let slug): RoleView(slug: slug)
                        case .document(let slug, let at): OfficialView(path: "/api/governance/documents/\(slug)", web: "/governance/\(slug)", fallback: slug == "bylaws" ? "The Bylaws" : "The Declaration", at: at)
                        case .rules: RulesView()
                        case .rule(let slug, let at): OfficialView(path: "/api/governance/rules/\(slug)", web: "/governance/rules/\(slug)", fallback: "A rule", at: at)
                        case .account: AccountView()
                        case .invite: InviteView()
                        }
                    }
                    .goesBack()
                }
        }
    }

    @ViewBuilder private var first: some View {
        switch tab {
        case .home: HomeTab()
        case .news: NewsTab()
        case .living: LivingHereTab()
        case .messages: MessagesTab()
        case .governance: GovernanceTab()
        }
    }
}

/// The charcoal head: the word mark, which leads home, and whoever is here, which leads to their account.
struct ShellHead: View {
    @Environment(Model.self) private var model
    var body: some View {
        HStack {
            Button { model.jump(.tab(.home)) } label: { Image("wordmark").resizable().scaledToFit().frame(width: 102, height: 34) }
                .accessibilityLabel("Inside Escala, home")
            Spacer()
            Button { model.go(.account) } label: {
                Avatar(id: model.me?.id ?? "", name: model.me?.name ?? "", size: 32)
                    .overlay { Circle().strokeBorder(Color.charcoal500, lineWidth: 1) }.frame(width: 44, height: 44)
            }
            .accessibilityLabel("Your account, \(model.me?.name ?? "")")
        }
        .padding(.leading, 16).padding(.trailing, 10).frame(height: 56)
        .background(Color.surfaceInk.ignoresSafeArea(edges: .top))
    }
}

/// The apps along the bottom: a glyph over its name. The one that is open is lit.
private struct AppsBar: View {
    @Environment(Model.self) private var model
    private static let apps: [(Tab, String, String)] = [(.news, "News", "newspaper"), (.living, "Living Here", "house"), (.messages, "Messages", "message-circle"), (.governance, "Governance", "landmark")]

    var body: some View {
        HStack(spacing: 4) {
            ForEach(Self.apps, id: \.0) { tab, name, glyph in
                let current = model.tab == tab
                Button { if current { model.paths[tab] = [] } else { model.tab = tab } } label: {
                    VStack(spacing: 6) {
                        Glyph(glyph).overlay(alignment: .topTrailing) { badge(tab, current) }
                        Text(name).font(.custom(current ? "EscalaJost-Medium" : "EscalaJost-Regular", fixedSize: 12)).lineLimit(1)
                    }
                    .foregroundStyle(current ? Color.marble100 : .charcoal300)
                    .padding(.top, 10).padding(.bottom, 9).frame(maxWidth: 104)
                    .background(current ? Color.charcoal750 : .clear, in: RoundedRectangle(cornerRadius: 10)).contentShape(Rectangle())
                }
                .buttonStyle(.plain).frame(maxWidth: .infinity)
                .accessibilityLabel(label(tab, name)).accessibilityAddTraits(current ? .isSelected : [])
            }
        }
        .padding(.horizontal, 8).padding(.top, 6).padding(.bottom, 6)
        .background(Color.surfaceInk.ignoresSafeArea(edges: .bottom))
    }

    /// What is new rides the glyph's shoulder, ringed in the ground so it reads as its own thing: a count where
    /// someone may be waiting for an answer, and a dot on News, which only says there is some.
    @ViewBuilder private func badge(_ tab: Tab, _ current: Bool) -> some View {
        let ring = current ? Color.charcoal750 : .surfaceInk
        if tab == .messages, model.unread > 0 {
            Text(model.unread > 99 ? "99+" : "\(model.unread)").font(.custom("EscalaJost-Medium", fixedSize: 12)).foregroundStyle(Color.highlightOn)
                .padding(.horizontal, 6).frame(minWidth: 20, minHeight: 20).background(Color.highlight, in: Capsule())
                .overlay { Capsule().strokeBorder(ring, lineWidth: 2).padding(-2) }.fixedSize().offset(x: 12, y: -8)
        } else if tab == .news, model.newsIsNew, !current {
            Circle().fill(Color.highlight).frame(width: 8, height: 8).overlay { Circle().strokeBorder(ring, lineWidth: 2).padding(-2) }.offset(x: 3, y: -2)
        }
    }

    private func label(_ tab: Tab, _ name: String) -> String {
        if tab == .messages, model.unread > 0 { return "\(name), \(model.unread) new" }
        if tab == .news, model.newsIsNew { return "\(name), new stories" }
        return name
    }
}

/// An app's first page: under the shell's head, and scrolling as one.
struct Front<Content: View>: View {
    var refresh: (() async -> Void)?
    @ViewBuilder var content: Content

    var body: some View {
        VStack(spacing: 0) {
            ShellHead()
            if let refresh { scroll.refreshable { await refresh() } } else { scroll }
        }
    }

    private var scroll: some View {
        ScrollView { VStack(alignment: .leading, spacing: 0) { content }.frame(maxWidth: .infinity, alignment: .leading) }
            .scrollDismissesKeyboard(.interactively).background(Color.surfaceFlat)
    }
}
