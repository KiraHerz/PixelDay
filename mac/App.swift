import AppKit
import WebKit
import ServiceManagement

private typealias JSON = [String: Any]

// The previous complete state is kept next to the active file. An unreadable
// primary is preserved separately before attempting recovery from the backup.
private final class Store {
    private let fm = FileManager.default
    private let directory = FileManager.default.urls(for: .applicationSupportDirectory,
                                                     in: .userDomainMask)[0]
        .appendingPathComponent("PixelDay", isDirectory: true)
    private var file: URL { directory.appendingPathComponent("tasks.json") }
    private var backup: URL { directory.appendingPathComponent("tasks.json.bak") }
    private(set) var recovered = false
    private var previous: Data?

    private func validate(_ state: JSON) throws {
        guard let items = state["items"] as? [JSON], items.allSatisfy({
            $0["id"] is String && $0["text"] is String && $0["day"] is String
        }) else { throw CocoaError(.fileReadCorruptFile) }
    }

    private func read(_ url: URL) throws -> JSON {
        let bytes = try Data(contentsOf: url)
        guard let state = try JSONSerialization.jsonObject(with: bytes) as? JSON else {
            throw CocoaError(.fileReadCorruptFile)
        }
        try validate(state)
        previous = bytes
        return state
    }

    func load() throws -> JSON? {
        let primaryExists = fm.fileExists(atPath: file.path)
        let backupExists = fm.fileExists(atPath: backup.path)
        if !primaryExists && !backupExists { return nil }
        if primaryExists, let state = try? read(file) { return state }
        let state = try read(backup)
        if primaryExists {
            try fm.copyItem(at: file, to: directory.appendingPathComponent("tasks.damaged-\(UUID().uuidString)"))
        }
        recovered = true
        return state
    }

    func save(_ state: JSON) throws {
        try validate(state)
        let bytes = try JSONSerialization.data(withJSONObject: state, options: [.sortedKeys])
        guard bytes != previous || recovered else { return }
        try fm.createDirectory(at: directory, withIntermediateDirectories: true)
        if let old = previous, !recovered { try old.write(to: backup, options: .atomic) }
        try bytes.write(to: file, options: .atomic)
        recovered = false
        previous = bytes
    }
}

private final class FloatingWindow: NSWindow {
    override var canBecomeKey: Bool { true }
    override var canBecomeMain: Bool { true }
    override func animationResizeTime(_ newFrame: NSRect) -> TimeInterval { 0.15 }
}

private final class EditorView: WKWebView {
    // Accessory applications have no visible Edit menu.
    override func performKeyEquivalent(with event: NSEvent) -> Bool {
        let modifiers = event.modifierFlags.intersection([.command, .option, .shift, .control])
        let key = event.charactersIgnoringModifiers?.lowercased() ?? ""
        let commands = ["a":"selectAll:", "c":"copy:", "v":"paste:", "x":"cut:", "z":"undo:"]
        var action: String?
        if modifiers == .command {
            if key == "q" { NSApp.terminate(nil); return true }
            action = commands[key]
        } else if modifiers == [.command, .shift] && key == "z" { action = "redo:" }
        if let action = action, NSApp.sendAction(NSSelectorFromString(action), to: nil, from: self) {
            return true
        }
        return super.performKeyEquivalent(with: event)
    }
}

// Transparent native input layer. Only the title, scenery and resize borders
// intercept events. All other clicks go straight to the HTML controls.
private final class Handles: NSView {
    enum Zone: Equatable { case move, resize(Int, Int) }
    override var isFlipped: Bool { true }
    override func acceptsFirstMouse(for event: NSEvent?) -> Bool { true }
    var compact = false
    var temporary = false
    var sizing: ((NSRect, NSPoint, Int, Int) -> Void)?
    var finished: (() -> Void)?
    private var start: (NSRect, NSPoint, Int, Int)?

