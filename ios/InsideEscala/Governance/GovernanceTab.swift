import SwiftUI

/// Governance: its band, with how it works, the archive and the row of dates, and under it whatever is open.
/// It opens on the next date there is.
struct GovernanceTab: View {
    @Environment(Model.self) private var model
    @State private var held: [Held]?
    @State private var failed = false

    var body: some View {
        Front(refresh: { await arrive() }) {
            if let held {
                let open = open(held)
                let row = Held.row(held, open: open?.date)
                Band(title: "Governance", hasOver: !row.isEmpty) {
                    HStack(spacing: 8) {
                        BandPill(glyph: "book-open", words: "How it works", current: open == nil && model.governing != .archive) { model.governing = .how }
                        BandPill(glyph: "search", words: "Archive", current: model.governing == .archive) { model.governing = .archive }
                    }
                } over: {
                    Carousel(items: row, current: open?.date ?? row.first?.date) { each in
                        DateCard(day: each.date, title: each.name, line: each.says(), current: each.date == open?.date) { model.governing = .date(each.date) }
                    }
                }
                if let open { MeetingPage(held: open, list: held).id(open.date) } else if model.governing == .archive { ArchivePage() } else { HowItWorksPage() }
                FeedbackLine(page: open.map { "/governance/meetings/\($0.date)" } ?? (model.governing == .archive ? "/governance/archive" : "/governance/how-it-works"))
                Foot()
            } else {
                Band("Governance")
                Arriving(failed: failed, what: "Governance") { await arrive() }
            }
        }
        .task { await arrive() }
    }

    /// The date that is open, where one is: the one that was picked, or the next there is. With no dates at all, how it works is.
    private func open(_ held: [Held]) -> Held? {
        guard case .date(let day) = model.governing else { return nil }
        return day.flatMap { day in held.first { $0.date == day } } ?? Held.next(held)
    }

    private func arrive() async {
        do { held = try await model.service.get("/api/governance/meetings"); failed = false } catch is CancellationError {} catch { failed = held == nil; model.heard(error) }
    }
}

/// The governing documents, as rows to open.
struct Governing: View {
    @Environment(Model.self) private var model
    var body: some View {
        row(.document("declaration", at: nil), "The Declaration", "What owners own and share")
        row(.document("bylaws", at: nil), "The Bylaws", "How the Board is chosen, and what it may do")
        row(.rules, "The rules", "Daily life in the building")
    }
    private func row(_ route: Route, _ title: String, _ line: String) -> some View { Button { model.go(route) } label: { CardRow(title: title, line: line) }.buttonStyle(.plain) }
}

/// A day as its month over its number.
struct DayMark: View {
    let day: String
    var body: some View {
        VStack(spacing: -2) {
            Text(Day.month(day)).font(.sans(13, .medium)).foregroundStyle(Color.textMuted)
            Text("\(Day.number(day))").font(.serif(25)).foregroundStyle(Color.cobalt)
        }
        .frame(minWidth: 40).accessibilityElement(children: .ignore).accessibilityLabel(Day.long(day))
    }
}

/// What a search of the archive and the governing documents finds.
struct Results: View {
    @Environment(Model.self) private var model
    let asked: String
    @State private var answer: Search?
    @State private var failed = false
    @State private var opened: Opened?

    var body: some View {
        VStack(alignment: .leading, spacing: 20) {
            if let answer {
                Quiet(answer.found.isEmpty ? "Nothing in the records matches that. Try other words." : answer.words ? "We could only look for your exact words just now." : "Closest matches first.")
                ForEach(answer.found.indices, id: \.self) { passage(answer.found[$0]) }
            } else if failed { Quiet("The search didn’t work just now. Try again in a minute.") } else { ProgressView().frame(maxWidth: .infinity).padding(.top, 60) }
        }
        .opens($opened)
        .task(id: asked) {
            answer = nil
            failed = false
            do { answer = try await model.service.get("/api/governance/archive/search?q=\(String(asked.prefix(300)).piece)") } catch is CancellationError {} catch { failed = true }
        }
    }

    private func passage(_ found: Passage) -> some View {
        let whence = found.date != nil ? ([Paper.meeting(found.kind), found.page.map { "page \($0)" }] as [String?]).compactMap(\.self).joined(separator: " · ") : found.heading
        return VStack(alignment: .leading, spacing: 5) {
            Button {
                if found.date != nil { opened = Opened(path: "/api/governance/archive/files/\(found.document.piece)", title: found.title, page: found.page) } else if let href = found.href, let url = URL(string: href) { _ = model.open(url) }
            } label: { Text(found.date.map { "\(found.title), \(Day.full($0))" } ?? found.title).font(.name).foregroundStyle(Color.textLink).multilineTextAlignment(.leading) }
            if let whence { Text(whence).font(.small).foregroundStyle(Color.textMuted) }
            Text(found.body).font(.sans(16)).foregroundStyle(Color.textBody).lineLimit(8)
        }
    }
}

