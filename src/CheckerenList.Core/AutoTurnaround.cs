namespace CheckerenList.Core;

public enum TurnaroundReason
{
    None,
    Refueling,
    SimBriefNewLeg,
    DeparturePrep
}

/// <summary>
/// Detects when a parked post-flight aircraft begins a second turnaround leg without power-down,
/// using three independent high-confidence operational signals:
/// 1) Fuel uplift (+300 kg above post-arrival minimum),
/// 2) A newly generated SimBrief OFP departing the arrival airport (generated at most 20 min before arrival),
/// 3) Departure preparation after gate deboarding (Pushback, Beacon OFF→ON, or Seat Belts OFF→ON).
/// </summary>
public sealed class AutoTurnaroundDetector
{
    public const double FuelUpliftThresholdKg = 300;
    private static readonly HashSet<string> GateArrivalChecklistIds = new(StringComparer.OrdinalIgnoreCase)
    {
        "after_landing", "parking", "shutdown"
    };

    private bool wasArrived;
    private DateTimeOffset arrivedAt;
    private double? minFuelKg;
    private DateTimeOffset? refuelSince;
    private bool refuelLatched;

    private bool baselinePlanCaptured;
    private string baselinePlanKey = "";
    private bool simBriefLatched;

    private DateTimeOffset? beaconOffSince, beaconOnSince;
    private DateTimeOffset? beltsOffSince, beltsOnSince;
    private bool prepLatched;

    public void Reset()
    {
        wasArrived = false;
        arrivedAt = default;
        minFuelKg = null;
        refuelSince = null;
        refuelLatched = false;
        baselinePlanCaptured = false;
        baselinePlanKey = "";
        simBriefLatched = false;
        beaconOffSince = beaconOnSince = null;
        beltsOffSince = beltsOnSince = null;
        prepLatched = false;
    }

    public TurnaroundReason Observe(
        bool enabled,
        bool arrived,
        FlightPhase phase,
        bool checklistActive,
        bool radioBusy,
        IReadOnlyList<ChecklistDefinition> pendingOffers,
        Snapshot snapshot,
        SimBriefPlan? currentPlan,
        string? landedAirportIcao,
        DateTimeOffset now)
    {
        if (!arrived)
        {
            if (wasArrived) Reset();
            return TurnaroundReason.None;
        }

        if (!wasArrived)
        {
            Reset();
            wasArrived = true;
            arrivedAt = now;
            if (currentPlan is not null)
            {
                baselinePlanCaptured = true;
                baselinePlanKey = PlanKey(currentPlan);
            }
        }

        if (!enabled || !snapshot.Usable(now) || snapshot.Replay) return TurnaroundReason.None;
        if (snapshot.Read(Sig.OnGround, now) is not > 0.5 ||
            snapshot.Read(Sig.GroundSpeed, now) is not { } gs || gs < 0)
            return TurnaroundReason.None;

        // 1. Track fuel uplift continuously (even while Parking / Shutdown checklist is being read)
        if (gs < 3 && snapshot.Read(Sig.FuelKg, now) is > 50 and var fuel)
        {
            if (minFuelKg is null || fuel < minFuelKg.Value)
            {
                minFuelKg = fuel;
                refuelSince = null;
            }
            else if (fuel - minFuelKg.Value >= FuelUpliftThresholdKg)
            {
                refuelSince ??= now;
                if ((now - refuelSince.Value).TotalSeconds >= 3)
                    refuelLatched = true;
            }
            else
            {
                refuelSince = null;
            }
        }

        // 2. Track SimBrief OFP changes for the next leg
        if (currentPlan is not null)
        {
            string key = PlanKey(currentPlan);
            bool nextLeg = IsFreshNextLeg(currentPlan, landedAirportIcao, arrivedAt);

            if (!baselinePlanCaptured)
            {
                baselinePlanCaptured = true;
                if (nextLeg) simBriefLatched = true;
                else baselinePlanKey = key;
            }
            else if (key != baselinePlanKey && nextLeg)
            {
                simBriefLatched = true;
            }
        }

        // 3. Track post-deboarding departure preparation (Pushback, Beacon OFF->ON, Seat Belts OFF->ON)
        bool pushbackStarted = phase == FlightPhase.Pushback && (now - arrivedAt).TotalSeconds >= 15;
        if (pushbackStarted) prepLatched = true;

        double? beacon = MaxSignal(snapshot, now, Sig.Beacon, "a32x.beacon", "b737.beacon", "b777.beacon", "a350.beacon");
        if (beacon is <= 0.1) { beaconOffSince ??= now; beaconOnSince = null; }
        else if (beacon is >= 0.5 && beaconOffSince is { } bOff && (now - bOff).TotalSeconds >= 25)
        {
            beaconOnSince ??= now;
            if ((now - beaconOnSince.Value).TotalSeconds >= 3) prepLatched = true;
        }

        double? belts = MaxSignal(snapshot, now, "a32x.seatBelts", "b737.signs", "b777.seatBelts", "a350.seatBelts");
        if (belts is <= 0.1) { beltsOffSince ??= now; beltsOnSince = null; }
        else if (belts is >= 0.5 && beltsOffSince is { } sbOff && (now - sbOff).TotalSeconds >= 30)
        {
            beltsOnSince ??= now;
            if ((now - beltsOnSince.Value).TotalSeconds >= 3) prepLatched = true;
        }

        // Never interrupt an active checklist or radio call; wait until gate-arrival checklists finish unless pushing back
        if (checklistActive || radioBusy || gs >= 5) return TurnaroundReason.None;
        if (!pushbackStarted && (now - arrivedAt).TotalSeconds < 20) return TurnaroundReason.None;
        if (!pushbackStarted && pendingOffers.Any(o => GateArrivalChecklistIds.Contains(o.Id))) return TurnaroundReason.None;

        if (refuelLatched) { Reset(); return TurnaroundReason.Refueling; }
        if (simBriefLatched) { Reset(); return TurnaroundReason.SimBriefNewLeg; }
        if (prepLatched && phase is FlightPhase.Parked or FlightPhase.Pushback or FlightPhase.EngineStart)
        {
            Reset();
            return TurnaroundReason.DeparturePrep;
        }
        return TurnaroundReason.None;
    }

