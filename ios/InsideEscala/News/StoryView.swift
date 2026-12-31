import SwiftUI

struct StoryView: View {
    @Environment(Model.self) private var model
    let slug: String
    @State private var story: Story?
    @State private var failed = false
    @State private var opened: Opened?

    var body: some View {
        ScrollView {
            if let story { page(story) } else { Arriving(failed: failed, what: "The story") { await arrive() } }
        }
        .pageBar()
        .toolbar { BarItem(place: .topBarTrailing) { ShareLink(item: model.service.server.appending(path: "news/\(slug)")) } }
        .task { await arrive() }
        .opens($opened)
    }

    private func arrive() async { do { story = try await model.service.get("/api/news/\(slug.piece)") } catch is CancellationError {} catch { failed = true; model.heard(error) } }

    @ViewBuilder private func page(_ story: Story) -> some View {
        let today = Day.today()
        let shown = story.pieces.filter(\.known)
        let letter = shown.first { $0.kind == "letter" }
        VStack(alignment: .leading, spacing: 0) {
            VStack(alignment: .leading, spacing: 8) {
                Text(([story.day == today ? "Today" : Day.within(story.day, today), story.source == "management" ? "From management" : nil] as [String?]).compactMap(\.self).joined(separator: " · ")).font(.small).foregroundStyle(Color.textMuted)
                Text(story.headline).font(.headline1).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                if let line = story.line { Text(line).font(.reading).foregroundStyle(Color.textBody) }
            }
            .padding(16).padding(.bottom, 8)
            if let letter { Letter(letter: letter) }
            VStack(alignment: .leading, spacing: 26) {
                let rest = shown.filter { $0.kind != "letter" }
                ForEach(rest.indices, id: \.self) { PieceView(piece: rest[$0], today: today) }
                if shown.count < story.pieces.count { Link("Some of this story is only on the web for now. Read it there.", destination: model.service.server.appending(path: "news/\(slug)")).font(.sans(16)) }
                if !story.documents.isEmpty {
                    Card {
                        ForEach(story.documents.indices, id: \.self) { at in
                            Button { opened = Opened(path: "/api/news/\(slug)/documents/\(at)", title: story.documents[at]) } label: { CardRow(title: story.documents[at], line: "PDF") }.buttonStyle(.plain)
                        }
                    }
                }
            }
            .padding(16)
        }
        .padding(.bottom, 24)
    }
}

struct Words: View {
    let words: String
    var body: some View { Text(Self.linked(words)).font(.reading).lineSpacing(3).foregroundStyle(Color.textBody).frame(maxWidth: .infinity, alignment: .leading) }

    /// With an email address to press where there is one.
    static func linked(_ words: String) -> AttributedString {
        var said = AttributedString(words)
        for found in words.matches(of: /[\w.+-]+@[\w-]+(?:\.[\w-]+)+/) { if let there = Range(found.range, in: said) { said[there].link = URL(string: "mailto:\(found.0)") } }
        return said
    }
}

private struct Letter: View {
    let letter: Piece
    var body: some View {
        VStack(alignment: .leading, spacing: 14) {
            VStack(spacing: 6) {
                Ornament().frame(width: 156)
                Text("Escala").font(.marquee(24)).textCase(.uppercase).tracking(4).foregroundStyle(Color.textStrong)
                Ornament(bottom: true).frame(width: 156)
            }
            .foregroundStyle(Color.highlight).frame(maxWidth: .infinity).padding(.vertical, 14).accessibilityHidden(true)
            let words = letter.words ?? []
            ForEach(words.indices, id: \.self) { at in
                if letter.headings?.contains(words[at]) == true { Text(words[at]).font(.serif(21, medium: true, as: .title3)).foregroundStyle(Color.textStrong).padding(.top, 6).accessibilityAddTraits(.isHeader) } else { Words(words: words[at]) }
            }
            if let signed = letter.signed { VStack(alignment: .leading, spacing: 2) { ForEach(signed.indices, id: \.self) { Text(signed[$0]) } }.font(.serifItalic(19)).foregroundStyle(Color.textStrong) }
        }
        .padding(22).background(Color.surfaceRaised).overlay(alignment: .top) { Divider() }.overlay(alignment: .bottom) { Divider() }
    }
}

private struct PieceView: View {
    let piece: Piece
    let today: String
    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            if let title = piece.title { Text(title).font(.title1).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader) }
            switch piece.kind {
            case "dates": if let dates = piece.dates { Dates(dates: dates, today: today) }
            case "schedule": if let days = piece.days, !days.isEmpty { Schedule(days: days.sorted { $0.on < $1.on }, today: today) }
            default: if let words = piece.words { ForEach(words.indices, id: \.self) { Words(words: words[$0]) } }
            }
            if let contacts = piece.contacts { Contacts(contacts: contacts) }
        }
    }
}

