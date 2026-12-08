using Microsoft.VisualStudio.TestTools.UnitTesting;
using Watershield.Core.Contracts;
using Watershield.Core.Controls;
using Watershield.Core.History;
using Watershield.Core.Mapping;
using Watershield.Core.Operations;
using Watershield.Core.Public;
using Watershield.Core.Risk;
using Watershield.Core.Telemetry;
using Watershield.Devices.Muhammad;
using Watershield.Devices.Operations;

namespace Watershield.DeviceTests.Keshav;

[TestClass]
public sealed class OperationalNetworkTests
{
    private static RoadSegment[] Roads() => RoadNetwork.Load(Path.Combine(AppContext.BaseDirectory, "system-data", "roads.geojson"));
    private static OperationalDeviceSet Network(string scenario, TimeProvider? clock = null) => OperationalDeviceFactory.Create(
        Path.Combine(AppContext.BaseDirectory, "scenarios", scenario), Roads(), Path.Combine(AppContext.BaseDirectory, "system-data", "fleet.csv"), clock);

    [TestMethod]
    public void ControlsListGroupsEachVehicleTogetherWithPrimaryFirstAndSignsLast()
    {
        var network = Network("light-snow");
        try
        {
            foreach (var d in network.Devices) d.Initialize();
            var ids = OperatorTargetFactory.Create(network.Devices).Select(t => t.Device.DeviceId).ToArray();
            CollectionAssert.AreEqual(new[] { "blade", "salt", "route", "dispatch" }, ids.Take(4).ToArray());
            CollectionAssert.AreEqual(new[] { "blade-PLOW-02", "salt-PLOW-02", "route-PLOW-02", "dispatch-PLOW-02" }, ids.Skip(4).Take(4).ToArray());
            int lastVehicle = Array.FindLastIndex(ids, id => !id.StartsWith("sign", StringComparison.Ordinal));
            Assert.IsTrue(ids.Skip(lastVehicle + 1).All(id => id.StartsWith("sign", StringComparison.Ordinal)));
            Assert.AreEqual("sign", ids[lastVehicle + 1]);
            Assert.IsTrue(ids.Skip(lastVehicle - 3).Take(4).All(id => id.EndsWith("PLOW-01", StringComparison.Ordinal)),
                "Out-of-service PLOW-01 is listed after the available vehicles.");
        }
        finally { foreach (var d in network.Devices) d.Shutdown(); }
    }

    [TestMethod]
    [DataRow("light-snow")]
    [DataRow("heavy-snow")]
    [DataRow("freezing-rain")]
    public void EveryRoadHasIndependentTrustedInputsAndSixVehiclePositions(string scenario)
    {
        var network = Network(scenario); var roads = Roads();
        try
        {
            foreach (var d in network.Devices) d.Initialize();
            var telemetry = new TelemetryManager(network.Devices, TimeSpan.FromSeconds(2));
            var rows = telemetry.Poll();
            Assert.HasCount(171, rows);
            Assert.IsTrue(rows.All(r => r.Status == DeviceStatus.Online && r.Quality == TelemetryQuality.Ok));
            var inputs = rows.Select(r => new DeviceReading(r.LatestPacket!, r.Status));
            var engine = new RiskEngine();
            Assert.IsTrue(roads.All(r => engine.Evaluate(r.Id, inputs, TimeSpan.FromSeconds(2)).IsAvailable));
            Assert.HasCount(6, rows.Where(r => r.LatestPacket!.Values.ContainsKey("latitude")));
            Assert.IsGreaterThan(1, rows.Where(r => r.LatestPacket!.Values.ContainsKey("road_temperature"))
                .Select(r => r.LatestPacket!.Values["road_temperature"].Value).Distinct().Count());
            network.Devices.Single(d => d.DeviceId == "humidity").Shutdown();
            rows = telemetry.Poll(); inputs = rows.Select(r => new DeviceReading(r.LatestPacket!, r.Status));
            Assert.IsFalse(engine.Evaluate(roads[0].Id, inputs, TimeSpan.FromSeconds(2)).IsAvailable);
            Assert.IsTrue(roads.Skip(1).All(r => engine.Evaluate(r.Id, inputs, TimeSpan.FromSeconds(2)).IsAvailable));
            var disabled = OperatorTargetFactory.Create(network.Devices).Where(t => !t.IsSelectable).ToArray();
            Assert.HasCount(4, disabled); Assert.IsTrue(disabled.All(t => t.AvailabilityReason.Contains("Out of Service")));
        }
        finally { foreach (var d in network.Devices) d.Shutdown(); }
    }

