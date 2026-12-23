import AppKit
import GeziraCore
import Observation
import SwiftUI

enum GameKind: String, CaseIterable {
    case snake, tiles, memory, xo
    var title: String { switch self { case .snake: "الثعبان"; case .tiles: "2048"; case .memory: "الذاكرة"; case .xo: "XO" } }
    var symbol: String { switch self { case .snake: "point.bottomleft.forward.to.point.topright.scurvepath"; case .tiles: "square.grid.3x3.fill"; case .memory: "rectangle.on.rectangle.angled"; case .xo: "xmark.circle" } }
}

@MainActor @Observable
final class GameCenter {
    static let memoryPairs = 9

    var kind = GameKind.snake { didSet { pause() } }
    private(set) var snake = GameCenter.newSnake()
    private(set) var isPlaying = false
    private(set) var tiles = Game2048()
    private(set) var memory = MemoryGame(pairs: GameCenter.memoryPairs)
    private(set) var xo = TicTacToe()
    private(set) var xoWins = 0
    private(set) var xoLosses = 0
    var isHard = false { didSet { xo = TicTacToe() } }

    @ObservationIgnored private var timer: Timer?
    @ObservationIgnored private var hide: Task<Void, Never>?
    @ObservationIgnored private var xoReply: Task<Void, Never>?
    /// Reports a finished or improved score.
    @ObservationIgnored var onScore: (GameKind, Int) -> Void = { _, _ in }

    private static func newSnake() -> Snake { Snake(width: 32, height: 14) }

    func restart() {
        switch kind {
        case .snake: snake = Self.newSnake(); play()
        case .tiles: tiles = Game2048()
        case .memory: hide?.cancel(); memory = MemoryGame(pairs: Self.memoryPairs)
        case .xo: xoReply?.cancel(); xo = TicTacToe()
        }
    }

    func play() {
        guard kind == .snake else { return }
        if snake.isOver { snake = Self.newSnake() }
        isPlaying = true
        timer?.invalidate()
        let t = Timer(timeInterval: 0.11, repeats: true) { [weak self] _ in MainActor.assumeIsolated { self?.stepSnake() } }
        RunLoop.main.add(t, forMode: .common)
        timer = t
    }

    func pause() { timer?.invalidate(); timer = nil; isPlaying = false }

    private func stepSnake() {
        snake.step()
        if snake.isOver { pause(); onScore(.snake, snake.score); NSHapticFeedbackManager.defaultPerformer.perform(.levelChange, performanceTime: .now) }
    }

    /// True when the key belongs to the game.
    func press(_ d: Direction) -> Bool {
        switch kind {
        case .snake:
            if !isPlaying { play() }
            snake.turn(d)
        case .tiles: if tiles.move(d) { onScore(.tiles, tiles.score) }
        default: return false
        }
        return true
    }
    func space() { if kind == .snake { isPlaying ? pause() : play() } }

    func flip(_ i: Int) {
        hide?.cancel()
        memory.flip(i)
        if memory.isOver { onScore(.memory, memory.tries) }
        if memory.open.count == 2 {
            hide = Task { [weak self] in
                try? await Task.sleep(for: .milliseconds(900))
                if !Task.isCancelled { self?.memory.hideWrongPair() }
            }
        }
    }

    func playXO(_ i: Int) {
        guard xoReply == nil, xo.play(i, .x) else { return }
        guard !xo.isOver else { return finishXO() }
        xoReply = Task { [weak self] in
            try? await Task.sleep(for: .milliseconds(350))
            guard let self else { return }
            defer { self.xoReply = nil }
            guard !Task.isCancelled else { return }
            // The easy level plays at random half of the time.
            let easy = !self.isHard && Bool.random() ? self.xo.free.randomElement() : nil
            if let m = easy ?? self.xo.bestMove(for: .o) { self.xo.play(m, .o) }
            if self.xo.isOver { self.finishXO() }
        }
    }
    private func finishXO() {
        if xo.winner == .x { xoWins += 1 } else if xo.winner == .o { xoLosses += 1 }
    }

