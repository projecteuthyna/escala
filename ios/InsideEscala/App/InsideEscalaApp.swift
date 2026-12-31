import SwiftUI

@main
struct InsideEscalaApp: App {
    @UIApplicationDelegateAdaptor(AppDelegate.self) private var delegate
    @Environment(\.scenePhase) private var phase
    @State private var model = Model.shared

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
        case .here: Shell().preferredColorScheme(.light)
        case .outdated: Outdated()
        }
    }
}

private struct Reached: View {
    @Environment(Model.self) private var model
    var body: some View {
        VStack { Arriving(failed: true, what: "Inside Escala") { await model.arrive() }; Spacer() }.underInk().preferredColorScheme(.light)
    }
}

/// For an app too old for the service to talk with.
private struct Outdated: View {
    var body: some View {
        VStack(spacing: 14) {
            Text("It’s time to update.").font(.headline1).foregroundStyle(Color.textStrong)
            Text("Get the newest Inside Escala from the App Store to go on.").font(.reading).foregroundStyle(Color.textBody)
        }
        .multilineTextAlignment(.center).padding(24).frame(maxWidth: .infinity, maxHeight: .infinity).underInk().preferredColorScheme(.light)
    }
}