/// The archive: the records to look back through, by what they say or by year.
struct ArchivePage: View {
    @Environment(Model.self) private var model
    @State private var papers: [Paper]?
    @State private var failed = false
    @State private var year = ""
    @State private var typed = ""
    @State private var asked = ""

    var body: some View {
        PageUnder {
            Opening(title: "Look back through the records.", say: "Agendas, minutes and meeting materials since 2011, and the documents Escala is governed by.")
            VStack(alignment: .leading, spacing: 16) {
                SearchBox(prompt: "Ask a question, or name a project", text: $typed) { asked = written(typed) ?? "" }
                if !asked.isEmpty { Results(asked: asked) } else if let papers { shown(papers) } else { Arriving(failed: failed, what: "The archive") { await arrive() } }
            }
        }
        .task { await arrive() }
        .onChange(of: typed) { if typed.isEmpty { asked = "" } }
    }

    private func arrive() async {
        do {
            let now: [Paper] = try await model.service.get("/api/governance/archive")
            papers = now
            if year.isEmpty { year = now.map { String($0.date.prefix(4)) }.max() ?? "" }
        } catch is CancellationError {} catch { failed = true }
    }

    private struct Together: Identifiable { var date: String; var kind: String; var papers: [Paper]; var id: String { "\(date) \(kind)" } }

    @ViewBuilder private func shown(_ papers: [Paper]) -> some View {
        let years = Set(papers.map { String($0.date.prefix(4)) }).sorted(by: >)
        let these = papers.filter { $0.date.hasPrefix(year) }
        let meetings = these.reduce(into: [Together]()) { all, one in
            if let at = all.firstIndex(where: { $0.date == one.date && $0.kind == one.kind }) { all[at].papers.append(one) } else { all.append(Together(date: one.date, kind: one.kind, papers: [one])) }
        }
        SectionLabel("By year").padding(.top, 4)
        LazyVGrid(columns: [GridItem(.adaptive(minimum: 74), spacing: 8)], spacing: 8) {
            ForEach(years, id: \.self) { each in
                Button { year = each } label: {
                    Text(each).font(.sans(16, .medium)).frame(maxWidth: .infinity, minHeight: 44)
                        .foregroundStyle(each == year ? Color.marble050 : .textLink).background(each == year ? Color.cobalt : .surfaceRaised, in: Capsule())
                        .overlay { if each != year { Capsule().strokeBorder(Color.borderStrong) } }
                }
                .accessibilityAddTraits(each == year ? .isSelected : [])
            }
        }
        if these.contains(where: { $0.blocked == true }) { BlockedNote() }
        ForEach(meetings) { held in
            VStack(alignment: .leading, spacing: 8) {
                Text("\(Day.short(held.date)) · \(Paper.meeting(held.kind))").font(.name).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                Papers(papers: held.papers)
            }
            .padding(.top, 6)
        }
        SectionLabel("The governing documents").padding(.top, 10)
        Card { Governing() }
    }
}

struct BlockedNote: View {
    var body: some View {
        Quiet("Records marked “blocked” were found to include sensitive data, so they can’t be opened here. You can ask for them by sending a records request to the General Manager.")
    }
}

struct Papers: View {
    let papers: [Paper]
    @State private var opened: Opened?
    var body: some View {
        Card {
            ForEach(papers) { paper in
                if paper.blocked == true { CardRow(title: "\(paper.title) (blocked)", tone: .textMuted, goes: false) } else {
                    Button { opened = Opened(path: "/api/governance/archive/files/\(paper.id.piece)", title: paper.title) } label: { CardRow(title: paper.title) }.buttonStyle(.plain)
                }
            }
        }
        .opens($opened)
    }
}

