// Draws the app icon: a sunset sky with the notch and the sun's path. Usage: swift make-icon.swift out.iconset
import AppKit
let out = CommandLine.arguments[1]
try! FileManager.default.createDirectory(atPath: out, withIntermediateDirectories: true)
func draw(_ px: Int) -> Data {
    let rep = NSBitmapImageRep(bitmapDataPlanes: nil, pixelsWide: px, pixelsHigh: px, bitsPerSample: 8, samplesPerPixel: 4,
                               hasAlpha: true, isPlanar: false, colorSpaceName: .deviceRGB, bytesPerRow: 0, bitsPerPixel: 0)!
    NSGraphicsContext.current = NSGraphicsContext(bitmapImageRep: rep)
    NSGraphicsContext.current!.cgContext.scaleBy(x: CGFloat(px) / 1024, y: CGFloat(px) / 1024)
    func c(_ h: Int) -> NSColor { NSColor(red: CGFloat(h >> 16 & 255) / 255, green: CGFloat(h >> 8 & 255) / 255, blue: CGFloat(h & 255) / 255, alpha: 1) }
    let tile = NSBezierPath(roundedRect: NSRect(x: 100, y: 100, width: 824, height: 824), xRadius: 186, yRadius: 186)
    tile.addClip()
    NSGradient(colors: [c(0xFFB04D), c(0xFF8466), c(0x5A4FB0), c(0x2B2A66)], atLocations: [0, 0.3, 0.75, 1], colorSpace: .sRGB)!
        .draw(in: NSRect(x: 100, y: 100, width: 824, height: 824), angle: 90)
    NSColor.black.setFill()
    NSBezierPath(roundedRect: NSRect(x: 292, y: 720, width: 440, height: 300), xRadius: 76, yRadius: 76).fill()
    let arc = NSBezierPath()
    arc.move(to: NSPoint(x: 220, y: 300))
    arc.curve(to: NSPoint(x: 804, y: 300), controlPoint1: NSPoint(x: 390, y: 640), controlPoint2: NSPoint(x: 634, y: 640))
    arc.lineWidth = 30; arc.lineCapStyle = .round
    NSColor.white.withAlphaComponent(0.45).setStroke(); arc.stroke()
    NSColor.white.setFill()
    NSBezierPath(ovalIn: NSRect(x: 436, y: 479, width: 152, height: 152)).fill()
    return rep.representation(using: .png, properties: [:])!
}
for s in [16, 32, 128, 256, 512] {
    try! draw(s).write(to: URL(fileURLWithPath: "\(out)/icon_\(s)x\(s).png"))
    try! draw(s * 2).write(to: URL(fileURLWithPath: "\(out)/icon_\(s)x\(s)@2x.png"))
}
