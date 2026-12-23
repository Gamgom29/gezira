import Foundation

public enum Direction: Sendable { case up, down, left, right
    public var opposite: Direction { switch self { case .up: .down; case .down: .up; case .left: .right; case .right: .left } }
}

/// The weeks of one month, Saturday first. nil pads days that belong to other months.
public enum MonthGrid {
    public static func weeks(containing date: Date) -> [[String?]] {
        let c = DayKey.calendar
        let first = c.date(from: c.dateComponents([.year, .month], from: date))!
        let count = c.range(of: .day, in: .month, for: first)!.count
        let lead = c.component(.weekday, from: first) % 7 // Saturday is 7
        var cells: [String?] = Array(repeating: nil, count: lead)
        cells += (0..<count).map { DayKey.of(c.date(byAdding: .day, value: $0, to: first)!) }
        while cells.count % 7 != 0 { cells.append(nil) }
        return stride(from: 0, to: cells.count, by: 7).map { Array(cells[$0..<$0 + 7]) }
    }
}

public struct TicTacToe: Equatable, Sendable {
    public enum Mark: Sendable { case x, o; public var other: Mark { self == .x ? .o : .x } }
    public private(set) var cells: [Mark?] = Array(repeating: nil, count: 9)
    public init() {}

    static let lines = [[0, 1, 2], [3, 4, 5], [6, 7, 8], [0, 3, 6], [1, 4, 7], [2, 5, 8], [0, 4, 8], [2, 4, 6]]
    public var winningLine: [Int]? { Self.lines.first { l in cells[l[0]] != nil && cells[l[0]] == cells[l[1]] && cells[l[1]] == cells[l[2]] } }
    public var winner: Mark? { winningLine.flatMap { cells[$0[0]] } }
    public var free: [Int] { cells.indices.filter { cells[$0] == nil } }
    public var isOver: Bool { winner != nil || free.isEmpty }

    @discardableResult public mutating func play(_ i: Int, _ m: Mark) -> Bool {
        guard !isOver, cells.indices.contains(i), cells[i] == nil else { return false }
        cells[i] = m
        return true
    }

    /// Perfect play: `m` never loses from an even position.
    public func bestMove(for m: Mark) -> Int? {
        isOver ? nil : free.max { score(after: $0, m) < score(after: $1, m) }
    }
    private func score(after i: Int, _ m: Mark) -> Int {
        var b = self
        b.cells[i] = m
        if b.winner == m { return b.free.count + 1 }
        if b.free.isEmpty { return 0 }
        return -(b.free.map { b.score(after: $0, m.other) }.max()!)
    }
}

public struct Game2048: Equatable, Sendable {
    /// Row by row, 0 for empty.
    public private(set) var cells: [Int]
    public private(set) var score = 0

    public init(cells: [Int]) { self.cells = cells }
    public init() { cells = Array(repeating: 0, count: 16); addTile(); addTile() }

    static func slide(_ line: [Int]) -> (line: [Int], gained: Int) {
        var out: [Int] = [], gained = 0, canMerge = false
        for v in line where v != 0 {
            if canMerge, out.last == v { out[out.count - 1] = v * 2; gained += v * 2; canMerge = false }
            else { out.append(v); canMerge = true }
        }
        return (out + Array(repeating: 0, count: line.count - out.count), gained)
    }

    private static func indices(_ d: Direction, _ n: Int) -> [Int] {
        switch d {
        case .left: (0..<4).map { n * 4 + $0 }
        case .right: (0..<4).map { n * 4 + 3 - $0 }
        case .up: (0..<4).map { $0 * 4 + n }
        case .down: (0..<4).map { (3 - $0) * 4 + n }
        }
    }

    private func moved(_ d: Direction) -> Game2048 {
        var g = self
        for n in 0..<4 {
            let ix = Self.indices(d, n), r = Self.slide(ix.map { cells[$0] })
            for (i, v) in zip(ix, r.line) { g.cells[i] = v }
            g.score += r.gained
        }
        return g
    }

    @discardableResult public mutating func move(_ d: Direction) -> Bool {
        let next = moved(d)
        guard next.cells != cells else { return false }
        self = next
        addTile()
        return true
    }

    public var isOver: Bool { [Direction.up, .down, .left, .right].allSatisfy { moved($0).cells == cells } }

    private mutating func addTile() {
        guard let i = cells.indices.filter({ cells[$0] == 0 }).randomElement() else { return }
        cells[i] = Int.random(in: 0..<10) == 0 ? 4 : 2
    }
}

public struct Snake: Equatable, Sendable {
    public struct Point: Hashable, Sendable { public var x, y: Int; public init(_ x: Int, _ y: Int) { self.x = x; self.y = y } }
    public let width, height: Int
    /// Head first.
    public private(set) var body: [Point]
    public internal(set) var food: Point
    public private(set) var isOver = false
    private var heading = Direction.right
    private var turns: [Direction] = []
    public var score: Int { body.count - 3 }

    public init(width: Int, height: Int) {
        self.width = width; self.height = height
        body = (0..<3).map { Point(width / 3 - $0, height / 2) }
        food = Point(width * 2 / 3, height / 2)
    }

    /// Remembers two quick turns, so a fast U-turn works and never bites the neck.
    public mutating func turn(_ d: Direction) {
        let last = turns.last ?? heading
        guard turns.count < 2, d != last, d != last.opposite else { return }
        turns.append(d)
    }

    /// Edges wrap around; only the snake itself ends the game.
    public mutating func step() {
        guard !isOver else { return }
        if !turns.isEmpty { heading = turns.removeFirst() }
        var h = body[0]
        switch heading { case .up: h.y -= 1; case .down: h.y += 1; case .left: h.x -= 1; case .right: h.x += 1 }
        h.x = (h.x + width) % width; h.y = (h.y + height) % height
        let eats = h == food
        if !eats { body.removeLast() }
        if body.contains(h) { isOver = true; return }
        body.insert(h, at: 0)
        if eats {
            let taken = Set(body)
            let free = (0..<width * height).map { Point($0 % width, $0 / width) }.filter { !taken.contains($0) }
            if let f = free.randomElement() { food = f } else { isOver = true }
        }
    }
}

public struct MemoryGame: Equatable, Sendable {
    public struct Card: Equatable, Sendable { public let face: Int; public var isMatched = false }
    public private(set) var cards: [Card]
    /// Indices face up and not matched yet.
    public private(set) var open: [Int] = []
    public private(set) var tries = 0

    public init(pairs: Int) { self.init(faces: (Array(0..<pairs) + Array(0..<pairs)).shuffled()) }
    init(faces: [Int]) { cards = faces.map { Card(face: $0) } }

    public var isOver: Bool { cards.allSatisfy(\.isMatched) }
    public func isUp(_ i: Int) -> Bool { cards[i].isMatched || open.contains(i) }

    /// Turning a third card first turns the wrong pair back down.
    public mutating func flip(_ i: Int) {
        guard !cards[i].isMatched else { return }
        if open.count == 2 { open = [] }
        guard !open.contains(i) else { return }
        open.append(i)
        guard open.count == 2 else { return }
        tries += 1
        if cards[open[0]].face == cards[open[1]].face {
            for o in open { cards[o].isMatched = true }
            open = []
        }
    }
    public mutating func hideWrongPair() { if open.count == 2 { open = [] } }
}
