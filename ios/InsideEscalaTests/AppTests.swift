import CryptoKit
import UserNotifications
import XCTest
@testable import InsideEscala

/// The people, rooms and units are made up.
final class AppTests: XCTestCase {
    private var calendar: Calendar { Day.seattle }
    private let ada = "11111111-1111-4111-8111-111111111111", grace = "22222222-2222-4222-8222-222222222222"

    private func said(_ id: Int, _ by: String, at: Date, mine: Bool = false, kind: String = "said", invitedBy: String? = nil) -> Said {
        Said(id: id, kind: kind, by: by, byName: by, mine: mine, text: "Line \(id)", at: at, invitedBy: invitedBy)
    }

    // MARK: How a conversation is laid out

    func testWhatOnePersonSaysInARunIsTogether() {
        let noon = Day.moment("2027-01-12")
        let laid = Laid.out([said(1, "Ada", at: noon), said(2, "Ada", at: noon + 60), said(3, "Ada", at: noon + 60 + 301), said(4, "Grace", at: noon + 370)], newAfter: nil, now: noon, calendar: calendar)
        XCTAssertEqual(laid.map(\.id), ["d1", "g1", "g3", "g4"])
        XCTAssertEqual(laid[0], .day(1, "Today"))
    }

    func testWhatIsNewIsMarkedOnceAndNotAtOnesOwnMessage() {
        let noon = Day.moment("2027-01-12")
        let messages = [said(1, "Ada", at: noon), said(2, "Me", at: noon, mine: true), said(3, "Ada", at: noon), said(4, "Ada", at: noon)]
        XCTAssertEqual(Laid.out(messages, newAfter: 1, now: noon, calendar: calendar).map(\.id), ["d1", "g1", "g2", "new", "g3"])
    }

    func testThoseWhoJoinAreToldInOneLine() {
        let noon = Day.moment("2027-01-12")
        func joined(_ id: Int, _ who: String, _ by: String? = nil) -> Said { said(id, who, at: noon, kind: "joined", invitedBy: by) }
        XCTAssertEqual(Laid.out([joined(1, "Ada"), joined(2, "Grace"), joined(3, "Linus")], newAfter: nil, now: noon, calendar: calendar).last, .joined(1, "Ada and 2 others joined"))
        XCTAssertEqual(Laid.out([joined(1, "Ada", "Grace")], newAfter: nil, now: noon, calendar: calendar).last, .joined(1, "Ada joined, invited by Grace"))
    }

    func testAKindTheAppDoesNotKnowIsPassedOver() {
        let noon = Day.moment("2027-01-12")
        XCTAssertEqual(Laid.out([said(1, "Ada", at: noon, kind: "danced"), said(2, "Ada", at: noon)], newAfter: nil, now: noon, calendar: calendar).map(\.id), ["d2", "g2"])
    }

    // MARK: Links

    func testAddressesOnTheSiteLeadToTheirPages() {
        let site = URL(string: "https://insideescala.com")!
        func to(_ text: String) -> Destination? { Destination(URL(string: text)!, site: site) }
        XCTAssertEqual(to("https://insideescala.com/messages?c=\(ada)"), .page(.conversation(ada)))
        XCTAssertEqual(to("/rooms/\(ada)"), .page(.room(ada)))
        XCTAssertEqual(to("/governance/meetings/2027-01-12"), .governance(.date("2027-01-12")))
        XCTAssertEqual(to("/governance"), .governance(.date(nil)))
        XCTAssertEqual(to("/governance/how-it-works"), .governance(.how))
        XCTAssertEqual(to("/governance/archive"), .governance(.archive))
        XCTAssertEqual(to("/"), .tab(.home))
        XCTAssertEqual(to("/living-here"), .tab(.living))
        XCTAssertEqual(to("/invite"), .page(.invite))
        XCTAssertEqual(to("/governance/declaration#s4.4"), .page(.document("declaration", at: "s4.4")))
        XCTAssertEqual(to("/governance/rules/pets"), .page(.rule("pets", at: nil)))
        XCTAssertEqual(to("/governance/board"), .page(.role("board")))
        XCTAssertEqual(to("/news/a-story"), .page(.story("a-story")))
        XCTAssertEqual(to("https://insideescala.com/join/ABCD-1234"), .invitation("ABCD1234"))
        for other in ["https://example.com/messages", "/surveys/one", "/admin", "/rooms/not-an-id", "/governance/meetings/soon"] { XCTAssertNil(to(other), other) }
    }

    func testTheCodeIsFoundInWhateverWasPasted() {
        XCTAssertEqual(codeIn("Here’s your invitation: https://insideescala.com/join/abcd1234efgh5678?to=x"), "ABCD1234EFGH5678")
        XCTAssertEqual(codeIn(" abcd 1234-efgh "), "ABCD1234EFGH")
        XCTAssertEqual(codeIn("  "), "")
    }

