import Foundation

/// What went wrong with something asked of the service: it answered with a
/// status that isn't yes, or it couldn't be reached.
enum Trouble: Error, Equatable {
    case answered(Int)
    case unreachable

    var status: Int { if case .answered(let status) = self { status } else { 0 } }
}

/// The service behind the site, asked as whoever is signed in.
struct Service: Sendable {
    var server: URL
    var token: String?

    private static let session: URLSession = {
        let how = URLSessionConfiguration.default
        how.urlCache = nil
        how.httpCookieStorage = nil
        how.timeoutIntervalForRequest = 20
        return URLSession(configuration: how)
    }()

    func request(_ path: String, body: Data? = nil, posting: Bool = false) -> URLRequest {
        var request = URLRequest(url: URL(string: path, relativeTo: server)!)
        request.httpMethod = posting ? "POST" : "GET"
        request.setValue("application/json", forHTTPHeaderField: "Accept")
        if let token { request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization") }
        if let body {
            request.httpBody = body
            request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        }
        return request
    }

    private func answer(_ request: URLRequest) async throws -> Data {
        let data: Data, response: URLResponse
        do {
            (data, response) = try await Service.session.data(for: request)
        } catch {
            if Task.isCancelled { throw CancellationError() }
            throw Trouble.unreachable
        }
        let status = (response as? HTTPURLResponse)?.statusCode ?? 0
        guard (200..<300).contains(status) else { throw Trouble.answered(status) }
        return data
    }

    func data(_ path: String) async throws -> Data { try await answer(request(path)) }
    func get<T: Decodable>(_ path: String) async throws -> T { try Service.read(await data(path)) }

    @discardableResult
    func post(_ path: String, _ body: some Encodable = Nothing()) async throws -> Data {
        try await answer(request(path, body: try JSONEncoder().encode(body), posting: true))
    }
    func ask<T: Decodable>(_ path: String, _ body: some Encodable = Nothing()) async throws -> T { try Service.read(await post(path, body)) }

    struct Nothing: Encodable {}

    static func read<T: Decodable>(_ data: Data) throws -> T { try decoder.decode(T.self, from: data) }

    private static let decoder: JSONDecoder = {
        let decoder = JSONDecoder()
        decoder.dateDecodingStrategy = .custom { from in
            let text = try from.singleValueContainer().decode(String.self)
            guard let date = moment(text) else {
                throw DecodingError.dataCorrupted(.init(codingPath: from.codingPath, debugDescription: "Not a time: \(text)"))
            }
            return date
        }
        return decoder
    }()

    /// A time as the service writes it, with as many places after the second as it happens to have.
    static func moment(_ text: String) -> Date? {
        guard let whole = text.wholeMatch(of: /(\d{4}-\d\d-\d\dT\d\d:\d\d:\d\d)(\.\d+)?(Z|[+-]\d\d:\d\d)/) else { return nil }
        guard let date = try? Date("\(whole.1)\(whole.3)", strategy: .iso8601) else { return nil }
        return date.addingTimeInterval(whole.2.flatMap { Double("0\($0)") } ?? 0)
    }
}

extension String {
    /// As one piece of an address.
    var piece: String { addingPercentEncoding(withAllowedCharacters: .alphanumerics.union(.init(charactersIn: "-._~"))) ?? "" }
}