/// How it works: the section's overview, whose words the service keeps.
struct HowItWorksPage: View {
    @Environment(Model.self) private var model
    @State private var overview: Overview?
    @State private var failed = false
    var body: some View {
        VStack(alignment: .leading, spacing: 0) {
            if let overview {
                VStack(spacing: 16) {
                    Text(overview.title).font(.serif(36, as: .largeTitle)).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                    Text(overview.lead).font(.lead).lineSpacing(3).foregroundStyle(Color.textBody)
                }
                .multilineTextAlignment(.center).frame(maxWidth: .infinity).padding(.top, 48).padding(.bottom, 40)
                ForEach(overview.sections) { section in
                    VStack(alignment: .leading, spacing: 24) {
                        VStack(alignment: .leading, spacing: 6) {
                            Text(section.title).font(.serif(24, as: .title2)).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                            if let note = section.note { Text(note).font(.serifItalic(15)).foregroundStyle(Color.textMuted) }
                            GoLink(href: section.href, words: section.link)
                        }
                        ForEach(section.briefs.indices, id: \.self) { Brief(brief: section.briefs[$0]) }
                    }
                    .frame(maxWidth: .infinity, alignment: .leading).padding(.vertical, 32).overlay(alignment: .top) { Divider().overlay(Color.borderDefault) }
                }
            } else { Arriving(failed: failed, what: "This page") { await arrive() } }
        }
        .padding(.horizontal, 16).padding(.bottom, 16)
        .task { await arrive() }
    }
    private func arrive() async { do { overview = try await model.service.get("/api/governance/how-it-works") } catch is CancellationError {} catch { failed = true } }
}

private struct GoLink: View {
    let href: String?
    let words: String?
    var body: some View {
        if let href, let words, let url = URL(string: href) {
            Link(destination: url) { HStack(spacing: 6) { Text(words); Glyph("arrow-right", size: 16) }.font(.rowStrong).foregroundStyle(Color.textLink).frame(minHeight: 44) }
        }
    }
}

/// A brief lies flat: a small label, the name, a short blurb, a link.
struct Brief: View {
    let brief: Overview.Brief
    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            if let label = brief.label { Text(label).font(.small).foregroundStyle(Color.textFaint) }
            Text(brief.title).font(.serif(20, medium: true, as: .headline)).foregroundStyle(Color.textStrong)
            Text(brief.about).font(.serif(17)).lineSpacing(2).foregroundStyle(Color.textBody).padding(.top, 4)
            GoLink(href: brief.href, words: brief.link)
        }
        .frame(maxWidth: .infinity, alignment: .leading)
    }
}

struct RoleView: View {
    private struct Kept: Decodable { var markdown: String }
    @Environment(Model.self) private var model
    let slug: String
    @State private var page: (title: String?, blocks: [Block])?
    @State private var failed = false
    var body: some View {
        ScrollView {
            if let page {
                LazyVStack(alignment: .leading, spacing: 4) {
                    Text(page.title ?? "Governance").font(.headline1).foregroundStyle(Color.textStrong).padding(.bottom, 8).accessibilityAddTraits(.isHeader)
                    ForEach(page.blocks) { BlockView(block: $0) }
                }
                .padding(16)
            } else { Arriving(failed: failed, what: "This page") { await arrive() } }
        }
        .pageBar()
        .toolbar { BarItem(place: .topBarTrailing) { ShareLink(item: model.service.server.appending(path: "governance/\(slug)")) } }
        .task { await arrive() }
    }
    private func arrive() async {
        do { let kept: Kept = try await model.service.get("/api/governance/roles/\(slug)"); page = Block.page(kept.markdown) } catch is CancellationError {} catch { failed = true }
    }
}

struct RulesView: View {
    private struct Kept: Decodable { var rules: [Rule] }
    @Environment(Model.self) private var model
    @State private var rules: [Rule]?
    @State private var failed = false
    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                Text("The rules").font(.headline1).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                Text("The rules cover daily life in the building. The Board adopts each one as a policy and can change it without a vote of the owners, but a rule has to fit within the Declaration and the Bylaws. A new or changed rule is delivered to every owner before it takes effect.").font(.reading).foregroundStyle(Color.textBody)
                if let rules {
                    ForEach(rules) { rule in
                        Button { model.go(.rule(rule.slug, at: nil)) } label: {
                            HStack {
                                VStack(alignment: .leading, spacing: 4) {
                                    Text(rule.name).font(.serif(21, medium: true, as: .title3)).foregroundStyle(Color.textStrong)
                                    Text(rule.blurb).font(.sans(16)).foregroundStyle(Color.textBody)
                                }
                                Spacer(minLength: 8)
                                Chevron()
                            }
                            .multilineTextAlignment(.leading).padding(16).background(Color.surfaceRaised, in: RoundedRectangle(cornerRadius: 16)).overlay { RoundedRectangle(cornerRadius: 16).strokeBorder(Color.borderFaint) }
                        }
                        .buttonStyle(.plain)
                    }
                } else { Arriving(failed: failed, what: "The list") { await arrive() } }
            }
            .padding(16)
        }
        .pageBar()
        .task { await arrive() }
    }
    private func arrive() async { do { let kept: Kept = try await model.service.get("/api/governance/rules"); rules = kept.rules } catch is CancellationError {} catch { failed = true } }
}