    // MARK: What the service says

    func testTimesAreReadHoweverManyPlacesTheyHave() throws {
        let whole = try XCTUnwrap(Service.moment("2027-01-12T20:00:00+00:00"))
        XCTAssertEqual(whole, Day.moment("2027-01-12"))
        XCTAssertEqual(try XCTUnwrap(Service.moment("2027-01-12T20:00:00.1234567Z")).timeIntervalSince(whole), 0.1234567, accuracy: 0.0001)
        XCTAssertNil(Service.moment("yesterday"))
    }

    func testFacesAreTheOnesOnTheSite() {
        XCTAssertEqual(Look.initials("Ada Made-Up"), "AM")
        XCTAssertEqual(Look.initials("ada"), "A")
        XCTAssertEqual(Look.initials("  "), "?")
        XCTAssertEqual(Look.hue("a"), 97 % 4)
        XCTAssertEqual(Look.hue("ab"), (97 * 31 + 98) % 4)
    }

    func testTheChallengeIsTheVerifiersHash() {
        // The example in RFC 7636.
        XCTAssertEqual(SignIn.challenge("dBjftJeZ4CVP-mB92K27uhbUJU1p1r_wW1gFWFOEjXk"), "E9Melhoa2OwvFrEMTJguCHaoeK1t8URWbuGJSstw-cM")
        XCTAssertEqual(SignIn.verifier().count, 43)
        XCTAssertNotEqual(SignIn.verifier(), SignIn.verifier())
    }

    func testANotificationSaysWhoWroteAndTheWordsOnlyWhereTheyMayShow() {
        let noticed = Noticed(id: 7, conversation: ada, kind: "room", room: "Made-up walkers", by: grace, byName: "Grace Made-Up", text: "Anyone out today?")
        func shown(_ words: Bool) -> UNNotificationContent {
            let content = UNMutableNotificationContent()
            content.userInfo = [Notice.conversation: ada, Notice.message: 7]
            return Notices.written(noticed, on: content, showsWords: words)
        }
        XCTAssertEqual(shown(true).body, "Anyone out today?")
        XCTAssertFalse(shown(false).body.contains("Anyone"))
        XCTAssertEqual(shown(true).threadIdentifier, ada)
        XCTAssertEqual(shown(true).categoryIdentifier, Notice.answerable)
    }

    func testTheSignInIsKeptInTheKeychain() {
        let before = Kept.read()
        defer { if let before { before.keep() } else { Kept.forget() } }
        var kept = Kept(token: "made-up", server: URL(string: "https://example.com")!)
        XCTAssertTrue(kept.keep())
        XCTAssertEqual(Kept.read(), kept)
        kept.showsWords = false
        XCTAssertTrue(kept.keep())
        XCTAssertEqual(Kept.read(), kept)
        Kept.forget()
        XCTAssertNil(Kept.read())
    }

    // MARK: Dates

    func testAMeetingStandsWhereTheBuildingsClockSays() {
        let board = Held(date: "2027-01-12", kind: "board", time: "17:00", agenda: false, zoom: true, minutes: false)
        XCTAssertEqual(board.stage(Day.moment("2027-01-11", "23:59")), .before)
        XCTAssertEqual(board.stage(Day.moment("2027-01-12", "19:59")), .today)
        XCTAssertEqual(board.stage(Day.moment("2027-01-12", "20:00")), .over)
        XCTAssertEqual(board.says(Day.moment("2027-01-11")), "5:00 PM")
        let closes = Held(date: "2027-01-15", kind: "nominations", time: "17:00", agenda: false, zoom: false, minutes: false)
        XCTAssertEqual(closes.stage(Day.moment("2027-01-15", "17:00")), .over)
        XCTAssertEqual(closes.says(Day.moment("2027-01-15")), "Close today at 5:00 PM")
    }

    func testTheRowOfDatesIsTheLastMeetingAndWhatIsToCome() {
        func held(_ date: String, _ kind: String = "board") -> Held { Held(date: date, kind: kind, time: "17:00", agenda: false, zoom: false, minutes: false) }
        let list = [held("2026-11-17"), held("2026-12-22"), held("2026-12-28", "nominations"), held("2027-01-12"), held("2027-01-26")]
        let now = Day.moment("2027-01-05")
        XCTAssertEqual(Held.next(list, now)?.date, "2027-01-12")
        XCTAssertEqual(Held.row(list, open: "2027-01-12", now).map(\.date), ["2026-12-22", "2027-01-12", "2027-01-26"])
        XCTAssertEqual(Held.row(list, open: "2026-11-17", now).map(\.date), ["2026-11-17", "2026-12-22", "2027-01-12", "2027-01-26"])
        XCTAssertEqual(Held.comingUp(list, now).map(\.date), ["2027-01-12", "2027-01-26"])
        // With nothing to come, Governance opens on the last there was.
        XCTAssertEqual(Held.next(list, Day.moment("2027-02-01"))?.date, "2027-01-26")
    }

