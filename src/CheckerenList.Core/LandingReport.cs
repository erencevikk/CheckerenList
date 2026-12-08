using System.Globalization;
using System.Text;

namespace CheckerenList.Core;

public sealed record LandingContact(double RateFpm, double IasKt, double PitchDeg, double BankDeg,
    double Latitude, double Longitude, double HeadingDeg, double TrackDeg, double? PeakG, double? WindFromDeg, double? WindKt)
{
    public double GroundSpeedKt { get; init; }
}

public sealed record LandingRunway(string Airport, string Ident, double Latitude, double Longitude,
    double HeadingDeg, double LengthM, double WidthM, double DisplacedThresholdM);

public sealed record LandingComponent(string Name, int Weight, double? Points);
public sealed record LandingReplayFrame(double Seconds, double Latitude, double Longitude, double AglFt, double IasKt, double VsFpm, double G, bool OnGround);

public sealed record ChecklistDebrief(int CompletedLists, int TotalLists, int VerifiedItems, int PilotItems, int Mismatches)
{
    public int VoiceItems { get; init; }
    public int SkippedItems { get; init; }
    public bool AllRequiredCompleted { get; init; }
    public string[] CompletedNames { get; init; } = [];
    public string[] SkippedNames { get; init; } = [];
}

public sealed record LandingAssessment(string Category, int? Score, string? Runway, double? ThresholdM,
    double? CenterlineM, double? AlignmentDeg, double? PeakG, LandingComponent[] Components)
{
    public LandingRunway? Geometry { get; init; }
    public int? BaseScore { get; init; }
    public int WindBonus { get; init; }
    public double? FlightPathAngle { get; init; }
    public double? CrosswindKt { get; init; }
    public double? HeadwindKt { get; init; }

    public string MainIssue(bool tr) => MainIssue(tr ? "tr" : "en");

    public string MainIssue(string? language)
    {
        var culture = I18n.Culture(language);
        if (Runway is null) return I18n.T(language, "Pist eşleşmesi belirsiz", "Runway match uncertain");
        if (Geometry is { } r && Math.Abs(CenterlineM ?? 0) > r.WidthM / 2)
            return I18n.F(language,
                "Pist dışında touchdown · centerline'dan {0:F1} m",
                "Touchdown outside runway · {0:F1} m off centerline",
                Math.Abs(CenterlineM!.Value));
        var missing = Components.Select((c, i) => (c, i)).Where(x => x.c.Points is null).Select(x => ComponentLabel(x.i, language)).ToArray();
        if (missing.Length > 0) return I18n.T(language, "Eksik ölçüm · ", "Missing measurements · ") + string.Join(", ", missing);
        if (Geometry is { } geometry && ThresholdM > 0.6 * (geometry.LengthM - geometry.DisplacedThresholdM))
            return I18n.F(language,
                "Geç touchdown · threshold'dan {0:F0} m",
                "Late touchdown · {0:F0} m from threshold",
                ThresholdM);
        var loss = Components.Select((c, i) => (Points: c.Weight - c.Points!.Value, Index: i)).OrderByDescending(x => x.Points).FirstOrDefault();
        return loss.Points < 0.1
            ? ""
            : I18n.T(language, "En büyük puan kaybı · ", "Largest deduction · ") + ComponentLabel(loss.Index, language) + $" −{loss.Points.ToString("F1", culture)}";
    }

    public static string ComponentLabel(int index, bool tr) => ComponentLabel(index, tr ? "tr" : "en");

    public static string ComponentLabel(int index, string? language) => index switch
    {
        0 => I18n.T(language, "Dikey hız", "Vertical speed"),
        1 => I18n.T(language, "G kuvveti", "G-force"),
        2 => I18n.T(language, "Touchdown bölgesi", "Touchdown zone"),
        3 => "Centerline",
        4 => I18n.T(language, "Burun hizası", "Nose alignment"),
        5 => I18n.T(language, "Yatış (Bank)", "Bank"),
        6 => I18n.T(language, "Yunuslama (Pitch)", "Pitch"),
        _ => ""
    };
}

