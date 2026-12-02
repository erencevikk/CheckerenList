using System.IO;
using System.Text.Json;
using CheckerenList.Core;

namespace CheckerenList.App;

/// <summary>Keeps the flight in progress on disk, so a restarted app can finish the arrival. Stays on this PC.</summary>
public sealed class FlightStore
{
    private DateTimeOffset written;
    private string writtenWhat = "";

    public static FlightState? Load(bool example)
    {
        try
        {
            string file = AppPaths.SavedFlight(example);
            return File.Exists(file) ? JsonSerializer.Deserialize<FlightState>(File.ReadAllText(file)) : null;
        }
        catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
        {
            Log.Write("saved flight load", e);
            return null;
        }
    }

    /// <summary>At once when a checklist opens or finishes, otherwise every few seconds.</summary>
    public void Save(FlightState state)
    {
        string what = $"{state.Open}|{state.CardOpened}|{string.Join(",", state.Completed)}|{state.HasFlown}|{state.Arrived}";
        if (what == writtenWhat && (state.Saved - written).Duration() < TimeSpan.FromSeconds(3)) return;
        try
        {
            Directory.CreateDirectory(AppPaths.Data);
            string file = AppPaths.SavedFlight(state.Replay), temp = file + ".tmp";
            File.WriteAllText(temp, JsonSerializer.Serialize(state));
            File.Move(temp, file, true);   // never a half-written file, even if the app dies here
            written = state.Saved;
            writtenWhat = what;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write("saved flight", e); }
    }

    public void Clear(bool example)
    {
        writtenWhat = "";
        try
        {
            string file = AppPaths.SavedFlight(example);
            if (File.Exists(file)) File.Delete(file);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Log.Write("saved flight clear", e); }
    }
}
