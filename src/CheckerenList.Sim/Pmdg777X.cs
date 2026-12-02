namespace CheckerenList.Sim;

/// <summary>
/// Read-only decoder for PMDG 777's PMDG_777X_Data broadcast block (offsets computed from PMDG_777X_SDK.h installed
/// with PMDG 777-300ER / 777F). Never opens PMDG_777X_Control. Requires [SDK] EnableDataBroadcast=1 in 777_Options.ini.
/// </summary>
public static class Pmdg777X
{
    public const string Prefix = "PMDG777:";
    public const string DataName = "PMDG_777X_Data";
    public const uint DataId = 0x504D4447, DataDefinition = 0x504D4448;
    public const int Size = 684;

    private const int
        AdiruSwOn = 28,
        BatterySwOn = 37,
        ApuSelector = 41,
        EmerLightsSelector = 67,  // 0 OFF, 1 ARMED, 2 ON
        WindowHeatSwOn = 71,      // bool[4]
        SeatBeltsSelector = 99,   // 0 OFF, 1 AUTO, 2 ON
        LandingLightsSwOn = 109,  // bool[3]: Left, Right, Nose
        BeaconSwOn = 112,
        WingLightSwOn = 115,
        StrobeSwOn = 119,
        FuelPumpFwdSw = 148,      // bool[2], followed by Aft bool[2] (150) and Ctr bool[2] (152)
        WingAntiIceSw = 170,      // 0 OFF, 1 AUTO, 2 ON
        EngAntiIceSw = 171,       // uchar[2]: 0 OFF, 1 AUTO, 2 ON
        PackSwAuto = 173,         // bool[2]
        ApuBleedSwAuto = 194,
        GearLever = 212,          // 0 UP, 1 DOWN
        AutobrakeSelector = 222,  // 0 RTO, 1 OFF, 2 DISARM, 3..7 = 1..MAX AUTO
        DspChklSw = 380,          // momentary CHKL pushbutton
        SpeedbrakeLever = 420,    // 0 DOWN, 25 ARMED, 26..100 DEPLOYED
        FlapsLever = 421,         // 0 UP, 1=1, 2=5, 3=15, 4=20, 5=25, 6=30
        FuelControlRun = 422,     // bool[2]
        ParkingBrakeOn = 424,
        XpdrModeSel = 449,        // 0 STBY, 1 ALT RPTG OFF, 2 XPNDR, 3 TA ONLY, 4 TA/RA
        AileronTrimSw = 457,      // 0 LWD, 1 NEUTRAL, 2 RWD
        RudderTrimKnob = 458,     // 0 NL, 1 NEUTRAL, 2 NR
        CockpitDoorOpen = 483,    // bool: true when open, false when closed
        IrsAligned = 512,
        EfisDisplay = 536,        // uchar[6]: 7 == CHKL on any of the 6 DUs
        AircraftModel = 542,      // 1..6 when written, 0 when empty
        ApuRunning = 586,
        EclComplete = 588;        // bool[10]: 0 PREFLIGHT .. 9 SECURE

    private const byte EfisDisplayChkl = 7;
    public const int EclChecklistCount = 10;

    /// <summary>An unwritten PMDG 777 block has AircraftModel == 0.</summary>
    public static bool Written(byte[] block) => block.Length >= Size && block[AircraftModel] != 0;

