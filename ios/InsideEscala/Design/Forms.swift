import SwiftUI

// The design system's forms for a page, as they are on a phone: the Band, its
// Pills, the Carousel of DateCards, the Page under them with its Opening and
// Sheet, and the foot.

/// The cobalt across the top of an app: the app's name, the scrollwork, and
/// the pills for what can be opened at any time. What is given to `over` sits
/// across its bottom edge, half on the cobalt and half on the page below.
struct Band<Pills: View, Over: View>: View {
    let title: String
    var hasOver = false
    @ViewBuilder var pills: Pills
    @ViewBuilder var over: Over

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            VStack(alignment: .leading, spacing: 8) {
                Text(title).font(.band).foregroundStyle(Color.marble050).accessibilityAddTraits(.isHeader)
                pills
            }
            .frame(maxWidth: .infinity, alignment: .leading)
            .padding(.horizontal, 16).padding(.top, 20).padding(.bottom, hasOver ? 72 : 20)
            .background(alignment: .topTrailing) { Ornament().frame(width: 160).foregroundStyle(Color.scrollworkPale).padding(.top, 16).padding(.trailing, 16) }
            .background(Color.cobalt)
            if hasOver { over.padding(.top, -60) }
        }
    }
}

extension Band where Pills == EmptyView, Over == EmptyView {
    init(_ title: String) { self.init(title: title) {} over: {} }
}

/// What can be opened in an app at any time: a small round-ended button on the
/// Band. The one that is open is outlined there, as a date card is.
struct BandPill: View {
    let glyph: String
    let words: String
    let current: Bool
    let open: () -> Void

    var body: some View {
        Button(action: open) {
            HStack(spacing: 8) {
                Glyph(glyph, size: 18).foregroundStyle(current ? Color.marble050 : .cobalt200)
                Text(words).font(.sans(16)).foregroundStyle(Color.marble050).lineLimit(1)
            }
            .padding(.leading, 12).padding(.trailing, 16).frame(minHeight: 44)
            .background(Color.cobaltRecessed, in: Capsule())
            .overlay { Capsule().strokeBorder(current ? Color.marble050 : .cobaltBorder, lineWidth: current ? 2 : 1) }
            .contentShape(Capsule())
        }
        .buttonStyle(.plain).accessibilityAddTraits(current ? .isSelected : [])
    }
}

/// A short row of cards that runs off its edge, the next one peeking in. It
/// starts where the card that is open can be seen.
struct Carousel<Item: Identifiable, Card: View>: View where Item.ID: Hashable {
    let items: [Item]
    var current: Item.ID?
    @ViewBuilder var card: (Item) -> Card

    var body: some View {
        ScrollViewReader { row in
            ScrollView(.horizontal, showsIndicators: false) {
                HStack(spacing: 12) { ForEach(items) { card($0).frame(width: 248).id($0.id) } }
                    .scrollTargetLayout().padding(.top, 4).padding(.bottom, 28)
            }
            .contentMargins(.horizontal, 16, for: .scrollContent)
            .scrollTargetBehavior(.viewAligned)
            .onAppear { if let current { row.scrollTo(current, anchor: .leading) } }
            .onChange(of: current) { if let current { withAnimation { row.scrollTo(current, anchor: .leading) } } }
        }
        // The room under the row is for the cards' shadows.
        .padding(.bottom, -20)
    }
}

/// Something with a date, on a raised card: the day as a tear-off calendar
/// shows it, what it is, and one line about it. The one that is open is edged
/// in cobalt.
struct DateCard: View {
    let day: String
    let title: String
    let line: String
    var current = false
    let open: () -> Void

    var body: some View {
        Button(action: open) {
            HStack(spacing: 16) {
                VStack(spacing: 2) {
                    Text(Day.month(day)).font(.sans(12, .medium, as: .caption)).foregroundStyle(Color.textMuted)
                    Text("\(Day.number(day))").font(.serif(28, as: .title)).foregroundStyle(Color.cobalt)
                }
                .frame(width: 52)
                VStack(alignment: .leading, spacing: 3) {
                    Text(title).font(.serif(20, medium: true, as: .headline)).foregroundStyle(Color.textStrong)
                    Text(line).font(.sans(13, as: .footnote)).foregroundStyle(Color.textMuted)
                }
                .multilineTextAlignment(.leading)
                Spacer(minLength: 0)
            }
            .padding(.horizontal, 16).padding(.vertical, 12).frame(minHeight: 96)
            .background(Color.surfaceRaised, in: RoundedRectangle(cornerRadius: 14))
            .overlay { if current { RoundedRectangle(cornerRadius: 14).strokeBorder(Color.accentFill, lineWidth: 2) } }
            .lifted(open: current).contentShape(RoundedRectangle(cornerRadius: 14))
        }
        .buttonStyle(.plain)
        .accessibilityElement(children: .ignore).accessibilityLabel("\(Day.long(day)), \(title), \(line)").accessibilityAddTraits(current ? [.isButton, .isSelected] : .isButton)
    }
}

/// The light page under a Band: how it opens, the one thing beside that, and the rest, in that order.
struct PageUnder<Content: View>: View {
    @ViewBuilder var content: Content
    var body: some View {
        VStack(alignment: .leading, spacing: 32) { content }
            .frame(maxWidth: .infinity, alignment: .leading).padding(.horizontal, 16).padding(.top, 32).padding(.bottom, 48)
    }
}

