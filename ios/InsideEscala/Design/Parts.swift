import SwiftUI

/// Someone, or a room, by their letters.
struct Avatar: View {
    let id: String
    let name: String
    var room = false
    var size: CGFloat = 46

    var body: some View {
        ZStack {
            Color(uiColor: Look.ground(id))
            if room {
                Image(systemName: "person.2").font(.system(size: size * 0.4)).foregroundStyle(Color(uiColor: Look.letters(id)))
            } else {
                Text(Look.initials(name)).font(.custom("EscalaJost-Medium", fixedSize: size * 0.36)).foregroundStyle(Color(uiColor: Look.letters(id)))
            }
        }
        .frame(width: size, height: size)
        .clipShape(room ? AnyShape(RoundedRectangle(cornerRadius: size * 0.22)) : AnyShape(Circle()))
        .accessibilityHidden(true)
    }
}

struct Pill: ButtonStyle {
    enum Kind { case filled, outlined, inverse, danger }
    var kind = Kind.filled
    var small = false
    var wide = false
    @Environment(\.isEnabled) private var enabled

    func makeBody(configuration: Configuration) -> some View {
        let ground: Color = switch kind { case .filled: .accentFill; case .danger: .critical; default: .surfaceRaised }
        let ink: Color = switch kind { case .filled, .danger: .marble050; case .outlined: .textLink; case .inverse: .cobalt }
        configuration.label
            .font(.sans(small ? 15 : 16, .medium))
            .lineLimit(1).minimumScaleFactor(0.8)
            .padding(.horizontal, small ? 18 : 22)
            .frame(minWidth: 44, maxWidth: wide ? .infinity : nil, minHeight: small ? 44 : 50)
            .foregroundStyle(ink)
            .background(ground, in: Capsule())
            .overlay { if kind == .outlined { Capsule().strokeBorder(Color.borderStrong) } }
            .contentShape(Capsule())
            .opacity(!enabled ? 0.45 : configuration.isPressed ? 0.75 : 1)
    }
}

/// A round mark to press, on the cobalt.
struct Round: ViewModifier {
    func body(content: Content) -> some View {
        content.font(.system(size: 18, weight: .medium)).foregroundStyle(Color.marble050)
            .frame(width: 44, height: 44).background(.white.opacity(0.16), in: Circle()).contentShape(Circle())
    }
}

struct SectionLabel: View {
    let text: String
    init(_ text: String) { self.text = text }
    var body: some View {
        Text(text).font(.sans(12, .medium, as: .caption)).tracking(1.4).textCase(.uppercase).foregroundStyle(Color.textMuted)
            .frame(maxWidth: .infinity, alignment: .leading).accessibilityAddTraits(.isHeader)
    }
}

/// A card that holds rows, with a line between each.
struct Card<Content: View>: View {
    @ViewBuilder var content: Content
    var body: some View {
        VStack(spacing: 0) {
            Group(subviews: content) { rows in
                ForEach(rows) { row in
                    row
                    if row.id != rows.last?.id { Divider().overlay(Color.borderFaint).padding(.leading, 16) }
                }
            }
        }
        .background(Color.surfaceRaised, in: RoundedRectangle(cornerRadius: 16))
        .overlay { RoundedRectangle(cornerRadius: 16).strokeBorder(Color.borderFaint) }
    }
}

/// A line to press in a card.
struct CardRow: View {
    let title: String
    var line: String?
    var tone = Color.textStrong
    var goes = true
    var body: some View {
        HStack(spacing: 12) {
            VStack(alignment: .leading, spacing: 1) {
                Text(title).font(.sans(17)).foregroundStyle(tone)
                if let line { Text(line).font(.small).foregroundStyle(Color.textMuted) }
            }
            Spacer(minLength: 0)
            if goes { Chevron() }
        }
        .multilineTextAlignment(.leading)
        .padding(.horizontal, 16).padding(.vertical, 12).frame(minHeight: 54).contentShape(Rectangle())
    }
}

struct Chevron: View {
    var body: some View { Image(systemName: "chevron.right").font(.system(size: 14, weight: .medium)).foregroundStyle(Color.textMuted).accessibilityHidden(true) }
}

struct Ornament: View {
    var bottom = false
    var body: some View {
        Image(bottom ? "ornament-bottom" : "ornament-top").renderingMode(.template).resizable().scaledToFit().accessibilityHidden(true)
    }
}

/// The cobalt head of one of the three tabs.
struct TabHead<Trailing: View, Below: View>: View {
    let title: String
    @ViewBuilder var trailing: Trailing
    @ViewBuilder var below: Below

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            HStack(alignment: .bottom) {
                Text(title).font(.serif(36, as: .largeTitle)).foregroundStyle(Color.marble050).accessibilityAddTraits(.isHeader)
                    .background(alignment: .bottomLeading) { Ornament().frame(width: 160).fixedSize(horizontal: false, vertical: true).foregroundStyle(Color.cobalt200.opacity(0.32)).offset(y: -44) }
                Spacer()
                HStack(spacing: 10) { trailing }
            }
            .padding(.top, 34)
            below
        }
        .padding(.horizontal, 16).padding(.bottom, 14)
        .background(Color.cobalt.ignoresSafeArea(edges: .top))
    }
}

