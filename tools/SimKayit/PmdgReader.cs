using System.Runtime.InteropServices;

/// <summary>
/// A second SimConnect client that only asks for PMDG's data broadcast. The imports below are all there are: no
/// event is transmitted and no data is set, and PMDG's control area is never opened.
/// </summary>
public sealed class PmdgReader(
    PmdgLayout layout,
    string dataName = "PMDG_NG3_Data",
    uint dataId = 0x4E473331,
    uint dataDefinition = 0x4E473332) : IDisposable
{
    private const uint RequestId = 1;
    private const uint PeriodOnSet = 3, FlagChanged = 1;
    private static bool resolverSet;

    private nint connection;
    private DateTime nextAttempt;

    public string ProfileDataName => dataName;
    public int Packets { get; private set; }
    public int Errors { get; private set; }
    public bool Connected => connection != 0;

    public static void UseLibrary(string path)
    {
        if (resolverSet) return;
        nint library = NativeLibrary.Load(path);
        NativeLibrary.SetDllImportResolver(typeof(PmdgReader).Assembly,
            (name, _, _) => name == "SimConnect.dll" ? library : 0);
        resolverSet = true;
    }

    /// <summary>Newest data block since the last call, or null.</summary>
    public byte[]? Poll()
    {
        if (connection == 0)
        {
            if (DateTime.UtcNow < nextAttempt) return null;
            nextAttempt = DateTime.UtcNow.AddSeconds(5);
            if (Native.Open(out connection, "CheckerenList SimKayit", 0, 0, 0, 0) < 0) { connection = 0; return null; }
            if (Native.Map(connection, dataName, dataId) < 0 ||
                Native.Add(connection, dataDefinition, 0, (uint)layout.Size, 0, uint.MaxValue) < 0 ||
                Native.Request(connection, dataId, RequestId, dataDefinition, PeriodOnSet, FlagChanged, 0, 0, 0) < 0)
            {
                Dispose();
                return null;
            }
        }

        byte[]? latest = null;
        for (int i = 0; i < 1024 && connection != 0; i++)
        {
            if (Native.Next(connection, out var packet, out uint size) < 0) break;
            if (packet == 0 || size < 12) continue;
            switch (Marshal.ReadInt32(packet, 8))
            {
                case 1: Errors++; break;
                case 3: Dispose(); break;
                case 16 when size >= 40 + layout.Size && Marshal.ReadInt32(packet, 12) == RequestId:
                    latest = new byte[layout.Size];
                    Marshal.Copy(packet + 40, latest, 0, latest.Length);
                    Packets++;
                    break;
            }
        }
        return latest;
    }

    public void Dispose()
    {
        if (connection != 0) _ = Native.Close(connection);
        connection = 0;
    }

    private static class Native
    {
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_Open", CharSet = CharSet.Ansi)] internal static extern int Open(out nint handle, string name, nint window, uint msg, nint ev, uint config);
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_Close")] internal static extern int Close(nint h);
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_MapClientDataNameToID", CharSet = CharSet.Ansi)] internal static extern int Map(nint h, string name, uint id);
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_AddToClientDataDefinition")] internal static extern int Add(nint h, uint definition, uint offset, uint size, float epsilon, uint datum);
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_RequestClientData")] internal static extern int Request(nint h, uint clientData, uint request, uint definition, uint period, uint flags, uint origin, uint interval, uint limit);
        [DllImport("SimConnect.dll", EntryPoint = "SimConnect_GetNextDispatch")] internal static extern int Next(nint h, out nint data, out uint size);
    }
}