/// How a page begins: when it is, what happens in one plain sentence, a line
/// or two about it, and what the reader can do now.
struct Opening<Actions: View>: View {
    var when: String?
    let title: String
    var say: String?
    @ViewBuilder var actions: Actions

    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            if let when, !when.isEmpty { Text(when).font(.rowStrong).foregroundStyle(Color.textLink).padding(.bottom, 8) }
            Text(title).font(.opening).tracking(-0.4).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
            if let say { Text(say).font(.lead).lineSpacing(3).foregroundStyle(Color.textBody).padding(.top, 12) }
            actions.padding(.top, 20)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }
}

extension Opening where Actions == EmptyView {
    init(title: String, say: String? = nil) { self.init(when: nil, title: title, say: say) {} }
}

/// One thing, lifted off the page.
struct Sheet<Content: View>: View {
    var title: String?
    @ViewBuilder var content: Content
    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            if let title { Text(title).font(.serif(24, as: .title2)).foregroundStyle(Color.textStrong).padding(.bottom, 12).accessibilityAddTraits(.isHeader) }
            content
        }
        .frame(maxWidth: .infinity, alignment: .leading).padding(20)
        .background(Color.surfaceRaised, in: RoundedRectangle(cornerRadius: 14)).lifted()
    }
}

/// The name of a part of a page.
struct PartTitle: View {
    let text: String
    init(_ text: String) { self.text = text }
    var body: some View { Text(text).font(.serif(24, as: .title2)).foregroundStyle(Color.textStrong).frame(maxWidth: .infinity, alignment: .leading).accessibilityAddTraits(.isHeader) }
}

/// Where a note is written: a sheet's own box, with a round mark to send it. A
/// note that didn't go in stays in the box. With no `page` the note is the home page's.
struct NoteBox: View {
    @Environment(Model.self) private var model
    var page: String?
    @State private var note = ""
    @State private var sent = false
    @State private var problem = ""
    @State private var busy = false

    private struct Given: Encodable { var note: String; var page: String? }
    private var ready: Bool { written(note) != nil && !busy }

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            VStack(alignment: .leading, spacing: 4) {
                TextField("", text: $note, prompt: Text("Write a note.").font(.serifItalic(18)).foregroundStyle(Color.textFaint), axis: .vertical)
                    .font(.serif(18)).foregroundStyle(Color.textBody).lineLimit(3...12).accessibilityLabel("Your note")
                    .onChange(of: note) { if note.count > 4000 { note = String(note.prefix(4000)) }; if !note.isEmpty { sent = false; problem = "" } }
                HStack(alignment: .bottom, spacing: 12) {
                    Text(sent ? "Your note is in." : "We don’t keep your name with your note. To stay anonymous, leave out your name and unit.")
                        .font(sent ? .sans(14, .medium, as: .subheadline) : .small).foregroundStyle(sent ? Color.secondaryStrong : .textFaint).frame(maxWidth: .infinity, alignment: .leading)
                    Button { Task { await send() } } label: {
                        Glyph("arrow-up", size: 18).foregroundStyle(ready ? Color.onAccent : .textFaint).frame(width: 40, height: 40).background(ready ? Color.accentFill : .surfaceRecessed, in: Circle())
                    }
                    .disabled(!ready).accessibilityLabel("Send")
                }
            }
            .padding(.leading, 16).padding(.trailing, 8).padding(.top, 14).padding(.bottom, 8)
            .background(Color.surfaceRaised, in: RoundedRectangle(cornerRadius: 10)).overlay { RoundedRectangle(cornerRadius: 10).strokeBorder(Color.borderDefault) }
            if !problem.isEmpty { Problem(problem) }
        }
    }

    private func send() async {
        busy = true
        defer { busy = false }
        do { try await model.service.post("/api/notes", Given(note: note, page: page)); note = ""; sent = true } catch {
            problem = (error as? Trouble)?.status == 429 ? "The box has had a lot from here today. Try again tomorrow." : "Your note didn’t go through. Try again in a moment."
        }
    }
}

/// Asking what people would like to see: the mark and the words, the same everywhere.
struct AskMark: View {
    let words: String
    var body: some View {
        HStack(alignment: .firstTextBaseline, spacing: 8) {
            Glyph("lightbulb", size: 20).foregroundStyle(Color.accentFill).alignmentGuide(.firstTextBaseline) { $0[.bottom] - 4 }
            Text(words).multilineTextAlignment(.leading)
        }
    }
}

/// The line at the end of a page that has something to read, which opens the box in place.
struct FeedbackLine: View {
    let page: String
    @State private var open = false
    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            Button { withAnimation { open.toggle() } } label: { AskMark(words: "What else would you like to see here?").font(.rowStrong).foregroundStyle(Color.textLink).frame(minHeight: 44) }
                .buttonStyle(.plain).accessibilityHint(open ? "" : "Opens a box to write in")
            if open { Sheet { NoteBox(page: page) } }
        }
        .frame(maxWidth: .infinity, alignment: .leading).padding(.horizontal, 16).padding(.bottom, 32)
    }
}

/// The foot of a page, which leads to the pages about the site itself. They open on the web.
struct Foot: View {
    @Environment(Model.self) private var model
    @Environment(\.openURL) private var openURL
    private static let ours = [("About", "about"), ("Terms", "terms"), ("Privacy", "privacy"), ("Accessibility", "accessibility")]
    var body: some View {
        VStack(spacing: 4) {
            HStack(spacing: 20) {
                ForEach(Self.ours, id: \.1) { name, path in
                    Button(name) { openURL(model.service.server.appending(path: path)) }.font(.small).foregroundStyle(Color.textMuted).frame(minHeight: 44)
                }
            }
            Text("1920 Fourth Avenue · Seattle").font(.small).foregroundStyle(Color.textMuted)
        }
        .frame(maxWidth: .infinity).padding(.horizontal, 16).padding(.vertical, 24)
    }
}