private struct Contacts: View {
    let contacts: [Contact]
    var body: some View {
        Card {
            ForEach(contacts.indices, id: \.self) { at in
                let one = contacts[at]
                VStack(alignment: .leading, spacing: 4) {
                    Text(one.name).font(.name).foregroundStyle(Color.textStrong)
                    if let role = one.role { Text(role).font(.small).foregroundStyle(Color.textMuted) }
                    if let phone = one.phone, let url = URL(string: "tel:\(phone.filter { $0.isNumber || $0 == "+" })") { Link(phone, destination: url).font(.sans(16)).frame(minHeight: 32) }
                    if let email = one.email, let url = URL(string: "mailto:\(email)") { Link(email, destination: url).font(.sans(16)).frame(minHeight: 32) }
                }
                .frame(maxWidth: .infinity, alignment: .leading).padding(.horizontal, 16).padding(.vertical, 11)
            }
        }
    }
}

/// Things with dates. Those with a day of their own stand beside its number, and those that run for a while go by name.
private struct Dates: View {
    @Environment(Model.self) private var model
    let dates: [Dated]
    let today: String
    @State private var earlier = false

    var body: some View {
        let (coming, over) = Dated.sorted(dates, today)
        let runs = dates.contains { $0.until != nil }
        VStack(alignment: .leading, spacing: 14) {
            ForEach(coming.indices, id: \.self) { at in
                if runs { named(coming[at], [coming[at].place, coming[at].when(today)]) } else {
                    HStack(alignment: .top, spacing: 14) { DayMark(day: coming[at].on); named(coming[at], [coming[at].detail(today)]) }
                }
            }
            if !over.isEmpty {
                if !coming.isEmpty && !runs {
                    Button(earlier ? "Hide earlier" : "Earlier") { earlier.toggle() }.font(.rowStrong).frame(minHeight: 44)
                }
                if coming.isEmpty || runs || earlier {
                    ForEach(over.indices, id: \.self) { at in named(over[at], [runs ? over[at].place : nil, over[at].when(today), runs ? nil : over[at].detail(today)]).opacity(0.7) }
                }
            }
        }
    }

    private func named(_ one: Dated, _ lines: [String?]) -> some View {
        VStack(alignment: .leading, spacing: 2) {
            if let page = one.page, let url = URL(string: page) { Button(one.title) { _ = model.open(url) }.font(.name).foregroundStyle(Color.textLink).multilineTextAlignment(.leading) } else { Text(one.title).font(.name).foregroundStyle(Color.textStrong) }
            ForEach(lines.compactMap(\.self).filter { !$0.isEmpty }, id: \.self) { Text($0).font(.sans(15)).foregroundStyle(Color.textMuted) }
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }
}

/// Who is on, by day: a month to press, opened on today.
private struct Schedule: View {
    let days: [OnDuty]
    let today: String
    @State private var picked: String?

    private var on: OnDuty { days.first { $0.on == picked } ?? days.first { $0.on >= today } ?? days.last! }
    private var cells: [String] {
        var day = Day.on(days[0].on, plus: 1 - Day.weekday(days[0].on)), all: [String] = []
        while day <= days.last!.on { all.append(day); day = Day.on(day, plus: 1) }
        return all
    }

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            VStack(alignment: .leading, spacing: 2) {
                Text("\(on.on == today ? "Today, " : "")\(Day.name(on.on)), \(Day.long(on.on))").font(.small).foregroundStyle(Color.textMuted)
                Text(on.names.formatted(.list(type: .and)).replacing(", and ", with: " and ")).font(.serif(22, medium: true)).foregroundStyle(Color.textStrong)
            }
            LazyVGrid(columns: Array(repeating: GridItem(.flexible(), spacing: 2), count: 7), spacing: 2) {
                ForEach(0..<7, id: \.self) { Text(["S", "M", "T", "W", "T", "F", "S"][$0]).font(.meta).foregroundStyle(Color.textMuted).accessibilityHidden(true) }
                ForEach(cells, id: \.self) { day in
                    if days.contains(where: { $0.on == day }) {
                        let open = day == on.on
                        Button { picked = day } label: {
                            Text("\(Day.number(day))").font(.sans(16, open || day == today ? .medium : .regular)).foregroundStyle(open ? Color.marble050 : day == today ? .textLink : .textStrong)
                                .frame(maxWidth: .infinity, minHeight: 44).background { if open { Circle().fill(Color.cobalt) } }
                        }
                        .accessibilityLabel("\(Day.name(day)), \(Day.long(day))").accessibilityAddTraits(open ? .isSelected : [])
                    } else { Color.clear.frame(height: 44) }
                }
            }
        }
    }
}
