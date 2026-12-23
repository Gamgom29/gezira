// swift-tools-version: 6.0
import PackageDescription

let package = Package(
    name: "Gezira",
    platforms: [.macOS(.v14)],
    targets: [
        .target(name: "GeziraCore"),
        .executableTarget(name: "Gezira", dependencies: ["GeziraCore"]),
        .testTarget(name: "GeziraCoreTests", dependencies: ["GeziraCore"]),
    ],
    swiftLanguageModes: [.v5]
)
