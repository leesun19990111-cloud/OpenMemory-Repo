import Foundation

public enum RestorePlan {
    public static let maximumApps = 3
    public static func groups(_ entries: [Entry]) -> [[Entry]] {
        var order: [String] = [], grouped: [String: [Entry]] = [:]
        for entry in entries {
            if grouped[entry.bundleID] == nil { order.append(entry.bundleID) }
            grouped[entry.bundleID, default: []].append(entry)
        }
        return order.compactMap { grouped[$0] }
    }
    public static func run(_ entries: [Entry], maximumApps: Int = RestorePlan.maximumApps,
                           operation: @Sendable @escaping (Entry) async throws -> Void) async throws {
        let batches = groups(entries)
        try await withThrowingTaskGroup(of: Void.self) { tasks in
            var next = 0
            func submit(_ batch: [Entry]) {
                tasks.addTask {
                    for entry in batch { try Task.checkCancellation(); try await operation(entry) }
                }
            }
            for _ in 0..<min(batches.count, max(1, min(Self.maximumApps, maximumApps))) {
                submit(batches[next]); next += 1
            }
            while try await tasks.next() != nil {
                try Task.checkCancellation()
                if next < batches.count { submit(batches[next]); next += 1 }
            }
        }
    }
}
