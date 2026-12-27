// Draws the logo files and the app icon: the sun behind an island, which is the Mac's notch turned over.
// Usage, from the repository's root: swift Resources/make-brand.swift
import AppKit
import CoreText

let brand = URL(fileURLWithPath: "docs/brand"), iconset = URL(fileURLWithPath: "build/AppIcon.iconset")
for f in [brand, iconset] { try! FileManager.default.createDirectory(at: f, withIntermediateDirectories: true) }
for w in ["Bold", "Medium"] { CTFontManagerRegisterFontsForURL(URL(fileURLWithPath: "Resources/Fonts/IBMPlexSansArabic-\(w).ttf") as CFURL, .process, nil) }

/// Text as one SVG path, so that the files need no font. `x` is the middle, or the left end.
func text(_ s: String, _ font: String, _ size: CGFloat, x: CGFloat, y: CGFloat, fill: String, centred: Bool = true, opacity: Double = 1) -> (svg: String, width: CGFloat) {
    let line = CTLineCreateWithAttributedString(NSAttributedString(string: s, attributes: [.font: NSFont(name: font, size: size)!]))
    let width = CTLineGetTypographicBounds(line, nil, nil, nil), left = centred ? x - width / 2 : x
    var d = ""
    for run in CTLineGetGlyphRuns(line) as! [CTRun] {
        let n = CTRunGetGlyphCount(run), f = (CTRunGetAttributes(run) as NSDictionary)[kCTFontAttributeName] as! CTFont
        var glyphs = [CGGlyph](repeating: 0, count: n), places = [CGPoint](repeating: .zero, count: n)
        CTRunGetGlyphs(run, CFRange(), &glyphs); CTRunGetPositions(run, CFRange(), &places)
        for (g, p) in zip(glyphs, places) {
            CTFontCreatePathForGlyph(f, g, nil)?.applyWithBlock { e in
                func q(_ i: Int) -> String { String(format: "%.1f %.1f", left + p.x + e.pointee.points[i].x, y - p.y - e.pointee.points[i].y) }
                switch e.pointee.type {
                case .moveToPoint: d += "M" + q(0)
                case .addLineToPoint: d += "L" + q(0)
                case .addQuadCurveToPoint: d += "Q" + q(0) + " " + q(1)
                case .addCurveToPoint: d += "C" + q(0) + " " + q(1) + " " + q(2)
                case .closeSubpath: d += "Z"
                @unknown default: break
                }
            }
        }
    }
    return ("<path fill=\"\(fill)\" opacity=\"\(opacity)\" d=\"\(d)\"/>", width)
}

func svg(_ w: CGFloat, _ h: CGFloat, _ body: String, box: String? = nil) -> String {
    "<svg xmlns=\"http://www.w3.org/2000/svg\" width=\"\(Int(w))\" height=\"\(Int(h))\" viewBox=\"\(box ?? "0 0 \(Int(w)) \(Int(h))")\">\(body)</svg>\n"
}
let dusk = """
    <linearGradient id="sky" x1="0" y1="0" x2="0" y2="1"><stop offset="0" stop-color="#14153F"/><stop offset=".42" stop-color="#6A4390"/><stop offset=".7" stop-color="#F0786C"/><stop offset="1" stop-color="#FFB765"/></linearGradient>
    <radialGradient id="glow"><stop offset="0" stop-color="#FFE9B8" stop-opacity=".6"/><stop offset="1" stop-color="#FFE9B8" stop-opacity="0"/></radialGradient>
    """
let night = "#0B0D26", sun = "#FFF1D0", light = "#FFC069"

/// Fewer and thicker parts when it is only some pixels wide.
func icon(small: Bool) -> String {
    svg(1024, 1024, """
        <defs>\(dusk)<clipPath id="tile"><rect x="100" y="100" width="824" height="824" rx="186"/></clipPath></defs>
        <g clip-path="url(#tile)"><rect x="100" y="100" width="824" height="570" fill="url(#sky)"/><circle cx="512" cy="452" r="330" fill="url(#glow)"/>
        <circle cx="512" cy="452" r="\(small ? 186 : 164)" fill="\(sun)"/>
        <path d="M80 660H270C352 660 342 548 430 548H594C682 548 672 660 754 660H944V944H80Z" fill="\(night)"/>
        \(small ? "<rect x=\"352\" y=\"744\" width=\"320\" height=\"56\" rx=\"28\" fill=\"\(light)\"/>"
                : "<rect x=\"372\" y=\"738\" width=\"280\" height=\"32\" rx=\"16\" fill=\"\(light)\"/><rect x=\"430\" y=\"812\" width=\"164\" height=\"32\" rx=\"16\" fill=\"\(light)\" opacity=\".75\"/>")
        </g>
        """)
}

/// One colour. Its box is 700 by 460.
func mark(_ c: String) -> String {
    """
    <path d="M186 226a164 164 0 0 1 328 0Z" fill="\(c)"/>
    <path d="M30 392H134C216 392 204 284 292 284H408C496 284 484 392 566 392H670" fill="none" stroke="\(c)" stroke-width="54" stroke-linecap="round"/>
    <path d="M250 462H450" stroke="\(c)" stroke-width="46" stroke-linecap="round"/>
    """
}