    [TestMethod]
    public async Task DispatchMovesVehicleRecordsTreatedRoadAndRecallReturnsToDepotWithPersistentServiceTime()
    {
        var clock = new Clock(); var roads = Roads(); var network = Network("heavy-snow", clock);
        string folder = Path.Combine(Path.GetTempPath(), "watershield-service-" + Guid.NewGuid()); Directory.CreateDirectory(folder);
        try
        {
            foreach (var d in network.Devices) d.Initialize();
            var repository = new SqliteEventRepository(Path.Combine(folder, "events.db")); repository.Initialize();
            await using var logger = new EventLogger(repository);
            var ledger = new RoadServiceLedger(repository, logger, Path.Combine(folder, "public-service-times.json"));
            network.Fleet.Serviced += ledger.Record;
            var initial = network.Fleet.Get("PLOW-04");
            var controls = new OperatorControls((_, _) => true, clock);
            ControlFeedback Send(string kind, string action, string? value, bool confirmed = true) => controls.Submit(new(
                network.Devices.OfType<IActuator>().Single(d => d.DeviceId == FleetSimulation.ControllerId(kind, "PLOW-04")), action, value, "Test effect"), "dispatcher", _ => confirmed);
            Assert.IsTrue(Send("dispatch", "Dispatch", roads[0].Id, false).Cancelled);
            Assert.AreEqual("AVAILABLE", network.Fleet.Get("PLOW-04").Status);
            Assert.AreEqual(CommandOutcome.Success, Send("dispatch", "Dispatch", roads[0].Id).Result!.Outcome);
            Assert.AreEqual(CommandOutcome.Success, Send("blade", "SetBlade", "DOWN").Result!.Outcome);
            Assert.AreEqual(CommandOutcome.Success, Send("salt", "SetSaltRate", "60").Result!.Outcome);
            Assert.AreEqual(CommandOutcome.Rejected, Send("route", "AssignRoute", "R-02").Result!.Outcome);
            Assert.AreEqual(CommandOutcome.Rejected, Send("salt", "SetSaltRate", "130").Result!.Outcome);
            clock.Now = clock.Now.AddSeconds(10);
            var moving = network.Fleet.Get("PLOW-04"); Assert.AreNotEqual(initial.Position, moving.Position);
            Assert.AreEqual("DISPATCHED", moving.Status); Assert.AreEqual("R-01", moving.RouteId);
            ledger.Apply(roads); Assert.IsNull(roads[0].LastServiceUtc);
            clock.Now = clock.Now.AddSeconds(11); network.Fleet.Get("PLOW-04"); ledger.Apply(roads);
            Assert.AreEqual(clock.Now, roads[0].LastServiceUtc);
            Assert.AreEqual(CommandOutcome.Success, Send("dispatch", "Recall", null).Result!.Outcome);
            Assert.AreEqual("RETURNING", network.Fleet.Get("PLOW-04").Status);
            clock.Now = clock.Now.AddSeconds(21);
            Assert.AreEqual("AVAILABLE", network.Fleet.Get("PLOW-04").Status);
            Assert.AreEqual(initial.Position, network.Fleet.Get("PLOW-04").Position);
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)); await logger.FlushAsync(timeout.Token);
            var reopened = new RoadServiceLedger(new SqliteEventRepository(Path.Combine(folder, "events.db")), logger, Path.Combine(folder, "public-service-times.json"));
            var restored = Roads(); reopened.Apply(restored); Assert.AreEqual(roads[0].LastServiceUtc, restored[0].LastServiceUtc);
            var publicRoads = Roads(); RoadServiceLedger.ApplyPublicTimes(publicRoads, Path.Combine(folder, "public-service-times.json"));
            Assert.AreEqual(roads[0].LastServiceUtc, publicRoads[0].LastServiceUtc);
            var service = repository.Query(new(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, Type: "Service"), 0, 20).Single();
            Assert.AreEqual(roads[0].Id, service.Source); StringAssert.Contains(service.Payload, "PLOW-04");
        }
        finally { foreach (var d in network.Devices) d.Shutdown(); Directory.Delete(folder, true); }
    }

    [TestMethod]
    public void OutOfServiceVehicleAndUnsupportedActionCannotChangeFleet()
    {
        var network = Network("light-snow");
        try
        {
            foreach (var d in network.Devices) d.Initialize();
            var outOfService = network.Devices.OfType<IActuator>().Single(d => d.DeviceId == "dispatch-PLOW-01");
            Assert.AreEqual(CommandOutcome.Rejected, outOfService.Execute(new(Guid.NewGuid(), outOfService.DeviceId, "Dispatch", Roads()[0].Id, "dispatcher", DateTimeOffset.UtcNow)).Outcome);
            var blade = network.Devices.OfType<IActuator>().Single(d => d.DeviceId == "blade");
            Assert.AreEqual(CommandOutcome.Rejected, blade.Execute(new(Guid.NewGuid(), "blade", "Dispatch", Roads()[0].Id, "dispatcher", DateTimeOffset.UtcNow)).Outcome);
            Assert.AreEqual("AVAILABLE", network.Fleet.Get("PLOW-04").Status);
        }
        finally { foreach (var d in network.Devices) d.Shutdown(); }
    }
    [TestMethod]
    public async Task ApprovedPlanUsesActualFleetControllersAndOverrideReachesPublicWarningWithSqliteAudit()
    {
        var network = Network("heavy-snow"); var roads = Roads();
        string folder = Path.Combine(Path.GetTempPath(), "watershield-decision-" + Guid.NewGuid()); Directory.CreateDirectory(folder);
        try
        {
            foreach (var device in network.Devices) device.Initialize();
            var telemetry = new TelemetryManager(network.Devices, TimeSpan.FromSeconds(2));
            var rows = telemetry.Poll(); var engine = new RiskEngine();
            var risk = roads.ToDictionary(r => r.Id, r => engine.Evaluate(r.Id, rows.Select(d => new DeviceReading(d.LatestPacket!, d.Status)), TimeSpan.FromSeconds(2)));
            var snapshot = new SystemSnapshot(rows, risk, DateTimeOffset.UtcNow);
            var alarms = new Watershield.Core.Alarms.AlarmManager(_ => true); alarms.Update(snapshot);
            var alarm = alarms.GetAll().Single(a => a.Source == roads[0].Id);
            var recommendation = new Watershield.Core.Recommendations.RecommendationService().Recommend(alarm, snapshot, roads);
            Assert.IsNotNull(recommendation.VehicleId);
            var repository = new SqliteEventRepository(Path.Combine(folder, "events.db")); repository.Initialize();
            await using var logger = new EventLogger(repository);
            var controls = new OperatorControls((_, _) => true);
            using var logs = new EventLogBindings(logger); logs.Attach(controls);
            var workflow = new Watershield.Core.Recommendations.DecisionWorkflow(u => u == "dispatcher", controls,
                d => logger.Log(d.SegmentId, "Decision", "Info", d.User, d.Override ? "Override" : "Approved", d, d.TimestampUtc));
            var plan = Watershield.Core.Recommendations.DecisionWorkflow.Plan(recommendation, roads[0].Id,
                network.Devices.OfType<IActuator>().ToArray(), roads[0].Id);
            var approved = workflow.Execute(alarm, snapshot, "dispatcher", false, "", plan, _ => true);
            Assert.IsTrue(approved.Completed); Assert.HasCount(3, approved.Results);
            var after = telemetry.Poll(); string vehicle = recommendation.VehicleId;
            var gps = after.Single(d => d.DeviceId == FleetSimulation.VehicleDeviceId(vehicle)).LatestPacket!;
            Assert.AreEqual("DISPATCHED", gps.Values["vehicle_status"].Value);
            Assert.AreEqual(roads[0].Id, gps.SegmentId);
            Assert.AreEqual("DOWN", after.Single(d => d.DeviceId == FleetSimulation.ControllerId("blade", vehicle)).LatestPacket!.Values["blade_state"].Value);
            Assert.AreEqual(recommendation.SaltRate, after.Single(d => d.DeviceId == FleetSimulation.ControllerId("salt", vehicle)).LatestPacket!.Values["salt_rate"].Value);
            var second = alarms.GetAll().First(a => a.Source != roads[0].Id && a.Kind == Watershield.Core.Alarms.AlarmKind.RoadRisk);
            var warningPlan = Watershield.Core.Recommendations.DecisionWorkflow.Plan(recommendation, second.Source,
                network.Devices.OfType<IActuator>().ToArray(), roads[0].Id, warningOnly: true);
            Assert.IsFalse(workflow.Execute(second, snapshot, "dispatcher", true, "", warningPlan, _ => true).Completed);
            Assert.IsTrue(workflow.Execute(second, snapshot, "dispatcher", true, "Keep vehicle available; warn drivers", warningPlan, _ => true).Completed);
            after = telemetry.Poll();
            var publicRows = PublicRoadStatusMapper.Map(roads, snapshot with { Devices = after });
            StringAssert.Contains(publicRows[Array.FindIndex(roads, r => r.Id == second.Source)].Warning, "Icy road ahead");
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)); await logger.FlushAsync(timeout.Token);
            Assert.HasCount(2, repository.Query(new(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, Type: "Decision"), 0, 20));
            Assert.HasCount(4, repository.Query(new(DateTimeOffset.MinValue, DateTimeOffset.MaxValue, Type: "Command"), 0, 20));
        }
        finally { foreach (var d in network.Devices) d.Shutdown(); Directory.Delete(folder, true); }
    }

    private sealed class Clock : TimeProvider { public DateTimeOffset Now = DateTimeOffset.UtcNow; public override DateTimeOffset GetUtcNow() => Now; }
}
