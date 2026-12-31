import Foundation

// What the service answers with, as the app reads it. A field an older app
// doesn't know of is passed over, and so is a kind it can't show.

struct Me: Decodable, Equatable {
    var id: String?
    var name: String
    var email: String
    var messages: Bool
    var member: Bool
    var news: Bool?
}

struct Person: Codable, Hashable, Identifiable { var id: String; var name: String }

enum TalkKind: String, Decodable { case room, direct }

struct Listed: Decodable, Identifiable, Equatable {
    var id: String
    var kind: TalkKind
    var name: String
    var purpose: String
    var people: Int
    var with: Person?
    var lastText: String?
    var lastBy: String?
    var lastMine: Bool
    var lastAt: Date
    var unread: Int
    var muted: Bool

    var isRoom: Bool { kind == .room }
    var title: String { isRoom ? name : with?.name ?? "A neighbor" }
    /// Whose letters and color stand for it.
    var face: String { with?.id ?? id }
    var line: String {
        guard let lastText, !lastText.isEmpty else { return isRoom ? (purpose.isEmpty ? peopleCount(people) : purpose) : "Not started yet" }
        let by = lastMine ? "You: " : isRoom ? lastBy.map { "\(firstName($0)): " } ?? "" : ""
        return by + lastText
    }
}

struct Invited: Decodable, Identifiable, Equatable { var id: String; var name: String; var purpose: String; var people: Int; var invitedBy: String }
struct Listing: Decodable, Equatable { var me: Person; var conversations: [Listed]; var invitations: [Invited] }
struct Member: Decodable, Identifiable, Equatable { var id: String; var name: String; var role: String }

struct Said: Decodable, Identifiable, Equatable {
    var id: Int
    var kind: String
    var by: String
    var byName: String
    var mine: Bool
    var text: String
    var at: Date
    var invitedBy: String?
}

struct Conversation: Decodable, Equatable {
    var id: String
    var kind: TalkKind
    var name: String
    var purpose: String
    var open: Bool
    var role: String
    var with: Person?
    var people: [Member]
    var messages: [Said]
    var readTo: Int
    var more: Bool
    var away: Bool
    var muted: Bool

    var isRoom: Bool { kind == .room }
    var title: String { isRoom ? name : with?.name ?? "A neighbor" }
    var face: String { with?.id ?? id }
}

struct FoundRoom: Decodable, Identifiable, Equatable { var id: String; var name: String; var purpose: String; var people: Int }
struct FoundPerson: Decodable, Identifiable, Equatable { var id: String; var name: String; var unit: String }
struct Found: Decodable, Equatable { var people: [FoundPerson]; var rooms: [FoundRoom] }
struct Neighbor: Decodable, Equatable {
    var id: String; var name: String; var unit: String; var email: String; var phone: String; var about: String; var blocked: Bool; var rooms: [FoundRoom]
}
struct RoomPage: Decodable, Equatable {
    var id: String; var name: String; var purpose: String; var open: Bool; var count: Int; var role: String; var invitedBy: String?; var people: [Member]; var standing: Bool
}
struct Started: Decodable { var id: String }
/// A room the site keeps, and whether whoever is here is in it.
struct StandingRoom: Decodable, Identifiable, Equatable {
    var id: String; var name: String; var purpose: String; var isIn: Bool
    private enum CodingKeys: String, CodingKey { case id, name, purpose, isIn = "in" }
}
struct Count: Decodable { var count: Int }

struct Profile: Codable, Equatable {
    var name = "", unit = "", email = "", phone = "", about = ""
}
struct Wants: Codable, Equatable { var messages: Bool; var news: Bool; var governance: Bool }
struct SignUpLink: Decodable, Equatable { var code: String; var name: String; var named: Bool; var joined: Int }
struct Standing: Decodable { var standing: String; var by: String? }

func peopleCount(_ n: Int) -> String { n == 1 ? "1 person" : "\(n) people" }
func firstName(_ name: String) -> String { name.split(separator: " ").first.map(String.init) ?? name }
/// Nothing, where there is only space.
func written(_ text: String) -> String? {
    let trimmed = text.trimmingCharacters(in: .whitespacesAndNewlines)
    return trimmed.isEmpty ? nil : trimmed
}
