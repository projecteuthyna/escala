import PDFKit
import SwiftUI

/// A PDF to open: where it is, what it is called, and the page to open at.
struct Opened: Identifiable, Equatable {
    var path: String
    var title: String
    var page: Int?
    var id: String { path }
}

/// A PDF, read as whoever is signed in and shown in the app.
struct PaperView: View {
    @Environment(Model.self) private var model
    @Environment(\.dismiss) private var dismiss
    let opened: Opened
    @State private var file: URL?
    @State private var paper: PDFDocument?
    @State private var failed = false

    var body: some View {
        NavigationStack {
            ZStack {
                if let paper { Pdf(paper: paper, page: opened.page).ignoresSafeArea(edges: .bottom) } else {
                    ScrollView { Arriving(failed: failed, what: "The document") { await arrive() } }
                }
            }
            .pageBar(opened.title)
            .toolbar {
                BarItem(place: .cancellationAction) { Button { dismiss() } label: { Label { Text("Close") } icon: { Glyph("x", size: 20) } } }
                if let file { BarItem(place: .primaryAction) { ShareLink(item: file) } }
            }
        }
        .task { await arrive() }
        // What was opened isn't left on the phone.
        .onDisappear { if let file { try? FileManager.default.removeItem(at: file.deletingLastPathComponent()) } }
    }

    private func arrive() async {
        guard paper == nil else { return }
        failed = false
        do {
            let data = try await model.service.data(opened.path)
            guard let read = PDFDocument(data: data) else { return failed = true }
            let folder = URL.temporaryDirectory.appending(path: UUID().uuidString)
            try FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
            let kept = folder.appending(path: opened.title.replacing(/[\/:\\]/, with: "-") + ".pdf")
            try data.write(to: kept, options: .completeFileProtection)
            (file, paper) = (kept, read)
        } catch is CancellationError {} catch { failed = true; model.heard(error) }
    }
}

private struct Pdf: UIViewRepresentable {
    let paper: PDFDocument
    let page: Int?
    func makeUIView(context: Context) -> PDFView {
        let view = PDFView()
        view.document = paper
        view.autoScales = true
        view.backgroundColor = UIColor(Color.surfaceRecessed)
        if let page, let there = paper.page(at: page - 1) { DispatchQueue.main.async { view.go(to: there) } }
        return view
    }
    func updateUIView(_ view: PDFView, context: Context) {}
}

extension View {
    func opens(_ opened: Binding<Opened?>) -> some View { sheet(item: opened) { PaperView(opened: $0) } }
}