    func setPreview(snakeSteps: Int) { for _ in 0..<snakeSteps { snake.step() } }
    func setPreview(tiles t: Game2048) { tiles = t }
}

struct GamesView: View {
    let model: AppModel

    var body: some View {
        let g = model.games
        HStack(spacing: 12) {
            VStack(spacing: 6) {
                ForEach(GameKind.allCases, id: \.self) { k in
                    let on = g.kind == k
                    Button { g.kind = k } label: {
                        Label(k.title, systemImage: k.symbol).font(.system(size: 13, weight: .semibold))
                            .foregroundStyle(on ? Color.onAccent : .ink)
                            .padding(.horizontal, 12).frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .leading)
                            .background(on ? model.sky : .card, in: RoundedRectangle(cornerRadius: 14, style: .continuous)).contentShape(Rectangle())
                    }
                    .buttonStyle(.plain).accessibilityAddTraits(on ? .isSelected : [])
                }
            }
            .frame(width: 136)

            // A ZStack, not a Group: one key catcher must stay in place when the game changes.
            ZStack {
                switch g.kind {
                case .snake: SnakeBoard(game: g, color: model.sky)
                case .tiles: TilesBoard(game: g)
                case .memory: MemoryBoard(game: g, color: model.sky)
                case .xo: XOBoard(game: g, color: model.sky)
                }
            }
            .frame(maxWidth: .infinity, maxHeight: .infinity)
            .background { KeyCatcher(game: g) }
            .environment(\.layoutDirection, .leftToRight)

            side(g).frame(width: 136)
        }
    }

    private func side(_ g: GameCenter) -> some View {
        let best = model.records.gameBest[g.kind.rawValue]
        return VStack(alignment: .leading, spacing: 8) {
            switch g.kind {
            case .snake: stat("النقط", g.snake.score); stat("أحسن نتيجة", best)
            case .tiles: stat("النقط", g.tiles.score); stat("أحسن نتيجة", best)
            case .memory: stat("المحاولات", g.memory.tries); stat("أقل محاولات", best)
            case .xo: stat("كسبت", g.xoWins); stat("خسرت", g.xoLosses)
            }
            Spacer(minLength: 0)
            Text(hint(g)).font(.system(size: 11.5)).foregroundStyle(Color.ink2).fixedSize(horizontal: false, vertical: true)
            if g.kind == .xo {
                Segments(items: [false, true], selection: Bindable(g).isHard, title: { $0 ? "صعب" : "سهل" })
            }
            Button("من الأول", action: g.restart).buttonStyle(IslandButtonStyle(fill: model.sky, foreground: .onAccent)).font(.system(size: 12.5, weight: .bold))
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity, alignment: .leading)
    }

    private func stat(_ name: String, _ value: Int?) -> some View {
        VStack(alignment: .leading, spacing: 0) {
            Text(name).font(.system(size: 11)).foregroundStyle(Color.ink2)
            Text(verbatim: value.map(String.init) ?? "–").font(.system(size: 21, weight: .bold, design: .rounded)).monospacedDigit()
        }
        .accessibilityElement(children: .combine)
    }

    private func hint(_ g: GameCenter) -> String {
        switch g.kind {
        case .snake: "اتحرك بالأسهم، والمسافة للإيقاف."
        case .tiles: g.tiles.isOver ? "مفيش حركات تانية. ابدأ من الأول." : "حرّك بالأسهم أو اسحب بالماوس."
        case .memory: g.memory.isOver ? "برافو، خلصتها!" : "اقلب كارتين زي بعض."
        case .xo: g.xo.winner == .x ? "كسبت!" : g.xo.winner == .o ? "الماك كسب. جرّب تاني." : g.xo.isOver ? "تعادل." : "انت X، ابدأ من أي خانة."
        }
    }
}

/// Takes the arrow keys while a game is on screen and the user has clicked it.
private struct KeyCatcher: NSViewRepresentable {
    let game: GameCenter