    func testTheColorsAreTheSites() throws {
        // Palette.swift is written from the site's tokens by sync-design.mjs; this fails when the two have parted.
        let ios = URL(fileURLWithPath: #filePath).deletingLastPathComponent().deletingLastPathComponent()
        let tokens = try String(contentsOf: ios.appending(path: "../src/web/design/tokens.css"), encoding: .utf8)
        let palette = try String(contentsOf: ios.appending(path: "InsideEscala/Design/Palette.swift"), encoding: .utf8)
        var plain: [String: String] = [:]
        for found in tokens.matches(of: /--([a-z0-9-]+):\s*#([0-9a-fA-F]{6})\s*;/) { plain[String(found.1)] = found.2.lowercased() }
        XCTAssertGreaterThan(plain.count, 20)
        for (name, hex) in plain {
            let parts = name.split(separator: "-")
            let swift = String(parts[0]) + parts.dropFirst().map { $0.prefix(1).uppercased() + $0.dropFirst() }.joined()
            XCTAssertTrue(palette.contains("static let \(swift) = Color(hex: 0x\(hex))"), "\(name) is not \(hex) in Palette.swift")
        }
    }

    func testDaysInAStoryAreSaidForTheDayTheyAreRead() {
        let run = Dated(on: "2027-01-05", title: "Painting", until: "2027-01-09")
        XCTAssertEqual(run.when("2027-01-01"), "January 5 to January 9")
        XCTAssertEqual(run.when("2027-01-06"), "Until January 9")
        XCTAssertEqual(run.when("2027-01-10"), "Ended January 9")
        XCTAssertEqual(Dated(on: "2027-01-07", title: "Wine", time: "5 PM", place: "Wine Cave").detail("2027-01-06"), "Tomorrow, 5 PM, Wine Cave")
        XCTAssertEqual(Day.on("2027-03-13", plus: 1), "2027-03-14")
        XCTAssertEqual(Day.on("2027-03-14", plus: 1), "2027-03-15")
    }

    // MARK: Pages that are read

    func testAPageOfTheSitesOwn() {
        let page = Block.page("# The Board\n\nFive owners\nare elected.\n\n## How\n\n- **Before,** read.\n- After, [see](/governance/board).\n")
        XCTAssertEqual(page.title, "The Board")
        XCTAssertEqual(page.blocks.map(\.kind), [.words, .heading(2), .item(0, nil), .item(0, nil)])
        XCTAssertEqual(page.blocks.map { String($0.text.characters) }, ["Five owners are elected.", "How", "Before, read.", "After, see."])
        XCTAssertEqual(page.blocks[3].text.runs.compactMap(\.link).first?.path(), "/governance/board")
    }

    func testAnAssociationDocument() {
        let read = Official(html: """
        <article data-title="Made-up &amp; Rules" data-effective="2024-08-17" data-revision="2" data-amended-by="x">
          <section data-kind="article" id="a1"><h2><span class="num">Article 1.</span> Words</h2>
            <section data-kind="provision" id="s1.1"><p><span class="num">1.1</span> One &lt; two.</p></section></section>
          <ul><li><p>First.</p></li><li>Second.<ul><li>Under.</li></ul></li></ul>
          <table><thead><tr><th>Size</th><th>Cost</th></tr></thead><tbody><tr><td>Big</td><td>$1</td></tr></tbody></table>
          <p class="note">A note.</p><script>no</script>
        </article>
        """, fallback: "A rule")
        XCTAssertEqual(read.title, "Made-up & Rules")
        XCTAssertEqual(read.meta, "In effect August 17, 2024 · Revision 2 · As amended")
        XCTAssertEqual(read.parts, [.init(id: "a1", label: "Article 1. Words")])
        XCTAssertEqual(read.blocks.prefix(5).map { String($0.text.characters) }, ["Article 1. Words", "1.1 One < two.", "First.", "Second.", "Under."])
        XCTAssertEqual(read.blocks.map(\.anchor).prefix(2), ["a1", "s1.1"])
        XCTAssertEqual(read.blocks[2].kind, .item(0, nil))
        XCTAssertEqual(read.blocks[4].kind, .item(1, nil))
        XCTAssertEqual(read.blocks[5].kind, .table([["Size", "Cost"], ["Big", "$1"]], head: true))
        XCTAssertEqual(read.blocks[6].kind, .note)
        XCTAssertEqual(String(read.blocks[7].text.characters), "<script>no</script>")
    }
}
