using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Alarms;
using Watershield.Core.Contracts;
using Watershield.Core.Controls;
using Watershield.Core.Operations;
using Watershield.Core.Recommendations;
using Watershield.Core.Risk;
using Watershield.Core.Settings;
using Watershield.Core.Telemetry;

namespace Watershield.DeviceTests.Keshav;

[TestClass]
public sealed class ResponseWorkflowTests
{
    private static readonly DateTimeOffset Now = DateTimeOffset.Parse("2026-12-07T14:00:00Z");
    private static SystemSnapshot Snapshot(DateTimeOffset time, int? score = 94) => new([], new Dictionary<string, RiskAssessment>
    { ["road"] = new("road", score, score.HasValue ? RiskLevel.Critical : null, new Dictionary<string, TelemetryValue>(), time) }, time);
    private static Alarm Alarm() => new(Guid.NewGuid(), AlarmKind.RoadRisk, "road", AlarmSeverity.Critical, "Risk", "94",
        AlarmState.ActiveUnacknowledged, Now, Now);

    [TestMethod]
    public void ApprovalAuditsBeforeExecutingCommandsInOrderAndPreventsDuplicateResponse()
    {
        var sequence = new List<string>();
        var one = new Target("one", sequence); var two = new Target("two", sequence);
        var workflow = new DecisionWorkflow(u => u == "dispatcher", new((_, _) => true), decision =>
        { sequence.Add("audit"); Assert.AreEqual("dispatcher", decision.User); Assert.IsFalse(decision.Override); return true; }, new Clock());
        var alarm = Alarm();
        var plan = new[] { new ControlRequest(one, "Test", null, "First action"), new(two, "Test", null, "Second action") };
        Assert.IsTrue(workflow.Execute(alarm, Snapshot(Now), "dispatcher", false, "", plan, _ => true).Completed);
        CollectionAssert.AreEqual(new[] { "audit", "one", "two" }, sequence);
        Assert.IsFalse(workflow.Execute(alarm, Snapshot(Now), "dispatcher", false, "", plan, _ => true).Completed);
        Assert.HasCount(3, sequence);
    }

    [TestMethod]
    [DataRow("operator")]
    [DataRow("crew")]
    public void UnprivilegedRolesCannotApprove(string user)
    {
        var calls = new List<string>(); var target = new Target("one", calls);
        var workflow = new DecisionWorkflow(_ => false, new((_, _) => true), _ => { calls.Add("audit"); return true; }, new Clock());
        Assert.IsFalse(workflow.Execute(Alarm(), Snapshot(Now), user, false, "", [new(target, "Test", null, "Effect")], _ => true).Completed);
        Assert.IsEmpty(calls);
    }

    [TestMethod]
    [DataRow("missing reason")]
    [DataRow("cancelled")]
    [DataRow("audit full")]
    [DataRow("permission revoked")]
    [DataRow("evidence lost")]
    public void RejectedDecisionsSendNoCommands(string failure)
    {
        bool authorized = true; var calls = new List<string>(); var target = new Target("one", calls);
        var current = Snapshot(Now);
        var workflow = new DecisionWorkflow(_ => authorized, new((_, _) => authorized), _ => failure != "audit full", new Clock(), () => current);
        var result = workflow.Execute(Alarm(), current, "dispatcher", true, failure == "missing reason" ? " " : "Chosen treatment",
            [new(target, "Test", null, "Effect")], _ =>
            {
                if (failure == "permission revoked") authorized = false;
                if (failure == "evidence lost") current = Snapshot(Now, null);
                return failure != "cancelled";
            });
        Assert.IsFalse(result.Completed); Assert.IsEmpty(calls);
    }

    [TestMethod]
    public void OverrideStoresReasonAndStopsAfterFailedStep()
    {
        var calls = new List<string>(); var first = new Target("one", calls); var second = new Target("two", calls, fail: true); var third = new Target("three", calls);
        RecommendationDecision? audit = null;
        var workflow = new DecisionWorkflow(_ => true, new((_, _) => true), d => { audit = d; return true; }, new Clock());
        var result = workflow.Execute(Alarm(), Snapshot(Now), "dispatcher", true, "  Vehicle unavailable; chosen warning  ",
            [new(first, "Test", null, "First"), new(second, "Test", null, "Second"), new(third, "Test", null, "Third")], _ => true);
        Assert.IsFalse(result.Completed); Assert.IsTrue(audit!.Override);
        Assert.AreEqual("Vehicle unavailable; chosen warning", audit.Reason);
        CollectionAssert.AreEqual(new[] { "one", "two" }, calls);
    }

