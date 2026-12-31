import SwiftUI

/// The home page: a question answered with one press, the rooms, a member's
/// invitation, the suggestion box, something good to know, and the next dates in Governance.
struct HomeTab: View {
    @Environment(Model.self) private var model
    @State private var question: Question?
    @State private var rooms: [StandingRoom]?
    @State private var know: GoodToKnow?
    @State private var soon: [Held] = []
    @State private var failed = false
    @State private var starting = false

    static let suggest = "What would make living at Escala better?"

    var body: some View {
        Front(refresh: { await arrive() }) {
            if let rooms {
                cover
                under(rooms)
                Foot()
            } else { Arriving(failed: failed, what: "Inside Escala") { await arrive() } }
        }
        .task(id: model.tab == .home) { if model.tab == .home { await arrive() } }
        .sheet(isPresented: $starting) {
            NavigationStack {
                NewRoom { starting = false }
                    .toolbar { BarItem(place: .cancellationAction) { Button { starting = false } label: { Label { Text("Close") } icon: { Glyph("x", size: 20) } } } }
            }
        }
    }

    private func arrive() async {
        async let asked: Question? = try? model.service.get("/api/question")
        async let known: GoodToKnow? = try? model.service.get("/api/good-to-know")
        async let held: [Held]? = try? model.service.get("/api/governance/meetings")
        do { rooms = try await model.service.get("/api/rooms"); failed = false } catch is CancellationError { return } catch { failed = rooms == nil; model.heard(error) }
        know = await known
        soon = Held.comingUp(await held ?? [])
        // One just answered here stays, with what everyone said.
        let next = await asked
        if question?.slug != next?.slug || question?.taken == false { question = next }
    }

    /// The cobalt the page opens on. The box sits across its bottom edge.
    private var cover: some View {
        VStack(alignment: .leading, spacing: 32) {
            Text(question?.ask ?? Self.suggest).font(.opening).tracking(-0.4).foregroundStyle(Color.marble050).accessibilityAddTraits(.isHeader)
            if let question { QuestionBox(question: question) { self.question = $0 } } else { Sheet(title: "The suggestion box is open.") { NoteBox() } }
        }
        .frame(maxWidth: .infinity, alignment: .leading).padding(.horizontal, 16).padding(.top, 32)
        .background { VStack(spacing: 0) { Color.cobalt; Color.clear.frame(height: 64) } }
    }

    private func under(_ rooms: [StandingRoom]) -> some View {
        VStack(alignment: .leading, spacing: 40) {
            VStack(spacing: 12) {
                PartTitle("Rooms").padding(.bottom, 4)
                ForEach(rooms) { room in
                    HomeCard(title: room.name, line: room.purpose) { Avatar(id: room.id, name: room.name, room: true, size: 40) } open: {
                        model.go(room.isIn ? .conversation(room.id) : .room(room.id))
                    }
                }
                HomeCard(title: "Start a room", line: "Wine, walking, dogs, bridge") {
                    Glyph("plus", size: 22).foregroundStyle(Color.cobalt700).frame(width: 40, height: 40).background(Color.glyphGround, in: Circle())
                } open: {
                    // Someone who hasn't turned Messages on does that first.
                    if model.me?.messages == true { starting = true } else { model.jump(.tab(.messages)) }
                }
            }
            VStack(alignment: .leading, spacing: 16) {
                VStack(alignment: .leading, spacing: 4) {
                    PartTitle("Know someone who should be here?")
                    Text("Neighbors join by invitation, and yours is ready to send.").font(.row).foregroundStyle(Color.textBody)
                }
                Button("Invite a neighbor") { model.go(.invite) }.buttonStyle(Pill(kind: .outlined))
            }
            .padding(.vertical, 24).overlay(alignment: .top) { Divider().overlay(Color.borderDefault) }.overlay(alignment: .bottom) { Divider().overlay(Color.borderDefault) }
            if question != nil {
                VStack(spacing: 16) {
                    PartTitle("The suggestion box is open.")
                    Sheet {
                        Text(Self.suggest).font(.row).foregroundStyle(Color.textBody).padding(.bottom, 16)
                        NoteBox()
                    }
                }
            }
            if let know {
                VStack(spacing: 16) {
                    PartTitle("Good to know")
                    Sheet {
                        Text(know.title).font(.serif(20, medium: true, as: .headline)).foregroundStyle(Color.textStrong)
                        Text(know.body).font(.row).foregroundStyle(Color.textBody).padding(.top, 6)
                    }
                }
            }
            if !soon.isEmpty {
                VStack(spacing: 12) {
                    PartTitle("Coming up").padding(.bottom, 4)
                    ForEach(soon) { held in DateCard(day: held.date, title: held.name, line: held.says()) { model.jump(.governance(.date(held.date))) } }
                }
            }
        }
        .padding(.horizontal, 16).padding(.top, 40).padding(.bottom, 48)
    }
}