/// <summary>
/// PilotPing's 7-component /100 TouchdownFX landing scorer (VS 30, G 15, TDZ 15, Centerline 10, Alignment 10, Bank 10, Pitch 10)
/// with runway geometry matching, crosswind allowance, wind bonus and safety penalties.
/// </summary>
public static class LandingAnalysis
{
    public static double Angle(double angle) => ((angle + 180) % 360 + 360) % 360 - 180;

    public static double DistanceNm(double lat1, double lon1, double lat2, double lon2)
    {
        const double rNm = 3440.065;
        double dLat = (lat2 - lat1) * Math.PI / 180;
        double dLon = Angle(lon2 - lon1) * Math.PI / 180;
        double a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2) +
                   Math.Cos(lat1 * Math.PI / 180) * Math.Cos(lat2 * Math.PI / 180) * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
        return 2 * rNm * Math.Atan2(Math.Sqrt(a), Math.Sqrt(Math.Max(0, 1 - a)));
    }

    public static LandingAssessment Assess(LandingContact c, IReadOnlyList<LandingRunway> runways, string? aircraft = null)
    {
        var (category, idealRate, maxRate, pitchLimit) = AircraftBand(aircraft, c.IasKt) switch
        {
            < 70 => ("LIGHT", 80, 400, 5),
            < 110 => ("TURBOPROP", 120, 500, 5),
            < 155 => ("AIRLINER", 180, 600, 7),
            _ => ("HEAVY", 240, 600, 7)
        };
        var runway = FindRunway(c, runways);
        double? alignment = runway is { } r && double.IsFinite(c.HeadingDeg) ? Angle(c.HeadingDeg - r.Runway.HeadingDeg) : null;
        double? zone = null;
        double? distanceFraction = null;
        if (runway is { } strip)
        {
            double lda = strip.Runway.LengthM - strip.Runway.DisplacedThresholdM;
            double end = Math.Min(914, lda / 2);
            double aim = lda switch { <= 800 => 150, <= 1200 => 250, <= 2400 => 300, _ => 400 };
            double tolerance = category == "LIGHT" ? 150 : 100;
            zone = strip.Along < 0 ? 0 : strip.Along < aim
                ? Falloff(aim - strip.Along, tolerance, Math.Max(aim, tolerance + 1))
                : Falloff(strip.Along, aim + tolerance, Math.Max(end, aim + tolerance + 1));
            distanceFraction = strip.Along / Math.Max(1, lda);
        }
        double bankAllowance = 1;
        double? crosswindKt = null, headwindKt = null;
        if (runway is { } windRunway && c.WindFromDeg is { } windFrom && c.WindKt is { } windSpeed)
        {
            double crosswind = windSpeed * Math.Sin(Angle(windFrom - windRunway.Runway.HeadingDeg) * Math.PI / 180);
            crosswindKt = crosswind;
            headwindKt = windSpeed * Math.Cos(Angle(windFrom - windRunway.Runway.HeadingDeg) * Math.PI / 180);
            if (double.IsFinite(c.BankDeg) && Math.Abs(crosswind) >= 5 && -Math.Sign(c.BankDeg) == Math.Sign(crosswind)) bankAllowance = 3;
        }
        LandingComponent[] components =
        [
            Component("VS", 30, double.IsFinite(c.RateFpm) && c.RateFpm < 0 ? Falloff(-c.RateFpm, idealRate, maxRate) : null),
            Component("G", 15, c.PeakG is > 0 and var g ? Falloff(g, 1.2, 1.5) : null),
            Component("TDZ", 15, zone),
            Component("Centerline", 10, runway is { } center ? Falloff(Math.Abs(center.Cross), 1, 20) : null),
            Component("Alignment", 10, alignment is { } a ? Falloff(Math.Abs(a), 0.5, 5) : null),
            Component("Bank", 10, double.IsFinite(c.BankDeg) ? Falloff(Math.Abs(c.BankDeg), bankAllowance, 10) : null),
            Component("Pitch", 10, double.IsFinite(c.PitchDeg) ? Falloff(Math.Max(3 - c.PitchDeg, c.PitchDeg - pitchLimit), 0, 5) : null)
        ];
        double? rawScore = double.IsFinite(c.IasKt) && c.IasKt > 0 && components.All(x => x.Points.HasValue)
            ? components.Sum(x => x.Points!.Value) : null;
        double penalty = (0.4 + 0.6 * Falloff(Math.Abs(alignment ?? 0), 5, 15))
            * (0.5 + 0.5 * Falloff(Math.Abs(runway?.Cross ?? 0), 20, 40))
            * (0.5 + 0.5 * Falloff(Math.Abs(c.BankDeg), 5, 10))
            * (0.4 + 0.6 * Falloff(c.PeakG ?? 0, 1.5, 2.5))
            * (0.4 + 0.6 * Falloff(distanceFraction ?? 0, 0.6, 0.8));
        static int Round(double value) => (int)Math.Round(value, MidpointRounding.AwayFromZero);
        int? score = rawScore is { } raw ? Round(raw * penalty) : null;
        int bonus = rawScore is >= 60 && crosswindKt is { } xw && headwindKt is { } hw
            ? Round(10 * Math.Pow(1 - Falloff(Math.Abs(xw), 5, 30), 1.6) +
                3 * (1 - Falloff(-hw, 3, 15)) + 2 * (1 - Falloff(c.WindKt ?? 0, 25, 45))) : 0;
        return new(category, score, runway is { } match ? $"{match.Runway.Airport} {match.Runway.Ident}" : null,
            runway?.Along, runway?.Cross, alignment, c.PeakG, components)
        {
            Geometry = runway?.Runway,
            BaseScore = rawScore is { } b ? Round(b) : null,
            WindBonus = bonus,
            FlightPathAngle = c.GroundSpeedKt > 0 && double.IsFinite(c.RateFpm) && c.RateFpm < 0
                ? Math.Atan2(c.RateFpm, c.GroundSpeedKt * 6076.11549 / 60) * 180 / Math.PI : null,
            CrosswindKt = crosswindKt,
            HeadwindKt = headwindKt
        };
    }

    private static double AircraftBand(string? aircraft, double ias)
    {
        if (string.IsNullOrWhiteSpace(aircraft)) return ias;
        string model = aircraft.ToUpperInvariant().Replace(" ", "").Replace("-", "");
        if (new[] { "A30", "A310", "A33", "A34", "A35", "A38", "B747", "B767", "B777", "B787", "BOEING747",
            "BOEING767", "BOEING777", "BOEING787", "PMDG777", "PMDG747" }.Any(model.Contains)) return 160;
        if (new[] { "A22", "A318", "A319", "A320", "A321", "B717", "B727", "B737", "737MAX", "B757", "BOEING737",
            "BOEING757", "PMDG737", "IFLY737", "E170", "E175", "E190", "E195", "CRJ", "MD80" }.Any(model.Contains)) return 140;
        if (new[] { "TBM", "ATR", "DASH8", "Q400", "PC12", "KINGAIR", "C208", "CARAVAN" }.Any(model.Contains)) return 100;
        if (new[] { "C152", "C172", "CESSNA152", "CESSNA172", "PA28", "DA40", "DA42", "SR22" }.Any(model.Contains)) return 65;
        return ias;
    }

    private static LandingComponent Component(string name, int weight, double? fraction) => new(name, weight, fraction * weight);
    private static double Falloff(double value, double full, double zero) => Math.Clamp((zero - value) / (zero - full), 0, 1);

    private static (LandingRunway Runway, double Along, double Cross)? FindRunway(LandingContact c, IReadOnlyList<LandingRunway> runways)
    {
        if (!double.IsFinite(c.TrackDeg)) return null;
        (LandingRunway Runway, double Along, double Cross)? best = null;
        double bestError = double.PositiveInfinity;
        const double metersPerDegree = Math.PI * 6371008.8 / 180;
        foreach (var runway in runways)
        {
            double angle = runway.HeadingDeg * Math.PI / 180;
            double north = (c.Latitude - runway.Latitude) * metersPerDegree;
            double east = Angle(c.Longitude - runway.Longitude) * metersPerDegree * Math.Cos(runway.Latitude * Math.PI / 180);
            double cross = east * Math.Cos(angle) - north * Math.Sin(angle);
            double along = east * Math.Sin(angle) + north * Math.Cos(angle) + runway.LengthM / 2;
            double headingError = Math.Abs(Angle(c.TrackDeg - runway.HeadingDeg));
            if (!(along >= -60 && along <= runway.LengthM + 30 && Math.Abs(cross) <= runway.WidthM / 2 + 45 && headingError <= 35))
                continue;
            double error = Math.Abs(cross) + headingError / 2 + Math.Max(0, -along);
            if (error >= bestError) continue;
            bestError = error;
            best = (runway, along - runway.DisplacedThresholdM, cross);
        }
        return best;
    }
}

