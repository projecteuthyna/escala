import UserNotifications

/// Puts the words in a notification before it is shown. Apple carried only the
/// ids; this asks the service for the rest as whoever is signed in on the
/// phone. Where it can't in time, what Apple carried is shown as it is.
final class NoticeService: UNNotificationServiceExtension {
    private var work: Task<Void, Never>?
    private var finish: (() -> Void)?

    override func didReceive(_ request: UNNotificationRequest, withContentHandler show: @escaping (UNNotificationContent) -> Void) {
        let plain = request.content
        let once = Once(show)
        finish = { once.call(plain) }
        work = Task { once.call(await Self.filled(plain) ?? plain) }
    }

    override func serviceExtensionTimeWillExpire() {
        work?.cancel()
        finish?()
    }

    private static func filled(_ plain: UNNotificationContent) async -> UNNotificationContent? {
        guard let kept = Kept.read(), let content = plain.mutableCopy() as? UNMutableNotificationContent else { return nil }
        let service = Service(server: kept.server, token: kept.token)
        if let message = plain.userInfo[Notice.message] as? Int {
            guard let said: Noticed = try? await service.get("/api/messages/notices/\(message)") else { return nil }
            return Notices.written(said, on: content, showsWords: kept.showsWords)
        }
        if let id = plain.userInfo[Notice.announcement] as? String {
            guard let said: Announced = try? await service.get("/api/phones/announcements/\(id.piece)") else { return nil }
            content.title = said.title
            content.body = said.text
            content.threadIdentifier = said.kind
            content.userInfo[Notice.path] = said.path
            return content
        }
        return nil
    }
}

/// The phone takes one answer, and time can run out as the words come in.
private final class Once: @unchecked Sendable {
    private let lock = NSLock()
    private var show: ((UNNotificationContent) -> Void)?
    init(_ show: @escaping (UNNotificationContent) -> Void) { self.show = show }

    func call(_ content: UNNotificationContent) {
        lock.lock()
        let show = self.show
        self.show = nil
        lock.unlock()
        show?(content)
    }
}
