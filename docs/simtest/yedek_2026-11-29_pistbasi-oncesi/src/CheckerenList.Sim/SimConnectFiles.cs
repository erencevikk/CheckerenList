// Reused from PilotPing 1.0.6 (installer/SimConnectFiles.cs); only the namespace differs.
using System;
using System.Collections.Generic;
using System.IO;

namespace CheckerenList.Sim
{
    internal static class SimConnectFiles
    {
        private const string FileName = "SimConnect.dll";

        internal static IEnumerable<string> InstalledCandidates(bool includeCompanions)
        {
            foreach (var root in new[] { Environment.GetEnvironmentVariable("MSFS2024_SDK"),
                Environment.GetEnvironmentVariable("MSFS_SDK"), @"C:\MSFS 2024 SDK", @"C:\MSFS SDK" })
                if (!string.IsNullOrWhiteSpace(root) && Path.IsPathRooted(root))
                    yield return Path.Combine(root, "SimConnect SDK", "lib", FileName);

            foreach (var drive in DriveInfo.GetDrives())
            {
                if (drive.DriveType != DriveType.Fixed || !drive.IsReady) continue;
                string root = drive.RootDirectory.FullName;
                yield return Path.Combine(root, "XboxGames", "Microsoft Flight Simulator 2024", "Content", FileName);
                yield return Path.Combine(root, "XboxGames", "Microsoft Flight Simulator", "Content", FileName);
                foreach (string steam in new[] { @"SteamLibrary\steamapps\common", @"Program Files (x86)\Steam\steamapps\common" })
                {
                    yield return Path.Combine(root, steam, "MicrosoftFlightSimulator2024", FileName);
                    yield return Path.Combine(root, steam, "MicrosoftFlightSimulator", FileName);
                }
                if (!includeCompanions) continue;
                yield return Path.Combine(root, @"Program Files\FenixSim A320\deps", FileName);
                yield return Path.Combine(root, @"BeyondATC\BeyondATC_Data\Plugins\x86_64", FileName);
                yield return Path.Combine(root, "FSUIPC7", FileName);
            }
            string local = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            if (includeCompanions && !string.IsNullOrWhiteSpace(local))
                yield return Path.Combine(local, @"Programs\BeyondATC\BeyondATC_Data\Plugins\x86_64", FileName);
        }

        internal static bool IsX64Dll(string path)
        {
            try
            {
                using (var reader = new BinaryReader(File.OpenRead(path)))
                {
                    if (reader.BaseStream.Length < 88 || reader.ReadUInt16() != 0x5A4D) return false;
                    reader.BaseStream.Position = 0x3C;
                    int header = reader.ReadInt32();
                    if (header < 64 || header > reader.BaseStream.Length - 24) return false;
                    reader.BaseStream.Position = header;
                    if (reader.ReadUInt32() != 0x4550 || reader.ReadUInt16() != 0x8664) return false;
                    reader.BaseStream.Position = header + 22;
                    return (reader.ReadUInt16() & 0x2000) != 0;
                }
            }
            catch (IOException) { return false; }
            catch (UnauthorizedAccessException) { return false; }
        }

        internal static bool Provision(string previousInstall, string stage, IEnumerable<string> localCandidates)
        {
            string target = Path.Combine(stage, FileName);
            if (File.Exists(target)) return IsX64Dll(target);
            string previous = Path.Combine(previousInstall, FileName);
            if (IsX64Dll(previous))
            {
                File.Copy(previous, target);
                return true;
            }
            foreach (string candidate in localCandidates)
            {
                if (!IsX64Dll(candidate)) continue;
                File.Copy(candidate, target);
                return true;
            }
            return false;
        }
    }
}
