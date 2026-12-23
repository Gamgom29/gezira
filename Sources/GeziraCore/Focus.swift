import Foundation

public struct FocusConfig: Codable, Equatable, Sendable {
    public var work = 25
    public var shortBreak = 5
    public var longBreak = 15
    public var beforeLong = 4
    public var total = 4
    public var dailyGoal = 120
    public init() {}
}

public struct Pomodoro: Equatable, Sendable {
    public enum Phase: Equatable, Sendable { case work, shortBreak, longBreak }
    public enum Event: Equatable, Sendable { case workFinished(minutes: Int), breakFinished, allFinished(minutes: Int) }

    public private(set) var phase: Phase = .work
    public private(set) var completed = 0
    public private(set) var countdown: Countdown

    public init(config: FocusConfig = .init()) { countdown = Countdown(duration: Double(config.work * 60)) }

    public mutating func setWork(minutes: Int) { if phase == .work { countdown.setDuration(Double(minutes * 60)) } }
    public mutating func toggle(at now: Date) { countdown.toggle(at: now) }
    public mutating func reset(_ c: FocusConfig) { self = Pomodoro(config: c) }

    /// Moves on without recording the current phase. Keeps running if it was running.
    public mutating func skip(_ c: FocusConfig, at now: Date) {
        let running = countdown.isRunning
        countdown.stop()
        if phase == .work { completed += 1 }
        begin(nextPhase(c), c)
        if running { countdown.toggle(at: now) }
    }

    /// Call on every tick. Starts the next phase by itself until all sessions are done.
    public mutating func tick(_ c: FocusConfig, at now: Date) -> Event? {
        let minutes = Int(countdown.duration / 60)
        guard countdown.finishIfDue(at: now) else { return nil }
        guard phase == .work else {
            begin(.work, c)
            countdown.toggle(at: now)
            return .breakFinished
        }
        completed += 1
        if completed >= c.total {
            reset(c)
            return .allFinished(minutes: minutes)
        }
        begin(nextPhase(c), c)
        countdown.toggle(at: now)
        return .workFinished(minutes: minutes)
    }

    private func nextPhase(_ c: FocusConfig) -> Phase {
        phase != .work ? .work : completed % max(1, c.beforeLong) == 0 ? .longBreak : .shortBreak
    }

    private mutating func begin(_ p: Phase, _ c: FocusConfig) {
        phase = p
        let m = switch p { case .work: c.work; case .shortBreak: c.shortBreak; case .longBreak: c.longBreak }
        countdown = Countdown(duration: Double(m * 60))
    }
}

public struct Stopwatch: Equatable, Sendable {
    private var accumulated: TimeInterval = 0
    private var startedAt: Date?
    public init() {}
    public var isRunning: Bool { startedAt != nil }
    public var isActive: Bool { isRunning || accumulated > 0 }
    public func elapsed(at now: Date) -> TimeInterval { accumulated + (startedAt.map { max(0, now.timeIntervalSince($0)) } ?? 0) }
    public mutating func toggle(at now: Date) {
        if isRunning { accumulated = elapsed(at: now); startedAt = nil } else { startedAt = now }
    }
    public mutating func reset() { self = Stopwatch() }
}
