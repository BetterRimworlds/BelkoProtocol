/*
 * This file is part of BelkoProtocol, a Better Rimworlds Project.
 *
 * Copyright © 2026 Theodore R. Smith
 * Author: Theodore R. Smith <hopeseekr@gmail.com>
 *   GPG Fingerprint: D8EA 6E4D 5952 159D 7759  2BB4 EEB6 CE72 F441 EC41
 *   https://github.com/BetterRimworlds/BelkoProtocol/
 *
 * This file is licensed under the CC BY-ND License.
 */

using System.IO;
using Verse;

namespace BetterRimworlds.BelkoProtocol;

internal static class LaborTrace
{
    private static bool reportedWriteFailure;

    internal const int IntervalTicks = 1250;

    internal static void Write(string message)
    {
        ContractUtility.DebugLog(message);

        try
        {
            string path = Path.Combine(GenFilePaths.SaveDataFolderPath, "LaborTrace.log");
            File.AppendAllText(path, $"{DateTime.Now:O} {message}{Environment.NewLine}");
        }
        catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
        {
            if (!reportedWriteFailure)
            {
                reportedWriteFailure = true;
                Log.Warning($"[BelkoProtocol] Could not write LaborTrace.log: {ex.Message}");
            }
        }
    }
}