/// A room, or the way to start one, on a raised card.
private struct HomeCard<Leading: View>: View {
    let title: String
    let line: String
    @ViewBuilder var leading: Leading
    let open: () -> Void
    var body: some View {
        Button(action: open) {
            HStack(spacing: 16) {
                leading
                VStack(alignment: .leading, spacing: 3) {
                    Text(title).font(.serif(20, medium: true, as: .headline)).foregroundStyle(Color.textStrong)
                    if !line.isEmpty { Text(line).font(.sans(13, as: .footnote)).foregroundStyle(Color.textMuted) }
                }
                .multilineTextAlignment(.leading)
                Spacer(minLength: 0)
            }
            .padding(.horizontal, 20).padding(.vertical, 16).frame(minHeight: 88)
            .background(Color.surfaceRaised, in: RoundedRectangle(cornerRadius: 14)).lifted().contentShape(RoundedRectangle(cornerRadius: 14))
        }
        .buttonStyle(.plain).accessibilityElement(children: .combine)
    }
}

/// The question the site asks. It is answered with one press, and kept without a name.
private struct QuestionBox: View {
    @Environment(Model.self) private var model
    let question: Question
    let answered: (Question) -> Void
    @State private var pick: String?
    @State private var busy = false
    @State private var failed = false

    var body: some View {
        Sheet {
            if !question.taken {
                // The words are the control, on hairlines from edge to edge of the sheet.
                VStack(spacing: 0) {
                    ForEach(question.options) { one in
                        Button { Task { await answer(one.id) } } label: {
                            HStack(spacing: 12) {
                                Text(one.label).font(.serif(22, as: .title3)).foregroundStyle(Color.textStrong).multilineTextAlignment(.leading)
                                Spacer(minLength: 0)
                                Circle().strokeBorder(Color.borderStrong, lineWidth: 1.5).frame(width: 20, height: 20)
                            }
                            .padding(.vertical, 16).contentShape(Rectangle())
                        }
                        .buttonStyle(.plain)
                        Divider().overlay(Color.borderDefault)
                    }
                }
                .padding(.top, -12).disabled(busy)
                Text("We don’t keep your name with your answer.").font(.small).foregroundStyle(Color.textMuted).padding(.top, 16)
                if failed { Problem("Your answer didn’t go through. Try again in a moment.").padding(.top, 12) }
            } else if let counts = question.counts {
                let total = max(counts.reduce(0) { $0 + $1.count }, 1)
                Text("Here’s how we answered.").font(.serif(24, as: .title2)).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                ForEach(counts, id: \.key) { one in
                    VStack(alignment: .leading, spacing: 6) {
                        HStack { Text(question.options.first { $0.id == one.key }?.label ?? ""); Spacer(); Text("\(one.count)").fontWeight(.medium) }.font(.row).foregroundStyle(Color.textStrong)
                        GeometryReader { RoundedRectangle(cornerRadius: 4).fill(one.key == pick ? Color.cobalt700 : .cobalt200).frame(width: max($0.size.width * Double(one.count) / Double(total), 4)) }.frame(height: 8)
                    }
                    .padding(.top, 12).accessibilityElement(children: .combine)
                }
            } else {
                Text("Your answer is in.").font(.serif(24, as: .title2)).foregroundStyle(Color.textStrong).accessibilityAddTraits(.isHeader)
                Text("We’ll show everyone’s at \(question.shownAt) answers.").font(.row).foregroundStyle(Color.textBody).padding(.top, 12)
            }
        }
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

/// An app that isn't open yet: what will be there, and a box for what people would like there.
struct LivingHereTab: View {
    var body: some View {
        Front {
            Band("Living Here")
            PageUnder {
                VStack(alignment: .leading, spacing: 16) {
                    Opening(title: "Get the most out of living at Escala.")
                    Text("There’s a lot to this building, and it can take years to learn it all. We’re going to gather it here: what the building offers, how to use it, and what your neighbors have found out along the way.").font(.lead).lineSpacing(3).foregroundStyle(Color.textBody)
                    Text("Tell us what you’d like to know, or what you know that the rest of us should.").font(.lead).lineSpacing(3).foregroundStyle(Color.textBody)
                }
                Sheet {
                    AskMark(words: "What would you put in Living Here?").font(.serif(24, as: .title2)).foregroundStyle(Color.textStrong).padding(.bottom, 12).accessibilityAddTraits(.isHeader)
                    NoteBox(page: "/living-here")
                }
            }
            Foot()
        }
    }
}
