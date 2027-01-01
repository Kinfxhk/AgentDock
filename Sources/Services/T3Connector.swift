import Foundation

/// Safe, read-only local T3 Code integration.
/// Discovers `t3` binary dynamically in standard user/Homebrew paths (zero hardcoded personal paths).
/// Drains stdout/stderr asynchronously with a byte cap so large outputs never deadlock pipe buffers,
/// and separates `waitingForInput` from `blockedOnThreadWait` to prevent false attention alarms.
public actor T3Connector {
    public struct SyncResult: Sendable {
        public var isAvailable: Bool
        public var workItems: [WorkItem]
        public var remoteEnvironments: [RemoteEnvironmentInfo]
        public var lastSyncedAt: Date
    }

    private let candidatePaths: [String] = [
        "\(NSHomeDirectory())/.local/bin/t3",
        "/opt/homebrew/bin/t3",
        "/usr/local/bin/t3"
    ]

    public init() {}

    public func locateBinary() -> String? {
        let fm = FileManager.default
        for p in candidatePaths where fm.isExecutableFile(atPath: p) {
            return p
        }
        return nil
    }

    public func syncReadOnly() async -> SyncResult {
        guard let bin = locateBinary() else {
            return SyncResult(isAvailable: false, workItems: [], remoteEnvironments: [], lastSyncedAt: Date())
        }

        let envs = await fetchEnvironments(binary: bin)
        let threads = await fetchRecentThreads(binary: bin)
        return SyncResult(
            isAvailable: true,
            workItems: threads,
            remoteEnvironments: envs,
            lastSyncedAt: Date()
        )
    }

    private func fetchEnvironments(binary: String) async -> [RemoteEnvironmentInfo] {
        guard let data = await runReadOnlyCommand(binary: binary, arguments: ["environment", "list", "--json"]) else {
            return []
        }
        guard let json = try? JSONSerialization.jsonObject(with: data) else { return [] }

        let array: [[String: Any]]
        if let arr = json as? [[String: Any]] {
            array = arr
        } else if let dict = json as? [String: Any], let links = dict["links"] as? [[String: Any]] {
            array = links
        } else {
            return []
        }

        return array.compactMap { item in
            let id = (item["environmentId"] as? String) ?? (item["id"] as? String) ?? UUID().uuidString
            let label = (item["label"] as? String) ?? (item["name"] as? String) ?? "Remote Node"
            let status = (item["status"] as? String) ?? "unknown"
            let reachable = status.lowercased() == "reachable" || status.lowercased() == "online"
            return RemoteEnvironmentInfo(id: id, label: label, status: status, isReachable: reachable)
        }
    }

    private func fetchRecentThreads(binary: String) async -> [WorkItem] {
        guard let data = await runReadOnlyCommand(binary: binary, arguments: ["thread", "list", "--json"]) else {
            return []
        }
        guard let json = try? JSONSerialization.jsonObject(with: data) else { return [] }

        let rows: [[String: Any]]
        if let arr = json as? [[String: Any]] {
            rows = arr
        } else if let dict = json as? [String: Any], let list = dict["threads"] as? [[String: Any]] {
            rows = list
        } else {
            return []
        }

        let isoFrac = ISO8601DateFormatter()
        isoFrac.formatOptions = [.withInternetDateTime, .withFractionalSeconds]
        let isoPlain = ISO8601DateFormatter()
        isoPlain.formatOptions = [.withInternetDateTime]

        var items: [WorkItem] = []

        for row in rows.prefix(20) {
            let id = (row["id"] as? String) ?? (row["threadId"] as? String) ?? UUID().uuidString
            let title = String(((row["title"] as? String) ?? "Untitled Thread").prefix(140))
            let status = ((row["status"] as? String) ?? "idle").lowercased()
            let waitingForInput = (row["waitingForInput"] as? Bool) ?? false
            let blockedOnChild = (row["blockedOnThreadWait"] as? Bool) ?? false
            let settled = (row["settled"] as? Bool) ?? false
            let snoozed = (row["snoozed"] as? Bool) ?? false
            let envLabel = (row["environmentName"] as? String) ?? "Local"
            let link = (row["url"] as? String) ?? (row["webUrl"] as? String)

            if settled || snoozed { continue }

            let state: WorkStateKind
            let subtitle: String
            if waitingForInput && !blockedOnChild {
                state = .waitingForHuman
                subtitle = "T3 Code · 等你回覆"
            } else if status == "failed" {
                state = .actionableError
                subtitle = "T3 Code · 執行出錯"
            } else if status == "running" || status == "starting" || status == "queued" || blockedOnChild {
                state = .running
                subtitle = blockedOnChild ? "T3 Code · 等待子任務中" : "T3 Code · 執行中"
            } else if status == "completed" {
                state = .completed
                subtitle = "T3 Code · 已完成"
            } else {
                continue
            }

            let updatedAt: Date
            if let ts = row["updatedAt"] as? String {
                updatedAt = isoFrac.date(from: ts) ?? isoPlain.date(from: ts) ?? Date()
            } else {
                updatedAt = Date()
            }

            items.append(WorkItem(
                id: "t3-\(id)",
                source: "t3",
                appBundleID: "com.t3tools.t3code",
                appDisplayName: "T3 Code",
                title: title,
                subtitle: subtitle,
                environmentName: envLabel,
                state: state,
                routeURL: link,
                outputFilePath: nil,
                isWatched: false,
                updatedAt: updatedAt
            ))
        }
        return items
    }

    /// Runs a read-only CLI command while concurrently draining stdout & stderr so pipes never deadlock.
    private func runReadOnlyCommand(binary: String, arguments: [String]) async -> Data? {
        final class OutputBuffer: @unchecked Sendable {
            private let lock = NSLock()
            private var data = Data()
            private let maxBytes = 1_048_576 // 1 MB cap
            func append(_ chunk: Data) {
                lock.lock()
                if data.count < maxBytes {
                    let remaining = maxBytes - data.count
                    data.append(chunk.prefix(remaining))
                }
                lock.unlock()
            }
            func snapshot() -> Data {
                lock.lock()
                defer { lock.unlock() }
                return data
            }
        }

        let proc = Process()
        proc.executableURL = URL(fileURLWithPath: binary)
        proc.arguments = arguments

        let outPipe = Pipe()
        let errPipe = Pipe()
        proc.standardOutput = outPipe
        proc.standardError = errPipe

        let outBuffer = OutputBuffer()
        outPipe.fileHandleForReading.readabilityHandler = { handle in
            let chunk = handle.availableData
            if chunk.isEmpty {
                handle.readabilityHandler = nil
            } else {
                outBuffer.append(chunk)
            }
        }
        errPipe.fileHandleForReading.readabilityHandler = { handle in
            let chunk = handle.availableData
            if chunk.isEmpty {
                handle.readabilityHandler = nil
            }
        }

        do {
            try proc.run()
        } catch {
            outPipe.fileHandleForReading.readabilityHandler = nil
            errPipe.fileHandleForReading.readabilityHandler = nil
            return nil
        }

        let deadline = Date().addingTimeInterval(3.5)
        while proc.isRunning && Date() < deadline {
            try? await Task.sleep(for: .milliseconds(40))
        }

        if proc.isRunning {
            proc.terminate()
            try? await Task.sleep(for: .milliseconds(80))
        }

        outPipe.fileHandleForReading.readabilityHandler = nil
        errPipe.fileHandleForReading.readabilityHandler = nil

        // Drain any residual bytes after process exits
        let tail = outPipe.fileHandleForReading.readDataToEndOfFile()
        if !tail.isEmpty {
            outBuffer.append(tail)
        }
        try? outPipe.fileHandleForReading.close()
        try? errPipe.fileHandleForReading.close()

        guard !proc.isRunning, proc.terminationStatus == 0 else {
            return nil
        }
        return outBuffer.snapshot()
    }
}
