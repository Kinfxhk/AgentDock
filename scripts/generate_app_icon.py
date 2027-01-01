#!/usr/bin/env python3
"""Generate a clean, native macOS squircle AppIcon.appiconset for AgentDock."""
import json
import os
import subprocess
import tempfile

BASE = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
ASSETS = os.path.join(BASE, "Assets.xcassets")
ICONSET = os.path.join(ASSETS, "AppIcon.appiconset")
os.makedirs(ICONSET, exist_ok=True)

with open(os.path.join(ASSETS, "Contents.json"), "w") as f:
    json.dump({"info": {"author": "xcode", "version": 1}}, f, indent=2)

# Clean obsidian + Liquid Glass left-rail glyph icon rendered via Swift/CoreGraphics
SWIFT_SCRIPT = r'''
import AppKit
import CoreGraphics

let outPath = CommandLine.arguments[1]
let size: CGFloat = 1024
let rep = NSBitmapImageRep(
    bitmapDataPlanes: nil,
    pixelsWide: Int(size),
    pixelsHigh: Int(size),
    bitsPerSample: 8,
    samplesPerPixel: 4,
    hasAlpha: true,
    isPlanar: false,
    colorSpaceName: .deviceRGB,
    bytesPerRow: 0,
    bitsPerPixel: 0
)!

NSGraphicsContext.saveGraphicsState()
let ctx = NSGraphicsContext(bitmapImageRep: rep)!
NSGraphicsContext.current = ctx
let cg = ctx.cgContext

// macOS icon optical inset (824x824 centered in 1024x1024)
let inset: CGFloat = 100
let cardRect = CGRect(x: inset, y: inset, width: size - inset * 2, height: size - inset * 2)
let cardRadius: CGFloat = 186

func roundedPath(_ rect: CGRect, radius: CGFloat) -> CGPath {
    NSBezierPath(roundedRect: rect, xRadius: radius, yRadius: radius).cgPath
}

// Soft outer drop shadow
cg.saveGState()
cg.setShadow(offset: CGSize(width: 0, height: -18), blur: 42, color: NSColor(white: 0, alpha: 0.45).cgColor)
cg.addPath(roundedPath(cardRect, radius: cardRadius))
cg.setFillColor(NSColor(red: 0.055, green: 0.072, blue: 0.098, alpha: 1).cgColor)
cg.fillPath()
cg.restoreGState()

// Clip to outer squircle
cg.saveGState()
cg.addPath(roundedPath(cardRect, radius: cardRadius))
cg.clip()

// Deep obsidian-slate gradient background
let cs = CGColorSpaceCreateDeviceRGB()
let bgGrad = CGGradient(
    colorsSpace: cs,
    colors: [
        NSColor(red: 0.125, green: 0.165, blue: 0.225, alpha: 1).cgColor,
        NSColor(red: 0.062, green: 0.078, blue: 0.106, alpha: 1).cgColor,
        NSColor(red: 0.035, green: 0.044, blue: 0.060, alpha: 1).cgColor,
    ] as CFArray,
    locations: [0.0, 0.55, 1.0]
)!
cg.drawLinearGradient(bgGrad, start: CGPoint(x: 150, y: 924), end: CGPoint(x: 880, y: 100), options: [])

// Subtle warm-gold top-left ambient glow
let glowGrad = CGGradient(
    colorsSpace: cs,
    colors: [
        NSColor(red: 0.965, green: 0.725, blue: 0.231, alpha: 0.24).cgColor,
        NSColor(red: 0.965, green: 0.725, blue: 0.231, alpha: 0.0).cgColor,
    ] as CFArray,
    locations: [0.0, 1.0]
)!
cg.drawRadialGradient(glowGrad, startCenter: CGPoint(x: 310, y: 760), startRadius: 10, endCenter: CGPoint(x: 310, y: 760), endRadius: 430, options: [])

// Left Dock Pill inside the icon (representing the permanent Left AI Rail!)
let railRect = CGRect(x: 214, y: 204, width: 196, height: 616)
let railPath = roundedPath(railRect, radius: 66)
cg.saveGState()
cg.setShadow(offset: CGSize(width: 0, height: -10), blur: 28, color: NSColor(white: 0, alpha: 0.55).cgColor)
cg.addPath(railPath)
cg.setFillColor(NSColor(red: 0.11, green: 0.145, blue: 0.195, alpha: 0.95).cgColor)
cg.fillPath()
cg.restoreGState()

// Rail rim highlight
cg.addPath(railPath)
cg.setStrokeColor(NSColor(white: 1.0, alpha: 0.24).cgColor)
cg.setLineWidth(4)
cg.strokePath()

// Three tactile slots inside left rail
let slotX: CGFloat = 250
let slotW: CGFloat = 124
let slotH: CGFloat = 124
let slotYs: [CGFloat] = [644, 450, 256]

// Slot 1: Warm Gold Active Agent Node
let s1 = CGRect(x: slotX, y: slotYs[0], width: slotW, height: slotH)
cg.addPath(roundedPath(s1, radius: 34))
cg.setFillColor(NSColor(red: 0.965, green: 0.725, blue: 0.231, alpha: 1.0).cgColor)
cg.fillPath()

// Active focus bar beside slot 1
let bar = CGRect(x: 226, y: slotYs[0] + 34, width: 12, height: 56)
cg.addPath(roundedPath(bar, radius: 6))
cg.setFillColor(NSColor(red: 0.965, green: 0.725, blue: 0.231, alpha: 1.0).cgColor)
cg.fillPath()

// Slot 2: Frosted Glass Slot + Amber Diamond Attention Marker
let s2 = CGRect(x: slotX, y: slotYs[1], width: slotW, height: slotH)
cg.addPath(roundedPath(s2, radius: 34))
cg.setFillColor(NSColor(white: 1.0, alpha: 0.16).cgColor)
cg.fillPath()
cg.addPath(roundedPath(s2, radius: 34))
cg.setStrokeColor(NSColor(white: 1.0, alpha: 0.26).cgColor)
cg.setLineWidth(3)
cg.strokePath()

// Amber diamond on upper-right of Slot 2
cg.saveGState()
cg.translateBy(x: slotX + slotW - 8, y: slotYs[1] + slotH - 8)
cg.rotate(by: .pi / 4)
let dia = CGRect(x: -18, y: -18, width: 36, height: 36)
cg.addPath(roundedPath(dia, radius: 8))
cg.setFillColor(NSColor(red: 0.949, green: 0.635, blue: 0.290, alpha: 1.0).cgColor)
cg.fillPath()
cg.restoreGState()

// Slot 3: Frosted Glass Slot
let s3 = CGRect(x: slotX, y: slotYs[2], width: slotW, height: slotH)
cg.addPath(roundedPath(s3, radius: 34))
cg.setFillColor(NSColor(white: 1.0, alpha: 0.10).cgColor)
cg.fillPath()
cg.addPath(roundedPath(s3, radius: 34))
cg.setStrokeColor(NSColor(white: 1.0, alpha: 0.18).cgColor)
cg.setLineWidth(3)
cg.strokePath()

// Right side: Floating Glass Drawer Card (representing Expansion Effect!)
let drawerRect = CGRect(x: 458, y: 318, width: 356, height: 420)
let drawerPath = roundedPath(drawerRect, radius: 56)
cg.saveGState()
cg.setShadow(offset: CGSize(width: 0, height: -12), blur: 32, color: NSColor(white: 0, alpha: 0.48).cgColor)
cg.addPath(drawerPath)
cg.setFillColor(NSColor(white: 1.0, alpha: 0.11).cgColor)
cg.fillPath()
cg.restoreGState()
cg.addPath(drawerPath)
cg.setStrokeColor(NSColor(white: 1.0, alpha: 0.25).cgColor)
cg.setLineWidth(4)
cg.strokePath()

// Clean abstract content lines inside floating drawer
let lineColor1 = NSColor(white: 0.96, alpha: 0.88).cgColor
let lineColor2 = NSColor(white: 0.78, alpha: 0.36).cgColor
let okColor = NSColor(red: 0.212, green: 0.847, blue: 0.588, alpha: 1.0).cgColor

cg.addPath(roundedPath(CGRect(x: 506, y: 632, width: 170, height: 26), radius: 13))
cg.setFillColor(lineColor1)
cg.fillPath()

cg.addPath(roundedPath(CGRect(x: 506, y: 554, width: 258, height: 20), radius: 10))
cg.setFillColor(lineColor2)
cg.fillPath()

cg.addPath(roundedPath(CGRect(x: 506, y: 504, width: 210, height: 20), radius: 10))
cg.setFillColor(lineColor2)
cg.fillPath()

// Verified green pill inside drawer
cg.addPath(roundedPath(CGRect(x: 506, y: 388, width: 138, height: 42), radius: 21))
cg.setFillColor(okColor)
cg.fillPath()

// Specular outer glass rim
cg.addPath(roundedPath(cardRect.insetBy(dx: 3, dy: 3), radius: cardRadius - 3))
cg.setStrokeColor(NSColor(white: 1.0, alpha: 0.22).cgColor)
cg.setLineWidth(6)
cg.strokePath()

cg.restoreGState()
NSGraphicsContext.restoreGraphicsState()

let png = rep.representation(using: .png, properties: [:])!
try png.write(to: URL(fileURLWithPath: outPath))
'''

