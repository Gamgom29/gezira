import Foundation
import Testing
@testable import GeziraCore

@Test func monthGridStartsOnSaturday() {
    // December 2026 starts on a Tuesday and has 31 days.
    let w = MonthGrid.weeks(containing: DayKey.date("2026-12-23")!)
    #expect(w.allSatisfy { $0.count == 7 })
    #expect(w[0] == [nil, nil, nil, "2026-12-01", "2026-12-02", "2026-12-03", "2026-12-04"])
    #expect(w.flatMap { $0 }.compactMap { $0 }.count == 31)
    #expect(MonthGrid.weeks(containing: DayKey.date("2027-01-10")!).count == 6) // starts on a Friday
}

@Test func ticTacToeComputerNeverLoses() {
    func explore(_ b: TicTacToe) {
        for i in b.free {
            var n = b
            n.play(i, .x)
            #expect(n.winner != .x)
            if let m = n.bestMove(for: .o) { n.play(m, .o); if !n.isOver { explore(n) } }
        }
    }
    explore(TicTacToe())
    var win = TicTacToe()
    for (i, m) in [(0, TicTacToe.Mark.o), (4, .x), (1, .o), (8, .x)] { win.play(i, m) }
    #expect(win.bestMove(for: .o) == 2)
}

@Test func slidingTiles() {
    #expect(Game2048.slide([2, 2, 2, 2]).line == [4, 4, 0, 0])
    #expect(Game2048.slide([4, 2, 2, 0]).line == [4, 4, 0, 0])
    #expect(Game2048.slide([0, 2, 0, 2]).gained == 4)
    var g = Game2048(cells: [2, 0, 0, 0, 2, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0])
    let slid = g.move(.down)
    #expect(slid)
    #expect(g.cells[12] == 4 && g.score == 4 && g.cells.filter { $0 != 0 }.count == 2)
    var stuck = Game2048(cells: [2, 4, 2, 4, 4, 2, 4, 2, 2, 4, 2, 4, 4, 2, 4, 2])
    let didMove = stuck.move(.left)
    #expect(stuck.isOver && !didMove)
}

@Test func snakeGrowsWrapsAndDies() {
    var s = Snake(width: 9, height: 5)
    s.food = .init(4, 2)
    s.step()
    #expect(s.score == 1 && s.body.count == 4)
    s.food = .init(0, 0)
    s.turn(.left)
    s.step()
    #expect(s.body[0] == .init(5, 2)) // it cannot reverse
    for _ in 0..<4 { s.step() }
    #expect(s.body[0] == .init(0, 2) && !s.isOver)
    for x in [1, 2] { s.food = .init(x, 2); s.step() }
    #expect(s.body.count == 6)
    s.turn(.down); s.step(); s.turn(.left); s.step(); s.turn(.up); s.step()
    #expect(s.isOver)
}

@Test func memoryPairs() {
    var m = MemoryGame(faces: [0, 1, 0, 1])
    m.flip(0); m.flip(0)
    #expect(m.open == [0])
    m.flip(1)
    #expect(m.tries == 1 && m.isUp(1))
    m.flip(2)
    #expect(m.open == [2])
    m.flip(0)
    #expect(m.cards[0].isMatched && m.open.isEmpty)
    m.flip(1); m.flip(3)
    #expect(m.isOver && m.tries == 3)
}
