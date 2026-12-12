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

namespace BetterRimworlds.BelkoProtocol;

/// Explicit operational states for an installed Belko confinement implant.
/// Operational state is kept separate from the permanent Hediff itself.
public enum BelkoImplantState
{
    Dormant = 0,
    Armed = 1,
    Incapacitating = 2,
    TerminalViolation = 3,
    TransportSuspension = 4
}
