import SwiftUI

struct ConversationPage: View {
    @Environment(Model.self) private var model
    @Environment(\.dismiss) private var dismiss
    @Bindable var talk: Talk
    @State private var deleting: Said?
    @State private var reporting: Said?
    @State private var problem = ""
    @State private var told = ""
    @State private var opened = false
    @State private var atEnd = true
    @State private var bringing = false
    @State private var place = ScrollPosition(edge: .bottom)

    var body: some View {
        ZStack {
            if let now = talk.now { thread(now) } else if talk.gone {
                Text("This conversation isn’t here anymore.").font(.reading).foregroundStyle(Color.textBody).frame(maxWidth: .infinity, maxHeight: .infinity)
            } else {
                VStack { Arriving(failed: talk.failed, what: "The conversation") { await talk.open() }; Spacer() }
            }
        }
        .navigationBarTitleDisplayMode(.inline).cobaltBar()
        .toolbar { ToolbarItem(placement: .principal) { head } }
        .onAppear { model.opened(talk.id) }
        .onDisappear { model.closed(talk.id) }
        .task { await talk.open() }
        .alert("Delete this message?", isPresented: $deleting.isThere, presenting: deleting) { said in
            Button("Delete it", role: .destructive) { Task { if !(await talk.delete(said)) { problem = "The message wasn’t deleted. Try again in a moment." } } }
            Button("Keep it", role: .cancel) {}
        } message: { _ in Text("It’s deleted for everyone in the conversation. Someone may already have read it.") }
        .alert("Report this message?", isPresented: $reporting.isThere, presenting: reporting) { said in
            Button("Report it", role: .destructive) {
                Task { if await talk.report(said) { told = "Inside Escala will look at it." } else { problem = "The message wasn’t reported. Try again in a moment." } }
            }
            Button("Cancel", role: .cancel) {}
        } message: { said in Text("The people who run Inside Escala will see this message and who reported it. \(firstName(said.byName)) isn’t told.") }
        .alert(problem, isPresented: Binding { !problem.isEmpty } set: { if !$0 { problem = "" } }) { Button("OK") {} }
        .alert("Reported", isPresented: Binding { !told.isEmpty } set: { if !$0 { told = "" } }) { Button("OK") {} } message: { Text(told) }
    }

    @ViewBuilder private var head: some View {
        let listed = model.listing?.conversations.first { $0.id == talk.id }
        if let title = talk.now?.title ?? listed?.title {
            let isRoom = talk.now?.isRoom ?? listed?.isRoom ?? true
            Button {
                if isRoom { model.go(.room(talk.id)) } else if let with = talk.now?.with { model.go(.neighbor(with.id)) }
            } label: {
                HStack(spacing: 10) {
                    Avatar(id: talk.now?.face ?? listed?.face ?? talk.id, name: title, room: isRoom, size: 36)
                    VStack(alignment: .leading, spacing: 0) {
                        HStack(spacing: 5) {
                            Text(title).font(isRoom ? .marquee(18) : .serif(19, medium: true)).textCase(isRoom ? .uppercase : nil).tracking(isRoom ? 1 : 0).lineLimit(1)
                            if talk.now?.muted ?? listed?.muted ?? false { Image(systemName: "bell.slash").font(.system(size: 12)).accessibilityLabel("Muted") }
                        }
                        if isRoom { Text(peopleCount(talk.now?.people.count ?? listed?.people ?? 0)).font(.sans(13)).foregroundStyle(Color.cobalt200) }
                    }
                }
                .foregroundStyle(Color.marble050).frame(maxWidth: .infinity, alignment: .leading)
            }
            .buttonStyle(.plain).frame(maxWidth: .infinity).disabled(talk.now?.away == true).accessibilityHint("Opens details")
        }
    }

    private func thread(_ now: Conversation) -> some View {
        let laid = Laid.out(now.messages, newAfter: talk.newAfter)
        return ScrollViewReader { scroll in
            ScrollView {
                VStack(alignment: .leading, spacing: 14) {
                    if now.more {
                        Button("Earlier messages") { bring(scroll, laid.first { if case .group = $0 { true } else { false } }?.id) }
                            .buttonStyle(Pill(kind: .outlined, small: true)).frame(maxWidth: .infinity).disabled(bringing)
                    } else if now.isRoom { start(now) }
                    if laid.isEmpty && talk.unsent.isEmpty {
                        Text(now.isRoom ? "Nothing has been said here yet." : "This is the start of your conversation with \(now.title).")
                            .font(.sans(15)).foregroundStyle(Color.textMuted).multilineTextAlignment(.center).frame(maxWidth: .infinity).padding(.top, 40)
                    }
                    ForEach(laid) { item in row(item, now).id(item.id) }
                    ForEach(talk.unsent) { UnsentBubble(one: $0) { talk.again($0) } discard: { one in talk.unsent.removeAll { $0.id == one.id } } }
                }
                .padding(.horizontal, 14).padding(.top, 14).padding(.bottom, 8)
            }
            .defaultScrollAnchor(.bottom)
            .scrollPosition($place)
            .scrollDismissesKeyboard(.interactively)
            .onScrollGeometryChange(for: Bool.self) { $0.contentSize.height - $0.visibleRect.maxY < 140 } action: { _, near in atEnd = near }
            .safeAreaInset(edge: .bottom, spacing: 0) { foot(now) }
            .onAppear {
                guard !opened else { return }
                opened = true
                settle(scroll)
            }
            .onChange(of: talk.newAfter) { settle(scroll) }
            .onChange(of: talk.toEnd) { toEnd() }
            .onChange(of: now.messages.last?.id) { if atEnd { toEnd() } }
        }
    }

