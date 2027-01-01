import Darwin
import Foundation

/// Hardened, non-blocking Unix domain socket event listener for Tier-3 agent hooks
/// (e.g., Hermes `on_human_input_request` / `on_human_input_resolved`, Codex/Claude/CLI hooks).
///
/// Security & reliability guarantees:
/// - Lives in a private 0700 user cache directory (`~/Library/Caches/AgentDock/events.sock`), verified < 104 bytes.
/// - Refuses to unlink non-socket files via `lstat`, verifies same-UID peers via `getpeereid`.
/// - Non-blocking client reads with a short `poll()` deadline and newline-immediate parsing (never hangs on open peers).
/// - Generation-tracked `DispatchSource` cancel handler prevents restart double-close / FD-steal races.
public final class AgentEventServer: @unchecked Sendable {
    public struct IncomingEvent: Codable, Sendable {
        public var id: String?
        public var source: String?
        public var appBundleID: String?
        public var appName: String?
        public var title: String?
        public var subtitle: String?
        public var environment: String?
        public var event: String          // "waiting_input" | "resolved" | "completed" | "error" | "running" | "clear"
        public var routeURL: String?
        public var outputFilePath: String?
        public var watched: Bool?
    }

    public let socketPath: String
    public var onEvent: (@Sendable (IncomingEvent) -> Void)?
    public var onListenStateChange: (@Sendable (Bool) -> Void)?

    private var listenFD: Int32 = -1
    private var acceptSource: DispatchSourceRead?
    private var generation: UInt64 = 0
    private let queue = DispatchQueue(label: "io.github.agentdock.eventsocket", qos: .utility)

    public init() {
        let defaultDir = URL(fileURLWithPath: NSHomeDirectory())
            .appendingPathComponent("Library/Caches/AgentDock", isDirectory: true)
        if let overridePath = ProcessInfo.processInfo.environment["AGENTDOCK_SOCKET_PATH"],
           !overridePath.isEmpty,
           overridePath.utf8.count < 100 {
            self.socketPath = overridePath
        } else {
            self.socketPath = defaultDir.appendingPathComponent("events.sock").path
        }
    }

    public func start() {
        queue.async { [weak self] in
            self?.startOnQueue()
        }
    }

    public func stop() {
        queue.async { [weak self] in
            self?.stopOnQueue()
        }
    }

    private func startOnQueue() {
        stopOnQueue()
        generation &+= 1
        let activeGen = generation

        let fm = FileManager.default
        let dirPath = (socketPath as NSString).deletingLastPathComponent
        try? fm.createDirectory(atPath: dirPath, withIntermediateDirectories: true, attributes: [.posixPermissions: 0o700])
        _ = chmod(dirPath, 0o700)

        // Refuse to unlink regular files or symlinks left at socketPath
        var st = stat()
        if lstat(socketPath, &st) == 0 {
            if (st.st_mode & S_IFMT) == S_IFSOCK {
                unlink(socketPath)
            } else {
                onListenStateChange?(false)
                return
            }
        }

        let fd = socket(AF_UNIX, SOCK_STREAM, 0)
        guard fd >= 0 else {
            onListenStateChange?(false)
            return
        }

        var addr = sockaddr_un()
        addr.sun_family = sa_family_t(AF_UNIX)
        let pathBytes = Array(socketPath.utf8)
        let maxLen = MemoryLayout.size(ofValue: addr.sun_path)
        guard pathBytes.count < maxLen else {
            close(fd)
            onListenStateChange?(false)
            return
        }
        withUnsafeMutablePointer(to: &addr.sun_path) { ptr in
            ptr.withMemoryRebound(to: UInt8.self, capacity: maxLen) { dst in
                for i in 0..<pathBytes.count {
                    dst[i] = pathBytes[i]
                }
                dst[pathBytes.count] = 0
            }
        }

        let bindResult = withUnsafePointer(to: &addr) { ptr in
            ptr.withMemoryRebound(to: sockaddr.self, capacity: 1) { sa in
                bind(fd, sa, socklen_t(MemoryLayout<sockaddr_un>.size))
            }
        }
        guard bindResult == 0 else {
            close(fd)
            onListenStateChange?(false)
            return
        }

        // Tighten permissions without following symlinks
        _ = fchmodat(AT_FDCWD, socketPath, 0o600, AT_SYMLINK_NOFOLLOW)

        guard listen(fd, 16) == 0 else {
            close(fd)
            unlink(socketPath)
            onListenStateChange?(false)
            return
        }

        let flags = fcntl(fd, F_GETFL, 0)
        _ = fcntl(fd, F_SETFL, flags | O_NONBLOCK)
        self.listenFD = fd

        let pathCopy = socketPath
        let source = DispatchSource.makeReadSource(fileDescriptor: fd, queue: queue)
        source.setEventHandler { [weak self] in
            self?.acceptPendingConnections(expectedGen: activeGen)
        }
        source.setCancelHandler { [weak self] in
            // Cancel handler exclusively owns closing `fd` and unlinking only if still current generation
            close(fd)
            if let self, self.generation == activeGen {
                var stCheck = stat()
                if lstat(pathCopy, &stCheck) == 0, (stCheck.st_mode & S_IFMT) == S_IFSOCK {
                    unlink(pathCopy)
                }
            }
        }
        self.acceptSource = source
        source.resume()
        onListenStateChange?(true)
    }