/// <summary>Formats PilotPing's shareable landing &amp; flight report card enriched with CheckerenList's checklist score.</summary>
public static class LandingReportFormatter
{
    private const int BarLength = 10;

    public static string ScoreLabel(int score, bool tr) => ScoreLabel(score, tr ? "tr" : "en");

    public static string ScoreLabel(int score, string? language) => score switch
    {
        >= 90 => I18n.T(language, "Mükemmel", "Excellent"),
        >= 75 => I18n.T(language, "İyi", "Good"),
        >= 60 => I18n.T(language, "Kabul edilebilir", "Acceptable"),
        >= 40 => I18n.T(language, "Ortalamanın altında", "Below average"),
        >= 20 => I18n.T(language, "Zayıf", "Poor"),
        _ => I18n.T(language, "Tehlikeli", "Dangerous")
    };

    public static string ScoreMark(int score) => score switch
    {
        >= 90 => "🟢",
        >= 75 => "🔵",
        >= 60 => "🟡",
        >= 40 => "🟠",
        >= 20 => "🔴",
        _ => "⛔"
    };

    public static string Bar(double? points, int weight)
    {
        int filled = points is { } p && weight > 0 ? (int)Math.Round(Math.Clamp(p / weight, 0, 1) * BarLength, MidpointRounding.AwayFromZero) : 0;
        return new string('▰', filled) + new string('▱', BarLength - filled);
    }

