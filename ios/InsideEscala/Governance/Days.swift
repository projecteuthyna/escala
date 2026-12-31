import Foundation

/// A day on the building's own clock, as the service writes it: '2027-01-12'.
/// Days compare as they are written.
enum Day {
    static let seattle: Calendar = {
        var calendar = Calendar(identifier: .gregorian)
        calendar.timeZone = TimeZone(identifier: "America/Los_Angeles")!
        return calendar
    }()

    static func today(_ now: Date = .now) -> String {
        let part = seattle.dateComponents([.year, .month, .day], from: now)
        return String(format: "%04d-%02d-%02d", part.year!, part.month!, part.day!)
    }

    /// The moment it is so many minutes into a day in Seattle.
    static func moment(_ day: String, _ time: String = "12:00") -> Date {
        let part = (day.split(separator: "-") + time.split(separator: ":")).compactMap { Int($0) }
        guard part.count >= 5 else { return .distantPast }
        return seattle.date(from: DateComponents(year: part[0], month: part[1], day: part[2], hour: part[3], minute: part[4])) ?? .distantPast
    }

    static func on(_ day: String, plus days: Int) -> String { today(seattle.date(byAdding: .day, value: days, to: moment(day))!) }
    static func weekday(_ day: String) -> Int { seattle.component(.weekday, from: moment(day)) }
    static func number(_ day: String) -> Int { Int(day.suffix(2)) ?? 0 }

    private static func said(_ day: String, _ how: Date.FormatStyle) -> String {
        var how = how.locale(Locale(identifier: "en_US"))
        how.timeZone = seattle.timeZone
        return moment(day).formatted(how)
    }
    /// 'January 12', 'Tuesday', 'Jan', 'September 15, 2026' and 'Sep 15'.
    static func long(_ day: String) -> String { said(day, .dateTime.month(.wide).day()) }
    static func name(_ day: String) -> String { said(day, .dateTime.weekday(.wide)) }
    static func month(_ day: String) -> String { said(day, .dateTime.month(.abbreviated)) }
    static func full(_ day: String) -> String { said(day, .dateTime.year().month(.wide).day()) }
    static func short(_ day: String) -> String { said(day, .dateTime.month(.abbreviated).day()) }

    /// 'December 18', with its year when that isn't this one.
    static func within(_ day: String, _ today: String) -> String { day.prefix(4) == today.prefix(4) ? long(day) : full(day) }

    /// '17:00' as '5:00 PM'.
    static func hour(_ time: String) -> String {
        let part = time.split(separator: ":").compactMap { Int($0) }
        guard part.count >= 2 else { return time }
        return "\(part[0] % 12 == 0 ? 12 : part[0] % 12):\(String(format: "%02d", part[1])) \(part[0] < 12 ? "AM" : "PM")"
    }
}

/// What anyone may know of a date in Governance.
struct Held: Decodable, Equatable, Identifiable {
    enum Stage { case before, today, over }
    var date: String
    var kind: String
    var time: String?
    var line: String?
    var agenda: Bool
    var zoom: Bool
    var minutes: Bool
    var id: String { date }

    var closes: Bool { kind == "nominations" }
    var name: String { switch kind { case "annual": "Annual meeting"; case "nominations": "Nominations"; default: "Board meeting" } }

    func stage(_ now: Date = .now) -> Stage {
        let today = Day.today(now)
        if date != today { return date < today ? .over : .before }
        guard let time else { return .today }
        // A meeting is still on three hours after it starts. Nominations are over the minute they close.
        return now < Day.moment(date, time).addingTimeInterval(closes ? 0 : 3 * 3600) ? .today : .over
    }

    /// What its row says under its name.
    func says(_ now: Date = .now) -> String {
        let stage = stage(now), hour = time.map(Day.hour)
        if closes { return stage == .over ? "Closed" : (["Close", stage == .today ? "today" : nil, hour.map { "at \($0)" }] as [String?]).compactMap(\.self).joined(separator: " ") }
        switch stage {
        case .over: return minutes ? "The minutes are in" : "Minutes to come"
        case .today: return hour.map { "Today, \($0)" } ?? "Today"
        case .before: return hour ?? "Time to come"
        }
    }

    /// The date Governance opens on: the next one, or the last there was.
    static func next(_ list: [Held], _ now: Date = .now) -> Held? { list.first { $0.stage(now) != .over } ?? list.last }

    /// The row of dates: the last meeting there was, what is to come, and the one that is open.
    static func row(_ list: [Held], open: String?, _ now: Date = .now) -> [Held] {
        let last = list.last { !$0.closes && $0.stage(now) == .over }
        return list.filter { $0 == last || $0.date == open || $0.stage(now) != .over }
    }

    /// The next dates there are, three at most.
    static func comingUp(_ list: [Held], _ now: Date = .now) -> [Held] { Array(list.filter { $0.stage(now) != .over }.prefix(3)) }

    /// The headline of its page, and a line under it.
    func headline(_ now: Date = .now) -> (String, String?) {
        let stage = stage(now), day = stage == .today ? "today" : Day.long(date)
        if closes { return stage == .over ? ("Nominations closed \(day).", nil) : ("Nominations close \(day).", line) }
        if stage == .over { return (kind == "annual" ? "The annual meeting was \(day)." : "The Board met \(day).", minutes ? "The minutes are in." : "Minutes to come.") }
        return kind == "annual" ? ("The annual meeting is \(day).", line) : ("The Board meets \(day).", line ?? "Owners can speak at the start and near the end.")
    }
}

struct Matter: Decodable, Equatable { var title: String; var note: String?; var speak: Bool?; var outcome: String? }
struct Zoom: Decodable, Equatable { var link: String; var number: String; var passcode: String; var phone: String }
struct Meeting: Decodable, Equatable {
    struct Part: Decodable, Equatable { var title: String; var text: String?; var items: [Matter]? }
    var place: String?
    var email: String?
    var form: Bool
    var package: Bool
    var earlier: String?
    var parts: [Part]
    var agenda: [Matter]
    var usual: Bool
    var decided: [Matter]?
    var raised: String?
    var zoom: Zoom?
}

/// A meeting's document in the archive.
struct Paper: Decodable, Equatable, Identifiable {
    var id: String
    var title: String
    var date: String
    var kind: String
    var blocked: Bool?

    static func meeting(_ kind: String) -> String {
        switch kind {
        case "special": "Special Board meeting"
        case "organizational": "Organizational meeting"
        case "annual": "Annual meeting"
        case "budget": "Budget meeting"
        case "board": "Board meeting"
        case "governing": "Governing document"
        default: "Meeting"
        }
    }
    /// The documents of the meeting a page is about. A budget meeting has no page.
    static func of(_ papers: [Paper], _ held: Held) -> [Paper] {
        papers.filter { $0.date == held.date && (held.kind == "annual" ? $0.kind == "annual" : held.kind == "board" && ["board", "special", "organizational"].contains($0.kind)) }
    }
}
struct Passage: Decodable, Equatable { var document: String; var title: String; var date: String?; var kind: String; var href: String?; var page: Int?; var heading: String?; var body: String }
struct Search: Decodable { var found: [Passage]; var words: Bool }
struct Rule: Decodable, Identifiable { var slug: String; var name: String; var blurb: String; var id: String { slug } }
struct Overview: Decodable {
    struct Brief: Decodable { var label: String?; var title: String; var about: String; var href: String?; var link: String? }
    struct Section: Decodable, Identifiable { var id: String; var title: String; var note: String?; var href: String?; var link: String?; var briefs: [Brief] }
    var title: String
    var lead: String
    var sections: [Section]
}