    public static bool TryRead(string variable, byte[] block, out double value)
    {
        value = 0;
        if (!variable.StartsWith(Prefix, StringComparison.Ordinal) || !Written(block)) return false;
        string name = variable[Prefix.Length..];
        if (name.StartsWith("eclComplete", StringComparison.Ordinal) &&
            int.TryParse(name["eclComplete".Length..], out int eclIndex) &&
            eclIndex is >= 0 and < EclChecklistCount)
        {
            value = block[EclComplete + eclIndex] != 0 ? 1 : 0;
            return true;
        }
        switch (name)
        {
            case "adiru": value = block[AdiruSwOn] != 0 ? 1 : 0; return true;
            case "irsAligned": value = block[IrsAligned] != 0 ? 1 : 0; return true;
            case "battery": value = block[BatterySwOn] != 0 ? 1 : 0; return true;
            case "apuSelector": value = block[ApuSelector]; return true; // 0 OFF, 1 ON, 2 START
            case "apuRunning": value = block[ApuRunning] != 0 ? 1 : 0; return true;
            case "emerLights": value = block[EmerLightsSelector]; return true; // 0 OFF, 1 ARMED, 2 ON
            case "windowHeat1": value = block[WindowHeatSwOn] != 0 ? 1 : 0; return true;
            case "windowHeat2": value = block[WindowHeatSwOn + 1] != 0 ? 1 : 0; return true;
            case "windowHeat3": value = block[WindowHeatSwOn + 2] != 0 ? 1 : 0; return true;
            case "windowHeat4": value = block[WindowHeatSwOn + 3] != 0 ? 1 : 0; return true;
            case "seatBelts": // 0 OFF, 1 AUTO, 2 ON; AUTO does not state whether signs are illuminated, but selector >= 1 means AUTO/ON
                value = block[SeatBeltsSelector];
                return true;
            case "landingLights":
                value = (block[LandingLightsSwOn] != 0 || block[LandingLightsSwOn + 1] != 0 || block[LandingLightsSwOn + 2] != 0) ? 1 : 0;
                return true;
            case "beacon": value = block[BeaconSwOn] != 0 ? 1 : 0; return true;
            case "wingLight": value = block[WingLightSwOn] != 0 ? 1 : 0; return true;
            case "strobe": value = block[StrobeSwOn] != 0 ? 1 : 0; return true;
            case "fuelPumpsAny":
                value = (block[FuelPumpFwdSw] != 0 || block[FuelPumpFwdSw + 1] != 0 ||
                         block[FuelPumpFwdSw + 2] != 0 || block[FuelPumpFwdSw + 3] != 0 ||
                         block[FuelPumpFwdSw + 4] != 0 || block[FuelPumpFwdSw + 5] != 0) ? 1 : 0;
                return true;
            case "antiIce":
            {
                byte w = block[WingAntiIceSw], e1 = block[EngAntiIceSw], e2 = block[EngAntiIceSw + 1];
                value = (w == 0 && e1 == 0 && e2 == 0) ? 0
                    : (w == 1 && e1 == 1 && e2 == 1) ? 1
                    : (w == 2 || e1 == 2 || e2 == 2) ? 2 : 3;
                return true;
            }
            case "pack1": value = block[PackSwAuto] != 0 ? 1 : 0; return true;
            case "pack2": value = block[PackSwAuto + 1] != 0 ? 1 : 0; return true;
            case "apuBleed": value = block[ApuBleedSwAuto] != 0 ? 1 : 0; return true;
            case "gearLever": value = block[GearLever]; return true; // 0 UP, 1 DOWN
            case "autobrake": value = block[AutobrakeSelector]; return true; // 0 RTO, 1 OFF, 2 DISARM, 3..7 = 1..MAX
            case "chklSw": value = block[DspChklSw] != 0 ? 1 : 0; return true;
            case "speedbrakeArmed": value = block[SpeedbrakeLever] == 25 ? 1 : 0; return true;
            case "flapsLever": value = block[FlapsLever]; return true; // 0 UP, 1=1, 2=5, 3=15, 4=20, 5=25, 6=30
            case "fuelControl1": value = block[FuelControlRun] != 0 ? 1 : 0; return true;
            case "fuelControl2": value = block[FuelControlRun + 1] != 0 ? 1 : 0; return true;
            case "parkBrake": value = block[ParkingBrakeOn] != 0 ? 1 : 0; return true;
            case "xpdrMode": value = block[XpdrModeSel]; return true; // 0 STBY .. 4 TA/RA
            case "trimNeutral": value = (block[AileronTrimSw] == 1 && block[RudderTrimKnob] == 1) ? 1 : 0; return true;
            case "cockpitDoorClosed": value = block[CockpitDoorOpen] == 0 ? 1 : 0; return true;
            case "eclOpen":
                value = (block[EfisDisplay] == EfisDisplayChkl || block[EfisDisplay + 1] == EfisDisplayChkl ||
                         block[EfisDisplay + 2] == EfisDisplayChkl || block[EfisDisplay + 3] == EfisDisplayChkl ||
                         block[EfisDisplay + 4] == EfisDisplayChkl || block[EfisDisplay + 5] == EfisDisplayChkl) ? 1 : 0;
                return true;
            default: return false;
        }
    }
}