    /// Opens at what is new, or at the end.
    private func settle(_ scroll: ScrollViewProxy) {
        guard talk.newAfter != nil else { return }
        Task { scroll.scrollTo("new", anchor: UnitPoint(x: 0.5, y: 0.12)) }
    }

    /// Once what was just added has been laid out.
    private func toEnd() {
        Task { withAnimation { place.scrollTo(edge: .bottom) } }
    }

    private func bring(_ scroll: ScrollViewProxy, _ first: String?) {
        bringing = true
        Task {
            await talk.earlier()
            if let first { scroll.scrollTo(first, anchor: .top) }
            bringing = false
        }
    }

    private func start(_ now: Conversation) -> some View {
        VStack(spacing: 6) {
            Ornament().frame(width: 150).foregroundStyle(Color.accentFill.opacity(0.7))
            Text(now.name).font(.title1).foregroundStyle(Color.textStrong)
            if !now.purpose.isEmpty { Text(now.purpose).font(.reading).foregroundStyle(Color.textBody) }
            Text("\(peopleCount(now.people.count)) · \(now.open ? "Open to any resident" : "By invitation")").font(.small).foregroundStyle(Color.textMuted)
        }
        .multilineTextAlignment(.center).frame(maxWidth: .infinity).padding(.vertical, 16)
    }

    @ViewBuilder private func row(_ item: Laid, _ now: Conversation) -> some View {
        switch item {
        case .day(_, let label): Text(label).font(.label).tracking(1.4).textCase(.uppercase).foregroundStyle(Color.textMuted).frame(maxWidth: .infinity).padding(.top, 8).accessibilityAddTraits(.isHeader)
        case .joined(_, let text): Text(text).font(.meta).foregroundStyle(Color.textMuted).multilineTextAlignment(.center).frame(maxWidth: .infinity)
        case .new:
            VStack(spacing: 5) {
                HStack(spacing: 4) {
                    Rectangle().fill(Color.cobalt200).frame(height: 1)
                    Image("palmettes").renderingMode(.template).resizable().scaledToFit().frame(height: 22).accessibilityHidden(true)
                    Rectangle().fill(Color.cobalt200).frame(height: 1)
                }
                Text("New").font(.label).tracking(1.4).textCase(.uppercase)
            }
            .foregroundStyle(Color.textLink).accessibilityElement(children: .combine).accessibilityAddTraits(.isHeader)
        case .group(let said): group(said, isRoom: now.isRoom)
        }
    }

    private func group(_ said: [Said], isRoom: Bool) -> some View {
        let first = said[0], mine = first.mine
        return HStack(alignment: .bottom, spacing: 8) {
            if mine { Spacer(minLength: 56) } else if isRoom {
                Avatar(id: first.by, name: first.byName, size: 30).padding(.bottom, 22)
            }
            VStack(alignment: mine ? .trailing : .leading, spacing: 2) {
                if !mine && isRoom { Text(first.byName).font(.serif(16, medium: true)).foregroundStyle(Color.textBody).padding(.leading, 13).accessibilityHidden(true) }
                ForEach(said) { one in
                    // Inside a run the corners toward the speaker tighten.
                    Bubble(text: one.text, mine: mine, follows: one.id != first.id, leads: one.id != said.last!.id)
                        .contextMenu { menu(one) }
                        .accessibilityLabel("\(mine ? "You" : one.byName): \(one.text)")
                        .accessibilityValue(one.at.formatted(date: .omitted, time: .shortened))
                }
                Text(said.last!.at.formatted(date: .omitted, time: .shortened)).font(.sans(12, as: .caption)).foregroundStyle(Color.textFaint).padding(.horizontal, 13).padding(.top, 2).accessibilityHidden(true)
            }
            if !mine { Spacer(minLength: 40) }
        }
    }