    func zone(at point: NSPoint) -> Zone? {
        guard bounds.contains(point) else { return nil }
        let x = point.x, y = point.y, w = bounds.width, h = bounds.height
        if compact { return x < 54 ? .move : nil }
        if !temporary {
            let corner = (x < 11 || x > w-11) && (y < 11 || y > h-11)
            let edge: CGFloat = corner ? 11 : 5
            let dx = x < edge ? -1 : (x > w-edge ? 1 : 0)
            let dy = y < edge ? -1 : (y > h-edge ? 1 : 0)
            if dx != 0 || dy != 0 { return .resize(dx, dy) }
        }
        if y < 36 { return x < w-80 ? .move : nil }
        return y < 122 ? .move : nil
    }

    override func hitTest(_ point: NSPoint) -> NSView? {
        zone(at: convert(point, from: superview)) == nil ? nil : self
    }

    override func resetCursorRects() {
        super.resetCursorRects()
        let w = bounds.width, h = bounds.height
        if compact {
            addCursorRect(NSRect(x: 0, y: 0, width: 54, height: h), cursor: .openHand)
            return
        }
        addCursorRect(NSRect(x: 5, y: 5, width: w-85, height: 31), cursor: .openHand)
        addCursorRect(NSRect(x: 5, y: 36, width: w-10, height: 86), cursor: .openHand)
        guard !temporary else { return }
        for x in [CGFloat.zero, w-5] {
            addCursorRect(NSRect(x: x, y: 5, width: 5, height: h-10), cursor: .resizeLeftRight)
        }
        for y in [CGFloat.zero, h-5] {
            addCursorRect(NSRect(x: 0, y: y, width: w, height: 5), cursor: .resizeUpDown)
        }
    }

    override func mouseDown(with event: NSEvent) {
        guard let window = window, let hit = zone(at: convert(event.locationInWindow, from: nil)) else { return }
        switch hit {
        case .move:
            window.performDrag(with: event)
        case .resize(let dx, let dy):
            start = (window.frame, NSEvent.mouseLocation, dx, dy)
        }
    }

    override func mouseDragged(with event: NSEvent) {
        guard let (frame, origin, dx, dy) = start else { return }
        let mouse = NSEvent.mouseLocation
        sizing?(frame, NSPoint(x: mouse.x-origin.x, y: mouse.y-origin.y), dx, dy)
    }

    override func mouseUp(with event: NSEvent) {
        guard start != nil else { return }
        start = nil
        finished?()
    }
}

private struct Placement: Codable {
    var left: CGFloat?
    var top: CGFloat?
    var width: CGFloat = 344
    var manualHeight: CGFloat?
    var folded = false
}

private func clamp(_ value: CGFloat, _ low: CGFloat, _ high: CGFloat) -> CGFloat {
    min(max(value, low), high)
}