    final class Catcher: NSView {
        weak var game: GameCenter?
        private var tokens: [Any] = []
        override var acceptsFirstResponder: Bool { true }
        override var needsPanelToBecomeKey: Bool { true }
        override func viewDidMoveToWindow() {
            tokens.forEach { t in if let o = t as? NSObjectProtocol { NotificationCenter.default.removeObserver(o) } else { NSEvent.removeMonitor(t) } }
            tokens = []
            guard let window else { return }
            // Any click on the board (or the buttons beside it) hands the keys to the game.
            if let m = NSEvent.addLocalMonitorForEvents(matching: .leftMouseDown, handler: { [weak self] e in
                MainActor.assumeIsolated {
                    guard let self, let superview = self.superview, e.window === self.window else { return }
                    let p = superview.convert(e.locationInWindow, from: nil)
                    if self.frame.insetBy(dx: -150, dy: 0).contains(p) { self.takeKeys() }
                }
                return e
            }) { tokens.append(m) }
            tokens.append(NotificationCenter.default.addObserver(forName: NSWindow.didResignKeyNotification, object: window, queue: .main) { [weak self] _ in
                MainActor.assumeIsolated { self?.game?.pause() }
            })
        }
        func takeKeys() { window?.makeKey(); window?.makeFirstResponder(self) }
        override func keyDown(with e: NSEvent) {
            let d: Direction? = switch e.keyCode { case 126, 13: .up; case 125, 1: .down; case 123, 0: .left; case 124, 2: .right; default: nil }
            if let d, game?.press(d) == true { return }
            if e.keyCode == 49 { game?.space(); return }
            super.keyDown(with: e)
        }
    }

    func makeNSView(context: Context) -> Catcher { let v = Catcher(); v.game = game; return v }
    func updateNSView(_ v: Catcher, context: Context) {}
    static func dismantleNSView(_ v: Catcher, coordinator: ()) { v.game?.pause() }
}

private struct SnakeBoard: View {
    let game: GameCenter
    let color: Color
    var body: some View {
        let s = game.snake
        ZStack {
            Canvas { c, size in
                let w = size.width / CGFloat(s.width), h = size.height / CGFloat(s.height)
                func rect(_ p: Snake.Point, _ inset: CGFloat) -> CGRect { CGRect(x: CGFloat(p.x) * w, y: CGFloat(p.y) * h, width: w, height: h).insetBy(dx: inset, dy: inset) }
                for (i, p) in s.body.enumerated() {
                    c.fill(Path(roundedRect: rect(p, 0.7), cornerRadius: i == 0 ? 6 : 4), with: .color(i == 0 ? .ink : color.opacity(1 - 0.5 * Double(i) / Double(s.body.count))))
                }
                c.fill(Path(ellipseIn: rect(s.food, 2.5)), with: .color(.bad))
            }
            .aspectRatio(CGFloat(s.width) / CGFloat(s.height), contentMode: .fit)
            .background(Color.card)
            .clipShape(RoundedRectangle(cornerRadius: 14, style: .continuous))
            .accessibilityLabel("لوحة الثعبان، \(s.score) نقطة")
            if !game.isPlaying {
                VStack(spacing: 8) {
                    if s.isOver { Text("خبطت في نفسك").font(.system(size: 14, weight: .semibold)) }
                    Button(s.isOver ? "العب تاني" : s.score > 0 || s.body[0].x != s.width / 3 ? "كمّل" : "ابدأ", action: game.play)
                        .buttonStyle(IslandButtonStyle(fill: color, foreground: .onAccent, padding: 22)).font(.system(size: 14, weight: .bold))
                }
                .padding(14).background(.black.opacity(0.001))
            }
        }
    }
}

