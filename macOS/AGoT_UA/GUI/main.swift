import SwiftUI
import Foundation
import AppKit

@main
struct AGoTApp: App {
    var body: some Scene {
        WindowGroup {
            ContentView()
                .frame(width: 620, height: 420)
        }
        .windowResizability(.contentSize)
    }
}

struct ContentView: View {
    @State private var output = ""
    @State private var running = false

    var body: some View {
        VStack(spacing: 20) {
            Text("AGoT UA")
                .font(.largeTitle.bold())

            Text("Українська локалізація")
                .font(.title2)

            Text("A Game of Thrones: The Board Game")
                .foregroundColor(.secondary)

            HStack(spacing: 16) {
                Button("Встановити локалізацію") {
                    runInstaller(restore: false)
                }
                .buttonStyle(.borderedProminent)

                Button("Відновити оригінальну гру") {
                    runInstaller(restore: true)
                }
            }
            .disabled(running)

            if running {
                ProgressView()
                    .controlSize(.small)
            }

            ScrollView {
                Text(output.isEmpty
                     ? "Оберіть необхідну дію."
                     : output)
                    .font(.system(.caption, design: .monospaced))
                    .textSelection(.enabled)
                    .frame(maxWidth: .infinity,
                           alignment: .leading)
            }
            .padding(12)
            .background(Color.primary.opacity(0.05))
            .cornerRadius(8)

            Button("Закрити") {
                NSApplication.shared.terminate(nil)
            }
            .disabled(running)
        }
        .padding(24)
    }

    private func runInstaller(restore: Bool) {
        running = true
        output = ""

        #if arch(arm64)
        let architecture = "arm64"
        #else
        let architecture = "x64"
        #endif

        guard let resources = Bundle.main.resourceURL else {
            output = "Не знайдено ресурси програми."
            running = false
            return
        }

        let executable = resources
            .appendingPathComponent("bin")
            .appendingPathComponent(architecture)
            .appendingPathComponent("AGoT_UA")

        let process = Process()
        let pipe = Pipe()

        process.executableURL = executable
        process.arguments = restore ? ["--restore"] : []
        process.standardOutput = pipe
        process.standardError = pipe
        process.standardInput = FileHandle.nullDevice

        pipe.fileHandleForReading.readabilityHandler = { handle in
            let data = handle.availableData

            if data.isEmpty {
                handle.readabilityHandler = nil
                return
            }

            let text = String(decoding: data, as: UTF8.self)

            DispatchQueue.main.async {
                output += text
            }
        }

        process.terminationHandler = { process in
    DispatchQueue.main.async {
        running = false

        if process.terminationStatus != 0 {
            output += "\nКод помилки: \(process.terminationStatus)"
        }
    }
}

        do {
            try process.run()
        } catch {
            pipe.fileHandleForReading.readabilityHandler = nil
            output = error.localizedDescription
            running = false
        }
    }
}
