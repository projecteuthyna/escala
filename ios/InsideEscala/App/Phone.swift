import SwiftUI
import UserNotifications

/// This phone, as something that is told of things: whether its owner allows
/// it, the token Apple knows it by, and the notifications it is showing.
@MainActor @Observable
final class Phone {
    private(set) var allowed = UNAuthorizationStatus.notDetermined
    @ObservationIgnored private var token: String?
    @ObservationIgnored private let center = UNUserNotificationCenter.current()

    func look() async { allowed = await center.notificationSettings().authorizationStatus }

    /// Asks, the first time, and says whether it may.
    @discardableResult
    func ask() async -> Bool {
        let may = (try? await center.requestAuthorization(options: [.alert, .badge, .sound])) ?? false
        await look()
        if may { UIApplication.shared.registerForRemoteNotifications() }
        return may
    }

    /// The token can change, so the service is told it each time the app opens. What was
    /// read elsewhere is taken down then too, since the phone may hold back being told of it.
    func arrived(_ model: Model) {
        Task {
            await look()
            _ = await lookAgain(model.service)
            if allowed == .authorized || allowed == .provisional || allowed == .ephemeral { UIApplication.shared.registerForRemoteNotifications() }
        }
    }

    private struct Given: Encodable { var system = "ios"; var token: String; var sandbox: Bool }

    func registered(_ data: Data, _ model: Model) async {
        let token = data.map { String(format: "%02x", $0) }.joined()
        self.token = token
        guard model.me?.member == true else { return }
        #if DEBUG
        let sandbox = true
        #else
        let sandbox = false
        #endif
        _ = try? await model.service.post("/api/phones", Given(token: token, sandbox: sandbox))
    }

    func forget(_ model: Model) async {
        guard let token else { return }
        _ = try? await model.service.post("/api/phones/forget", ["token": token])
    }

    func left() {
        UIApplication.shared.unregisterForRemoteNotifications()
        token = nil
        center.removeAllDeliveredNotifications()
        show(0)
    }

    func show(_ unread: Int) { center.setBadgeCount(unread) }

    func clear(conversation: String) {
        Task {
            let gone = await center.deliveredNotifications().filter { $0.request.content.userInfo[Notice.conversation] as? String == conversation }
            center.removeDeliveredNotifications(withIdentifiers: gone.map(\.request.identifier))
        }
    }

    /// Takes down the notices of what has been read, on this phone or anywhere else.
    func lookAgain(_ service: Service) async -> Bool {
        guard let waiting: [Waiting] = try? await service.get("/api/messages/notices"), let unread: Count = try? await service.get("/api/messages/unread") else { return false }
        let still = Set(waiting.map(\.id))
        let gone = await center.deliveredNotifications().filter { notice in
            (notice.request.content.userInfo[Notice.message] as? Int).map { !still.contains($0) } ?? false
        }
        center.removeDeliveredNotifications(withIdentifiers: gone.map(\.request.identifier))
        try? await center.setBadgeCount(unread.count)
        return true
    }
}

final class AppDelegate: NSObject, UIApplicationDelegate, UNUserNotificationCenterDelegate {
    func application(_ application: UIApplication, didFinishLaunchingWithOptions options: [UIApplication.LaunchOptionsKey: Any]? = nil) -> Bool {
        let center = UNUserNotificationCenter.current()
        center.delegate = self
        center.setNotificationCategories([UNNotificationCategory(identifier: Notice.answerable, actions: [
            UNTextInputNotificationAction(identifier: Notice.reply, title: "Reply", options: [.authenticationRequired], textInputButtonTitle: "Send", textInputPlaceholder: "Message"),
            UNNotificationAction(identifier: Notice.read, title: "Mark as read", options: []),
        ], intentIdentifiers: [])])
        return true
    }

    func application(_ application: UIApplication, didRegisterForRemoteNotificationsWithDeviceToken token: Data) {
        Task { await Model.shared.phone.registered(token, .shared) }
    }

    /// Something was read elsewhere, or is gone.
    func application(_ application: UIApplication, didReceiveRemoteNotification info: [AnyHashable: Any], fetchCompletionHandler done: @escaping (UIBackgroundFetchResult) -> Void) {
        guard Model.shared.kept != nil else { return done(.noData) }
        Task { done(await Model.shared.phone.lookAgain(Model.shared.service) ? .newData : .failed) }
    }

    /// With the app open, a message in the conversation on the screen needs no notice.
    func userNotificationCenter(_ center: UNUserNotificationCenter, willPresent notification: UNNotification) async -> UNNotificationPresentationOptions {
        let conversation = notification.request.content.userInfo[Notice.conversation] as? String
        return await MainActor.run { conversation != nil && conversation == Model.shared.reading ? [] : [.banner, .list, .sound, .badge] }
    }

    func userNotificationCenter(_ center: UNUserNotificationCenter, didReceive response: UNNotificationResponse) async {
        let info = response.notification.request.content.userInfo
        let conversation = info[Notice.conversation] as? String
        let message = info[Notice.message] as? Int
        let path = info[Notice.path] as? String
        let text = (response as? UNTextInputNotificationResponse)?.userText
        await answer(response.actionIdentifier, conversation: conversation, message: message, path: path, text: text)
    }

    @MainActor
    private func answer(_ action: String, conversation: String?, message: Int?, path: String?, text: String?) async {
        let model = Model.shared
        switch action {
        case Notice.reply:
            guard let conversation, let text = text.flatMap(written) else { return }
            do {
                try await model.service.post("/api/messages/conversations/\(conversation)/messages", ["text": text])
                if let message { _ = try? await model.service.post("/api/messages/conversations/\(conversation)/read", ["to": message]) }
            } catch {
                await unsent(text, conversation)
            }
            _ = await model.phone.lookAgain(model.service)
        case Notice.read:
            guard let conversation, let message else { return }
            _ = try? await model.service.post("/api/messages/conversations/\(conversation)/read", ["to": message])
            _ = await model.phone.lookAgain(model.service)
        default:
            guard model.kept != nil else { return }
            if let conversation { model.jump(.page(.conversation(conversation))) } else if let path, let to = Destination(path: path) { model.jump(to) }
        }
    }

    /// A reply that didn't go is kept where it can be sent from, and its writer is told.
    @MainActor
    private func unsent(_ text: String, _ conversation: String) async {
        Model.shared.talk(conversation).draft = text
        let content = UNMutableNotificationContent()
        content.title = "Your reply didn’t send"
        content.body = "Open the conversation to try again."
        content.userInfo = [Notice.conversation: conversation]
        try? await UNUserNotificationCenter.current().add(UNNotificationRequest(identifier: UUID().uuidString, content: content, trigger: nil))
    }
}