    private func stopOnQueue() {
        generation &+= 1
        if let source = acceptSource {
            acceptSource = nil
            listenFD = -1
            source.cancel()
        } else if listenFD >= 0 {
            close(listenFD)
            listenFD = -1
        }
        onListenStateChange?(false)
    }

    private func acceptPendingConnections(expectedGen: UInt64) {
        guard generation == expectedGen, listenFD >= 0 else { return }

        var handled = 0
        while handled < 16 && listenFD >= 0 && generation == expectedGen {
            let clientFD = accept(listenFD, nil, nil)
            if clientFD < 0 {
                if errno == EINTR { continue }
                break
            }
            handled += 1
            handleClient(clientFD)
        }
    }

    private func handleClient(_ clientFD: Int32) {
        defer { close(clientFD) }

        // Enforce same-UID peer identity
        var peerUID: uid_t = 0
        var peerGID: gid_t = 0
        guard getpeereid(clientFD, &peerUID, &peerGID) == 0, peerUID == getuid() else {
            return
        }

        // Non-blocking timed read (max 250ms total, max 16 KB, parses immediately on newline)
        let flags = fcntl(clientFD, F_GETFL, 0)
        _ = fcntl(clientFD, F_SETFL, flags | O_NONBLOCK)

        var buffer = Data()
        var chunk = [UInt8](repeating: 0, count: 4096)
        let deadline = Date().addingTimeInterval(0.25)

        while buffer.count < 16_384 {
            let remainingMs = Int32(max(0, deadline.timeIntervalSinceNow * 1000))
            if remainingMs <= 0 { break }

            var pfd = pollfd(fd: clientFD, events: Int16(POLLIN), revents: 0)
            let pr = poll(&pfd, 1, remainingMs)
            if pr < 0 {
                if errno == EINTR { continue }
                break
            }
            if pr == 0 { break } // Timed out cleanly

            let n = read(clientFD, &chunk, min(chunk.count, 16_384 - buffer.count))
            if n > 0 {
                buffer.append(contentsOf: chunk[0..<n])
                // Complete JSON line received -> process right away without forcing peer close
                if buffer.contains(0x0A) { break }
            } else if n == 0 {
                break
            } else {
                if errno == EINTR { continue }
                if errno == EAGAIN || errno == EWOULDBLOCK { continue }
                break
            }
        }

        guard let text = String(data: buffer, encoding: .utf8) else { return }
        for line in text.split(separator: "\n") {
            let trimmed = line.trimmingCharacters(in: .whitespacesAndNewlines)
            guard !trimmed.isEmpty, let lineData = trimmed.data(using: .utf8) else { continue }
            if let evt = try? JSONDecoder().decode(IncomingEvent.self, from: lineData) {
                onEvent?(evt)
            }
        }
    }
}