    public static string Describe(TurnaroundReason reason, bool turkish) =>
        Describe(reason, turkish ? "tr" : "en");

    public static string Describe(TurnaroundReason reason, string? language) => reason switch
    {
        TurnaroundReason.Refueling => I18n.T(language, "yakıt ikmali (+300 kg)", "refueling (+300 kg)"),
        TurnaroundReason.SimBriefNewLeg => I18n.T(language, "yeni SimBrief OFP", "new SimBrief OFP"),
        TurnaroundReason.DeparturePrep => I18n.T(language, "kalkış hazırlığı (kemer / beacon / geri itme)", "departure prep (belts / beacon / pushback)"),
        _ => ""
    };

    /// <summary>
    /// A plan starts a new leg only when it departs the arrival airport, goes somewhere else and was generated
    /// around or after this arrival. An old OFP or one with no generation time never does: the pilot can still
    /// start the leg by hand, and refueling or departure prep still detect it.
    /// </summary>
    private static bool IsFreshNextLeg(SimBriefPlan plan, string? landedAirportIcao, DateTimeOffset arrivedAt)
    {
        string arrIcao = (landedAirportIcao ?? "").Trim();
        return arrIcao.Length == 4 &&
               plan.Origin.Equals(arrIcao, StringComparison.OrdinalIgnoreCase) &&
               !plan.Destination.Equals(arrIcao, StringComparison.OrdinalIgnoreCase) &&
               plan.GeneratedUtc is { } generated && generated >= arrivedAt - TimeSpan.FromMinutes(20);
    }

    private static string PlanKey(SimBriefPlan p) =>
        $"{p.RequestId}|{p.GeneratedUtc?.ToUnixTimeSeconds()}|{p.Origin}>{p.Destination}";

    private static double? MaxSignal(Snapshot s, DateTimeOffset now, params string[] names)
    {
        double? max = null;
        foreach (string n in names)
        {
            if (s.Read(n, now) is { } v && double.IsFinite(v))
                max = max is null ? v : Math.Max(max.Value, v);
        }
        return max;
    }
}
