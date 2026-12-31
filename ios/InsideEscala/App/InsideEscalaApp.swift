import SwiftUI

@main
struct InsideEscalaApp: App {
    @UIApplicationDelegateAdaptor(AppDelegate.self) private var delegate
    @Environment(\.scenePhase) private var phase
    @State private var model = Model.shared

    init() {
        let bar = UITabBarAppearance()
        bar.configureWithDefaultBackground()
        for item in [bar.stackedLayoutAppearance, bar.inlineLayoutAppearance, bar.compactInlineLayoutAppearance] {
            for state in [item.normal, item.selected] {
                state.badgeBackgroundColor = UIColor(.highlight)
                state.badgeTextAttributes = [.foregroundColor: UIColor(.textStrong)]
            }
        }
        UITabBar.appearance().standardAppearance = bar
    }

    var body: some Scene {
        WindowGroup {
            Root().environment(model).tint(.textLink)
                .environment(\.openURL, OpenURLAction { model.open($0) ? .handled : .systemAction })
                .onOpenURL { if let to = Destination($0, site: Model.server) { model.jump(to) } }
                .task {
                    await model.arrive()
                    #if DEBUG
                    if let path = UserDefaults.standard.string(forKey: "open"), let url = URL(string: path, relativeTo: Model.server) { _ = model.open(url.absoluteURL) }
                    #endif
                }
                .onChange(of: phase) { model.active = phase != .background }
        }
    }
}

struct Root: View {
    @Environment(Model.self) private var model

    var body: some View {
        switch model.standing {
        case .out: Welcome()
        case .arriving: ZStack { Color.cobalt.ignoresSafeArea(); Image("wordmark").resizable().scaledToFit().frame(width: 140).accessibilityLabel("Inside Escala") }
        case .unreached: Reached()
        case .uninvited: Uninvited().preferredColorScheme(.light)
        case .here: Tabs().preferredColorScheme(.light)
        case .outdated: Outdated()
        }
    }
}

private struct Reached: View {
    @Environment(Model.self) private var model
    var body: some View {
        VStack { Arriving(failed: true, what: "Inside Escala") { await model.arrive() }; Spacer() }.underCobalt().preferredColorScheme(.light)
    }
}

/// For an app too old for the service to talk with.
private struct Outdated: View {
    var body: some View {
        VStack(spacing: 14) {
            Text("It’s time to update.").font(.headline1).foregroundStyle(Color.textStrong)
            Text("Get the newest Inside Escala from the App Store to go on.").font(.reading).foregroundStyle(Color.textBody)
        }
        .multilineTextAlignment(.center).padding(24).frame(maxWidth: .infinity, maxHeight: .infinity).underCobalt().preferredColorScheme(.light)
    }
}

struct Tabs: View {
    @Environment(Model.self) private var model

    var body: some View {
        @Bindable var model = model
        TabView(selection: $model.tab) {
            SwiftUI.Tab("Messages", systemImage: "message", value: Tab.messages) {
                Pages(tab: .messages) { MessagesTab() }
            }
            .badge(model.unread)
            SwiftUI.Tab("News", systemImage: "newspaper", value: Tab.news) { Pages(tab: .news) { NewsTab() } }
                .badge(model.newsIsNew ? Text("New") : nil)
            SwiftUI.Tab("Governance", systemImage: "building.columns", value: Tab.governance) { Pages(tab: .governance) { GovernanceTab() } }
        }
        .tint(.textLink)
    }
}

/// One tab: its first page, and whatever has been opened from it.
private struct Pages<First: View>: View {
    @Environment(Model.self) private var model
    let tab: Tab
    @ViewBuilder let first: First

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
                        case .meeting(let day): MeetingView(day: day)
                        case .howItWorks: HowItWorksView()
                        case .role(let slug): RoleView(slug: slug)
                        case .document(let slug, let at): OfficialView(path: "/api/governance/documents/\(slug)", web: "/governance/\(slug)", fallback: slug == "bylaws" ? "The Bylaws" : "The Declaration", at: at)
                        case .rules: RulesView()
                        case .rule(let slug, let at): OfficialView(path: "/api/governance/rules/\(slug)", web: "/governance/rules/\(slug)", fallback: "A rule", at: at)
                        case .archive: ArchiveView()
                        case .account: AccountView()
                        }
                    }
                    .goesBack()
                }
        }
    }
}

/// Whoever is here, at the head of each tab, leading to their account.
struct AccountButton: View {
    @Environment(Model.self) private var model
    var body: some View {
        Button { model.go(.account) } label: {
            Avatar(id: model.me?.id ?? "", name: model.me?.name ?? "", size: 40)
                .overlay { Circle().strokeBorder(Color.marble050, lineWidth: 1.5) }.frame(width: 44, height: 44)
        }
        .accessibilityLabel("Your account")
    }
}