with tempfile.NamedTemporaryFile("w", suffix=".swift", delete=False) as tf:
    tf.write(SWIFT_SCRIPT)
    swift_path = tf.name

master_png = os.path.join(ICONSET, "icon_1024.png")
try:
    subprocess.run(["swift", swift_path, master_png], check=True)
finally:
    os.unlink(swift_path)

sizes = [
    ("16x16", 16, "1x"), ("16x16", 32, "2x"),
    ("32x32", 32, "1x"), ("32x32", 64, "2x"),
    ("128x128", 128, "1x"), ("128x128", 256, "2x"),
    ("256x256", 256, "1x"), ("256x256", 512, "2x"),
    ("512x512", 512, "1x"), ("512x512", 1024, "2x"),
]
images = []
for label, px, scale in sizes:
    fname = f"icon_{label}_{scale}.png"
    out = os.path.join(ICONSET, fname)
    subprocess.run(["sips", "-z", str(px), str(px), master_png, "--out", out], check=True, stdout=subprocess.DEVNULL)
    images.append({
        "filename": fname,
        "idiom": "mac",
        "scale": scale,
        "size": label,
    })
os.unlink(master_png)

with open(os.path.join(ICONSET, "Contents.json"), "w") as f:
    json.dump({"images": images, "info": {"author": "xcode", "version": 1}}, f, indent=2)

print("Generated AppIcon.appiconset successfully.")
