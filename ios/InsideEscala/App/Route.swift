import Foundation

/// The apps, and the home page, which the word mark leads to.
enum Tab: Hashable, CaseIterable { case home, news, living, messages, governance }

/// What Governance has open under its band: a date, how it works, or the archive.
/// With no date named it is the next one there is.
enum Showing: Hashable { case date(String?), how, archive }

/// A page there is to open from another, a notification or a link.
enum Route: Hashable {
    case conversation(String)
    case room(String)
    case neighbor(String)
    case story(String)
    case role(String)
    case document(String, at: String?)
    case rules
    case rule(String, at: String?)
    case account
    case invite

    var tab: Tab? {
        switch self {
        case .conversation, .room, .neighbor: .messages
        case .story: .news
        case .account, .invite: nil
        default: .governance
        }
    }
}

/// Where an address on the site leads in the app.
enum Destination: Equatable {
    case tab(Tab)
    case page(Route)
    case governance(Showing)
    case invitation(String)

    static let roles = ["your-part", "association", "board", "management-company"]

    /// Nothing, for one the app has no page for, which opens on the web.
    init?(_ url: URL, site: URL) {
        guard url.host() == nil || url.host() == site.host() || url.host() == "insideescala.com" || url.host() == "www.insideescala.com" else { return nil }
        self.init(path: url.path(), query: URLComponents(url: url, resolvingAgainstBaseURL: true)?.queryItems ?? [], fragment: url.fragment())
    }

    init?(path: String, query: [URLQueryItem] = [], fragment: String? = nil) {
        let parts = path.split(separator: "/").map(String.init)
        let id = parts.count > 1 ? parts[1] : nil
        switch (parts.first, parts.count) {
        case (nil, _): self = .tab(.home)
        case ("living-here", 1): self = .tab(.living)
        case ("account", 1): self = .page(.account)
        case ("invite", 1): self = .page(.invite)
        case ("messages", 1):
            if let talk = query.first(where: { $0.name == "c" })?.value, Self.isID(talk) { self = .page(.conversation(talk.lowercased())) } else { self = .tab(.messages) }
        case ("rooms", 2) where Self.isID(id!): self = .page(.room(id!.lowercased()))
        case ("neighbors", 2) where Self.isID(id!): self = .page(.neighbor(id!.lowercased()))
        case ("join", 2): self = .invitation(codeIn(id!))
        case ("news", 1): self = .tab(.news)
        case ("news", 2) where Self.isName(id!): self = .page(.story(id!))
        case ("governance", 1): self = .governance(.date(nil))
        case ("governance", 2):
            switch id! {
            case "how-it-works": self = .governance(.how)
            case "archive": self = .governance(.archive)
            case "rules": self = .page(.rules)
            case "declaration", "bylaws": self = .page(.document(id!, at: fragment))
            case let role where Self.roles.contains(role): self = .page(.role(role))
            default: return nil
            }
        case ("governance", 3) where id == "meetings" && parts[2].wholeMatch(of: /\d{4}-\d\d-\d\d/) != nil: self = .governance(.date(parts[2]))
        case ("governance", 3) where id == "rules" && Self.isName(parts[2]): self = .page(.rule(parts[2], at: fragment))
        default: return nil
        }
    }

    static func isID(_ text: String) -> Bool { UUID(uuidString: text) != nil }
    static func isName(_ text: String) -> Bool { text.wholeMatch(of: /[a-z0-9-]{1,120}/) != nil }
}

/// The invitation code in what someone typed or pasted: a link, the message a link came in, or the code itself, however it was spaced.
func codeIn(_ written: String) -> String {
    let link = written.firstMatch(of: /(?i)\/join\/([^\s\/?#]+)/).map { String($0.1) }
    return String((link ?? written).filter { $0.isASCII && ($0.isLetter || $0.isNumber) }.uppercased().prefix(32))
}

/// What to say when an invitation didn't let someone in.
func refused(_ status: Int) -> String {
    switch status {
    case 400: "That invitation code didn’t match. Check it and try again."
    case 410: "That invitation can’t be used anymore."
    case 429: "That’s too many tries. Try again later."
    default: "Something went wrong. Try again in a moment."
    }
}
