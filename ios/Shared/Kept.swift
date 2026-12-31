import Foundation
import Security

/// What the app and its notification extension both need, in the phone's
/// keychain: the sign-in, and whether a notification may show what was written.
struct Kept: Codable, Equatable {
    var token: String
    var server: URL
    var showsWords = true

    private static let query: [CFString: Any] = [
        kSecClass: kSecClassGenericPassword,
        kSecAttrService: "com.projecteuthyna.escala",
        kSecAttrAccount: "sign-in",
        kSecAttrAccessGroup: group,
        kSecUseDataProtectionKeychain: true,
    ]

    /// The group's whole name starts with the team's id, which the build puts in the Info.plist.
    private static let group = Bundle.main.object(forInfoDictionaryKey: "ESKeychainGroup") as? String ?? ""

    static func read() -> Kept? {
        var found: CFTypeRef?
        let asked = query.merging([kSecReturnData: true, kSecMatchLimit: kSecMatchLimitOne]) { $1 }
        guard SecItemCopyMatching(asked as CFDictionary, &found) == errSecSuccess, let data = found as? Data else { return nil }
        return try? JSONDecoder().decode(Kept.self, from: data)
    }

    /// Readable once the phone has been unlocked since it was started, so a
    /// notification can be filled in while it is locked. It never leaves this phone.
    @discardableResult
    func keep() -> Bool {
        guard let data = try? JSONEncoder().encode(self) else { return false }
        let held: [CFString: Any] = [kSecValueData: data, kSecAttrAccessible: kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly]
        let changed = SecItemUpdate(Kept.query as CFDictionary, held as CFDictionary)
        if changed == errSecItemNotFound {
            return SecItemAdd(Kept.query.merging(held) { $1 } as CFDictionary, nil) == errSecSuccess
        }
        return changed == errSecSuccess
    }

    static func forget() {
        SecItemDelete(query as CFDictionary)
    }
}