/// A place to type what to look for, on the cobalt.
struct SearchBox: View {
    let prompt: String
    @Binding var text: String
    var onSubmit: () -> Void = {}
    @FocusState private var typing: Bool

    var body: some View {
        HStack(spacing: 10) {
            Image(systemName: "magnifyingglass").foregroundStyle(Color.cobalt200).accessibilityHidden(true)
            TextField("", text: $text, prompt: Text(prompt).foregroundStyle(Color.cobalt200))
                .font(.sans(17)).foregroundStyle(Color.marble050).tint(.marble050).focused($typing)
                .submitLabel(.search).autocorrectionDisabled().onSubmit(onSubmit).accessibilityLabel(prompt)
            if !text.isEmpty {
                Button { text = ""; onSubmit() } label: { Image(systemName: "xmark.circle.fill").foregroundStyle(Color.cobalt200).frame(width: 32, height: 44) }
                    .accessibilityLabel("Clear")
            }
        }
        .padding(.leading, 14).padding(.trailing, text.isEmpty ? 14 : 4).frame(minHeight: 46)
        .background(.white.opacity(0.16), in: Capsule()).contentShape(Capsule()).onTapGesture { typing = true }
    }
}

/// A line of text to fill in, under its name.
struct Entry: View {
    let label: String
    var hint = ""
    @Binding var text: String
    var most = 80
    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            Text(label).font(.rowStrong).foregroundStyle(Color.textStrong)
            TextField("", text: $text, prompt: Text(hint).foregroundStyle(Color.textMuted)).font(.sans(17)).foregroundStyle(Color.textStrong)
                .padding(.horizontal, 14).frame(minHeight: 50)
                .background(Color.surfaceRaised, in: RoundedRectangle(cornerRadius: 12))
                .overlay { RoundedRectangle(cornerRadius: 12).strokeBorder(Color.borderStrong) }
                .onChange(of: text) { if text.count > most { text = String(text.prefix(most)) } }
                .accessibilityLabel(label)
        }
    }
}

struct SwitchRow: View {
    let title: String
    let line: String
    @Binding var on: Bool
    var body: some View {
        Toggle(isOn: $on) {
            Text(title).font(.sans(17)).foregroundStyle(Color.textStrong)
            Text(line).font(.small).foregroundStyle(Color.textMuted)
        }
        .tint(.accentFill)
    }
}

/// Something that didn't work.
struct Problem: View {
    let text: String
    init(_ text: String) { self.text = text }
    var body: some View {
        Text(text).font(.sans(15)).foregroundStyle(Color.critical).frame(maxWidth: .infinity, alignment: .leading)
            .onAppear { AccessibilityNotification.Announcement(text).post() }
    }
}

struct Quiet: View {
    let text: String
    init(_ text: String) { self.text = text }
    var body: some View { Text(text).font(.sans(15)).foregroundStyle(Color.textMuted).frame(maxWidth: .infinity, alignment: .leading) }
}

/// What a page is while it is read for the first time, or when it can't be.
struct Arriving: View {
    let failed: Bool
    let what: String
    let again: () async -> Void
    var body: some View {
        VStack(spacing: 16) {
            if failed {
                Text("\(what) didn’t open just now.").font(.reading).foregroundStyle(Color.textBody).multilineTextAlignment(.center)
                Button("Try again") { Task { await again() } }.buttonStyle(Pill(kind: .outlined))
            } else {
                ProgressView()
            }
        }
        .frame(maxWidth: .infinity).padding(.top, 80).padding(.horizontal, 24)
    }
}

extension View {
    /// A page with no bar of its own: the phone's status stays on the cobalt.
    func underCobalt() -> some View {
        background(Color.surfaceFlat.ignoresSafeArea()).safeAreaInset(edge: .top, spacing: 0) { Color.cobalt.frame(height: 1).background(Color.cobalt.ignoresSafeArea(edges: .top)) }
    }

    /// A page opened from another: the cobalt bar with the way back.
    func pageBar(_ title: String = "") -> some View {
        navigationTitle(title).navigationBarTitleDisplayMode(.inline)
            .toolbar { ToolbarItem(placement: .principal) { Text(title).font(.serif(21, as: .headline)).foregroundStyle(Color.marble050) } }
            .cobaltBar()
    }
    func cobaltBar() -> some View {
        toolbarBackground(Color.cobalt, for: .navigationBar).toolbarBackground(.visible, for: .navigationBar).toolbarColorScheme(.dark, for: .navigationBar)
            .background(Color.surfaceFlat.ignoresSafeArea())
    }
}
