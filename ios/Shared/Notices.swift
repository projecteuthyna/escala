import Foundation

/// A message a phone was told of, as the service says it to whoever it is for.
struct Noticed: Decodable {
    var id: Int
    var conversation: String
    var kind: String
    var room: String
    var by: String
    var byName: String
    var text: String
}

/// A message there is still a notice of.
struct Waiting: Decodable { var id: Int; var conversation: String }

/// Something else a phone was told of, and the page it is about.
struct Announced: Decodable { var kind: String; var title: String; var text: String; var path: String }

/// The names of things in what the service sends to a phone.
enum Notice {
    static let conversation = "conversation"
    static let message = "message"
    static let announcement = "announcement"
    /// The page an announcement opens, which the extension adds.
    static let path = "path"
    /// The kind of notification that can be answered from.
    static let answerable = "message"
    static let reply = "reply"
    static let read = "read"
}
