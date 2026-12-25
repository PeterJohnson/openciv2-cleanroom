// Foreground Riverbend probe. Use only the window owned by the measured child.
import AppKit
import CoreGraphics

let args = CommandLine.arguments
guard args.count == 4, let pid = pid_t(args[1]),
      let app = NSRunningApplication(processIdentifier: pid),
      let windows = CGWindowListCopyWindowInfo([.optionOnScreenOnly, .excludeDesktopElements],
                                              kCGNullWindowID) as? [[String: Any]],
      let bounds = windows.first(where: {
          ($0[kCGWindowOwnerPID as String] as? Int) == Int(pid) &&
          ($0[kCGWindowLayer as String] as? Int) == 0
      })?[kCGWindowBounds as String] as? [String: CGFloat],
      let left = bounds["X"], let top = bounds["Y"],
      let width = bounds["Width"], let height = bounds["Height"], width > 500 else {
    exit(1)
}

if !app.isActive {
    app.activate(options: [.activateAllWindows])
    usleep(450000)
}
guard app.isActive, let x = Double(args[2]), let y = Double(args[3]) else { exit(2) }
// Negative y is a distance from the bottom of the client area.
let point = CGPoint(x: left + x, y: top + (y < 0 ? height + y : y))
guard CGRect(x: left, y: top, width: width, height: height).contains(point) else { exit(3) }
for type: CGEventType in [.mouseMoved, .leftMouseDown, .leftMouseUp] {
    guard let event = CGEvent(mouseEventSource: nil, mouseType: type,
                              mouseCursorPosition: point, mouseButton: .left) else { exit(4) }
    event.post(tap: .cghidEventTap)
    usleep(60000)
}
