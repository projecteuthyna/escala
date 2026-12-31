import SwiftUI

struct GovernanceTab: View {
    @Environment(Model.self) private var model
    @State private var held: [Held]?
    @State private var failed = false
    @State private var typed = ""
    @State private var asked = ""

    var body: some View {
        VStack(spacing: 0) {
            TabHead(title: "Governance") { AccountButton() } below: {
                SearchBox(prompt: "Search the records since 2011", text: $typed) { asked = written(typed) ?? "" }
            }
            ScrollView {
                if !asked.isEmpty { Results(asked: asked).padding(16) } else if let held { front(held) } else { Arriving(failed: failed, what: "Governance") { await arrive() } }
            }
            .scrollDismissesKeyboard(.immediately).refreshable { await arrive() }
        }
        .task { await arrive() }
        .onChange(of: typed) { if typed.isEmpty { asked = "" } }
    }

    private func arrive() async {
        do { held = try await model.service.get("/api/governance/meetings"); failed = false } catch is CancellationError {} catch { failed = true }
    }

    private func front(_ held: [Held]) -> some View {
        let coming = held.filter { $0.stage() != .over }.prefix(4)
        let last = held.last { !$0.closes && $0.stage() == .over }
        return VStack(alignment: .leading, spacing: 12) {
            if !coming.isEmpty {
                SectionLabel("Coming up")
                Card { ForEach(coming) { HeldRow(held: $0) } }
            }
            if let last {
                SectionLabel("Latest").padding(.top, 10)
                Card { HeldRow(held: last) }
            }
            SectionLabel("Documents").padding(.top, 10)
            Card {
                Governing()
                go(.archive, "The archive", "Agendas, minutes and meeting materials since 2011")
            }
            SectionLabel("How it works").padding(.top, 10)
            Card {
                go(.howItWorks, "How it works", "The owners, the Board and the company it hires")
                go(.role("your-part"), "Your part in it", "Keep up, have your say, and decide")
            }
        }
        .padding(16)
    }
    private func go(_ route: Route, _ title: String, _ line: String) -> some View { Button { model.go(route) } label: { CardRow(title: title, line: line) }.buttonStyle(.plain) }
}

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

struct HeldRow: View {
    @Environment(Model.self) private var model
    let held: Held
    var body: some View {
        Button { model.go(.meeting(held.date)) } label: {
            HStack(spacing: 16) {
                DayMark(day: held.date)
                VStack(alignment: .leading, spacing: 1) {
                    Text(held.name).font(.name).foregroundStyle(Color.textStrong)
                    Text(held.says()).font(.small).foregroundStyle(Color.textMuted)
                }
                Spacer(minLength: 0)
                Chevron()
            }
            .padding(.horizontal, 16).padding(.vertical, 8).contentShape(Rectangle()).accessibilityElement(children: .combine)
        }
        .buttonStyle(.plain)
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

struct ArchiveView: View {
    @Environment(Model.self) private var model
    @State private var papers: [Paper]?
    @State private var failed = false
    @State private var year = ""
    @State private var typed = ""
    @State private var asked = ""

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                Text("Look back through the records.").font(.headline1).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                Text("Agendas, minutes and meeting materials since 2011, and the documents Escala is governed by.").font(.reading).foregroundStyle(Color.textBody)
                HStack(spacing: 10) {
                    Image(systemName: "magnifyingglass").foregroundStyle(Color.textMuted).accessibilityHidden(true)
                    TextField("", text: $typed, prompt: Text("Ask a question, or name a project").foregroundStyle(Color.textMuted)).font(.sans(17)).submitLabel(.search)
                        .accessibilityLabel("Search the archive").onSubmit { asked = written(typed) ?? "" }
                }
                .padding(.horizontal, 14).frame(minHeight: 46).background(Color.surfaceRecessed, in: Capsule())
                if !asked.isEmpty { Results(asked: asked) } else if let papers { shown(papers) } else { Arriving(failed: failed, what: "The archive") { await arrive() } }
            }
            .padding(16)
        }
        .scrollDismissesKeyboard(.immediately).pageBar()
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

struct HowItWorksView: View {
    @Environment(Model.self) private var model
    @State private var overview: Overview?
    @State private var failed = false
    var body: some View {
        ScrollView {
            if let overview {
                VStack(alignment: .leading, spacing: 16) {
                    Text(overview.title).font(.headline1).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                    Text(overview.lead).font(.reading).foregroundStyle(Color.textBody)
                    ForEach(overview.sections) { section in
                        VStack(alignment: .leading, spacing: 4) {
                            Text(section.title).font(.title1).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                            if let note = section.note { Text(note).font(.small).foregroundStyle(Color.textMuted) }
                            GoLink(href: section.href, words: section.link)
                        }
                        .padding(.top, 14)
                        ForEach(section.briefs.indices, id: \.self) { BriefCard(brief: section.briefs[$0]) }
                    }
                }
                .padding(16)
            } else { Arriving(failed: failed, what: "This page") { await arrive() } }
        }
        .pageBar("How it works")
        .task { await arrive() }
    }
    private func arrive() async { do { overview = try await model.service.get("/api/governance/how-it-works") } catch is CancellationError {} catch { failed = true } }
}

private struct GoLink: View {
    let href: String?
    let words: String?
    var body: some View {
        if let href, let words, let url = URL(string: href) {
            Link(destination: url) { HStack(spacing: 6) { Text(words); Image(systemName: "arrow.right").font(.system(size: 13, weight: .medium)) }.font(.rowStrong).foregroundStyle(Color.textLink).frame(minHeight: 44) }
        }
    }
}

struct BriefCard: View {
    let brief: Overview.Brief
    var body: some View {
        VStack(alignment: .leading, spacing: 4) {
            if let label = brief.label { Text(label).font(.meta).foregroundStyle(Color.secondaryStrong) }
            Text(brief.title).font(.serif(22, medium: true, as: .title3)).foregroundStyle(Color.textStrong)
            Text(brief.about).font(.sans(16)).foregroundStyle(Color.textBody)
            GoLink(href: brief.href, words: brief.link)
        }
        .frame(maxWidth: .infinity, alignment: .leading).padding(16).background(Color.surfaceRaised, in: RoundedRectangle(cornerRadius: 16)).overlay { RoundedRectangle(cornerRadius: 16).strokeBorder(Color.borderFaint) }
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
                    LazyVStack(alignment: .leading, spacing: 4) {
                        VStack(alignment: .leading, spacing: 10) {
                            Image("mark").resizable().scaledToFit().frame(width: 84).accessibilityHidden(true)
                            Text(official.title).font(.serif(29, as: .title)).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                            if let meta = official.meta { Text(meta).font(.small).foregroundStyle(Color.textMuted) }
                            Divider()
                        }
                        .padding(.bottom, 12)
                        ForEach(official.blocks) { block in BlockView(block: block).id(block.id) }
                    }
                    .padding(18).background(Color.surfaceRaised)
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
