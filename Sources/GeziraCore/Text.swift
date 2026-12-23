import Foundation

public enum LinkCleaner {
    private static let exact: Set<String> = ["fbclid", "gclid", "gbraid", "wbraid", "dclid", "msclkid", "ttclid", "twclid", "yclid",
        "igshid", "igsh", "mc_cid", "mc_eid", "_hsenc", "_hsmi", "mkt_tok", "vero_id", "oly_anon_id", "oly_enc_id", "ref_src", "ref_url", "srsltid"]
    /// Names that are tracking only on these sites; elsewhere they can be real parameters.
    private static let perSite: [String: Set<String>] = [
        "youtube.com": ["si", "pp", "feature"], "youtu.be": ["si", "feature"], "open.spotify.com": ["si", "context"],
        "x.com": ["s", "t"], "twitter.com": ["s", "t"], "tiktok.com": ["_t", "_r", "is_from_webapp", "sender_device"],
        "facebook.com": ["mibextid", "__tn__", "__cft__[0]"],
    ]

    /// The cleaned link, or nil when the text is not a single web link or has nothing to remove.
    public static func clean(_ text: String) -> String? {
        let t = text.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !t.contains(where: \.isWhitespace), t.lowercased().hasPrefix("http"),
              var c = URLComponents(string: t), c.scheme == "https" || c.scheme == "http",
              let host = c.host?.lowercased(), let items = c.percentEncodedQueryItems, !items.isEmpty else { return nil }
        let site = perSite.first { host == $0.key || host.hasSuffix("." + $0.key) }?.value ?? []
        let kept = items.filter {
            let n = $0.name.lowercased()
            return !n.hasPrefix("utm_") && !exact.contains(n) && !site.contains(n)
        }
        guard kept.count < items.count else { return nil }
        c.percentEncodedQueryItems = kept.isEmpty ? nil : kept
        return c.string
    }
}

public struct LyricLine: Equatable, Sendable {
    public let time: TimeInterval
    public let text: String
}

public enum Lyrics {
    public static func parse(_ lrc: String) -> [LyricLine] {
        var out: [LyricLine] = []
        for line in lrc.split(whereSeparator: \.isNewline) {
            var rest = Substring(line), times: [TimeInterval] = []
            while rest.first == "[", let close = rest.firstIndex(of: "]") {
                let parts = rest[rest.index(after: rest.startIndex)..<close].split(separator: ":")
                if parts.count == 2, let m = Double(parts[0]), let s = Double(parts[1]) { times.append(m * 60 + s) }
                rest = rest[rest.index(after: close)...]
            }
            let text = rest.trimmingCharacters(in: .whitespaces)
            out += times.map { LyricLine(time: $0, text: text) }
        }
        return out.filter { !$0.text.isEmpty }.sorted { $0.time < $1.time }
    }

    public static func index(in lines: [LyricLine], at t: TimeInterval) -> Int? { lines.lastIndex { $0.time <= t } }
}

public enum ArabicText {
    private static let hours = ["اتناشر", "واحدة", "اتنين", "تلاتة", "أربعة", "خمسة", "ستة", "سبعة", "تمانية", "تسعة", "عشرة", "حداشر"]
    private static let past = ["", "وخمسة", "وعشرة", "وربع", "وتلت", "ونص إلا خمسة", "ونص", "ونص وخمسة", "إلا تلت", "إلا ربع", "إلا عشرة", "إلا خمسة"]

    /// The time as it is said in Egypt, to the nearest five minutes: "الساعة تسعة إلا ربع".
    public static func spokenTime(hour: Int, minute: Int) -> String {
        let total = (hour * 60 + minute + 2) / 5
        let step = total % 12
        let h = (total / 12 + (step >= 8 ? 1 : 0)) % 12
        return ("الساعة " + hours[h] + " " + past[step]).trimmingCharacters(in: .whitespaces)
    }

    public static func duration(minutes m: Int) -> String {
        if m < 60 { return "\(m)د" }
        return m % 60 == 0 ? "\(m / 60)س" : "\(m / 60)س \(m % 60)د"
    }

    public static func days(_ n: Int) -> String {
        switch n { case 1: "يوم"; case 2: "يومين"; case 3...10: "\(n) أيام"; default: "\(n) يوم" }
    }
}