private final class PixelDay: NSObject, NSApplicationDelegate, NSWindowDelegate,
                              WKNavigationDelegate, WKScriptMessageHandler {
    private let testing = CommandLine.arguments.contains("--smoke-test")
    private let testWindow = CommandLine.arguments.contains("--test-window")
    private let key = "widgetPlacement"
    private let store = Store()
    private var window: FloatingWindow!
    private var web: EditorView!
    private var index: URL!
    private let handles = Handles()
    private var statusItem: NSStatusItem?
    private var placement = Placement()
    private var wanted: CGFloat = 250
    private var minimum: CGFloat = 180
    private var temporary = false
    private var resizing = false
    private var applying = false
    private var loaded = false
    private var initialized = false
    private var receivedLayout = false
    private var pending: JSON?

    func applicationDidFinishLaunching(_ notification: Notification) {
        guard let html = Bundle.main.url(forResource: "index", withExtension: "html", subdirectory: "ui") else {
            fail("Не найден файл ui/index.html."); return
        }
        index = html.standardizedFileURL.resolvingSymlinksInPath()
        if !testing {
            if let bytes = UserDefaults.standard.data(forKey: key),
               let saved = try? JSONDecoder().decode(Placement.self, from: bytes) { placement = saved }
        }
        if !testing || testWindow { addStatusMenu() }
        let config = WKWebViewConfiguration()
        config.websiteDataStore = .nonPersistent()
        config.userContentController.add(self, name: "pixelday")
        config.preferences.javaScriptCanOpenWindowsAutomatically = false
        let box = NSRect(x: 0, y: 0, width: 344, height: 250)
        window = FloatingWindow(contentRect: box, styleMask: [.borderless], backing: .buffered, defer: false)
        window.title = "PixelDay — Мои дела"
        window.level = .floating
        window.collectionBehavior = [.canJoinAllSpaces, .fullScreenAuxiliary]
        window.isOpaque = false
        window.backgroundColor = .clear
        window.hasShadow = true
        window.isReleasedWhenClosed = false
        window.delegate = self
        let root = NSView(frame: box)
        window.contentView = root
        web = EditorView(frame: box, configuration: config)
        web.autoresizingMask = [.width, .height]
        web.navigationDelegate = self
        if #available(macOS 12.0, *) { web.underPageBackgroundColor = .clear }
        if web.responds(to: NSSelectorFromString("setDrawsBackground:")) {
            web.setValue(false, forKey: "drawsBackground")
        }
        root.addSubview(web)
        handles.frame = box
        handles.autoresizingMask = [.width, .height]
        handles.sizing = { [weak self] in self?.resize($0, $1, $2, $3) }
        handles.finished = { [weak self] in self?.finishResize() }
        root.addSubview(handles)
        applyFrame(animate: false)
        DispatchQueue.main.asyncAfter(deadline: .now()+35) { [weak self] in
            guard let self = self, !self.initialized || !self.receivedLayout else { return }
            self.fail("Не удалось загрузить список дел. Проверьте обновления Safari и macOS, затем откройте PixelDay из папки «Программы».")
        }
        web.loadFileURL(index, allowingReadAccessTo: index.deletingLastPathComponent())
    }

    private func addStatusMenu() {
        let status = NSStatusBar.system.statusItem(withLength: NSStatusItem.squareLength)
        if #available(macOS 12.0, *),
           let image = NSImage(systemSymbolName: "pawprint.fill", accessibilityDescription: "PixelDay") {
            image.isTemplate = true
            status.button?.image = image
        } else { status.button?.title = "PD" }
        status.button?.toolTip = "PixelDay"
        let menu = NSMenu()
        menu.addItem(withTitle: "Открыть PixelDay", action: #selector(reveal), keyEquivalent: "").target = self
        menu.addItem(.separator())
        menu.addItem(withTitle: "Выйти из PixelDay", action: #selector(NSApplication.terminate(_:)),
                     keyEquivalent: "q").target = NSApp
        status.menu = menu
        statusItem = status
    }

    @objc private func reveal() {
        guard initialized else { return }
        if placement.folded { run("window.pixelExpand(); void 0;") }
        NSApp.activate(ignoringOtherApps: true)
        window.makeKeyAndOrderFront(nil)
    }

    func applicationShouldHandleReopen(_ sender: NSApplication, hasVisibleWindows flag: Bool) -> Bool {
        reveal()
        return true
    }

    func applicationDidBecomeActive(_ notification: Notification) {
        if initialized { preferences() }
    }

    func applicationDidChangeScreenParameters(_ notification: Notification) {
        if window != nil { applyFrame(animate: false) }
    }

    private var screen: NSRect {
        let screens = NSScreen.screens
        if let left = placement.left, let top = placement.top,
           let matched = screens.first(where: { $0.frame.contains(NSPoint(x: left + 10, y: top-10)) }) {
            return matched.visibleFrame
        }
        return (NSScreen.main ?? screens.first)?.visibleFrame ?? NSRect(x: 0, y: 0, width: 1440, height: 900)
    }

    private func persistPlacement() {
        guard !testing, let bytes = try? JSONEncoder().encode(placement) else { return }
        UserDefaults.standard.set(bytes, forKey: key)
    }

    private func applyFrame(animate: Bool) {
        guard !resizing, !applying else { return }
        applying = true
        defer { applying = false }
        let area = screen
        let small = placement.folded
        let width = small ? 188 : clamp(placement.width, 284, min(area.width, 760))
        let preferred = temporary ? wanted : (placement.manualHeight ?? wanted)
        let height = small ? 54 : clamp(preferred, minimum, area.height)
        let left = clamp(placement.left ?? (area.maxX - width - 18), area.minX, area.maxX-width)
        let top = clamp(placement.top ?? (area.maxY - 24), area.minY+height, area.maxY)
        let next = NSRect(x: left.rounded(), y: (top-height).rounded(), width: width.rounded(), height: height.rounded())
        if placement.left == nil { placement.left = next.minX; placement.top = next.maxY }
        handles.compact = small
        handles.temporary = temporary
        if window.frame != next {
            let smooth = animate && window.isVisible && !NSWorkspace.shared.accessibilityDisplayShouldReduceMotion
            window.setFrame(next, display: true, animate: smooth)
        }
        window.invalidateCursorRects(for: handles)
        window.invalidateShadow()
    }

    func windowDidMove(_ notification: Notification) {
        guard !applying, !resizing, window != nil else { return }
        placement.left = window.frame.minX
        placement.top = window.frame.maxY
        persistPlacement()
    }

    private func resize(_ frame: NSRect, _ delta: NSPoint, _ x: Int, _ y: Int) {
        resizing = true
        let area = window.screen?.visibleFrame ?? screen
        var next = frame
        if x != 0 {
            let maxWidth = x < 0 ? frame.maxX - area.minX : area.maxX - frame.minX
            let width = clamp(frame.width + CGFloat(x)*delta.x, 284, min(760, maxWidth)).rounded()
            next.size.width = width
            if x < 0 { next.origin.x = frame.maxX-width }
            placement.width = width
        }
        if y != 0 {
            let maxHeight = y < 0 ? area.maxY - frame.minY : frame.maxY - area.minY
            let height = clamp(frame.height - CGFloat(y)*delta.y, minimum, maxHeight).rounded()
            next.size.height = height
            if y > 0 { next.origin.y = frame.maxY-height }
            placement.manualHeight = height
        }
        window.setFrame(next, display: true)
        placement.left = next.minX
        placement.top = next.maxY
    }

    private func finishResize() {
        resizing = false
        applyFrame(animate: false)
        persistPlacement()
        preferences()
    }

    private var startupEnabled: Bool {
        guard #available(macOS 13.0, *) else { return false }
        return (!testing || testWindow) && SMAppService.mainApp.status == .enabled
    }

    private func toggleStartup(_ value: Bool) {
        guard !testing else { return }
        guard #available(macOS 13.0, *) else {
            notify("Как настроить автозапуск",
                   "Откройте «Системные настройки» → «Пользователи и группы». Выберите свою учётную запись и вкладку «Объекты входа». Перетащите туда PixelDay из папки «Программы». Чтобы отключить автозапуск, выберите PixelDay в списке и нажмите «−».")
            preferences()
            return
        }
        let service = SMAppService.mainApp
        do {
            if value {
                if service.status != .enabled && service.status != .requiresApproval { try service.register() }
                if service.status == .requiresApproval {
                    let alert = NSAlert()
                    alert.messageText = "Разрешите автозапуск PixelDay в настройках macOS"
                    alert.informativeText = "В разделе «Объекты входа» включите PixelDay."
                    alert.addButton(withTitle: "Открыть настройки")
                    alert.addButton(withTitle: "Позже")
                    if alert.runModal() == .alertFirstButtonReturn { SMAppService.openSystemSettingsLoginItems() }
                }
            } else if service.status == .enabled || service.status == .requiresApproval {
                try service.unregister()
            }
        } catch {
            notify("Не удалось изменить автозапуск",
                   "Переместите PixelDay в папку «Программы», откройте оттуда и попробуйте ещё раз.\n\(error.localizedDescription)")
        }
        preferences()
    }

    private func run(_ code: String, onSuccess: (() -> Void)? = nil) {
        web.evaluateJavaScript(code) { [weak self] _, error in
            if let error = error {
                self?.fail("Ошибка интерфейса PixelDay. \(error.localizedDescription)")
            } else { onSuccess?() }
        }
    }

    private func send(_ method: String, _ value: JSON, onSuccess: (() -> Void)? = nil) {
        do {
            // Encode the data as a JSON string so that user text is never interpreted as program code.
            let state = String(decoding: try JSONSerialization.data(withJSONObject: value), as: UTF8.self)
            let literal = String(decoding: try JSONSerialization.data(withJSONObject: [state]), as: UTF8.self)
            run("window.\(method)(JSON.parse(\(literal)[0])); void 0;", onSuccess: onSuccess)
        } catch { fail(error.localizedDescription) }
    }

    private func preferences() {
        send("pixelPrefs", ["startup": startupEnabled, "systemLogin": systemLogin, "manual": placement.manualHeight != nil])
    }

    private var systemLogin: Bool {
        if #available(macOS 13.0, *) { return false }
        return true
    }

    private func initializePage() {
        do {
            var state: JSON?
            if !testing { state = try store.load() }
            var args: JSON = ["startup": startupEnabled, "systemLogin": systemLogin, "manual": placement.manualHeight != nil,
                              "folded": placement.folded, "state": NSNull()]
            if let state = state { args["state"] = state }
            let recovered = store.recovered
            loaded = true
            initialized = false
            receivedLayout = false
            send("pixelInit", args) { [weak self] in
                guard let self = self else { return }
                self.initialized = true
                if self.testing {
                    self.checkSmoke()
                } else {
                    self.window.orderFrontRegardless()
                    if recovered {
                        self.notify("Задачи восстановлены из резервной копии",
                                    "Проверьте последние изменения в списке.")
                    }
                }
            }
        } catch {
            fail("Не удалось прочитать задачи. Проверьте файлы в ~/Library/Application Support/PixelDay. " +
                 "Сохранённые данные не изменены.\n\(error.localizedDescription)")
        }
    }

    func userContentController(_ userContentController: WKUserContentController,
                               didReceive message: WKScriptMessage) {
        guard message.name == "pixelday", message.frameInfo.isMainFrame,
              let source = message.frameInfo.request.url, source.isFileURL,
              matchesBundledPage(source),
              let body = message.body as? JSON, let type = body["type"] as? String else { return }
        if type == "ready" { initializePage(); return }
        guard loaded else { return }
        switch type {
        case "save":
            guard !testing, let state = body["state"] as? JSON else { return }
            do { try store.save(state); pending = nil }
            catch {
                let first = pending == nil
                pending = state
                if first { notify("Не удалось сохранить задачи", error.localizedDescription) }
            }
        case "layout":
            guard let h = body["height"] as? NSNumber, let minH = body["minimum"] as? NSNumber,
                  h.doubleValue.isFinite, minH.doubleValue.isFinite else { return }
            wanted = clamp(CGFloat(h.doubleValue).rounded(.up), 54, 10000)
            minimum = clamp(CGFloat(minH.doubleValue).rounded(.up), 54, 2000)
            let folded = body["folded"] as? Bool ?? false
            let changed = placement.folded != folded
            placement.folded = folded
            temporary = body["temporary"] as? Bool ?? false
            applyFrame(animate: !changed && receivedLayout)
            if changed { persistPlacement() }
            receivedLayout = true
            if testing { checkSmoke() }
        case "startup":
            if let enabled = body["enabled"] as? Bool { toggleStartup(enabled) }
        case "reset":
            if body["width"] as? Bool == true { placement.width = 344 }
            placement.manualHeight = nil
            applyFrame(animate: true)
            persistPlacement()
            preferences()
        case "quit":
            if !testing { NSApp.terminate(nil) }
        default: break
        }
    }

    // Only the bundled page may use the native bridge.
    private func matchesBundledPage(_ url: URL) -> Bool {
        let file = url.standardizedFileURL
        return file.path == index.path || file.resolvingSymlinksInPath().path == index.path
    }

    func webView(_ webView: WKWebView, decidePolicyFor action: WKNavigationAction,
                 decisionHandler: @escaping (WKNavigationActionPolicy) -> Void) {
        guard let url = action.request.url, url.isFileURL,
              matchesBundledPage(url), action.targetFrame?.isMainFrame == true else {
            decisionHandler(.cancel)
            return
        }
        decisionHandler(.allow)
    }

    func webView(_ webView: WKWebView, didFailProvisionalNavigation navigation: WKNavigation!,
                 withError error: Error) { fail(error.localizedDescription) }
    func webView(_ webView: WKWebView, didFail navigation: WKNavigation!,
                 withError error: Error) { fail(error.localizedDescription) }
    func webViewWebContentProcessDidTerminate(_ webView: WKWebView) {
        if testing || !initialized { fail("Процесс интерфейса завершился во время запуска."); return }
        if pending != nil { notify("Не все изменения сохранены", "Проверьте список после перезагрузки.") }
        loaded = false
        webView.loadFileURL(index, allowingReadAccessTo: index.deletingLastPathComponent())
    }

    func applicationShouldTerminate(_ sender: NSApplication) -> NSApplication.TerminateReply {
        if let latest = pending {
            do { try store.save(latest); pending = nil }
            catch {
                let alert = NSAlert()
                alert.messageText = "Последние изменения не сохранены. Всё равно выйти?"
                alert.informativeText = error.localizedDescription
                alert.addButton(withTitle: "Остаться")
                alert.addButton(withTitle: "Выйти")
                if alert.runModal() != .alertSecondButtonReturn { return .terminateCancel }
            }
        }
        return .terminateNow
    }

    private func notify(_ title: String, _ details: String) {
        let alert = NSAlert()
        alert.messageText = title
        alert.informativeText = details
        alert.runModal()
    }

    private func fail(_ message: String) {
        if testing {
            FileHandle.standardError.write(Data((message + "\n").utf8))
            exit(1)
        }
        notify("Не удалось открыть PixelDay", message)
        NSApp.terminate(nil)
    }

    private func checkSmoke() {
        guard initialized && receivedLayout else { return }
        if testWindow {
            window.orderFrontRegardless()
            guard window.isVisible, statusItem?.button != nil, web.window === window else {
                fail("The widget window or menu bar item did not appear."); return
            }
            print("PixelDay window and menu bar item are visible.")
        }
        let w = handles.bounds.width, h = handles.bounds.height
        guard w == 344, h >= 130, !placement.folded,
              handles.zone(at: NSPoint(x: w-22, y: 22)) == nil,
              handles.zone(at: NSPoint(x: w-61, y: 22)) == nil,
              handles.zone(at: NSPoint(x: 70, y: 22)) == .move,
              handles.zone(at: NSPoint(x: w-20, y: 87)) == .move,
              handles.zone(at: NSPoint(x: 2, y: 110)) == .resize(-1, 0),
              handles.zone(at: NSPoint(x: w-2, y: h-2)) == .resize(1, 1)
        else { fail("Unexpected initial frame or mouse hit zones."); return }
        // Exercise the same handlers as a resize drag on the native window.
        // This hidden window belongs to the test process and never persists settings.
        let before = window.frame
        resize(before, NSPoint(x: 24, y: 0), -1, 0)
        guard window.frame.width == before.width - 24, window.frame.maxX == before.maxX,
              placement.manualHeight == nil else { fail("Horizontal resize failed."); return }
        resize(before, NSPoint(x: 16, y: -26), -1, 1)
        guard window.frame.width == before.width - 16, window.frame.maxY == before.maxY,
              placement.manualHeight == window.frame.height else { fail("Corner resize failed."); return }
        print("PixelDay smoke test passed: local page, native bridge, pixelInit, layout, hit zones and resize.")
        exit(0)
    }
}

private let app = NSApplication.shared
private let delegate = PixelDay()
app.setActivationPolicy(.accessory)
app.delegate = delegate
app.run()