    @ViewBuilder private func menu(_ said: Said) -> some View {
        Button("Copy", systemImage: "doc.on.doc") { UIPasteboard.general.string = said.text }
        if said.mine {
            Button("Delete", systemImage: "trash", role: .destructive) { deleting = said }
        } else {
            if talk.now?.isRoom == true {
                Button("Message \(firstName(said.byName))", systemImage: "message") {
                    Task { if !(await model.write(to: said.by)) { problem = "That didn’t work. Try again in a moment." } }
                }
            }
            Button("Report to Inside Escala", systemImage: "flag", role: .destructive) { reporting = said }
        }
    }

    @ViewBuilder private func foot(_ now: Conversation) -> some View {
        if now.away {
            Text("\(now.title) isn’t in Messages right now, so you can’t write to them.")
                .font(.sans(15)).foregroundStyle(Color.textMuted).multilineTextAlignment(.center).padding(14).frame(maxWidth: .infinity).background(Color.surfaceFlat)
        } else {
            Writer(to: now.title, text: $talk.draft) { talk.send() }
        }
    }
}

private struct Bubble: View {
    let text: String
    let mine: Bool
    /// Whether it comes after another in the same run, and whether another comes after it.
    var follows = false
    var leads = false

    /// Addresses in it can be pressed.
    private var words: AttributedString {
        var words = AttributedString(text)
        guard let links = try? NSDataDetector(types: NSTextCheckingResult.CheckingType.link.rawValue) else { return words }
        for found in links.matches(in: text, range: NSRange(text.startIndex..., in: text)) {
            guard let url = found.url, let range = Range(found.range, in: text), let there = Range(range, in: words) else { continue }
            words[there].link = url
            words[there].underlineStyle = .single
        }
        return words
    }

    var body: some View {
        let top: CGFloat = follows ? 6 : 18, bottom: CGFloat = leads ? 6 : 18
        let shape = UnevenRoundedRectangle(topLeadingRadius: mine ? 18 : top, bottomLeadingRadius: mine ? 18 : bottom, bottomTrailingRadius: mine ? bottom : 18, topTrailingRadius: mine ? top : 18)
        Text(words).font(.sans(17)).foregroundStyle(mine ? Color.marble050 : .textStrong).tint(mine ? .marble050 : .textLink)
            .padding(.horizontal, 14).padding(.vertical, 9)
            .background(mine ? Color.cobalt : .surfaceRaised, in: shape)
            .overlay { if !mine { shape.strokeBorder(Color.borderDefault) } }
            .contentShape(.contextMenuPreview, shape)
    }
}

private struct UnsentBubble: View {
    let one: Unsent
    let again: (Unsent) -> Void
    let discard: (Unsent) -> Void
    var body: some View {
        HStack {
            Spacer(minLength: 56)
            VStack(alignment: .trailing, spacing: 4) {
                Bubble(text: one.text, mine: true).opacity(0.6)
                if one.failed {
                    HStack(spacing: 14) {
                        Text("Didn’t send").foregroundStyle(Color.criticalStrong)
                        Button("Try again") { again(one) }.frame(minHeight: 44)
                        Button("Discard") { discard(one) }.frame(minHeight: 44)
                    }
                    .font(.sans(14, .medium)).padding(.horizontal, 13)
                } else {
                    Text("Sending…").font(.sans(12, as: .caption)).foregroundStyle(Color.textMuted).padding(.horizontal, 13)
                }
            }
        }
    }
}

/// Where a message is written.
private struct Writer: View {
    let to: String
    @Binding var text: String
    let send: () -> Void
    private var ready: Bool { written(text) != nil }

    var body: some View {
        HStack(alignment: .bottom, spacing: 8) {
            TextField("", text: $text, prompt: Text("Message \(to)").font(.serifItalic(18)).foregroundStyle(Color.textMuted), axis: .vertical)
                .font(.sans(17)).foregroundStyle(Color.textStrong).lineLimit(1...6).accessibilityLabel("Message \(to)")
                .padding(.horizontal, 18).padding(.vertical, 11).frame(minHeight: 46)
                .background(Color.surfaceRaised, in: RoundedRectangle(cornerRadius: 23))
                .overlay { RoundedRectangle(cornerRadius: 23).strokeBorder(Color.borderDefault) }
                .onChange(of: text) { if text.count > 4000 { text = String(text.prefix(4000)) } }
            Button(action: send) {
                Glyph("arrow-up", size: 20)
                    .foregroundStyle(ready ? Color.marble050 : .textFaint).frame(width: 46, height: 46).background(ready ? Color.accentFill : .surfaceRecessed, in: Circle())
            }
            .disabled(!ready).accessibilityLabel("Send")
        }
        .padding(.horizontal, 12).padding(.vertical, 8).background(Color.surfaceFlat)
    }
}

extension Binding where Value: ExpressibleByNilLiteral & Equatable, Value: Sendable {
    /// Whether there is one, for a question asked about it.
    var isThere: Binding<Bool> {
        Binding<Bool> { wrappedValue != nil } set: { if !$0 { wrappedValue = nil } }
    }
}
