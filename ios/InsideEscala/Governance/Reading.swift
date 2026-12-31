import SwiftUI

/// A piece of a page that is read: the site's own pages, kept as Markdown, and
/// the Association's documents, kept as HTML in a small form. Both are turned
/// into these, and drawn by the app itself.
struct Block: Identifiable, Equatable {
    enum Kind: Equatable {
        case heading(Int)
        case words
        case note
        /// An item of a list, how deep it is, and its number where the list has them.
        case item(Int, String?)
        case table([[AttributedString]], head: Bool)
    }
    var id: Int
    var kind: Kind
    var text = AttributedString()
    /// What it can be gone to by.
    var anchor: String?

    /// A page of the site's own. Its first heading is its title.
    static func page(_ markdown: String) -> (title: String?, blocks: [Block]) {
        var title: String?
        var blocks: [Block] = []
        var words: [String] = []
        func said(_ text: String) -> AttributedString {
            (try? AttributedString(markdown: text, options: .init(interpretedSyntax: .inlineOnlyPreservingWhitespace))) ?? AttributedString(text)
        }
        func add(_ kind: Kind, _ text: String) { blocks.append(Block(id: blocks.count, kind: kind, text: said(text))) }
        func end() {
            if !words.isEmpty { add(.words, words.joined(separator: " ")) }
            words = []
        }
        for raw in markdown.split(separator: "\n", omittingEmptySubsequences: false) {
            let line = raw.trimmingCharacters(in: .whitespaces)
            if line.isEmpty { end() } else if let found = line.wholeMatch(of: /(#{1,5})\s+(.+)/) {
                end()
                if found.1.count == 1 && blocks.isEmpty && title == nil { title = String(found.2) } else { add(.heading(found.1.count), String(found.2)) }
            } else if let found = line.wholeMatch(of: /(?:[-*+]|(\d+)[.)])\s+(.+)/) {
                end()
                add(.item(raw.prefix { $0 == " " }.count / 2, found.1.map { "\($0)." }), String(found.2))
            } else if words.isEmpty, raw.first == " ", case .item? = blocks.last?.kind {
                blocks[blocks.count - 1].text += said(" " + line)
            } else { words.append(line) }
        }
        end()
        return (title, blocks)
    }
}

/// An Association document as it is shown.
struct Official: Equatable {
    var title: String
    /// When it took effect and which revision it is, where the document says.
    var meta: String?
    var blocks: [Block]
    /// Its articles and exhibits, for a document that has them.
    var parts: [Part]
    struct Part: Equatable, Identifiable { var id: String; var label: String }