private struct TilesBoard: View {
    let game: GameCenter
    /// From sand through orange to violet as tiles double.
    private static let colors: [UInt32] = [0xE9DFC9, 0xF3D9A0, 0xF7BE6B, 0xF79B57, 0xF47A5A, 0xE85A6E, 0xD250A0, 0xA85AE0, 0x7B6CFF, 0x4F8DFF, 0x33C2B0]
    var body: some View {
        Grid(horizontalSpacing: 6, verticalSpacing: 6) {
            ForEach(0..<4) { r in
                GridRow {
                    ForEach(0..<4) { c in
                        let v = game.tiles.cells[r * 4 + c]
                        RoundedRectangle(cornerRadius: 10, style: .continuous)
                            .fill(v == 0 ? Color.card : Color(hex: Self.colors[min(Self.colors.count - 1, v.trailingZeroBitCount - 1)]))
                            .overlay { if v != 0 { Text(verbatim: "\(v)").font(.system(size: v > 999 ? 16 : 21, weight: .bold, design: .rounded)).foregroundStyle(.black) } }
                            .animation(.easeOut(duration: 0.12), value: v)
                    }
                }
            }
        }
        .aspectRatio(1, contentMode: .fit)
        .opacity(game.tiles.isOver ? 0.45 : 1)
        .contentShape(Rectangle())
        .gesture(DragGesture(minimumDistance: 18).onEnded { g in
            let t = g.translation
            _ = game.press(abs(t.width) > abs(t.height) ? (t.width > 0 ? .right : .left) : (t.height > 0 ? .down : .up))
        })
        .accessibilityElement(children: .combine)
    }
}

private struct MemoryBoard: View {
    let game: GameCenter
    let color: Color
    private static let faces = ["moon.stars.fill", "heart.fill", "leaf.fill", "bolt.fill", "fish.fill", "car.fill", "crown.fill", "football.fill", "umbrella.fill"]
    private static let tints: [UInt32] = [0x7B6CFF, 0xFF5C7A, 0x5FD08A, 0xFFD466, 0x3E8BFF, 0xFF6B4A, 0xF2A33A, 0x4FC3D9, 0xB56CFF]
    var body: some View {
        Grid(horizontalSpacing: 7, verticalSpacing: 7) {
            ForEach(0..<3) { r in
                GridRow {
                    ForEach(0..<6) { c in
                        let i = r * 6 + c, card = game.memory.cards[i], up = game.memory.isUp(i), tint = Color(hex: Self.tints[card.face])
                        Button { game.flip(i) } label: {
                            RoundedRectangle(cornerRadius: 13, style: .continuous)
                                .fill(up ? tint.opacity(card.isMatched ? 0.25 : 0.9) : Color.raised)
                                .overlay {
                                    if up { Image(systemName: Self.faces[card.face]).font(.system(size: 25)).foregroundStyle(card.isMatched ? tint : .black) }
                                    else { Circle().fill(color.opacity(0.5)).frame(width: 9, height: 9) }
                                }
                                .contentShape(Rectangle())
                        }
                        .buttonStyle(.plain)
                        .animation(.easeOut(duration: 0.15), value: up)
                        .accessibilityLabel(up ? "مكشوف، شكل \(card.face + 1)" : "كارت \(i + 1)")
                    }
                }
            }
        }
    }
}

private struct XOBoard: View {
    let game: GameCenter
    let color: Color
    var body: some View {
        let line = game.xo.winningLine ?? []
        Grid(horizontalSpacing: 7, verticalSpacing: 7) {
            ForEach(0..<3) { r in
                GridRow {
                    ForEach(0..<3) { c in
                        let i = r * 3 + c, m = game.xo.cells[i]
                        Button { game.playXO(i) } label: {
                            RoundedRectangle(cornerRadius: 14, style: .continuous).fill(line.contains(i) ? Color.good.opacity(0.35) : .card)
                                .overlay {
                                    if let m { Image(systemName: m == .x ? "xmark" : "circle").font(.system(size: 32, weight: .bold)).foregroundStyle(m == .x ? color : .task) }
                                }
                                .contentShape(Rectangle())
                        }
                        .buttonStyle(.plain)
                        .accessibilityLabel("خانة \(i + 1)").accessibilityValue(m == .x ? "X" : m == .o ? "O" : "فاضية")
                    }
                }
            }
        }
        .aspectRatio(1, contentMode: .fit)
    }
}
