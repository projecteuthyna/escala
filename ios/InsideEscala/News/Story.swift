import Foundation

struct Headline: Decodable, Identifiable, Equatable {
    var slug: String
    var day: String
    var source: String
    var glyph: String
    var headline: String
    var line: String?
    var parts: [String]
    var letter: Bool
    var new: Bool
    var draft: Bool
    var id: String { slug }

    /// The parts to list, or none where the story is short enough to just read.
    var listed: [String] { parts.count >= 4 ? parts : [] }
    func when(_ today: String) -> String { ([day == today ? "Today" : Day.within(day, today), source == "management" ? "From management" : nil] as [String?]).compactMap(\.self).joined(separator: " · ") }

    var symbol: String {
        switch glyph {
        case "bell": "bell"
        case "calendar": "calendar"
        case "car": "car"
        case "clock": "clock"
        case "concierge": "bell.and.waves.left.and.right"
        case "key": "key"
        case "landmark": "building.columns"
        case "newspaper": "newspaper"
        case "package": "shippingbox"
        case "person": "person"
        case "people": "person.2"
        case "stairs": "stairs"
        case "trash": "trash"
        case "warning": "exclamationmark.triangle"
        case "wine": "wineglass"
        case "wrench": "wrench"
        default: "envelope"
        }
    }
}

struct Contact: Decodable, Equatable { var name: String; var role: String?; var email: String?; var phone: String? }

/// Something with a date. `until` is its last day, where it runs for more than one.
struct Dated: Decodable, Equatable {
    var on: String
    var title: String
    var until: String?
    var time: String?
    var place: String?
    var note: String?
    var page: String?

    var last: String { until ?? on }
    func isOver(_ today: String) -> Bool { last < today }

    /// What stands beside its number: 'Tomorrow, 5 PM, Wine Cave'.
    func detail(_ today: String) -> String {
        ([on == today ? "Today" : on == Day.on(today, plus: 1) ? "Tomorrow" : nil, time, place, note] as [String?]).compactMap(\.self).filter { !$0.isEmpty }.joined(separator: ", ")
    }

    /// When it is, in words: 'Until December 26', 'January 5 to January 9' or 'December 25'.
    func when(_ today: String) -> String {
        if isOver(today) { return until.map { "Ended \(Day.within($0, today))" } ?? Day.within(on, today) }
        let days = until.map { on <= today ? "Until \(Day.within($0, today))" : "\(Day.within(on, today)) to \(Day.within($0, today))" } ?? (on == today ? "Today" : Day.within(on, today))
        return ([days, time, note] as [String?]).compactMap(\.self).filter { !$0.isEmpty }.joined(separator: ", ")
    }

    /// What is still to come, the soonest first, and what is over, the latest first.
    static func sorted(_ dates: [Dated], _ today: String) -> (coming: [Dated], over: [Dated]) {
        (dates.filter { !$0.isOver(today) }.sorted { $0.on < $1.on }, dates.filter { $0.isOver(today) }.sorted { $0.last > $1.last })
    }
}

struct OnDuty: Decodable, Equatable { var on: String; var names: [String] }

struct Piece: Decodable, Equatable {
    var kind: String
    var title: String?
    var words: [String]?
    var headings: [String]?
    var signed: [String]?
    var contacts: [Contact]?
    var dates: [Dated]?
    var days: [OnDuty]?
    /// Whether this app knows how to show it.
    var known: Bool { ["text", "letter", "dates", "schedule", "contacts"].contains(kind) }
}

struct Story: Decodable, Equatable {
    var slug: String
    var day: String
    var source: String
    var headline: String
    var line: String?
    var pieces: [Piece]
    var documents: [String]
}

struct Question: Decodable, Equatable {
    struct Option: Decodable, Equatable, Identifiable { var id: String; var label: String }
    struct Tally: Decodable, Equatable { var key: String; var count: Int }
    var slug: String
    var ask: String
    var options: [Option]
    var taken: Bool
    var shownAt: Int
    var counts: [Tally]?
}
struct GoodToKnow: Decodable, Equatable { var title: String; var body: String }
