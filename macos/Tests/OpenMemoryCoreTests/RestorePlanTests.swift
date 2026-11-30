import XCTest
@testable import OpenMemoryCore

private actor RestoreProbe {
    var active = Set<String>(), overlap = false, peak = 0, started: [String] = []
    func begin(_ entry: Entry) {
        if !active.insert(entry.bundleID).inserted { overlap = true }
        peak = max(peak, active.count); started.append(entry.title)
    }
    func end(_ entry: Entry) { active.remove(entry.bundleID) }
    func summary() -> (Int, Bool, [String]) { (peak, overlap, started) }
}
final class RestorePlanTests: XCTestCase {
    private func entries() -> [Entry] {
        (0..<8).map { index in Entry(kind: .file, bundleID: "app.\(index % 4)", appPath: "/Applications/Test.app", appName: "Test", title: "\(index)", url: "file:///tmp/\(index).txt") }
    }
    func testStableApplicationGroups() {
        XCTAssertEqual(RestorePlan.groups(entries()).map { $0.map(\.title) }, [["0", "4"], ["1", "5"], ["2", "6"], ["3", "7"]])
    }
    func testBoundedConcurrencyAndSameAppOrder() async throws {
        let probe = RestoreProbe()
        try await RestorePlan.run(entries()) { entry in
            await probe.begin(entry); try await Task.sleep(nanoseconds: 50_000_000); await probe.end(entry)
        }
        let (peak, overlap, started) = await probe.summary()
        XCTAssertEqual(peak, 3); XCTAssertFalse(overlap); XCTAssertEqual(started.count, 8)
        for i in 0..<4 { XCTAssertLessThan(started.firstIndex(of: "\(i)")!, started.firstIndex(of: "\(i + 4)")!) }
    }
    func testCancellationPreventsQueuedApps() async throws {
        let probe = RestoreProbe(), values = entries()
        let work = Task {
            try await RestorePlan.run(values, maximumApps: 1) { entry in
                await probe.begin(entry); try await Task.sleep(nanoseconds: 5_000_000_000)
            }
        }
        for _ in 0..<100 {
            if await probe.summary().2.count > 0 { break }
            try await Task.sleep(nanoseconds: 10_000_000)
        }
        work.cancel()
        do { try await work.value; XCTFail("Expected cancellation") } catch is CancellationError {} catch { XCTFail("\(error)") }
        let summary = await probe.summary(); XCTAssertEqual(summary.2.count, 1)
    }
    func testEmptyPlanDoesNotLaunch() async throws {
        try await RestorePlan.run([]) { _ in XCTFail("Unexpected launch") }
    }
}