    init(html: String, fallback: String) {
        title = fallback
        meta = nil
        blocks = []
        parts = []
        var kinds: [String] = []
        var lists: [Int?] = []
        var anchor: String?
        var part: String?
        var text = AttributedString()
        var kind: Block.Kind?
        var strong = false, slanted = false, numbered = false
        var rows: [[AttributedString]] = []
        var hasHead = false

        func end() {
            let trimmed = Self.trimmed(text)
            text = AttributedString()
            guard let its = kind else { return }
            kind = nil
            guard !trimmed.characters.isEmpty else { return }
            blocks.append(Block(id: blocks.count, kind: its, text: trimmed, anchor: anchor))
            anchor = nil
            if its == .heading(2), let id = part {
                parts.append(Part(id: id, label: String(trimmed.characters)))
                part = nil
            }
        }
        func item() -> Block.Kind {
            let number = lists.last.flatMap { $0 }
            return .item(max(lists.count - 1, 0), number.map { "\($0)." })
        }
        func say(_ kept: Substring) {
            let plain = Self.plain(kept).replacing(/\s+/, with: " ")
            guard !plain.isEmpty else { return }
            if kind == nil && plain == " " { return }
            if kind == nil { kind = .words }
            var run = AttributedString(text.characters.isEmpty ? String(plain.drop { $0 == " " }) : plain)
            if strong { run.inlinePresentationIntent = .stronglyEmphasized }
            if slanted { run.inlinePresentationIntent = .emphasized }
            if numbered { run.foregroundColor = Color.textMuted }
            text += run
        }

        var rest = html[...]
        while let tag = rest.firstMatch(of: /<(\/?)([a-zA-Z][a-zA-Z0-9]*)((?:\s+[a-zA-Z][a-zA-Z0-9-]*(?:\s*=\s*"[^"]*")?)*)\s*>/) {
            say(rest[..<tag.range.lowerBound])
            rest = rest[tag.range.upperBound...]
            let closing = tag.1 == "/", name = tag.2.lowercased()
            let said = closing ? [:] : Self.attributes(tag.3)
            switch name {
            case "article":
                if !closing {
                    title = said["data-title"].flatMap(written) ?? title
                    let day = said["data-effective"].flatMap { $0.wholeMatch(of: /\d{4}-\d\d-\d\d/) != nil ? "In effect \(Day.full($0))" : nil }
                    let lines = ([day, said["data-revision"].flatMap(written).map { "Revision \($0)" }, said["data-amended-by"] == nil ? nil : "As amended"] as [String?]).compactMap(\.self)
                    meta = lines.isEmpty ? nil : lines.joined(separator: " · ")
                } else { end() }
            case "section":
                end()
                if closing { _ = kinds.popLast() } else {
                    kinds.append(said["data-kind"] ?? "")
                    anchor = said["id"] ?? anchor
                    if ["article", "exhibit"].contains(kinds.last), let id = said["id"] { part = id }
                }
            case "h2", "h3", "h4", "h5":
                end()
                if !closing { kind = .heading(Int(name.dropFirst())!) }
            case "p":
                // The first paragraph of an item is the item's own.
                if !lists.isEmpty, !closing, case .item? = kind, text.characters.isEmpty { continue }
                end()
                if !closing { kind = said["class"] == "note" ? .note : .words }
            case "ul", "ol":
                end()
                if closing { _ = lists.popLast() } else { lists.append(name == "ol" ? 0 : nil) }
            case "li":
                end()
                if !closing {
                    if let at = lists.indices.last, let number = lists[at] { lists[at] = number + 1 }
                    kind = item()
                }
            case "table":
                end()
                if closing {
                    if !rows.isEmpty { blocks.append(Block(id: blocks.count, kind: .table(rows, head: hasHead), anchor: anchor)); anchor = nil }
                }
                rows = []
                hasHead = false
            case "tr": if !closing { rows.append([]) }
            case "th", "td":
                if closing {
                    if !rows.isEmpty { rows[rows.count - 1].append(Self.trimmed(text)) }
                    text = AttributedString()
                    kind = nil
                } else {
                    if name == "th" && rows.count == 1 { hasHead = true }
                    kind = .words
                }
            case "strong", "b": strong = !closing
            case "em", "i": slanted = !closing
            case "span": numbered = !closing && said["class"] == "num"
            case "thead", "tbody": break
            // Anything outside the documents' form is shown as text.
            default: say(tag.0)
            }
        }
        say(rest)
        end()
    }

    private static func attributes(_ kept: Substring) -> [String: String] {
        var found: [String: String] = [:]
        for one in kept.matches(of: /([a-zA-Z][a-zA-Z0-9-]*)(?:\s*=\s*"([^"]*)")?/) { found[one.1.lowercased()] = one.2.map { plain($0) } ?? "" }
        return found
    }

    private static let named = ["amp": "&", "lt": "<", "gt": ">", "quot": "\"", "apos": "'", "nbsp": "\u{a0}", "rsquo": "’", "lsquo": "‘", "rdquo": "”", "ldquo": "“", "mdash": "—", "ndash": "–"]
    static func plain(_ kept: Substring) -> String {
        guard kept.contains("&") else { return String(kept) }
        return String(kept).replacing(/&(?:#(\d{1,7})|#x([0-9a-fA-F]{1,6})|([a-zA-Z]+));/) { found in
            if let name = found.3 { return named[String(name)] ?? String(found.0) }
            let code = found.1.flatMap { UInt32($0) } ?? found.2.flatMap { UInt32($0, radix: 16) }
            return code.flatMap(Unicode.Scalar.init).map { String(Character($0)) } ?? String(found.0)
        }
    }

    private static func trimmed(_ text: AttributedString) -> AttributedString {
        var text = text
        while let last = text.characters.last, last.isWhitespace { text.characters.removeLast() }
        while let first = text.characters.first, first.isWhitespace { text.characters.removeFirst() }
        return text
    }
}

struct BlockView: View {
    let block: Block
    var body: some View {
        switch block.kind {
        case .heading(let level):
            Text(block.text).font(level <= 2 ? .title1 : level == 3 ? .serif(21, medium: true, as: .title3) : .serifItalic(19)).foregroundStyle(Color.textStrong)
                .padding(.top, block.id == 0 ? 0 : level <= 2 ? 26 : 14).padding(.bottom, 2).accessibilityAddTraits(.isHeader)
        case .words: Text(block.text).font(.reading).lineSpacing(3).foregroundStyle(Color.textBody).padding(.bottom, 8)
        case .note: Text(block.text).font(.small).foregroundStyle(Color.textMuted).padding(.bottom, 8)
        case .item(let depth, let number):
            HStack(alignment: .firstTextBaseline, spacing: 10) {
                Text(number ?? "•").font(.reading).foregroundStyle(Color.textMuted).frame(minWidth: 16, alignment: .trailing).accessibilityHidden(number == nil)
                Text(block.text).font(.reading).lineSpacing(3).foregroundStyle(Color.textBody)
            }
            .padding(.leading, CGFloat(min(depth, 4)) * 22).padding(.bottom, 4)
        case .table(let rows, let head): Tabled(rows: rows, head: head)
        }
    }
}

private struct Tabled: View {
    let rows: [[AttributedString]]
    let head: Bool
    var body: some View {
        ScrollView(.horizontal) {
            Grid(alignment: .topLeading, horizontalSpacing: 18, verticalSpacing: 9) {
                ForEach(rows.indices, id: \.self) { at in
                    GridRow {
                        ForEach(rows[at].indices, id: \.self) { cell in
                            Text(rows[at][cell]).font(.sans(15, head && at == 0 ? .medium : .regular)).foregroundStyle(head && at == 0 ? Color.textMuted : .textBody).frame(maxWidth: 240, alignment: .leading)
                        }
                    }
                    Divider()
                }
            }
            .padding(.vertical, 8)
        }
        .scrollBounceBehavior(.basedOnSize, axes: .horizontal)
    }
}