    public static string Plain(JournalFlight flight, int landingIndex, bool tr) =>
        Plain(flight, landingIndex, tr ? "tr" : "en");

    public static string Plain(JournalFlight flight, int landingIndex, string? language)
    {
        var culture = I18n.Culture(language);
        string N(double value, string format) => value.ToString(format, culture).Replace('-', '−');
        var h = flight.Header;
        var l = landingIndex >= 0 && landingIndex < flight.Landings.Length ? flight.Landings[landingIndex] : flight.Landings.LastOrDefault();
        var a = l?.Assessment;

        var sb = new StringBuilder();
        string cs = string.IsNullOrWhiteSpace(h.Callsign) ? "CheckerenList" : h.Callsign;
        sb.Append("✈️ ").Append(I18n.T(language, "UÇUŞ & İNİŞ RAPORU · ", "FLIGHT & LANDING REPORT · ")).Append(cs).Append('\n');
        string dep = string.IsNullOrWhiteSpace(h.Departure) ? "—" : h.Departure;
        string arr = string.IsNullOrWhiteSpace(h.Arrival) ? "—" : h.Arrival;
        sb.Append(dep).Append(" → ").Append(arr);
        if (!string.IsNullOrWhiteSpace(h.Aircraft)) sb.Append(" · ").Append(h.Aircraft);
        sb.Append("\n\n");

        if (a?.Score is { } score)
        {
            sb.Append(ScoreMark(score)).Append(' ').Append($"{score}/100 · {ScoreLabel(score, language)}");
            if (a.WindBonus > 0) sb.Append(I18n.F(language, "  +{0} rüzgâr bonusu", "  +{0} wind bonus", a.WindBonus));
            sb.Append('\n');
        }
        var headline = new List<string>();
        if (a?.Runway is { } rwy) headline.Add(rwy);
        if (l?.Rate is { } vs && vs < 0) headline.Add(N(vs, "F0") + " fpm");
        if (a?.PeakG is { } g) headline.Add(N(g, "F2") + " G");
        if (l?.Ias is { } ias && ias > 0) headline.Add(N(ias, "F0") + " kt");
        if (headline.Count > 0) sb.Append(string.Join(" · ", headline)).Append('\n');

        if (a is not null)
        {
            sb.Append('\n').Append(I18n.T(language, "Puan dağılımı", "Score breakdown")).Append('\n');
            for (int i = 0; i < a.Components.Length; i++)
            {
                var comp = a.Components[i];
                string val = comp.Points is { } p ? $"{N(Math.Round(p, MidpointRounding.AwayFromZero), "F0")}/{comp.Weight}" : $"—/{comp.Weight}";
                sb.Append(Bar(comp.Points, comp.Weight)).Append(' ').Append(val).Append(" · ")
                  .Append(LandingAssessment.ComponentLabel(i, language)).Append('\n');
            }
            if (a.BaseScore is { } bs && a.Score is { } fin && bs != fin)
                sb.Append("⚠️ ").Append(I18n.F(language, "Güvenlik cezası: {0} → {1}", "Safety penalty: {0} → {1}", bs, fin)).Append('\n');
            if (a.MainIssue(language) is { Length: > 0 } issue)
                sb.Append("💡 ").Append(issue).Append('\n');

            var pos = new List<string>();
            if (a.ThresholdM is { } th) pos.Add(I18n.F(language, "threshold'dan {0} m", "{0} m past threshold", N(th, "F0")));
            if (a.CenterlineM is { } cl) pos.Add(I18n.F(language, "centerline'dan {0} m", "{0} m off centerline", N(Math.Abs(cl), "F1")));
            if (a.FlightPathAngle is { } fpa) pos.Add($"FPA {N(fpa, "F1")}°");
            if (a.CrosswindKt is { } xw && Math.Abs(xw) >= 1) pos.Add(I18n.F(language, "yan rüzgâr {0} kt", "crosswind {0} kt", N(Math.Abs(xw), "F0")));
            if (pos.Count > 0) sb.Append("Touchdown: ").Append(string.Join(" · ", pos)).Append('\n');
        }

        sb.Append('\n');
        int mins = (int)Math.Round(h.AirSeconds / 60);
        string dur = mins >= 60
            ? I18n.F(language, "{0} sa {1:D2} dk", "{0} h {1:D2} min", mins / 60, mins % 60)
            : I18n.F(language, "{0} dk", "{0} min", mins);
        sb.Append(I18n.T(language, "Uçuş: ", "Flight: ")).Append(dur);
        if (h.DistanceNm >= 1) sb.Append($" · {N(h.DistanceNm, "F0")} NM");
        sb.Append('\n');

        if (h.ChecklistsTotal > 0)
        {
            sb.Append(I18n.T(language, "Checklist karnesi: ", "Checklist debrief: "))
              .Append($"{h.ChecklistsDone}/{h.ChecklistsTotal} checklist");
            if (h.VerifiedItems > 0) sb.Append(I18n.F(language, " · {0} telemetri doğrulaması", " · {0} telemetry-verified", h.VerifiedItems));
            sb.Append(h.Mismatches == 0
                ? I18n.T(language, " · 0 uyuşmazlık ✓", " · 0 mismatches ✓")
                : I18n.F(language, " · {0} uyuşmazlık", " · {0} mismatch(es)", h.Mismatches));
            sb.Append('\n');
        }
        return sb.ToString().TrimEnd('\n');
    }