    [TestMethod]
    public void TrendShowsBeforeAfterAndFlagsOnlyContinuousNonImprovement()
    {
        var tracker = new ResponseTracker { EvaluationPeriod = TimeSpan.FromSeconds(10), ExpectedInterval = TimeSpan.FromSeconds(2) };
        tracker.Update(Snapshot(Now)); tracker.Mark("road", Now, 94, "Dispatch", "dispatcher");
        for (int i = 2; i <= 10; i += 2) tracker.Update(Snapshot(Now.AddSeconds(i)));
        Assert.AreEqual("No improvement", tracker.For("road", Now.AddSeconds(10)).Assessment);
        tracker.Update(Snapshot(Now.AddSeconds(12), 61));
        StringAssert.Contains(tracker.For("road", Now.AddSeconds(12)).Assessment, "94 → 61");
        Assert.AreEqual(Now, tracker.For("road", Now.AddSeconds(12)).Responses.Single().TimestampUtc);
    }

    [TestMethod]
    public void MissingEvidenceAndLongPollingGapsDoNotClaimNoImprovement()
    {
        var tracker = new ResponseTracker { EvaluationPeriod = TimeSpan.FromSeconds(10) };
        tracker.Update(Snapshot(Now)); tracker.Mark("road", Now, 94, "Dispatch", "dispatcher");
        tracker.Update(Snapshot(Now.AddSeconds(2), null)); tracker.Update(Snapshot(Now.AddSeconds(12)));
        StringAssert.Contains(tracker.For("road", Now.AddSeconds(12)).Assessment, "Insufficient");
        tracker.Update(Snapshot(Now.AddSeconds(14), null));
        StringAssert.Contains(tracker.For("road", Now.AddSeconds(14)).Assessment, "unavailable");
        tracker.Update(Snapshot(Now.AddSeconds(16)));
        tracker.Mark("road", Now.AddSeconds(16), 94, "New response after recovery", "dispatcher");
        for (int i = 18; i <= 26; i += 2) tracker.Update(Snapshot(Now.AddSeconds(i)));
        Assert.AreEqual("No improvement", tracker.For("road", Now.AddSeconds(26)).Assessment,
            "Gaps before this response must not invalidate its later continuous observation period.");
    }

    [TestMethod]
    public void ObservationHistoryIsBoundedAndCoversMaximumConfiguredPeriod()
    {
        var tracker = new ResponseTracker { EvaluationPeriod = TimeSpan.FromHours(1), ExpectedInterval = TimeSpan.FromSeconds(1) };
        for (int i = 0; i < 8000; i++) tracker.Update(Snapshot(Now.AddSeconds(i)));
        Assert.HasCount(3900, tracker.For("road", Now.AddSeconds(8000)).Samples);
        for (int i = 0; i < 100; i++) tracker.Mark("road", Now.AddSeconds(i), 94, "Dispatch", "dispatcher");
        Assert.HasCount(30, tracker.For("road", Now).Responses);
    }

    [TestMethod]
    [DataRow("{bad json")]
    [DataRow("null")]
    [DataRow("{\"PollingIntervalSeconds\":0,\"Risk\":{}}")]
    public void DamagedSettingsRecoverWithoutDeletingOriginalAndCanBeRepaired(string damaged)
    {
        string folder = Path.Combine(Path.GetTempPath(), "watershield-settings-" + Guid.NewGuid()); Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, "settings.json"); File.WriteAllText(path, damaged);
        try
        {
            var changes = new List<string>();
            var service = new SystemSettingsService(path, u => u == "admin", (_, key, _, _) => { changes.Add(key); return true; });
            var loaded = service.Load(); Assert.AreEqual(2, loaded.PollingIntervalSeconds); Assert.IsNotNull(service.LoadWarning);
            Assert.AreEqual(damaged, File.ReadAllText(path));
            Assert.IsFalse(service.TrySave("operator", loaded, out _));
            Assert.IsTrue(service.TrySave("admin", loaded with { ResponseWindowSeconds = 30 }, out _));
            Assert.IsNull(service.LoadWarning); CollectionAssert.Contains(changes, "ResponseWindowSeconds");
            Assert.AreEqual(30, new SystemSettingsService(path, _ => true, (_, _, _, _) => true).Load().ResponseWindowSeconds);
        }
        finally { Directory.Delete(folder, true); }
    }

    private sealed class Clock : TimeProvider { public override DateTimeOffset GetUtcNow() => Now; }
    private sealed class Target(string id, List<string> calls, bool fail = false) : IActuator
    {
        public string DeviceId => id; public string Name => id; public DeviceStatus Status => DeviceStatus.Online;
        public event Action<DeviceEvent>? EventRaised { add { } remove { } }
        public void Initialize() { } public void Shutdown() { }
        public TelemetryPacket ReadTelemetry() => throw new NotSupportedException();
        public CommandResult Execute(ControlCommand command) { calls.Add(id); return new(command.CommandId, fail ? CommandOutcome.Rejected : CommandOutcome.Success, "State", "Result"); }
    }
}
