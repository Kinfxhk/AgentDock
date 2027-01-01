import Foundation

private final class NoRedirectSessionDelegate: NSObject, URLSessionTaskDelegate, Sendable {
    func urlSession(
        _ session: URLSession,
        task: URLSessionTask,
        willPerformHTTPRedirection response: HTTPURLResponse,
        newRequest request: URLRequest,
        completionHandler: @escaping (URLRequest?) -> Void
    ) {
        // Never follow redirects off loopback during local health checks
        completionHandler(nil)
    }
}

/// Strictly loopback-only, read-only health probe for local AI inference & agent servers.
/// Never sends credentials, disables redirects, and marks intentionally stopped optional services calmly as `.stopped`.
public actor LocalServiceProbe {
    public static let defaultEndpoints: [LocalServiceEndpoint] = [
        LocalServiceEndpoint(id: "omlx", name: "oMLX / Local OpenAI", port: 8000, healthPath: "/health", isOptional: true),
        LocalServiceEndpoint(id: "llama", name: "llama.cpp Server", port: 8004, healthPath: "/health", isOptional: true),
        LocalServiceEndpoint(id: "ollama", name: "Ollama", port: 11434, healthPath: "/api/tags", isOptional: true),
        LocalServiceEndpoint(id: "lmstudio", name: "LM Studio", port: 1234, healthPath: "/v1/models", isOptional: true),
        LocalServiceEndpoint(id: "firecrawl", name: "Firecrawl Local", port: 3002, healthPath: "/health", isOptional: true),
        LocalServiceEndpoint(id: "hermes", name: "Hermes Gateway", port: 9120, healthPath: "/api/health", isOptional: true),
        LocalServiceEndpoint(id: "t3", name: "T3 Service", port: 3773, healthPath: "/", isOptional: true),
        LocalServiceEndpoint(id: "comfyui", name: "ComfyUI", port: 8188, healthPath: "/system_stats", isOptional: true)
    ]

    private static let allowedLoopbackHosts: Set<String> = ["127.0.0.1", "localhost", "::1"]

    private let session: URLSession
    private let delegate = NoRedirectSessionDelegate()

    public init() {
        let cfg = URLSessionConfiguration.ephemeral
        cfg.timeoutIntervalForRequest = 1.4
        cfg.timeoutIntervalForResource = 1.8
        cfg.waitsForConnectivity = false
        self.session = URLSession(configuration: cfg, delegate: delegate, delegateQueue: nil)
    }

    public func probeAll(custom: [LocalServiceEndpoint] = []) async -> [LocalServiceStatus] {
        // Deduplicate by endpoint id safely so hand-edited configs never trap
        var seen = Set<String>()
        var targets: [LocalServiceEndpoint] = []
        for ep in Self.defaultEndpoints + custom {
            if seen.insert(ep.id).inserted {
                targets.append(ep)
            }
        }

        return await withTaskGroup(of: LocalServiceStatus.self) { group in
            for ep in targets {
                group.addTask {
                    await self.probe(ep)
                }
            }
            var results: [LocalServiceStatus] = []
            for await status in group {
                results.append(status)
            }
            let order = Dictionary(targets.enumerated().map { ($0.element.id, $0.offset) }, uniquingKeysWith: { first, _ in first })
            return results.sorted { (order[$0.id] ?? 999) < (order[$1.id] ?? 999) }
        }
    }

    private func probe(_ endpoint: LocalServiceEndpoint) async -> LocalServiceStatus {
        let host = endpoint.host.trimmingCharacters(in: .whitespacesAndNewlines).lowercased()
        guard Self.allowedLoopbackHosts.contains(host),
              (1...65535).contains(endpoint.port),
              endpoint.healthPath.hasPrefix("/"),
              endpoint.healthPath.rangeOfCharacter(from: .newlines) == nil else {
            return LocalServiceStatus(endpoint: endpoint, state: .unreachable, detail: "只允許本機端點", checkedAt: Date())
        }

        var comps = URLComponents()
        comps.scheme = "http"
        comps.host = host
        comps.port = endpoint.port
        comps.path = endpoint.healthPath
        guard let url = comps.url else {
            return LocalServiceStatus(endpoint: endpoint, state: .stopped, detail: "無效端點", checkedAt: Date())
        }

        var req = URLRequest(url: url)
        req.httpMethod = "GET"

        do {
            let (_, response) = try await session.data(for: req)
            if let http = response as? HTTPURLResponse {
                switch http.statusCode {
                case 200...299:
                    return LocalServiceStatus(endpoint: endpoint, state: .healthy, detail: ":\(endpoint.port) · 正常", checkedAt: Date())
                case 401, 403:
                    return LocalServiceStatus(endpoint: endpoint, state: .reachableAuthRequired, detail: ":\(endpoint.port) · 可達（需驗證）", checkedAt: Date())
                case 300...399:
                    return LocalServiceStatus(endpoint: endpoint, state: .healthy, detail: ":\(endpoint.port) · 運行中", checkedAt: Date())
                default:
                    return LocalServiceStatus(endpoint: endpoint, state: .unreachable, detail: ":\(endpoint.port) · HTTP \(http.statusCode)", checkedAt: Date())
                }
            }
            return LocalServiceStatus(endpoint: endpoint, state: .healthy, detail: ":\(endpoint.port) · 可達", checkedAt: Date())
        } catch {
            return LocalServiceStatus(endpoint: endpoint, state: .stopped, detail: ":\(endpoint.port) · 已停止", checkedAt: Date())
        }
    }
}