    public static JournalFlight CreateDemoFlight(DateTimeOffset now)
    {
        var runway = new LandingRunway("LTFJ", "06R", 40.898, 29.309, 47, 3000, 45, 0);
        const double metersPerDegree = Math.PI * 6371008.8 / 180;
        double heading = runway.HeadingDeg * Math.PI / 180, along = 385 - runway.LengthM / 2, cross = 0.9;
        double north = along * Math.Cos(heading) - cross * Math.Sin(heading);
        double east = along * Math.Sin(heading) + cross * Math.Cos(heading);
        var contact = new LandingContact(-168, 139, 4.2, -0.9, runway.Latitude + north / metersPerDegree,
            runway.Longitude + east / (metersPerDegree * Math.Cos(runway.Latitude * Math.PI / 180)), 47.4, 47.1, 1.14, 25, 8)
            { GroundSpeedKt = 141 };
        var assessment = LandingAnalysis.Assess(contact, [runway], "Airbus A320");
        var replay = Enumerable.Range(-25, 36).Select(s =>
            new LandingReplayFrame(s, contact.Latitude, contact.Longitude, s < 0 ? Math.Max(0, -s * 11.5) : 0, 142 - Math.Max(0, s) * 2.1,
                s < 0 ? -680 + (s + 25) * 18 : 0, s == 0 ? 1.14 : 1.0, s >= 0)).ToArray();
        var landing = new JournalLanding(now, -168, 139, 4.2, -0.9, assessment, replay);
        var header = new JournalHeader(Guid.NewGuid(), now.AddMinutes(-78), now, now, "LTFM", "LTFJ",
            "Fenix A320 (DEMO)", "THY1923", "VATSIM", "MSFS 2024", JournalState.Completed,
            312.4, 78 * 60, 1, -168, 1.14, assessment.Score)
        {
            Results = [new JournalResult(now, -168, assessment.Score)],
            ChecklistsDone = 11,
            ChecklistsTotal = 11,
            VerifiedItems = 28,
            Mismatches = 0,
            PilotItems = 16,
            VoiceItems = 14,
            CompletedChecklistNames = ["Cockpit preparation", "Before start", "After start", "Taxi", "Line up", "Approach", "Landing", "After landing", "Parking", "Securing the aircraft", "Turnaround"]
        };
        var demoTrack = new[]
        {
            (41.275, 28.752), (41.320, 28.810), (41.310, 28.940), (41.220, 29.060),
            (41.080, 29.120), (40.920, 29.080), (40.790, 29.090), (40.760, 29.155),
            (40.815, 29.210), (40.858, 29.258), (contact.Latitude, contact.Longitude)
        }.Select((p, idx) => new JournalPoint(now.AddMinutes(-78 + idx * 7.8), p.Item1, p.Item2)).ToArray();

        return new JournalFlight(header, demoTrack, [],
        [
            new(now.AddMinutes(-82), JournalMark.Parked),
            new(now.AddMinutes(-78), JournalMark.Takeoff),
            new(now.AddMinutes(-55), JournalMark.Cruise),
            new(now.AddMinutes(-22), JournalMark.Descent),
            new(now.AddMinutes(-8), JournalMark.Approach),
            new(now, JournalMark.Touchdown),
            new(now.AddMinutes(4), JournalMark.Finished)
        ], [landing]);
    }
}
