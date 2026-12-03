namespace CheckerenList.Sim;

/// <summary>
/// The few values CheckerenList takes from the PMDG 737's data broadcast. The aircraft does not mirror these into
/// standard SimVars. A profile asks for one with a "var" such as "PMDG:fastenBelts".
/// Offsets are positions in the PMDG_NG3_Data block of PMDG's published SDK (checked on 29.11.2026 against the header
/// installed with the PMDG 737-800; the header itself is PMDG's and is not part of this project).
/// The broadcast only exists when 737_Options.ini has [SDK] EnableDataBroadcast=1.
/// </summary>
public static class PmdgNg3
{
    public const string Prefix = "PMDG:";
    public const string DataName = "PMDG_NG3_Data";
    public const uint DataId = 0x4E473331, DataDefinition = 0x4E473332;
    public const int Size = 916;

    private const int IrsMode = 11, Autobrake = 487, FastenBelts = 219, WindowHeat = 230, ApuSelector = 379,
        GearTransit = 500, GearLocked = 503, GearLever = 506, AircraftModel = 654;
    private const int McpSpeed = 420, McpSpeedBlank = 424, McpHeading = 428, McpAltitude = 430, McpPowered = 457,
        FmcV1 = 621, FmcVr = 622, FmcV2 = 623, FmcLandingFlaps = 624, FmcLandingVref = 625;

    /// <summary>A block PMDG has not written yet is all zeroes, which would read as "everything off".</summary>
    public static bool Written(byte[] block) => block.Length >= Size && BitConverter.ToUInt16(block, AircraftModel) != 0;

    /// <summary>False when this block cannot answer: unknown name, nothing written yet, or no honest value.</summary>
    public static bool TryRead(string variable, byte[] block, out double value)
    {
        value = 0;
        if (!variable.StartsWith(Prefix, StringComparison.Ordinal) || !Written(block)) return false;
        switch (variable[Prefix.Length..])
        {
            case "windowHeat1": value = block[WindowHeat]; return true;
            case "windowHeat2": value = block[WindowHeat + 1]; return true;
            case "windowHeat3": value = block[WindowHeat + 2]; return true;
            case "windowHeat4": value = block[WindowHeat + 3]; return true;
            // The shared 737 checklist counts these two in steps of ten, like the iFly's own switches.
            case "irs1": value = block[IrsMode] * 10; return true; // 0 OFF, 10 ALIGN, 20 NAV, 30 ATT
            case "irs2": value = block[IrsMode + 1] * 10; return true;
            case "autobrake": value = block[Autobrake] * 10; return true; // 0 RTO, 10 OFF, 20..40 = 1..3, 50 MAX
            case "apuSelector": value = block[ApuSelector]; return true; // 0 OFF, 1 ON, 2 START
            case "mcpSpeed":
                if (block[McpPowered] != 1 || block[McpSpeedBlank] != 0) return false;
                value = BitConverter.ToSingle(block, McpSpeed);
                return value is >= 10 and <= 500; // Below 10 the SDK reports Mach, not knots.
            case "mcpHeading":
                value = BitConverter.ToUInt16(block, McpHeading);
                return block[McpPowered] == 1 && value <= 360;
            case "mcpAltitude":
                value = BitConverter.ToUInt16(block, McpAltitude);
                return block[McpPowered] == 1 && value <= 50000;
            case "fmcV1": value = block[FmcV1]; return value > 0;
            case "fmcVr": value = block[FmcVr]; return value > 0;
            case "fmcV2": value = block[FmcV2]; return value > 0;
            case "fmcLandingFlaps": value = block[FmcLandingFlaps]; return value > 0;
            case "fmcLandingVref": value = block[FmcLandingVref]; return value > 0;
            case "fastenBelts": // 0 OFF, 1 AUTO, 2 ON. In AUTO the switch does not say whether the signs are lit.
                if (block[FastenBelts] == 1) return false;
                value = block[FastenBelts] == 2 ? 1 : 0;
                return true;
            case "gearDown": // 1 = three green. With the lever down and every gear light dark there is no power.
                bool Lit(int at) => block[at] != 0 || block[at + 1] != 0 || block[at + 2] != 0;
                if (block[GearLocked] != 0 && block[GearLocked + 1] != 0 && block[GearLocked + 2] != 0 &&
                    block[GearLever] == 2 && !Lit(GearTransit)) { value = 1; return true; }
                return block[GearLever] != 2 || Lit(GearLocked) || Lit(GearTransit);
            default: return false;
        }
    }
}
