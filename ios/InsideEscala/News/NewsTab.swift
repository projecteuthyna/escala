import SwiftUI

/// The building's news, the newest first.
struct NewsTab: View {
    @Environment(Model.self) private var model
    @State private var stories: [Headline]?
    @State private var failed = false
    /// What was new when the app was opened stays marked for this visit.
    @State private var fresh: Set<String> = []

    var body: some View {
        Front(refresh: { await arrive() }) {
            Band("News")
            if let stories {
                list(stories)
                FeedbackLine(page: "/news")
                Foot()
            } else { Arriving(failed: failed, what: "News") { await arrive() } }
        }
        .task(id: model.tab == .news) { if model.tab == .news { await arrive() } }
    }

    private func arrive() async {
        do {
            let now: [Headline] = try await model.service.get("/api/news")
            stories = now
            failed = false
            fresh.formUnion(now.filter(\.new).map(\.slug))
            if (try? await model.service.post("/api/news/opened")) != nil { model.newsIsNew = false }
        } catch is CancellationError {} catch { failed = stories == nil; model.heard(error) }
    }

    @ViewBuilder private func list(_ stories: [Headline]) -> some View {
        let today = Day.today()
        if stories.isEmpty {
            PageUnder { Opening(title: "The building’s news is coming here.", say: "Notices from management will appear here, along with reports on what’s before the Board, news from the committees, and events in the building.") }
        } else {
            LazyVStack(alignment: .leading, spacing: 0) {
                ForEach(stories.indices, id: \.self) { at in
                    if at > 0 { Divider().overlay(Color.borderDefault) }
                    Button { model.go(.story(stories[at].slug)) } label: { StoryRow(story: stories[at], fresh: fresh.contains(stories[at].slug), today: today) }.buttonStyle(.plain)
                }
            }
            .padding(.horizontal, 16).padding(.bottom, 16)
        }
    }
}

private struct StoryRow: View {
    let story: Headline
    let fresh: Bool
    let today: String
    var body: some View {
        HStack(alignment: .top, spacing: 16) {
            Glyph(story.glyphName, size: 22).foregroundStyle(Color.cobalt700).frame(width: 44, height: 44).background(Color.glyphGround, in: Circle())
            VStack(alignment: .leading, spacing: 0) {
                HStack(spacing: 8) {
                    if fresh { Text("New").font(.sans(12, .medium, as: .caption)).foregroundStyle(Color.highlightOn).padding(.horizontal, 8).padding(.vertical, 1).background(Color.highlight, in: Capsule()) }
                    Text(story.when(today)).font(.small).foregroundStyle(Color.textMuted)
                }
                .padding(.bottom, 4)
                Text(story.headline).font(.serif(28, as: .title)).foregroundStyle(Color.textStrong)
                if let line = story.line { Text(line).font(.serif(18)).lineSpacing(3).foregroundStyle(Color.textBody).padding(.top, 12) }
                if !story.listed.isEmpty { Text(story.listed.joined(separator: "   ")).font(.row).foregroundStyle(Color.textLink).padding(.top, 12) } else if story.letter { Text("Read the letter").font(.rowStrong).foregroundStyle(Color.textLink).padding(.top, 12) }
            }
            .multilineTextAlignment(.leading)
            Spacer(minLength: 0)
        }
        .padding(.vertical, 32).contentShape(Rectangle()).accessibilityElement(children: .combine)
    }
}
