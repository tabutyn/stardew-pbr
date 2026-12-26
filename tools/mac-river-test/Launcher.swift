import AppKit
import Darwin

final class Launcher: NSObject, NSApplicationDelegate {
    private let files = FileManager.default
    private var game: Process?
    private var build: Process?
    private var updateWindow: NSWindow?
    private var output: FileHandle?
    private var launchLock: Int32 = -1

    private var testDirectory: URL {
        files.urls(for: .applicationSupportDirectory, in: .userDomainMask)[0]
            .appendingPathComponent("StardewPBRLauncher/River Test", isDirectory: true)
    }

    func applicationDidFinishLaunching(_ notification: Notification) {
        startOrFocus()
    }

    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows: Bool) -> Bool {
        if let game, game.isRunning {
            focus(game.processIdentifier)
        } else {
            startOrFocus()
        }
        return false
    }

    func applicationShouldTerminate(_ sender: NSApplication) -> NSApplication.TerminateReply {
        // Keep the launch lock until an active build/install transaction finishes.
        build == nil ? .terminateNow : .terminateCancel
    }

    func applicationWillTerminate(_ notification: Notification) {
        if launchLock >= 0 { close(launchLock) }
    }

    private func startOrFocus() {
        if build != nil {
            updateWindow?.makeKeyAndOrderFront(nil)
            NSApp.activate(ignoringOtherApps: true)
            return
        }
        if let running = runningStardew() {
            focus(running)
            if game == nil {
                DispatchQueue.main.asyncAfter(deadline: .now() + .milliseconds(350)) {
                    NSApp.terminate(nil)
                }
            }
            return
        }

        let directory = testDirectory
        let runtime = directory.appendingPathComponent("Game/MacOS", isDirectory: true)
        let program = runtime.appendingPathComponent("StardewModdingAPI")
        let profile = directory.appendingPathComponent("Profile", isDirectory: true)
        let config = profile.appendingPathComponent(".config", isDirectory: true)
        let saves = config.appendingPathComponent("StardewValley/Saves", isDirectory: true)
        let content = directory.appendingPathComponent("Game/Resources/Content", isDirectory: true)
        guard files.isExecutableFile(atPath: program.path),
              files.fileExists(atPath: content.path),
              files.fileExists(atPath: saves.appendingPathComponent("RiverTest_457923996").path) else {
            showError("The River Test build, Stardew content, or test save is missing.",
                      detail: directory.path)
            return
        }

        if launchLock < 0 {
            launchLock = open(directory.appendingPathComponent(".launch.lock").path, O_CREAT | O_RDWR, 0o600)
        }
        guard launchLock >= 0, flock(launchLock, LOCK_EX | LOCK_NB) == 0 else {
            showError("River Test is already starting.", detail: "Give the game a moment to open.")
            return
        }
        if let running = runningStardew() {
            focus(running)
            NSApp.terminate(nil)
            return
        }

        do {
            let log = directory.appendingPathComponent("launcher.log")
            if !files.fileExists(atPath: log.path) {
                files.createFile(atPath: log.path, contents: nil)
            }
            let output = try FileHandle(forWritingTo: log)
            try output.seekToEnd()
            try output.write(contentsOf: Data("\nRiver Test launch \(Date())\n".utf8))
            self.output = output

            guard let script = Bundle.main.url(forResource: "build-latest", withExtension: "sh"),
                  let sdk = Bundle.main.object(forInfoDictionaryKey: "RiverTestDotnet") as? String else {
                showError("River Test is missing its build settings.", detail: Bundle.main.bundlePath)
                return
            }
            let process = Process()
            process.currentDirectoryURL = directory
            process.executableURL = URL(fileURLWithPath: "/bin/bash")
            process.arguments = [script.path, directory.path, sdk]
            process.standardOutput = output
            process.standardError = output
            process.terminationHandler = { [weak self] result in
                DispatchQueue.main.async {
                    guard let self else { return }
                    self.build = nil
                    self.updateWindow?.close()
                    self.updateWindow = nil
                    if result.terminationStatus != 0 {
                        self.showError("River Test couldn’t build the latest version.", detail: log.path)
                    } else if let running = self.runningStardew() {
                        self.focus(running)
                        NSApp.terminate(nil)
                    } else {
                        self.startGame(program: program, runtime: runtime, profile: profile,
                                       config: config, saves: saves, output: output, log: log)
                    }
                }
            }
            showUpdate()
            try process.run()
            build = process
        } catch {
            updateWindow?.close()
            showError("River Test could not start.", detail: error.localizedDescription)
        }
    }

    private func showUpdate() {
        let window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 370, height: 88),
                              styleMask: [.titled], backing: .buffered, defer: false)
        window.title = "River Test"
        window.isReleasedWhenClosed = false
        let label = NSTextField(labelWithString: "Updating and building Stardew PBR…")
        label.frame = NSRect(x: 20, y: 53, width: 330, height: 20)
        let progress = NSProgressIndicator(frame: NSRect(x: 20, y: 24, width: 330, height: 16))
        progress.style = .bar
        progress.isIndeterminate = true
        window.contentView?.addSubview(label)
        window.contentView?.addSubview(progress)
        progress.startAnimation(nil)
        updateWindow = window
        window.center()
        window.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
    }

    private func prepareWindow(config: URL) throws {
        // SDL's borderless mode can put the top of the render surface under
        // the macOS menu bar. Use the game's regular resizable window.
        let settings = config.appendingPathComponent("StardewValley", isDirectory: true)
        for name in ["startup_preferences", "default_options"] {
            let url = settings.appendingPathComponent(name)
            guard files.fileExists(atPath: url.path) else { continue }
            let xml = try XMLDocument(contentsOf: url, options: [.nodePreserveAll, .nodeLoadExternalEntitiesNever])
            var changed = false
            for (path, value) in [
                ("/StartupPreferences/windowMode", "1"),
                ("//fullscreen", "false"),
                ("//windowedBorderlessFullscreen", "false")
            ] {
                for option in try xml.nodes(forXPath: path) where option.stringValue != value {
                    option.stringValue = value
                    changed = true
                }
            }
            if changed { try xml.xmlData(options: [.nodePreserveAll]).write(to: url, options: .atomic) }
        }
    }

    private func startGame(program: URL, runtime: URL, profile: URL, config: URL,
                           saves: URL, output: FileHandle, log: URL) {
        let process = Process()
        process.currentDirectoryURL = runtime
        process.executableURL = program
        process.arguments = ["--no-terminal"]
        var variables = ProcessInfo.processInfo.environment
        variables["HOME"] = profile.path
        variables["XDG_CONFIG_HOME"] = config.path
        variables["PBR_DISPOSABLE_SAVES"] = saves.path
        variables["SDL_AUDIODRIVER"] = "dummy"
        process.environment = variables
        process.standardOutput = output
        process.standardError = output
        process.terminationHandler = { [weak self] result in
            DispatchQueue.main.async {
                try? self?.output?.close()
                self?.game = nil
                if result.terminationStatus != 0 {
                    self?.showError("River Test closed with an error.", detail: log.path)
                } else {
                    NSApp.terminate(nil)
                }
            }
        }
        do {
            try prepareWindow(config: config)
            try process.run()
            game = process
            let pid = process.processIdentifier
            DispatchQueue.main.asyncAfter(deadline: .now() + 1) { [weak self] in self?.focus(pid) }
            DispatchQueue.main.asyncAfter(deadline: .now() + 4) { [weak self] in
                if NSApp.isActive { self?.focus(pid) }
            }
        } catch {
            showError("River Test could not open the game.", detail: error.localizedDescription)
        }
    }

    private func runningStardew() -> pid_t? {
        let ps = Process()
        let pipe = Pipe()
        ps.executableURL = URL(fileURLWithPath: "/bin/ps")
        ps.arguments = ["-axo", "pid=,comm="]
        ps.standardOutput = pipe
        do { try ps.run() } catch { return nil }
        let text = String(decoding: pipe.fileHandleForReading.readDataToEndOfFile(), as: UTF8.self)
        ps.waitUntilExit()
        for line in text.split(separator: "\n") {
            let fields = line.split(maxSplits: 1, whereSeparator: \.isWhitespace)
            guard fields.count == 2, let pid = pid_t(fields[0]), pid != getpid() else { continue }
            let command = (String(fields[1]) as NSString).lastPathComponent.lowercased()
            if command == "stardewmoddingapi" || command == "stardew valley" || command == "stardewvalley" {
                return pid
            }
        }
        return nil
    }

    private func focus(_ pid: pid_t) {
        NSRunningApplication(processIdentifier: pid)?.activate(options: [.activateAllWindows])
    }

    private func showError(_ message: String, detail: String) {
        NSApp.activate(ignoringOtherApps: true)
        let alert = NSAlert()
        alert.messageText = message
        alert.informativeText = detail
        alert.addButton(withTitle: "OK")
        alert.runModal()
        NSApp.terminate(nil)
    }
}

let application = NSApplication.shared
let launcher = Launcher()
application.setActivationPolicy(.regular)
application.delegate = launcher
application.run()
