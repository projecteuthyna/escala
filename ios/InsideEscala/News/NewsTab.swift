import SwiftUI

struct NewsTab: View {
    @Environment(Model.self) private var model
    @State private var stories: [Headline]?
    @State private var know: GoodToKnow?
    @State private var question: Question?
    @State private var failed = false
    /// What was new when the app was opened stays marked for this visit.
    @State private var fresh: Set<String> = []

    var body: some View {
        VStack(spacing: 0) {
            TabHead(title: "News") { AccountButton() } below: {}
            ScrollView {
                if let stories { list(stories) } else { Arriving(failed: failed, what: "News") { await arrive() } }
            }
            .refreshable { await arrive() }
        }
        .task(id: model.tab == .news) { if model.tab == .news { await arrive() } }
    }

    private func arrive() async {
        async let known: GoodToKnow? = try? model.service.get("/api/good-to-know")
        async let asked: Question? = try? model.service.get("/api/question")
        do {
            let now: [Headline] = try await model.service.get("/api/news")
            stories = now
            failed = false
            fresh.formUnion(now.filter(\.new).map(\.slug))
            if (try? await model.service.post("/api/news/opened")) != nil { model.newsIsNew = false }
        } catch is CancellationError { return } catch { failed = true; model.heard(error) }
        know = await known
        // One just answered here stays, with what everyone said.
        let next = await asked
        if question?.slug != next?.slug || question?.taken == false { question = next }
    }

    private func list(_ stories: [Headline]) -> some View {
        let today = Day.today()
        return LazyVStack(alignment: .leading, spacing: 0) {
            if let know { Knowing(know: know).padding(.horizontal, 16).padding(.top, 16) }
            if stories.isEmpty { Quiet("The newsletter, and notices from management, will be here.").padding(16) }
            ForEach(stories.indices, id: \.self) { at in
                Button { model.go(.story(stories[at].slug)) } label: { StoryRow(story: stories[at], fresh: fresh.contains(stories[at].slug), today: today) }.buttonStyle(Pressed())
                Divider().overlay(Color.borderDefault)
                if at == 0, let question { Asked(question: question) { self.question = $0 }; Divider().overlay(Color.borderDefault) }
            }
            if stories.isEmpty, let question { Asked(question: question) { self.question = $0 } }
        }
        .padding(.bottom, 24)
    }
}

private struct Knowing: View {
    let know: GoodToKnow
    @State private var open = false
    var body: some View {
        Button { withAnimation { open.toggle() } } label: {
            VStack(alignment: .leading, spacing: 6) {
                SectionLabel("Good to know")
                Text(know.title).font(.name).foregroundStyle(Color.textStrong)
                if open { Text(know.body).font(.sans(16)).foregroundStyle(Color.textBody) }
            }
            .multilineTextAlignment(.leading).frame(maxWidth: .infinity, alignment: .leading).padding(16)
            .background(Color.surfaceRaised, in: RoundedRectangle(cornerRadius: 16)).overlay { RoundedRectangle(cornerRadius: 16).strokeBorder(Color.borderFaint) }
        }
        .buttonStyle(.plain).accessibilityHint(open ? "" : "Shows more")
    }
}

private struct StoryRow: View {
    let story: Headline
    let fresh: Bool
    let today: String
    var body: some View {
        HStack(alignment: .top, spacing: 14) {
            Image(systemName: story.symbol).font(.system(size: 18)).foregroundStyle(Color.textLink).frame(width: 42, height: 42).background(Color.cobalt050, in: Circle()).accessibilityHidden(true)
            VStack(alignment: .leading, spacing: 6) {
                HStack(spacing: 8) {
                    if fresh { Text("New").font(.sans(12, .medium)).foregroundStyle(Color.textStrong).padding(.horizontal, 8).padding(.vertical, 2).background(Color.highlight, in: Capsule()) }
                    Text(story.when(today)).font(.small).foregroundStyle(Color.textMuted)
                }
                Text(story.headline).font(.title1).foregroundStyle(Color.textStrong)
                if let line = story.line { Text(line).font(.reading).foregroundStyle(Color.textBody) }
                if !story.listed.isEmpty { Text(story.listed.joined(separator: " · ")).font(.small).foregroundStyle(Color.textMuted) } else if story.letter { Text("Read the letter").font(.rowStrong).foregroundStyle(Color.textLink) }
            }
            .multilineTextAlignment(.leading)
            Spacer(minLength: 0)
        }
        .padding(16).padding(.vertical, 6)
    }
}

/// The question the site asks. It is answered with one press, and kept without a name.
private struct Asked: View {
    @Environment(Model.self) private var model
    let question: Question
    let answered: (Question) -> Void
    @State private var pick: String?
    @State private var busy = false
    @State private var failed = false

    var body: some View {
        VStack(alignment: .leading, spacing: 12) {
            Text(question.ask).font(.title1).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
            if !question.taken {
                LazyVGrid(columns: [GridItem(.flexible(), spacing: 10), GridItem(.flexible())], spacing: 10) {
                    ForEach(question.options) { one in
                        Button { Task { await answer(one.id) } } label: {
                            Text(one.label).font(.sans(16, .medium)).foregroundStyle(Color.textLink).multilineTextAlignment(.center).padding(8).frame(maxWidth: .infinity, minHeight: 50, maxHeight: .infinity)
                                .background(Color.surfaceRaised, in: RoundedRectangle(cornerRadius: 14)).overlay { RoundedRectangle(cornerRadius: 14).strokeBorder(Color.borderStrong) }
                        }
                    }
                }
                .disabled(busy)
                Quiet("We don’t keep your name with your answer.")
                if failed { Problem("Your answer didn’t go through. Try again in a moment.") }
            } else if let counts = question.counts {
                let total = max(counts.reduce(0) { $0 + $1.count }, 1)
                Text("Here’s how we answered.").font(.reading).foregroundStyle(Color.textBody)
                ForEach(counts, id: \.key) { one in
                    VStack(alignment: .leading, spacing: 4) {
                        HStack { Text(question.options.first { $0.id == one.key }?.label ?? ""); Spacer(); Text("\(one.count)") }.font(.sans(16, one.key == pick ? .medium : .regular)).foregroundStyle(Color.textStrong)
                        GeometryReader { Capsule().fill(one.key == pick ? Color.accentFill : .cobalt200).frame(width: max($0.size.width * Double(one.count) / Double(total), 4)) }.frame(height: 8)
                    }
                    .accessibilityElement(children: .combine)
                }
            } else { Text("Your answer is in. We’ll show everyone’s at \(question.shownAt) answers.").font(.reading).foregroundStyle(Color.textBody) }
        }
        .padding(16).padding(.vertical, 6)
    }

    private func answer(_ id: String) async {
        busy = true
        defer { busy = false }
        guard let now: Question = try? await model.service.ask("/api/question/\(question.slug)", ["pick": id]) else { return failed = true }
        pick = id
        failed = false
        answered(now)
    }
}
