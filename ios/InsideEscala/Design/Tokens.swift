import SwiftUI

// The design system's colors are in Palette.swift, written from the site's
// tokens. What is here is what the tokens don't name by themselves: the colors
// a surface takes on cobalt, and the type.

extension Color {
    init(hex: UInt32) { self.init(uiColor: UIColor(hex: hex)) }

    /// The cobalt of a Band, and of one's own words.
    static let cobalt = cobalt900
    static let accentFill = accent

    // On cobalt: what is cut into it, and its edges.
    static let cobaltRecessed = cobalt200.opacity(0.10)
    static let cobaltBorder = cobalt200.opacity(0.45)
    /// The scrollwork's pale ink.
    static let scrollworkPale = cobalt200.opacity(0.5)
    /// The ground of a glyph that stands for something: cobalt-200 at 60% over the raised surface.
    static let glyphGround = Color(hex: 0xdde4f6)
}

/// The type. Each size grows with the size someone has chosen on their phone.
extension Font {
    static func serif(_ size: CGFloat, medium: Bool = false, as style: TextStyle = .body) -> Font {
        .custom(medium ? "EscalaGaramond-Medium" : "EscalaGaramond-Regular", size: size, relativeTo: style)
    }
    static func serifItalic(_ size: CGFloat) -> Font { .custom("EscalaGaramond-Italic", size: size, relativeTo: .body) }
    static func sans(_ size: CGFloat, _ weight: Weight = .regular, as style: TextStyle = .body) -> Font {
        .custom(weight == .semibold ? "EscalaJost-SemiBold" : weight == .medium ? "EscalaJost-Medium" : "EscalaJost-Regular", size: size, relativeTo: style)
    }
    static func marquee(_ size: CGFloat) -> Font { .custom("EscalaForum-Regular", size: size, relativeTo: .headline) }

    /// An app's name on its Band.
    static let band = serif(38, as: .largeTitle)
    /// How a page begins.
    static let opening = serif(38, as: .largeTitle)
    static let headline1 = serif(34, as: .largeTitle)
    /// The name of a part of a page.
    static let title1 = serif(26, as: .title2)
    static let lead = serif(20)
    static let reading = serif(19)
    static let name = serif(19, medium: true, as: .headline)
    static let row = sans(16)
    static let rowStrong = sans(16, .medium)
    static let small = sans(14, as: .subheadline)
    static let meta = sans(13, as: .footnote)
    /// A small word in capitals over what it names.
    static let label = sans(12, .medium, as: .caption)
}