func lockup(_ c: String) -> String {
    let ar = text("جزيرة", "IBMPlexSansArabic-Bold", 290, x: 0, y: 262, fill: c, centred: false)
    let en = text("Gezira", "IBMPlexSansArabic-Medm", 118, x: 0, y: 440, fill: c, centred: false, opacity: 0.75)
    let w = max(ar.width, en.width)
    // The words end beside the mark, which is on the right as Arabic starts there.
    return svg(w + 70 + 700, 500, "<g transform=\"translate(\(w - ar.width) 0)\">\(ar.svg)</g><g transform=\"translate(\(w - en.width) 0)\">\(en.svg)</g><g transform=\"translate(\(w + 70) 0)\">\(mark(c))</g>")
}

func cover(_ line: String) -> String {
    var seed: UInt64 = 11
    func next() -> CGFloat { seed = seed &* 6364136223846793005 &+ 1442695040888963407; return CGFloat(seed >> 33) / CGFloat(UInt32.max >> 1) }
    var stars = ""
    for _ in 0..<120 {
        let x = next() * 1280, y = 8 + next() * 250, r = 0.7 + next() * 0.9, a = 0.25 + next() * 0.6
        // Not behind the words.
        if abs(x - 640) > 400 || y < 40 { stars += String(format: "<circle cx=\"%.0f\" cy=\"%.0f\" r=\"%.1f\" fill=\"#fff\" opacity=\"%.2f\"/>", x, y, r, a) }
    }
    return svg(1280, 640, """
        <defs>\(dusk)<linearGradient id="day" x1="0" y1="0" x2="1" y2="0"><stop offset="0" stop-color="#A996FF"/><stop offset=".2" stop-color="#FF8466"/><stop offset=".5" stop-color="#FFD466"/><stop offset=".85" stop-color="#6CC8FF"/><stop offset="1" stop-color="#8FA8FF"/></linearGradient></defs>
        <rect width="1280" height="530" fill="url(#sky)"/>\(stars)<circle cx="640" cy="424" r="250" fill="url(#glow)"/><circle cx="640" cy="424" r="104" fill="\(sun)"/>
        <path d="M-10 528H470C532 528 526 462 588 462H692C754 462 748 528 810 528H1290V650H-10Z" fill="\(night)"/>
        <path d="M-10 528H470C532 528 526 462 588 462H692C754 462 748 528 810 528H1290" fill="none" stroke="url(#day)" stroke-width="4"/>
        <rect x="560" y="566" width="160" height="10" rx="5" fill="\(light)"/><rect x="594" y="592" width="92" height="10" rx="5" fill="\(light)" opacity=".7"/>
        \(text("جزيرة", "IBMPlexSansArabic-Bold", 128, x: 640, y: 172, fill: "#fff").svg)
        \(text(line, "IBMPlexSansArabic-Medm", 31, x: 640, y: 250, fill: "#fff", opacity: 0.94).svg)
        """)
}

func png(_ s: String, _ w: Int, _ h: Int, _ to: URL) {
    let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: w, pixelsHigh: h, bitsPerSample: 8, samplesPerPixel: 4, hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
    NSImage(data: Data(s.utf8))!.draw(in: NSRect(x: 0, y: 0, width: w, height: h))
    try! rep.representation(using: .png, properties: [:])!.write(to: to)
}
func save(_ s: String, _ name: String, _ w: Int, _ h: Int) {
    try! Data(s.utf8).write(to: brand.appendingPathComponent(name + ".svg"))
    png(s, w, h, brand.appendingPathComponent(name + ".png"))
}

save(icon(small: false), "icon", 1024, 1024)
for (name, c) in [("dark", "#0B0D26"), ("white", "#FFFFFF")] {
    save(svg(700, 500, mark(c)), "mark-\(name)", 1400, 1000)
    let l = lockup(c), w = Int(l.components(separatedBy: "width=\"")[1].prefix { $0 != "\"" })!
    save(l, "logo-\(name)", w, 500)
}
save(cover("Your whole day on the horizon, up in the Mac's notch"), "cover-en", 1280, 640)
save(cover("يومك كله على خط الأفق، فوق في نوتش الماك"), "cover-ar", 1280, 640)
for s in [16, 32, 128, 256, 512] {
    png(icon(small: s <= 32), s, s, iconset.appendingPathComponent("icon_\(s)x\(s).png"))
    png(icon(small: s <= 16), s * 2, s * 2, iconset.appendingPathComponent("icon_\(s)x\(s)@2x.png"))
}
let p = Process()
p.executableURL = URL(fileURLWithPath: "/usr/bin/iconutil")
p.arguments = ["-c", "icns", iconset.path, "-o", "Resources/AppIcon.icns"]
try! p.run(); p.waitUntilExit()
try! FileManager.default.removeItem(at: iconset)
