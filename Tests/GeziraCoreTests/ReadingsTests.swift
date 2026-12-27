import Foundation
import Testing
@testable import GeziraCore

struct ReadingsTests {
    let r = Readings.all
    let day = PrayerSchedule(now: Date(timeIntervalSince1970: 1_766_480_000), city: City.find("cairo")).today

    private func letters(_ s: String) -> String { String(String.UnicodeScalarView(s.unicodeScalars.filter { (0x621...0x64A).contains($0.value) || $0.value == 0x671 })) }

    @Test func everyTextIsThere() {
        #expect(Verse.suras.count == 114)
        #expect(r.verses.count > 40 && r.daily.count > 50)
        #expect(r.verses.allSatisfy { !$0.text.isEmpty && !$0.meaning.isEmpty })
        #expect(r.daily.allSatisfy { r.hadith($0) != nil })
        #expect(r.hadiths.allSatisfy { $0.grade.hasPrefix("صحيح") || $0.grade.hasPrefix("حسن") })
        #expect(r.verses.first { $0.sura == 94 && $0.aya == 5 }?.reference == "سورة الشرح، آية 5")
    }

    /// A dhikr is quoted from its hadith, never written by hand.
    @Test func adhkarAreExactQuotations() {
        for set in DhikrSet.allCases {
            #expect(r[set].count > 7)
            for d in r[set] where !d.isQuran {
                // Only the first of the evening is taken from the explanation, which has it in full.
                let isFromExplanation = set == .evening && d.hadith == 5490
                #expect(r.hadiths.contains { (isFromExplanation ? $0.explanation : $0.text).contains(d.text) }, "\(d.text)")
                #expect(r.hadith(d.hadith) != nil)
            }
        }
        for set in [DhikrSet.morning, .evening] { #expect(letters(r[set].first { $0.hadith == 5490 }!.text).hasPrefix(letters("اللهم بك"))) }
        let sayyid = r[.morning].first { $0.hadith == 5503 }!
        #expect(letters(sayyid.text).hasSuffix(letters("يغفر الذنوب إلا أنت")) && letters(sayyid.text).contains(letters("وأبوء لك بذنبي")))
    }

    @Test func theDayChangesTheReading() {
        let d = Date(timeIntervalSince1970: 1_798_000_000)
        #expect(r.verse(on: d) == r.verse(on: DayKey.calendar.startOfDay(for: d)))
        #expect(r.verse(on: d) != r.verse(on: d.addingTimeInterval(86400)))
        #expect(r.hadith(on: d) != r.hadith(on: d.addingTimeInterval(86400)))
    }

    @Test func adhkarComeInTheirTime() {
        func due(_ p: Prayer, _ minutes: Double, done: Set<DhikrSet> = []) -> DhikrSet? { DhikrSet.due(at: day[p].addingTimeInterval(minutes * 60), day) { done.contains($0) } }
        #expect(due(.fajr, -30) == nil)
        #expect(due(.fajr, 5) == .morning)
        #expect(due(.fajr, 15) == .prayer)
        #expect(due(.fajr, 15, done: [.prayer]) == .morning)
        #expect(due(.sunrise, 60) == .morning)
        #expect(due(.dhuhr, 60) == nil)
        #expect(due(.asr, 60) == .evening)
        #expect(due(.asr, 60, done: [.evening]) == nil)
        #expect(due(.isha, 120) == nil)
        #expect(DhikrSet.prayer.key(at: day[.asr].addingTimeInterval(60), day) != DhikrSet.prayer.key(at: day[.maghrib].addingTimeInterval(60), day))
    }

    @Test func countingStopsAtItsNumberAndStartsOverTheNextDay() {
        var rec = Records()
        let set = r[.evening]
        for (i, d) in set.enumerated() {
            #expect(rec.nextDhikr("evening", set, "2026-12-27") == i)
            for _ in 0..<d.times + 2 { rec.sayDhikr("evening", i, set, "2026-12-27") }
            #expect(rec.dhikrCount("evening", i, "2026-12-27") == d.times)
        }
        #expect(rec.nextDhikr("evening", set, "2026-12-27") == nil)
        #expect(rec.nextDhikr("evening", set, "2026-12-28") == 0)
        rec.sayDhikr("morning", 0, r[.morning], "2026-12-28")
        #expect(rec.dhikrCounts.keys.sorted() == ["morning"])
    }
}
