import SwiftUI

// The design system's colors and type, by the names they have there. The
// values are the ones in src/web/design/tokens.css, and change when it does.

extension Color {
    init(hex: UInt32) { self.init(uiColor: UIColor(hex: hex)) }

    static let marble050 = Color(hex: 0xfdfdfb)
    static let surfaceFlat = Color(hex: 0xf7f6f2)
    static let surfaceRaised = marble050
    static let surfaceRecessed = Color(hex: 0xe4e1d9)
    static let surfaceWood = Color(hex: 0xfcf7ee)
    static let cobalt = Color(hex: 0x0f1f52)
    static let cobalt800 = Color(hex: 0x16307a)
    static let cobalt200 = Color(hex: 0xc7d3f3)
    static let cobalt050 = Color(hex: 0xeff3fb)
    static let textStrong = Color(hex: 0x141518)
    static let textBody = Color(hex: 0x2e3138)
    static let textMuted = Color(hex: 0x62676f)
    static let textLink = Color(hex: 0x1d3f9e)
    static let borderFaint = Color(hex: 0xe4e1d9)
    static let borderDefault = Color(hex: 0xd2cec4)
    static let borderStrong = Color(hex: 0xb4afa3)
    static let accentFill = Color(hex: 0x2550c0)
    static let secondaryStrong = Color(hex: 0x1a5255)
    static let highlight = Color(hex: 0xa3c41f)
    static let critical = Color(hex: 0x8a2730)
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

    static let headline1 = serif(34, as: .largeTitle)
    static let title1 = serif(26, as: .title2)
    static let reading = serif(19)
    static let name = serif(19, medium: true, as: .headline)
    static let row = sans(16)
    static let rowStrong = sans(16, .medium)
    static let small = sans(14, as: .subheadline)
    static let meta = sans(13, as: .footnote)
}
