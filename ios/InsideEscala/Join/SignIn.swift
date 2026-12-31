import AuthenticationServices
import CryptoKit
import SwiftUI

/// Signing in on the site's own pages, in a sheet the phone keeps apart from
/// the app, which is handed a code at the end and trades it for a token.
@MainActor
final class SignIn: NSObject, ASWebAuthenticationPresentationContextProviding {
    enum Ended: Error { case left, failed }
    private struct Given: Encodable { var code: String; var verifier: String }
    private struct Token: Decodable { var token: String }

    nonisolated static func verifier() -> String {
        var bytes = [UInt8](repeating: 0, count: 32)
        precondition(SecRandomCopyBytes(kSecRandomDefault, bytes.count, &bytes) == errSecSuccess)
        return base64(Data(bytes))
    }
    nonisolated static func challenge(_ verifier: String) -> String { base64(Data(SHA256.hash(data: Data(verifier.utf8)))) }
    nonisolated private static func base64(_ data: Data) -> String {
        data.base64EncodedString().replacingOccurrences(of: "+", with: "-").replacingOccurrences(of: "/", with: "_").replacingOccurrences(of: "=", with: "")
    }

    func token(creating: Bool, at server: URL) async throws -> String {
        let verifier = Self.verifier()
        let page = URL(string: "/app/signin?challenge=\(Self.challenge(verifier))\(creating ? "&create=1" : "")", relativeTo: server)!.absoluteURL
        let back = try await address(page, server)
        guard let code = URLComponents(url: back, resolvingAgainstBaseURL: false)?.queryItems?.first(where: { $0.name == "code" })?.value else { throw Ended.failed }
        let given: Token = try await Service(server: server).ask("/api/app/token", Given(code: code, verifier: verifier))
        return given.token
    }

    private func address(_ page: URL, _ server: URL) async throws -> URL {
        try await withCheckedThrowingContinuation { answer in
            // Only the site's own address will do, which the phone checks with the site. A developer's machine has none it can check.
            let back: ASWebAuthenticationSession.Callback = server.scheme == "https" ? .https(host: server.host()!, path: "/app/signed-in") : .customScheme("insideescala-dev")
            let session = ASWebAuthenticationSession(url: page, callback: back) { url, error in
                if let url { answer.resume(returning: url) } else {
                    answer.resume(throwing: (error as? ASWebAuthenticationSessionError)?.code == .canceledLogin ? Ended.left : Ended.failed)
                }
            }
            session.presentationContextProvider = self
            session.prefersEphemeralWebBrowserSession = true
            if !session.start() { answer.resume(throwing: Ended.failed) }
        }
    }

    func presentationAnchor(for session: ASWebAuthenticationSession) -> ASPresentationAnchor {
        UIApplication.shared.connectedScenes.compactMap { ($0 as? UIWindowScene)?.keyWindow }.first ?? ASPresentationAnchor()
    }
}
