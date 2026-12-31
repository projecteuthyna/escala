import SwiftUI

/// A button in a page's dark bar. The system's glass is drawn for a pale bar
/// and glares on this one, so these have a ground of their own.
struct BarItem<Content: View>: ToolbarContent {
    let place: ToolbarItemPlacement
    @ViewBuilder let content: Content

    var body: some ToolbarContent {
        if #available(iOS 26, *) { item.sharedBackgroundVisibility(.hidden) } else { item }
    }

    private var item: some ToolbarContent {
        ToolbarItem(placement: place) { content.menuStyle(.button).buttonStyle(InBar()).labelStyle(.iconOnly) }
    }
}

private struct InBar: ButtonStyle {
    @Environment(\.isEnabled) private var enabled
    func makeBody(configuration: Configuration) -> some View {
        configuration.label.font(.sans(17, .medium)).fixedSize().foregroundStyle(Color.marble050.opacity(enabled ? 1 : 0.45))
            .padding(.horizontal, 10).frame(minWidth: 40, minHeight: 40).background(Color.marble050.opacity(configuration.isPressed ? 0.3 : 0.18), in: Capsule())
            .contentShape(Capsule().inset(by: -4))
    }
}

extension View {
    /// The way back from a page that was opened from another.
    func goesBack() -> some View { modifier(GoesBack()) }
}

private struct GoesBack: ViewModifier {
    @Environment(\.dismiss) private var dismiss
    func body(content: Content) -> some View {
        content
            .navigationBarBackButtonHidden()
            .toolbar { BarItem(place: .topBarLeading) { Button { dismiss() } label: { Label { Text("Back") } icon: { Glyph("chevron-left", size: 22) } } } }
            .background { SwipesBack() }
    }
}

/// Keeps the swipe from the edge, which goes when the system's own button does.
private struct SwipesBack: UIViewControllerRepresentable {
    func makeUIViewController(context: Context) -> Here { Here() }
    func updateUIViewController(_ here: Here, context: Context) {}

    final class Here: UIViewController, UIGestureRecognizerDelegate {
        override func viewDidAppear(_ animated: Bool) {
            super.viewDidAppear(animated)
            navigationController?.interactivePopGestureRecognizer?.delegate = self
        }
        func gestureRecognizerShouldBegin(_ gesture: UIGestureRecognizer) -> Bool { (navigationController?.viewControllers.count ?? 0) > 1 }
    }
}
