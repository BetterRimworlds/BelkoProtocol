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

using System.Collections.Generic;
using RimWorld;
using Verse;

namespace BetterRimworlds.BelkoProtocol;

/// Generates diverse humanlike prison populations for Belko penal colony contracts,
/// including probabilistic hardened-criminal distribution and strict medical validation
/// (excluding Blood Rot and Paralytic Abasia while preserving natural medical conditions).
public static class PrisonerGenerator
{
    private static readonly string[] OrdinaryPawnKindNames =
    {
        "SpaceRefugee",
        "SpaceRefugee_Clothed",
        "Villager",
        "Town_Councilman",
        "Town_Trader",
        "Town_Guard",
        "Drifter",
        "Tribesperson",
        "Empire_Common_Townsfolk",
        "Empire_Common_Trader"
    };

    private static readonly string[] HardenedPawnKindNames =
    {
        "Pirate",
        "Mercenary_Gunner",
        "Mercenary_Slasher",
        "Mercenary_Sniper",
        "Mercenary_Heavy",
        "Scavenger",
        "Drifter",
        "SpaceRefugee"
    };

    private static readonly string[] HardenedTraitNames =
    {
        "Bloodlust",
        "Psychopath",
        "Abrasive",
        "Brawler",
        "Pyromaniac",
        "Greedy",
        "Cannibal"
    };

    private static readonly string[] ProhibitedHediffNames =
    {
        "BloodRot",
        "Abasia"
    };

    public static List<Pawn> GeneratePrisoners(
        int count,
        Faction sponsorFaction,
        out int hardenedCriminalCount,
        out List<Pawn> hardenedPrisoners)
    {
        List<Pawn> result = new List<Pawn>(count);
        hardenedPrisoners = new List<Pawn>();

        float hardenedFraction = Rand.Range(0.10f, 0.20f);
        hardenedCriminalCount = GenMath.RoundRandom(count * hardenedFraction);
        if (hardenedCriminalCount > count)
        {
            hardenedCriminalCount = count;
        }

        List<PawnKindDef> ordinaryKinds = ResolveAvailableKinds(OrdinaryPawnKindNames, sponsorFaction);
        List<PawnKindDef> hardenedKinds = ResolveAvailableKinds(HardenedPawnKindNames, sponsorFaction);
        List<TraitDef> hardenedTraits = ResolveAvailableTraits(HardenedTraitNames);

        for (int i = 0; i < count; i++)
        {
            bool isHardened = i < hardenedCriminalCount;
            PawnKindDef kind = PickPawnKind(isHardened ? hardenedKinds : ordinaryKinds, sponsorFaction);

            PawnGenerationRequest request = new PawnGenerationRequest(
                kind: kind,
                faction: sponsorFaction,
                context: PawnGenerationContext.NonPlayer,
                forceGenerateNewPawn: true,
                allowDead: false,
                allowDowned: true,
                canGeneratePawnRelations: true,
                mustBeCapableOfViolence: isHardened,
                allowGay: true,
                allowPregnant: false,
                allowFood: true,
                allowAddictions: true,
                forbidAnyTitle: true,
                developmentalStages: DevelopmentalStage.Adult,
                dontGiveWeapon: true
            );

            Pawn pawn = PawnGenerator.GeneratePawn(request);
            if (pawn == null)
            {
                continue;
            }

            if (isHardened)
            {
                ApplyHardenedCriminalTraits(pawn, hardenedTraits);
                hardenedPrisoners.Add(pawn);
            }

            // Strictly remove prohibited conditions (BloodRot, Abasia) while preserving
            // all unrelated, naturally generated medical conditions.
            RemoveProhibitedMedicalConditions(pawn);

            // Ensure prisoners do not arrive armed.
            pawn.equipment?.DestroyAllEquipment();

            // Phase II: Every contract prisoner arrives with a sponsor-supplied Belko implant
            // initialized in a transport-safe state (no cost to receiving colony).
            BelkoImplantUtility.EnsureContractImplant(pawn, startSuspended: true);

            result.Add(pawn);
        }

        // Randomize ordering so hardened criminals are not identifiable by delivery order.
        result.Shuffle();
        return result;
    }

