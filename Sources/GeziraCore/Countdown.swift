import Foundation

/// Countdown based on an end date, so it stays right through sleep and missed ticks.
public struct Countdown: Equatable, Sendable {
    public enum State: Equatable, Sendable {
        case idle
        case running(end: Date)
        case paused(remaining: TimeInterval)
    }
    public private(set) var state: State = .idle
    public private(set) var duration: TimeInterval

    public init(duration: TimeInterval = 25 * 60) { self.duration = duration }

    public var isActive: Bool { state != .idle }
    public var isRunning: Bool { if case .running = state { true } else { false } }

    public func remaining(at now: Date) -> TimeInterval {
        switch state {
        case .idle: duration
        case .running(let end): max(0, end.timeIntervalSince(now))
        case .paused(let r): r
        }
    }

    public func progress(at now: Date) -> Double {
        isActive && duration > 0 ? 1 - remaining(at: now) / duration : 0
    }

    public mutating func setDuration(_ seconds: TimeInterval) {
        guard !isActive else { return }
        duration = min(180 * 60, max(60, seconds))
    }

    /// Starts when idle, resumes when paused, pauses when running.
    public mutating func toggle(at now: Date) {
        switch state {
        case .idle: state = .running(end: now.addingTimeInterval(duration))
        case .running: state = .paused(remaining: remaining(at: now))
        case .paused(let r): state = .running(end: now.addingTimeInterval(r))
        }
    }

    public mutating func stop() { state = .idle }

    /// Returns true once, when the countdown reaches zero, and resets it.
    public mutating func finishIfDue(at now: Date) -> Bool {
        guard case .running(let end) = state, now >= end else { return false }
        state = .idle
        return true
    }

    public static func format(_ t: TimeInterval) -> String {
        let s = Int(t.rounded(.up))
        return s >= 3600 ? String(format: "%d:%02d:%02d", s / 3600, s / 60 % 60, s % 60)
                         : String(format: "%d:%02d", s / 60, s % 60)
    }
}
