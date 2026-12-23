import Foundation

public struct YouTubeVideo: Identifiable, Equatable, Sendable {
    public let id: String
    public let title: String
    public let channel: String
    public let published: Date
    public init(id: String, title: String, channel: String, published: Date) {
        self.id = id; self.title = title; self.channel = channel; self.published = published
    }
    public var thumbnail: URL { URL(string: "https://i.ytimg.com/vi/\(id)/mqdefault.jpg")! }
    public var watch: URL { URL(string: "https://www.youtube.com/watch?v=\(id)")! }
}

public struct YouTubeChannel: Codable, Identifiable, Equatable, Sendable {
    public var id: String
    public var name: String
    public var topic: String
    public init(id: String, name: String, topic: String) { self.id = id; self.name = name; self.topic = topic }
    public var feed: URL { URL(string: "https://www.youtube.com/feeds/videos.xml?channel_id=\(id)")! }

    public static let defaults = [
        YouTubeChannel(id: "UCmMcOjsVehVlEOteyrhjI2Q", name: "Alafasy", topic: "قرآن"),
        YouTubeChannel(id: "UClhJaB9R-6zSaUs60K3FPCA", name: "عبد الباسط عبد الصمد", topic: "قرآن"),
        YouTubeChannel(id: "UCwjLh640nGXSGa9iHRS31ag", name: "إذاعة ثمانية", topic: "بودكاست"),
        YouTubeChannel(id: "UCEg4_mU2CqqtQxWwzL_uh-w", name: "AJ+ ساحة", topic: "معرفة"),
        YouTubeChannel(id: "UCEHvaZ336u7TIsUQ2c6SAeQ", name: "دروس أونلاين", topic: "تعلّم"),
    ]
}

public enum YouTube {
    /// Where typing in the search box should go: a YouTube link opens as is, anything else is a search.
    public static func destination(for input: String) -> URL? {
        let t = input.trimmingCharacters(in: .whitespacesAndNewlines)
        guard !t.isEmpty else { return nil }
        let candidate = t.lowercased().hasPrefix("http") ? t : "https://" + t
        if !t.contains(" "), let u = URL(string: candidate), isYouTube(u) {
            if u.host == "youtu.be" { return URL(string: "https://www.youtube.com/watch?v=" + u.lastPathComponent) }
            return u
        }
        var c = URLComponents(string: "https://www.youtube.com/results")!
        c.queryItems = [URLQueryItem(name: "search_query", value: t)]
        return c.url
    }

    public static func isYouTube(_ url: URL) -> Bool {
        guard url.scheme == "https" || url.scheme == "http", let h = url.host?.lowercased() else { return false }
        return h == "youtu.be" || h == "youtube.com" || h.hasSuffix(".youtube.com")
    }

    public static func channelID(inPage html: String) -> String? {
        guard let r = html.range(of: #"youtube\.com/channel/UC[\w-]{22}"#, options: .regularExpression) else { return nil }
        return String(html[r].suffix(24))
    }

    public static func parseFeed(_ data: Data) -> [YouTubeVideo] {
        let p = FeedParser()
        let x = XMLParser(data: data)
        x.delegate = p
        return x.parse() ? p.videos : []
    }

    private final class FeedParser: NSObject, XMLParserDelegate {
        var videos: [YouTubeVideo] = []
        private var inEntry = false, text = "", fields: [String: String] = [:]
        private let dates = ISO8601DateFormatter()

        func parser(_ parser: XMLParser, didStartElement name: String, namespaceURI: String?, qualifiedName: String?, attributes: [String: String]) {
            if name == "entry" { inEntry = true; fields = [:] }
            text = ""
        }
        func parser(_ parser: XMLParser, foundCharacters s: String) { text += s }
        func parser(_ parser: XMLParser, didEndElement name: String, namespaceURI: String?, qualifiedName: String?) {
            guard inEntry else { return }
            if ["yt:videoId", "title", "name", "published"].contains(name) { fields[name] = text.trimmingCharacters(in: .whitespacesAndNewlines) }
            if name == "entry" {
                inEntry = false
                if let id = fields["yt:videoId"], id.range(of: #"^[\w-]{11}$"#, options: .regularExpression) != nil, let title = fields["title"] {
                    videos.append(YouTubeVideo(id: id, title: title, channel: fields["name"] ?? "",
                                               published: fields["published"].flatMap(dates.date) ?? .distantPast))
                }
            }
        }
    }
}
