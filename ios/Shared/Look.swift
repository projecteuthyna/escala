import UIKit

/// How a person or a room is drawn where there is no picture: letters, and one
/// of four colors, always the same for the same one and the same as on the site.
enum Look {
    static func initials(_ name: String) -> String {
        let words = name.split(whereSeparator: \.isWhitespace).compactMap { word in word.first { $0.isLetter || $0.isNumber } }
        guard let first = words.first else { return "?" }
        return words.count > 1 ? "\(first)\(words.last!)".uppercased() : String(first).uppercased()
    }

    /// Verdigris, cobalt, charcoal or amber.
    static func hue(_ id: String) -> Int {
        id.utf16.reduce(0) { ($0 * 31 + Int($1)) % 9973 } % 4
    }

    private static let grounds: [UInt32] = [0x1a5255, 0x16307a, 0x62676f, 0xb06f22]
    static func ground(_ id: String) -> UIColor { UIColor(hex: grounds[hue(id)]) }
    static func letters(_ id: String) -> UIColor { UIColor(hex: hue(id) == 3 ? 0x141518 : 0xfdfdfb) }

    /// The same, as a picture for a notification.
    static func picture(id: String, name: String, side: CGFloat = 120) -> Data {
        UIGraphicsImageRenderer(size: CGSize(width: side, height: side)).pngData { context in
            ground(id).setFill()
            context.fill(CGRect(x: 0, y: 0, width: side, height: side))
            let text = NSAttributedString(string: initials(name), attributes: [
                .font: UIFont.systemFont(ofSize: side * 0.38, weight: .medium), .foregroundColor: letters(id),
            ])
            let size = text.size()
            text.draw(at: CGPoint(x: (side - size.width) / 2, y: (side - size.height) / 2))
        }
    }
}

extension UIColor {
    convenience init(hex: UInt32) {
        self.init(red: CGFloat(hex >> 16 & 0xff) / 255, green: CGFloat(hex >> 8 & 0xff) / 255, blue: CGFloat(hex & 0xff) / 255, alpha: 1)
    }
}