/// Where a governing document stands: under how it works, among the documents Escala is governed by.
private struct Beside: View {
    @Environment(Model.self) private var model
    /// The address of the document that is open, or of a rule.
    let open: String
    private static let governing: [(String, String, Route)] = [
        ("The Declaration", "/governance/declaration", .document("declaration", at: nil)), ("The Bylaws", "/governance/bylaws", .document("bylaws", at: nil)), ("The rules", "/governance/rules", .rules),
    ]
    var body: some View {
        let rule = open.hasPrefix("/governance/rules/")
        VStack(alignment: .leading, spacing: 20) {
            HStack(spacing: 6) {
                Button("How it works") { model.jump(.governance(.how)) }.foregroundStyle(Color.textLink)
                Text("/").accessibilityHidden(true)
                if rule { Button("The rules") { model.jump(.page(.rules)) }.foregroundStyle(Color.textLink) } else { Text("The governing documents") }
            }
            .font(.small).foregroundStyle(Color.textMuted)
            VStack(alignment: .leading, spacing: 0) {
                SectionLabel("The governing documents").padding(.bottom, 4)
                ForEach(Self.governing, id: \.1) { name, address, route in
                    let current = open == address || (rule && address == "/governance/rules")
                    Button(name) { if open != address { model.jump(.page(route)) } }
                        .font(.sans(16, current ? .medium : .regular)).foregroundStyle(current ? Color.textStrong : .textBody).frame(minHeight: 44)
                        .accessibilityAddTraits(current ? .isSelected : [])
                }
            }
        }
    }
}

/// The Declaration, the Bylaws or a rule, under the Association's mark.
struct OfficialView: View {
    private struct Kept: Decodable { var html: String }
    @Environment(Model.self) private var model
    let path: String
    let web: String
    let fallback: String
    var at: String?
    @State private var official: Official?
    @State private var failed = false

    var body: some View {
        ScrollViewReader { scroll in
            ScrollView {
                if let official {
                    VStack(alignment: .leading, spacing: 24) {
                        Beside(open: web)
                        LazyVStack(alignment: .leading, spacing: 4) {
                            VStack(alignment: .leading, spacing: 20) {
                                HStack(alignment: .center, spacing: 20) {
                                    Image("mark").resizable().scaledToFit().frame(width: 80).accessibilityHidden(true)
                                    VStack(alignment: .leading, spacing: 10) {
                                        Text(official.title).font(.serif(28, as: .title)).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                                        if let meta = official.meta { Text(meta).font(.small).foregroundStyle(Color.textMuted) }
                                    }
                                }
                                Divider().overlay(Color.borderDefault)
                            }
                            .padding(.bottom, 16)
                            ForEach(official.blocks) { block in BlockView(block: block).id(block.id) }
                        }
                        .padding(.horizontal, 20).padding(.vertical, 24).background(Color.surfaceRaised)
                        .overlay { Rectangle().strokeBorder(Color.borderFaint) }.overlay(alignment: .top) { Color.cobalt700.frame(height: 4) }.lifted()
                    }
                    .padding(.horizontal, 16).padding(.top, 24).padding(.bottom, 48)
                    .onAppear { if let at { go(to: at, official, scroll) } }
                } else { Arriving(failed: failed, what: "The document") { await arrive() } }
            }
            .toolbar {
                if let official, !official.parts.isEmpty {
                    BarItem(place: .topBarTrailing) {
                        Menu("In this document", systemImage: "list.bullet") { ForEach(official.parts) { part in Button(part.label) { go(to: part.id, official, scroll) } } }
                    }
                }
                BarItem(place: .topBarTrailing) { ShareLink(item: model.service.server.appending(path: web)) }
            }
        }
        .pageBar(official == nil ? "" : fallback == "A rule" ? "The rules" : fallback)
        .task { await arrive() }
    }

    private func go(to anchor: String, _ official: Official, _ scroll: ScrollViewProxy) {
        guard let block = official.blocks.first(where: { $0.anchor == anchor }) else { return }
        Task {
            scroll.scrollTo(block.id, anchor: .top)
            // How tall what is above it is was a guess until it was drawn.
            for _ in 1...3 {
                try? await Task.sleep(for: .milliseconds(60))
                scroll.scrollTo(block.id, anchor: .top)
            }
        }
    }
    private func arrive() async {
        guard official == nil else { return }
        do {
            let kept: Kept = try await model.service.get(path)
            official = await Task.detached { [fallback] in Official(html: kept.html, fallback: fallback) }.value
        } catch is CancellationError {} catch { failed = true }
    }
}
