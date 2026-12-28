import AppKit
import GeziraCore

/// Development aid: GEZIRA_SELFTEST=<folder> drives the real window with a simulated pointer and real network streams (muted), then exits.
@MainActor
enum SelfTest {
    private static var failures = 0

    private static func check(_ name: String, _ ok: Bool) {
        print(ok ? "ok   " : "FAIL ", name)
        if !ok { failures += 1 }
    }
    private static func pause(_ ms: Int) async { try? await Task.sleep(for: .milliseconds(ms)) }
    private static func wait(_ seconds: Double, _ until: () async -> Bool) async -> Bool {
        let end = Date().addingTimeInterval(seconds)
        while Date() < end { if await until() { return true }; await pause(250) }
        return await until()
    }

    static func run(folder: URL) async {
        setvbuf(stdout, nil, _IONBF, 0)
        try? FileManager.default.createDirectory(at: folder, withIntermediateDirectories: true)
        let model = AppModel(storage: nil)
        let c = NotchController(model: model)
        var p = NSPoint(x: 100, y: 100)
        c.pointer = { p }
        func move(_ x: CGFloat, _ depth: CGFloat, wait ms: Int = 900) async {
            p = NSPoint(x: c.screenFrame.midX + x, y: c.screenFrame.maxY - depth)
            c.evaluate()
            await pause(ms)
        }
        func mouse(_ type: NSEvent.EventType, _ x: CGFloat, _ depth: CGFloat) {
            c.panel.sendEvent(NSEvent.mouseEvent(with: type, location: NSPoint(x: c.panel.frame.width / 2 + x, y: c.panel.frame.height - depth), modifierFlags: [],
                                                 timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: c.panel.windowNumber, context: nil, eventNumber: 0, clickCount: 1, pressure: 1)!)
        }
        func click(_ x: CGFloat, _ depth: CGFloat, wait ms: Int = 450) async {
            await move(x, depth, wait: 50)
            mouse(.leftMouseDown, x, depth); mouse(.leftMouseUp, x, depth)
            await pause(ms)
        }
        func click(tab: Tab) async {
            await click(NavStrip.center(of: tab.word, in: model)!, 12, wait: 800)
            // The second page behind a word has a switch at the top of its own page.
            if tab != tab.word { await click(model.openSize.width / 2 - 26 - (tab == .clipboard ? 104 : 116), model.scene.horizon + 26, wait: 500) }
        }

        check("panel covers the screen from the top edge", c.panel.frame == c.screenFrame)
        await move(0, 300)
        check("closed at rest, clicks pass through", !model.isOpen && c.panel.ignoresMouseEvents)
        await move(0, 10, wait: 60); await move(0, 300)
        check("passing over quickly does not open", !model.isOpen)
        await move(0, 0)
        check("resting on the top edge opens", model.isOpen && !c.panel.ignoresMouseEvents)

        let half = model.openSize.width / 2, row = model.scene.horizon + 121
        await click(-half + 150, row)
        check("tapping a habit counts it", model.records.habitCount(model.records.habits[0], model.today) == 1)
        await click(-half + 40, row)
        check("the week opens", model.showsWeek)
        capture(c.panel, folder, "week")
        model.showsWeek = false
        // The verse of the day and the adhkar, by clicking.
        let sunLeft = model.scene.x < half, lineY = model.scene.horizon - 26
        await click(sunLeft ? half - 80 : -half + 80, lineY)
        check("the line in the sky opens a reading", model.reading != nil)
        model.read(.daily); await pause(700)
        capture(c.panel, folder, "read-daily")
        model.records.dhikrCounts = [:]
        model.read(.adhkar(.morning)); await pause(700)
        let ring = -half + 26 + 65, ringY = model.scene.horizon + 128
        await click(ring, ringY, wait: 900)
        let mk = model.dhikrKey(.morning)
        check("the ring counts and moves on", model.records.dhikrCount(mk, 0, model.today) == 1 && model.records.nextDhikr(mk, Readings.all[.morning], model.today) == 1)
        await click(100, ringY, wait: 300); await click(ring, ringY, wait: 300)
        check("tapping the words counts too", model.records.dhikrCount(mk, 1, model.today) == 2)
        capture(c.panel, folder, "read-morning")
        for (i, d) in Readings.all[.morning].enumerated() { for _ in 0..<d.times { model.say(.morning, i) } }
        check("finishing the morning ticks it", model.records.isDone("morning", model.today) && model.isSaid(.morning))
        await click(NavStrip.center(of: .home, in: model)!, 12)
        check("the word leads back to today", model.reading == nil)
        model.records.toggleWorship("morning", model.today); model.records.dhikrCounts = [:]
        // Takes the keyboard for a moment, so only when asked: GEZIRA_SELFTEST_KEYS=1.
        let keys = ProcessInfo.processInfo.environment["GEZIRA_SELFTEST_KEYS"] != nil
        if keys {
        let six = model.axis.x(18 * 60) - half
        await click(six, model.scene.horizon + 60)
        check("clicking the line picks its time", model.draft == TaskDraft(start: 18 * 60, end: 19 * 60))
        check("clicking the line takes the keyboard", c.panel.isKeyWindow && c.panel.firstResponder is NSText)
        (c.panel.firstResponder as? NSTextView)?.insertText("تاسك من الاختبار", replacementRange: NSRange(location: NSNotFound, length: 0))
        await pause(150)
        await move(0, 700)
        check("stays open while typing", model.isOpen)
        for type in [NSEvent.EventType.keyDown, .keyUp] {
            c.panel.sendEvent(NSEvent.keyEvent(with: type, location: .zero, modifierFlags: [], timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: c.panel.windowNumber,
                                               context: nil, characters: "\r", charactersIgnoringModifiers: "\r", isARepeat: false, keyCode: 36)!)
        }
        await pause(300)
        check("Enter adds the task", model.records.tasks.first?.title.contains("تاسك من الاختبار") == true && model.records.tasks.first?.start == 18 * 60)
        capture(c.panel, folder, "home")
        c.panel.makeFirstResponder(nil)
        c.evaluate(); await pause(1100)
        check("closes afterwards and gives the keyboard back", !model.isOpen && !c.panel.isKeyWindow)
        }
        await move(0, 0)

        for tab in Tab.allCases where tab != .home {
            await click(tab: tab)
            check("tab \(tab)", model.tab == tab && model.isOpen)
            if tab == .monitor { await pause(4000); check("monitor measures", model.monitor.last.cpu > 0 && model.monitor.last.memory > 0) }
            let shot = capture(c.panel, folder, "tab-\(tab)"), s = model.scene
            if !s.isMoon, s.lift >= 0, let shot {
                let k = CGFloat(shot.width) / model.screen.width, x = (model.screen.width - model.openSize.width) / 2 + s.x
                let b = NSBitmapImageRep(cgImage: shot).colorAt(x: Int(x * k), y: Int((s.horizon - s.lift - 2) * k))?.brightnessComponent ?? 0
                let sun = model.skyColors.sun, expected = max(sun.r, sun.g, sun.b)
                // Its colour is dimmer at dusk.
                print("     sun: \(b), expected \(expected)")
                check("the sun is up on \(tab)", b > min(0.9, expected - 0.06))
            }
        }
        await click(tab: .home)
        let samples = model.monitor.samples.last; await pause(3000)
        check("monitor stops when hidden", model.monitor.samples.last == samples)

        // Radio, silent.
        model.radio.volume = 0
        for s in Station.all {
            model.radio.select(s, play: true)
            check("radio: \(s.name)", await wait(25) { model.radio.state == .playing })
        }
        model.tab = .media; model.media = .radio; await pause(700)
        capture(c.panel, folder, "radio")
        await move(0, 700, wait: 1500)
        check("radio shows beside the notch", model.presentation == .live)
        check("live-radio: content is visible", showsContent(capture(c.panel, folder, "live-radio"), model))
        model.radio.stop()

        // YouTube
        await move(0, 0)
        model.media = .youtube
        check("YouTube feed loads", await wait(20) { !model.youtube.videos.isEmpty })
        print("     videos:", model.youtube.videos.count, "topics:", Set(model.youtube.videos.map(\.topic)))
        await pause(3000)
        capture(c.panel, folder, "youtube-home")
        if let v = model.youtube.videos.first(where: { $0.topic == "معرفة" }) ?? model.youtube.videos.first {
            let web = model.youtube.web
            model.watch(v.video.watch)
            let playing = await wait(35) {
                let t = try? await web.evaluateJavaScript("(()=>{const v=document.querySelector('video');if(!v)return -1;v.muted=true;return v.currentTime})()") as? Double
                return (t ?? 0) > 1.5
            }
            check("a video plays inside the island", playing)
            capture(c.panel, folder, "youtube-video")
            await move(0, 850)
            check("stays open while a video is pinned", model.isOpen)
            let width = model.openSize.width, height = model.openSize.height
            let x = width / 2 - 38, y = height - 18
            await move(x, y, wait: 50)
            mouse(.leftMouseDown, x, y); mouse(.leftMouseDragged, x + 40, y + 30); mouse(.leftMouseDragged, x + 60, y + 50); mouse(.leftMouseUp, x + 60, y + 50)
            await pause(300)
            print("     resized from \(width)x\(height) to", model.openSize)
            check("dragging the corner resizes", model.openSize.width > width + 60 && model.openSize.height > height + 20)
            model.isPinned = false
            await move(0, 900, wait: 1200)
            let paused = try? await web.evaluateJavaScript("document.querySelector('video')?.paused ?? true") as? Bool
            check("closing pauses the video", !model.isOpen && paused == true)
            model.youtube.goHome()
        }

        // Games: keys go straight to the board, without taking the keyboard from the user.
        await move(0, 0)
        model.tab = .games; await pause(700)
        func catcher(_ v: NSView) -> NSView? { String(describing: type(of: v)) == "Catcher" ? v : v.subviews.lazy.compactMap(catcher).first }
        if let board = c.panel.contentView.flatMap(catcher) {
            c.panel.makeFirstResponder(board)
            func key(_ code: UInt16) {
                c.panel.sendEvent(NSEvent.keyEvent(with: .keyDown, location: .zero, modifierFlags: [], timestamp: ProcessInfo.processInfo.systemUptime, windowNumber: c.panel.windowNumber,
                                                   context: nil, characters: " ", charactersIgnoringModifiers: " ", isARepeat: false, keyCode: code)!)
            }
            let start = model.games.snake.body[0]
            key(125); await pause(600)
            check("arrow keys steer the snake", model.games.isPlaying && model.games.snake.body[0].y != start.y)
            capture(c.panel, folder, "game-snake")
            key(49)
            check("space pauses", !model.games.isPlaying)
            model.games.kind = .tiles; await pause(300)
            let before = model.games.tiles
            key(123); key(126); key(124)
            check("arrow keys move the tiles", model.games.tiles != before)
            model.games.kind = .xo
            model.games.playXO(4); await pause(600)
            check("the Mac answers in XO", model.games.xo.free.count == 7)
            model.games.kind = .snake; model.games.play()
            c.panel.makeFirstResponder(nil)
        } else { check("game board found", false) }
        await move(0, 800, wait: 1200)
        check("closing pauses the game", !model.isOpen && !model.games.isPlaying)
        model.calendar.setPreview(upcoming: [.init(id: "e", title: "اجتماع", start: Date().addingTimeInterval(300), end: Date().addingTimeInterval(900), color: .red)])
        model.tick(Date())
        check("a calendar event announces itself", model.alert?.title == "اجتماع")
        model.show(.init(symbol: "x.circle", title: "", sound: false), for: 0.1); await pause(600)

        // The horizon line, closed and open, by day, at Maghrib and at night.
        let day = model.schedule.today
        for (name, date) in [("noon", day[.dhuhr].addingTimeInterval(3600)), ("call", day[.maghrib].addingTimeInterval(5)), ("night", day[.isha].addingTimeInterval(4 * 3600))] {
            model.setPreview(sunAt: date); await pause(2600)
            check("sun line: \(name)", model.isCalling == (name == "call") && model.horizon.isNight == (name == "night"))
            capture(c.panel, folder, "horizon-\(name)")
        }
        let call = day[.maghrib].addingTimeInterval(5)
        model.setPreview(sunAt: call)
        Sample.fill(model, call); model.prefs.prayerAlerts = false; model.tick(call)
        model.tab = .home; await move(0, 0, wait: 2600)
        capture(c.panel, folder, "horizon-open-call")
        model.prefs.prayerAlerts = true; model.tick(Date())
        model.setPreview(sunAt: day[.dhuhr].addingTimeInterval(3600)); await pause(1500)
        capture(c.panel, folder, "horizon-open-noon")
        // The island stays open while the sun goes down to the line.
        model.setPreview(sunAt: day[.maghrib].addingTimeInterval(-45 * 60)); await pause(1500)
        if let shot = capture(c.panel, folder, "horizon-open-low") {
            let s = model.scene, k = CGFloat(shot.width) / model.screen.width, left = (model.screen.width - model.openSize.width) / 2, rep = NSBitmapImageRep(cgImage: shot)
            func light(_ dx: CGFloat) -> CGFloat { rep.colorAt(x: Int((left + s.x + dx) * k), y: Int((s.horizon - s.lift + 3) * k))?.brightnessComponent ?? 0 }
            check("the sun stays as it goes down", light(3) - light(24) > 0.12)
        }
        await move(0, 800, wait: 1200)

        // Ramadan, on a day of 1448.
        check("the app's font is loaded", AppFont.isPlex)
        let fasting = PrayerDay(date: ISO8601DateFormatter().date(from: "2027-02-16T10:00:00Z")!, city: model.city)
        model.prefs.prayerAlerts = true
        model.tick(fasting[.maghrib].addingTimeInterval(-600))
        check("the last minutes before iftar show beside the notch", model.lastHourOfFast?.phase == .fasting && model.liveTime?.text == "10:00")
        model.tick(fasting[.maghrib].addingTimeInterval(-1)); model.tick(fasting[.maghrib])
        check("iftar is announced", model.alert?.title == "حان وقت الفطار" && model.isIftarTime)
        let nextFajr = model.schedule.tomorrow[.fajr]
        model.tick(nextFajr.addingTimeInterval(-46 * 60)); model.show(.init(symbol: "x.circle", title: "", sound: false), for: 60)
        model.tick(nextFajr.addingTimeInterval(-45 * 60))
        check("suhoor is announced", model.alert?.title == "وقت السحور")
        model.show(.init(symbol: "x.circle", title: "", sound: false), for: 60); model.tick(nextFajr.addingTimeInterval(-44 * 60))
        check("suhoor is announced once", model.alert?.title == "")
        model.prefs.ramadan = false
        check("Ramadan can be turned off", model.fast == nil && model.ramadanDay == nil)
        model.prefs.ramadan = true
        model.show(.init(symbol: "x.circle", title: "", sound: false), for: 0.1); model.tick(Date()); await pause(500)

        // The shortcut's opening, without taking the keyboard.
        await move(0, 800, wait: 600)
        c.toggleFromKeyboard(takesKeyboard: false); await pause(900)
        check("the shortcut opens today and it stays with the pointer away", model.isOpen && c.isHeld && model.tab == .home)
        c.toggleFromKeyboard(takesKeyboard: false); await pause(700)
        check("the shortcut again closes it", !model.isOpen && !c.isHeld)
        let key = HotKey(), accepted = key.set(Shortcut())
        var none = Shortcut(); none.isEnabled = false; key.set(none)
        check("the system accepts the shortcut", accepted)
        check("the shortcut's name", Shortcut().name == "⌃⌥G")

        // Reminders beside the island's own tasks, with sample data.
        Sample.fill(model, Date()); Sample.reminders(model)
        let reminder = model.reminders.tasks[0], own = model.records.tasks.count
        model.toggleTask(reminder)
        check("a reminder is ticked in its own place", model.reminders.tasks[0].isDone && model.records.tasks.count == own && model.allTasks(for: model.today).contains { $0.id == reminder.id })

        // An AI app's calls, through the real socket and the real helper.
        let line = FileManager.default.temporaryDirectory.appendingPathComponent("gz-\(getpid()).sock").path
        let server = BridgeServer(path: line) { try model.answer($0, from: $1) }
        server.setRunning(true)
        let mode = (try? FileManager.default.attributesOfItem(atPath: line)[.posixPermissions]) as? Int
        check("only this user can open the socket", mode == 0o600)
        func ask(_ calls: [String]) async -> [[String: Any]] {
            let input = calls.map { $0 + "\n" }.joined()
            return await Task.detached {
                let p = Process(), i = Pipe(), o = Pipe()
                p.executableURL = URL(fileURLWithPath: Bundle.main.executablePath!)
                p.arguments = ["--mcp"]; p.environment = ["GEZIRA_SOCKET": line]
                p.standardInput = i; p.standardOutput = o
                try? p.run()
                i.fileHandleForWriting.write(Data(input.utf8)); try? i.fileHandleForWriting.close()
                let out = o.fileHandleForReading.readDataToEndOfFile()
                p.waitUntilExit()
                return out.split(separator: 10).compactMap { try? JSONSerialization.jsonObject(with: $0) as? [String: Any] }
            }.value
        }
        func rpc(_ tool: String, _ arguments: String = "{}") -> String { #"{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"\#(tool)","arguments":\#(arguments)}}"# }
        func text(_ r: [String: Any]) -> String { (((r["result"] as? [String: Any])?["content"] as? [[String: Any]])?.first?["text"] as? String) ?? "" }
        let answers = await ask([#"{"jsonrpc":"2.0","id":0,"method":"initialize","params":{"protocolVersion":"2025-06-18","clientInfo":{"name":"Tester"}}}"#,
                                 #"{"jsonrpc":"2.0","method":"notifications/initialized"}"#, rpc("get_day"),
                                 rpc("add_tasks", #"{"tasks":[{"title":"من الـAI","start":"10:00","end":"11:00"}]}"#), rpc("start_focus", #"{"minutes":10}"#)])
        check("the AI connection answers each call once", answers.count == 4)
        check("the AI reads the day", answers.count == 4 && text(answers[1]).contains("كلّم المكتب") && text(answers[1]).contains("المغرب"))
        check("the AI adds a task", model.records.tasks.contains { $0.title == "من الـAI" && $0.start == 600 && $0.end == 660 } && model.alert?.detail == "Tester")
        check("the AI starts focus", model.pomodoro.countdown.isRunning && model.pomodoro.countdown.duration == 600)
        model.pomodoro.reset(model.prefs.focus)
        server.setRunning(false)
        let off = await ask([rpc("get_day")])
        check("turned off, it says so and nothing is left behind", off.first.map { text($0).contains("not reachable") } == true && !FileManager.default.fileExists(atPath: line))
        model.prefs.showsReminders = false; model.show(.init(symbol: "x.circle", title: "", sound: false), for: 0.1); await pause(500)

        // Closed states
        model.toggleTimer(); await pause(700)
        check("timer shows beside the notch", model.presentation == .live)
        check("live-timer: content is visible", showsContent(capture(c.panel, folder, "live-timer"), model))
        model.countdown.stop()
        model.show(.init(symbol: "checklist", title: "دلوقتي: مراجعة التصميم", detail: "9:30–10:30 م", color: .task, sound: false)); await pause(700)
        check("alert: content is visible", showsContent(capture(c.panel, folder, "alert"), model))
        model.tick(Date())
        let minute = model.minuteOfDay
        model.records.tasks = [TaskItem(title: "بداية", day: model.today, start: minute, end: minute + 30)]
        model.tick(Date())
        check("a task announces its start", model.alert?.title == "دلوقتي: بداية")
        model.show(.init(symbol: "x.circle", title: "", sound: false), for: 0.1); await pause(500)
        model.music.setPreview(.init(player: .music, id: "1", title: "تجربة", artist: "فنان", duration: 200, position: 20, isPlaying: true, updated: Date()), lyrics: Sample.lyrics)
        await pause(700)
        check("playing music shows beside the notch", model.presentation == .live)
        c.evaluate(draggingFile: true)
        check("a file drag far away does not open", !model.isOpen)
        p = NSPoint(x: c.screenFrame.midX, y: c.screenFrame.maxY - 60)
        c.evaluate(draggingFile: true)
        check("a file drag near the notch opens Files", model.isOpen && model.tab == .files)
        for look in Look.allCases {
            Sample.fill(model, Date()); model.prefs.look = look; model.tab = .home
            await move(0, 20)
            capture(c.panel, folder, "home-\(look)")
        }

        // Text recognition, on an image drawn here.
        let image = folder.appendingPathComponent("ocr.png")
        drawText("مرحبا بالعالم Hello 123", to: image)
        let text = await QuickAction.recognize(image)
        print("     recognized:", text)
        check("reads Arabic and English from an image", text.contains("Hello") && text.contains("مرحبا"))

        // Saving
        let store = FileManager.default.temporaryDirectory.appendingPathComponent("gezira-test-\(UUID().uuidString)")
        let a = AppModel(storage: store)
        a.addTask("محفوظة", start: nil, end: nil); a.prefs.look = .white; a.saveNow()
        let b = AppModel(storage: store)
        check("records and settings survive a restart", b.records.tasks.first?.title == "محفوظة" && b.prefs.look == .white)
        try? FileManager.default.removeItem(at: store)

        if keys { SettingsWindow(model: model).show(.habits); await pause(1000) }
        if keys, let w = NSApp.windows.first(where: { $0.title.contains("جزيرة") || $0.styleMask.contains(.titled) }) { capture(w, folder, "settings") }
        print(failures == 0 ? "PASSED" : "FAILED \(failures)")
        exit(failures == 0 ? 0 : 1)
    }

    private static func drawText(_ s: String, to url: URL) {
        let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: 900, pixelsHigh: 160, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
        NSGraphicsContext.saveGraphicsState()
        NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
        NSColor.white.setFill(); NSRect(x: 0, y: 0, width: 900, height: 160).fill()
        (s as NSString).draw(at: NSPoint(x: 40, y: 45), withAttributes: [.font: NSFont.systemFont(ofSize: 54), .foregroundColor: NSColor.black])
        NSGraphicsContext.restoreGraphicsState()
        try? rep.representation(using: .png, properties: [:])?.write(to: url)
    }

    /// Captures only this app's own window, as the window server shows it.
    /// Something bright on both sides of the camera housing, above the horizon line.
    private static func showsContent(_ image: CGImage?, _ m: AppModel) -> Bool {
        guard let image else { return false }
        let rep = NSBitmapImageRep(cgImage: image), scale = CGFloat(image.width) / m.screen.width
        func bright(_ from: CGFloat, _ to: CGFloat) -> Bool {
            stride(from: from, to: to, by: 0.5).contains { x in
                stride(from: CGFloat(5), to: m.notch.height - 5, by: 0.5).contains { y in
                    (rep.colorAt(x: Int(x * scale), y: Int(y * scale))?.usingColorSpace(.sRGB)?.brightnessComponent ?? 0) > 0.45
                }
            }
        }
        let mid = m.screen.width / 2, half = m.islandSize.width / 2 - 6
        return bright(mid - half, mid - m.notch.width / 2) && bright(mid + m.notch.width / 2, mid + half)
    }

    @discardableResult
    private static func capture(_ window: NSWindow, _ folder: URL, _ name: String) -> CGImage? {
        typealias Fn = @convention(c) (CGRect, UInt32, UInt32, UInt32) -> Unmanaged<CGImage>?
        guard let sym = dlsym(UnsafeMutableRawPointer(bitPattern: -2), "CGWindowListCreateImage") else { return nil }
        guard let image = unsafeBitCast(sym, to: Fn.self)(.null, 8, UInt32(window.windowNumber), 1)?.takeRetainedValue() else { print("no capture"); return nil }
        try? NSBitmapImageRep(cgImage: image).representation(using: .png, properties: [:])?.write(to: folder.appendingPathComponent("\(name).png"))
        return image
    }
}