    private static List<PawnKindDef> ResolveAvailableKinds(string[] defNames, Faction sponsorFaction)
    {
        List<PawnKindDef> list = new List<PawnKindDef>();
        for (int i = 0; i < defNames.Length; i++)
        {
            PawnKindDef kind = DefDatabase<PawnKindDef>.GetNamedSilentFail(defNames[i]);
            if (kind != null && kind.RaceProps != null && kind.RaceProps.Humanlike)
            {
                list.Add(kind);
            }
        }

        if (sponsorFaction?.def?.basicMemberKind != null &&
            sponsorFaction.def.basicMemberKind.RaceProps != null &&
            sponsorFaction.def.basicMemberKind.RaceProps.Humanlike &&
            !list.Contains(sponsorFaction.def.basicMemberKind))
        {
            list.Add(sponsorFaction.def.basicMemberKind);
        }

        if (list.Count == 0 && PawnKindDefOf.SpaceRefugee != null)
        {
            list.Add(PawnKindDefOf.SpaceRefugee);
        }

        return list;
    }

    private static PawnKindDef PickPawnKind(List<PawnKindDef> pool, Faction sponsorFaction)
    {
        if (pool != null && pool.Count > 0)
        {
            return pool.RandomElement();
        }

        if (sponsorFaction?.def?.basicMemberKind != null)
        {
            return sponsorFaction.def.basicMemberKind;
        }

        return PawnKindDefOf.SpaceRefugee ?? PawnKindDefOf.Colonist;
    }

    private static List<TraitDef> ResolveAvailableTraits(string[] defNames)
    {
        List<TraitDef> traits = new List<TraitDef>();
        for (int i = 0; i < defNames.Length; i++)
        {
            TraitDef def = DefDatabase<TraitDef>.GetNamedSilentFail(defNames[i]);
            if (def != null)
            {
                traits.Add(def);
            }
        }

        return traits;
    }

    private static void ApplyHardenedCriminalTraits(Pawn pawn, List<TraitDef> hardenedTraits)
    {
        if (pawn?.story?.traits == null || hardenedTraits == null || hardenedTraits.Count == 0)
        {
            return;
        }

        // If the pawn already rolled a hardened criminal trait naturally, respect it.
        for (int i = 0; i < hardenedTraits.Count; i++)
        {
            if (pawn.story.traits.HasTrait(hardenedTraits[i]))
            {
                return;
            }
        }

        // Try to add 1 existing vanilla criminal-leaning trait if compatible with existing traits.
        List<TraitDef> shuffled = new List<TraitDef>(hardenedTraits);
        shuffled.Shuffle();

        for (int i = 0; i < shuffled.Count; i++)
        {
            TraitDef candidate = shuffled[i];
            if (CanAddTraitCleanly(pawn, candidate))
            {
                // Cap total traits at 3 so we don't overload the pawn's trait list.
                if (pawn.story.traits.allTraits.Count >= 3)
                {
                    Trait removable = pawn.story.traits.allTraits[pawn.story.traits.allTraits.Count - 1];
                    pawn.story.traits.RemoveTrait(removable);
                }

                pawn.story.traits.GainTrait(new Trait(candidate, 0, forced: false));
                return;
            }
        }
    }

    private static bool CanAddTraitCleanly(Pawn pawn, TraitDef candidate)
    {
        if (pawn?.story?.traits == null || candidate == null)
        {
            return false;
        }

        if (pawn.story.traits.HasTrait(candidate))
        {
            return false;
        }

        List<Trait> existing = pawn.story.traits.allTraits;
        for (int i = 0; i < existing.Count; i++)
        {
            Trait t = existing[i];
            if (t.def == candidate || candidate.ConflictsWith(t))
            {
                return false;
            }
        }

        return true;
    }

    /// Removes strictly prohibited Hediffs (Blood Rot, Paralytic Abasia) while preserving
    /// all other naturally generated injuries, cancers, scars, prosthetics, and chronic diseases.
    public static void RemoveProhibitedMedicalConditions(Pawn pawn)
    {
        if (pawn?.health?.hediffSet == null)
        {
            return;
        }

        List<Hediff> toRemove = null;
        List<Hediff> hediffs = pawn.health.hediffSet.hediffs;
        for (int i = 0; i < hediffs.Count; i++)
        {
            Hediff h = hediffs[i];
            if (h?.def == null)
            {
                continue;
            }

            for (int j = 0; j < ProhibitedHediffNames.Length; j++)
            {
                if (h.def.defName == ProhibitedHediffNames[j])
                {
                    if (toRemove == null)
                    {
                        toRemove = new List<Hediff>();
                    }
                    toRemove.Add(h);
                    break;
                }
            }
        }

        if (toRemove != null)
        {
            for (int i = 0; i < toRemove.Count; i++)
            {
                pawn.health.RemoveHediff(toRemove[i]);
            }
        }
    }
}
