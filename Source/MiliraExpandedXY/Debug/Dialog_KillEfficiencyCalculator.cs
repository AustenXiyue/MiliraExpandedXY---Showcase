using System;
using System.Collections.Generic;
using System.Globalization;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY;

public class Dialog_KillEfficiencyCalculator : Window
{
    private enum DamageMode
    {
        Bullet,
        Precision,
        LongbowAP,
        SkyArrow
    }

    private enum DamageArmorKind
    {
        Sharp,
        Blunt,
        Heat
    }

    private const int DefaultIterations = 50;
    private const int MaxIterationsLimit = 5000;
    private const int DefaultMaxShots = 500;
    private const int MaxShotsLimit = 5000;
    private const float RowHeight = 28f;
    private const float BodyRowHeight = 24f;
    private const float PrecisionFirstShotDamage = 2f;
    private const float PrecisionFirstShotArmorPenetration = 0.3f;
    private const string SkyArrowProjectileDefName = "MEXY_DroneBullet_SkyfallLongSkyArrow";

    private readonly Pawn target;
    private Vector2 bodyScroll;
    private string damageBuffer = "10";
    private string armorPenetrationBuffer = "0.15";
    private string hitChanceBuffer = "100";
    private string iterationsBuffer = DefaultIterations.ToString(CultureInfo.InvariantCulture);
    private string maxShotsBuffer = DefaultMaxShots.ToString(CultureInfo.InvariantCulture);
    private string resultText = "No result yet.";

    private DamageMode damageMode = DamageMode.Bullet;
    private DamageArmorKind damageArmorKind = DamageArmorKind.Sharp;
    private float damage = 10f;
    private float armorPenetration = 0.15f;
    private float hitChancePercent = 100f;
    private int iterations = DefaultIterations;
    private int maxShots = DefaultMaxShots;

    public Dialog_KillEfficiencyCalculator(Pawn target)
    {
        this.target = target;
        draggable = true;
        doCloseButton = false;
        doCloseX = true;
        absorbInputAroundWindow = false;
        closeOnClickedOutside = false;
        resizeable = true;
    }

    public override Vector2 InitialSize => new(760f, 720f);
    protected override float Margin => 12f;

    public override void DoWindowContents(Rect inRect)
    {
        Text.Font = GameFont.Medium;
        Widgets.Label(new Rect(inRect.x, inRect.y, inRect.width, 32f), "MEXY Kill Efficiency");
        Text.Font = GameFont.Small;

        float y = inRect.y + 36f;
        string targetLabel = target == null
            ? "Target: none"
            : $"Target: {target.LabelShortCap} | kind={target.kindDef?.defName ?? "none"} | race={target.def?.defName ?? "none"} | healthScale={target.HealthScale:0.###}";
        Widgets.Label(new Rect(inRect.x, y, inRect.width, 24f), targetLabel);
        y += 30f;

        float leftWidth = 330f;
        Rect leftRect = new(inRect.x, y, leftWidth, 292f);
        Rect resultRect = new(leftRect.xMax + 14f, y, inRect.width - leftWidth - 14f, 292f);
        DrawControls(leftRect);
        DrawResult(resultRect);

        y += 304f;
        Widgets.Label(new Rect(inRect.x, y, inRect.width, 24f), $"Body parts / {ArmorLabel(damageArmorKind)} path armor");
        y += 28f;
        DrawBodyTable(new Rect(inRect.x, y, inRect.width, inRect.yMax - y));
    }

    private void DrawControls(Rect rect)
    {
        Widgets.DrawMenuSection(rect);
        Rect inner = rect.ContractedBy(8f);
        float y = inner.y;

        DrawModeButtons(new Rect(inner.x, y, inner.width, 30f));
        y += 38f;
        DrawArmorKindButtons(new Rect(inner.x, y, inner.width, 30f));
        y += 38f;
        string damageLabel = damageMode == DamageMode.SkyArrow ? "Kinetic pool" : "Damage";
        DrawFloatInputRow(new Rect(inner.x, y, inner.width, RowHeight), damageLabel, ref damageBuffer, ref damage, 0.01f, 10000f);
        y += RowHeight + 4f;
        DrawFloatInputRow(new Rect(inner.x, y, inner.width, RowHeight), "Armor pen", ref armorPenetrationBuffer, ref armorPenetration, 0f, 10f);
        y += RowHeight + 4f;
        DrawFloatInputRow(new Rect(inner.x, y, inner.width, RowHeight), "Hit chance %", ref hitChanceBuffer, ref hitChancePercent, 0f, 100f);
        y += RowHeight + 4f;
        DrawIntInputRow(new Rect(inner.x, y, inner.width, RowHeight), "Iterations", ref iterationsBuffer, ref iterations, 1, MaxIterationsLimit);
        y += RowHeight + 4f;
        DrawIntInputRow(new Rect(inner.x, y, inner.width, RowHeight), "Max shots", ref maxShotsBuffer, ref maxShots, 1, MaxShotsLimit);
        y += RowHeight + 12f;

        if (Widgets.ButtonText(new Rect(inner.x, y, inner.width, 32f), "Run simulation"))
        {
            RunSimulation();
        }
    }

    private void DrawModeButtons(Rect rect)
    {
        const float gap = 4f;
        float buttonWidth = (rect.width - gap * 3f) / 4f;
        DrawModeButton(new Rect(rect.x, rect.y, buttonWidth, rect.height), DamageMode.Bullet, "Bullet");
        DrawModeButton(new Rect(rect.x + buttonWidth + gap, rect.y, buttonWidth, rect.height), DamageMode.Precision, "Precision");
        DrawModeButton(new Rect(rect.x + (buttonWidth + gap) * 2f, rect.y, buttonWidth, rect.height), DamageMode.LongbowAP, "Longbow AP");
        DrawModeButton(new Rect(rect.x + (buttonWidth + gap) * 3f, rect.y, buttonWidth, rect.height), DamageMode.SkyArrow, "SkyArrow");
    }

    private void DrawModeButton(Rect rect, DamageMode mode, string label)
    {
        bool selected = damageMode == mode;
        if (Widgets.ButtonText(rect, label, drawBackground: true, doMouseoverSound: true, active: !selected))
        {
            SetMode(mode);
        }

        if (selected)
        {
            Widgets.DrawHighlight(rect);
        }
    }

    private void DrawArmorKindButtons(Rect rect)
    {
        const float gap = 4f;
        float buttonWidth = (rect.width - gap * 2f) / 3f;
        DrawArmorKindButton(new Rect(rect.x, rect.y, buttonWidth, rect.height), DamageArmorKind.Sharp, "Sharp");
        DrawArmorKindButton(new Rect(rect.x + buttonWidth + gap, rect.y, buttonWidth, rect.height), DamageArmorKind.Blunt, "Blunt");
        DrawArmorKindButton(new Rect(rect.x + (buttonWidth + gap) * 2f, rect.y, buttonWidth, rect.height), DamageArmorKind.Heat, "Heat");
    }

    private void DrawArmorKindButton(Rect rect, DamageArmorKind kind, string label)
    {
        bool selected = damageArmorKind == kind;
        if (Widgets.ButtonText(rect, label, drawBackground: true, doMouseoverSound: true, active: !selected))
        {
            damageArmorKind = kind;
        }

        if (selected)
        {
            Widgets.DrawHighlight(rect);
        }
    }

    private void SetMode(DamageMode mode)
    {
        if (damageMode == mode)
        {
            return;
        }

        damageMode = mode;
        if (mode == DamageMode.Precision)
        {
            SetDamageInputs(80f, 2f);
        }
        else if (mode == DamageMode.LongbowAP)
        {
            ThingDef projectileDef = DefDatabase<ThingDef>.GetNamedSilentFail("MEXY_DroneBullet_LongbowAPIII");
            ProjectileProperties projectile = projectileDef?.projectile;
            SetDamageInputs(
                projectile != null ? Mathf.Max(0.01f, projectile.GetDamageAmount(null)) : 20f,
                projectile != null ? Mathf.Max(0f, projectile.GetArmorPenetration(null)) : 1.2f
            );
        }
        else if (mode == DamageMode.SkyArrow)
        {
            ThingDef projectileDef = DefDatabase<ThingDef>.GetNamedSilentFail(SkyArrowProjectileDefName);
            ProjectileProperties projectile = projectileDef?.projectile;
            CustomProjectile_ModExtension ext = projectileDef?.GetModExtension<CustomProjectile_ModExtension>();
            float programmedMultiplier = ext?.gravityTrailProgrammedSingleHit == true
                ? Mathf.Max(0f, ext.gravityTrailProgrammedDamagePoolMultiplier)
                : 1f;
            float kineticPool = Mathf.Max(0.01f, (ext?.gravityTrailPenetrationBudget ?? 77.5f) * programmedMultiplier);
            SetDamageInputs(
                kineticPool,
                projectile != null ? Mathf.Max(0f, projectile.GetArmorPenetration(null)) : 2f
            );
        }
    }

    private void SetDamageInputs(float newDamage, float newArmorPenetration)
    {
        damage = Mathf.Clamp(newDamage, 0.01f, 10000f);
        armorPenetration = Mathf.Clamp(newArmorPenetration, 0f, 10f);
        damageBuffer = damage.ToString("G", CultureInfo.InvariantCulture);
        armorPenetrationBuffer = armorPenetration.ToString("G", CultureInfo.InvariantCulture);
    }

    private static void DrawFloatInputRow(
        Rect rect,
        string label,
        ref string buffer,
        ref float value,
        float min,
        float max
    )
    {
        float labelWidth = rect.width * 0.48f;
        Widgets.Label(new Rect(rect.x, rect.y, labelWidth, rect.height), label);
        Rect fieldRect = new(rect.x + labelWidth + 8f, rect.y, rect.width - labelWidth - 8f, rect.height);
        string next = Widgets.TextField(fieldRect, buffer);
        if (next != buffer)
        {
            buffer = next;
            if (float.TryParse(next, NumberStyles.Float, CultureInfo.InvariantCulture, out float parsed))
            {
                value = Mathf.Clamp(parsed, min, max);
            }
        }
    }

    private static void DrawIntInputRow(
        Rect rect,
        string label,
        ref string buffer,
        ref int value,
        int min,
        int max
    )
    {
        float labelWidth = rect.width * 0.48f;
        Widgets.Label(new Rect(rect.x, rect.y, labelWidth, rect.height), label);
        Rect fieldRect = new(rect.x + labelWidth + 8f, rect.y, rect.width - labelWidth - 8f, rect.height);
        string next = Widgets.TextField(fieldRect, buffer);
        if (next != buffer)
        {
            buffer = next;
            if (int.TryParse(next, NumberStyles.Integer, CultureInfo.InvariantCulture, out int parsed))
            {
                value = Mathf.Clamp(parsed, min, max);
            }
        }
    }

    private void DrawResult(Rect rect)
    {
        Widgets.DrawMenuSection(rect);
        Rect inner = rect.ContractedBy(8f);
        Widgets.Label(inner, resultText);
    }

    private void DrawBodyTable(Rect rect)
    {
        Widgets.DrawMenuSection(rect);
        Rect outer = rect.ContractedBy(6f);
        Rect header = new(outer.x, outer.y, outer.width - 16f, BodyRowHeight);
        StatDef armorStat = ResolveArmorStatDef();
        DrawBodyRow(header, "Part", "Depth", "Coverage", "HP", $"{ArmorLabel(damageArmorKind)} armor", true);

        List<BodyPartRecord> parts = target?.RaceProps?.body?.AllParts;
        int rowCount = parts?.Count ?? 0;
        Rect view = new(outer.x, outer.y + BodyRowHeight + 4f, outer.width, outer.height - BodyRowHeight - 4f);
        Rect content = new(0f, 0f, view.width - 16f, Mathf.Max(view.height, rowCount * BodyRowHeight));

        Widgets.BeginScrollView(view, ref bodyScroll, content);
        if (parts != null)
        {
            float y = 0f;
            for (int i = 0; i < parts.Count; i++)
            {
                BodyPartRecord part = parts[i];
                if (part?.def == null || part.def.conceptual || part.def.hitPoints <= 0)
                {
                    continue;
                }

                bool missing = target.health?.hediffSet?.PartIsMissing(part) == true;
                float currentHealth = missing ? 0f : target.health?.hediffSet?.GetPartHealth(part) ?? 0f;
                float maxHealth = part.def.GetMaxHealth(target);
                string hp = missing ? "missing" : $"{currentHealth:0.#}/{maxHealth:0.#}";
                string coverage = part.coverageAbs.ToStringPercent("0.#");
                string armor = LongbowArmorPiercingUtility.GetPartPathArmor(target, part, armorStat).ToString("0.###");
                Rect row = new(0f, y, content.width, BodyRowHeight);
                DrawBodyRow(row, part.LabelCap, part.depth.ToString(), coverage, hp, armor, false);
                y += BodyRowHeight;
            }
        }
        Widgets.EndScrollView();
    }

    private static void DrawBodyRow(
        Rect rect,
        string part,
        string depth,
        string coverage,
        string hp,
        string armor,
        bool header
    )
    {
        if (header)
        {
            Widgets.DrawLightHighlight(rect);
        }
        else if (Mouse.IsOver(rect))
        {
            Widgets.DrawHighlight(rect);
        }

        GameFont oldFont = Text.Font;
        if (header)
        {
            Text.Font = GameFont.Tiny;
        }

        float partWidth = rect.width * 0.34f;
        float depthWidth = rect.width * 0.14f;
        float coverageWidth = rect.width * 0.16f;
        float hpWidth = rect.width * 0.18f;
        Widgets.Label(new Rect(rect.x + 4f, rect.y, partWidth - 6f, rect.height), part);
        Widgets.Label(new Rect(rect.x + partWidth, rect.y, depthWidth, rect.height), depth);
        Widgets.Label(new Rect(rect.x + partWidth + depthWidth, rect.y, coverageWidth, rect.height), coverage);
        Widgets.Label(new Rect(rect.x + partWidth + depthWidth + coverageWidth, rect.y, hpWidth, rect.height), hp);
        Widgets.Label(new Rect(rect.x + partWidth + depthWidth + coverageWidth + hpWidth, rect.y, rect.width - partWidth - depthWidth - coverageWidth - hpWidth, rect.height), armor);
        Text.Font = oldFont;
    }

    private void RunSimulation()
    {
        if (target == null || target.Destroyed || target.Dead || target.kindDef == null)
        {
            resultText = "Target is missing, destroyed, dead, or has no PawnKindDef.";
            return;
        }

        damage = Mathf.Clamp(damage, 0.01f, 10000f);
        armorPenetration = Mathf.Clamp(armorPenetration, 0f, 10f);
        hitChancePercent = Mathf.Clamp(hitChancePercent, 0f, 100f);
        iterations = Mathf.Clamp(iterations, 1, MaxIterationsLimit);
        maxShots = Mathf.Clamp(maxShots, 1, MaxShotsLimit);

        int killed = 0;
        int failed = 0;
        long totalShotsToKill = 0;
        long totalHitsToKill = 0;
        float hitChance = hitChancePercent / 100f;
        DamageDef damageDef = ResolveDamageDef();
        if (damageDef == null)
        {
            resultText = "Selected DamageDef is missing.";
            return;
        }

        bool usesSelectedDamageKind = damageMode == DamageMode.Bullet || damageMode == DamageMode.Precision;
        int seed = GenTicks.TicksAbs
            ^ target.thingIDNumber
            ^ Mathf.RoundToInt(damage * 100f)
            ^ Mathf.RoundToInt(armorPenetration * 10000f)
            ^ (int)damageMode
            ^ (usesSelectedDamageKind ? (int)damageArmorKind << 8 : 0);

        try
        {
            Rand.PushState(seed);
            for (int i = 0; i < iterations; i++)
            {
                Pawn sim = CreateSimulationPawn(target);
                if (sim == null)
                {
                    resultText = "Could not create simulation pawn.";
                    return;
                }

                int hits = 0;
                bool died = false;
                bool precisionSecondShot = false;
                bool precisionFirstShotHit = false;
                try
                {
                    for (int shot = 1; shot <= maxShots; shot++)
                    {
                        if (damageMode == DamageMode.Precision && precisionSecondShot)
                        {
                            hits++;
                            BodyPartRecord hitPart = precisionFirstShotHit ? FindHeadPart(sim) : null;
                            ApplySimulationDamage(sim, damageDef, damage, armorPenetration, hitPart);
                            precisionSecondShot = false;
                            precisionFirstShotHit = false;
                        }
                        else if (Rand.Chance(hitChance))
                        {
                            hits++;
                            if (damageMode == DamageMode.Precision)
                            {
                                ApplySimulationDamage(sim, damageDef, PrecisionFirstShotDamage, PrecisionFirstShotArmorPenetration);
                            }
                            else
                            {
                                ApplySimulationDamage(sim, damageDef, damage, armorPenetration);
                            }

                            if (damageMode == DamageMode.Precision)
                            {
                                precisionSecondShot = true;
                                precisionFirstShotHit = true;
                            }
                        }
                        else if (damageMode == DamageMode.Precision)
                        {
                            precisionSecondShot = true;
                            precisionFirstShotHit = false;
                        }

                        if (sim.Dead)
                        {
                            killed++;
                            totalShotsToKill += shot;
                            totalHitsToKill += hits;
                            died = true;
                            break;
                        }
                    }
                }
                finally
                {
                    if (!sim.Destroyed)
                    {
                        sim.Destroy(DestroyMode.Vanish);
                    }
                }

                if (!died)
                {
                    failed++;
                }
            }
        }
        catch (Exception ex)
        {
            resultText = "Simulation failed:\n" + ex.Message;
            return;
        }
        finally
        {
            Rand.PopState();
        }

        float killRate = (float)killed / iterations;
        string avgShots = killed > 0 ? ((float)totalShotsToKill / killed).ToString("0.##") : "-";
        string avgHits = killed > 0 ? ((float)totalHitsToKill / killed).ToString("0.##") : "-";
        string modeNote = damageMode == DamageMode.Precision
            ? $"\nPrecision: first shot {PrecisionFirstShotDamage:0.###} damage / {PrecisionFirstShotArmorPenetration:0.###} AP; second shot uses input and locks head after first hit."
            : damageMode == DamageMode.LongbowAP
                ? "\nLongbow AP: uses MEXY_LongbowArmorPiercing worker, including internal-part damage distribution."
                : damageMode == DamageMode.SkyArrow
                    ? "\nSkyArrow: Damage field is the kinetic pool remaining at impact; uses MEXY_FoldedSpaceKineticMapping."
                    : string.Empty;
        resultText =
            $"Mode: {ModeLabel(damageMode)}\n" +
            $"{(usesSelectedDamageKind ? "Damage type" : "Armor table type")}: {ArmorLabel(damageArmorKind)}\n" +
            $"DamageDef: {damageDef.defName}\n" +
            $"{(damageMode == DamageMode.SkyArrow ? "Kinetic pool" : "Damage")}: {damage:0.###}, AP: {armorPenetration:0.###}, hit chance: {hitChancePercent:0.##}%\n" +
            $"Iterations: {iterations}, max shots: {maxShots}\n" +
            $"Killed: {killed}/{iterations} ({killRate:P1})\n" +
            $"Average shots to kill: {avgShots}\n" +
            $"Average hits to kill: {avgHits}\n" +
            $"Failed within cap: {failed}" +
            modeNote;
    }

    private DamageDef ResolveDamageDef()
    {
        return damageMode switch
        {
            DamageMode.LongbowAP => DefDatabase<DamageDef>.GetNamedSilentFail("MEXY_LongbowArmorPiercing"),
            DamageMode.SkyArrow => DefDatabase<DamageDef>.GetNamedSilentFail("MEXY_FoldedSpaceKineticMapping"),
            _ => damageArmorKind switch
            {
                DamageArmorKind.Blunt => DamageDefOf.Blunt,
                DamageArmorKind.Heat => DamageDefOf.Burn,
                _ => DamageDefOf.Bullet
            }
        };
    }

    private StatDef ResolveArmorStatDef()
    {
        return damageArmorKind switch
        {
            DamageArmorKind.Blunt => StatDefOf.ArmorRating_Blunt,
            DamageArmorKind.Heat => StatDefOf.ArmorRating_Heat,
            _ => StatDefOf.ArmorRating_Sharp
        };
    }

    private static void ApplySimulationDamage(
        Pawn pawn,
        DamageDef damageDef,
        float amount,
        float armorPenetration,
        BodyPartRecord hitPart = null
    )
    {
        pawn.TakeDamage(new DamageInfo(damageDef, amount, armorPenetration, -1f, null, hitPart, null));
    }

    private static BodyPartRecord FindHeadPart(Pawn pawn)
    {
        List<BodyPartRecord> parts = pawn?.RaceProps?.body?.AllParts;
        if (parts == null)
        {
            return null;
        }

        for (int i = 0; i < parts.Count; i++)
        {
            BodyPartRecord part = parts[i];
            if (part?.groups != null
                && part.groups.Contains(BodyPartGroupDefOf.FullHead)
                && pawn.health?.hediffSet?.PartIsMissing(part) == false)
            {
                return part;
            }
        }

        BodyPartGroupDef headAttackToolGroup = DefDatabase<BodyPartGroupDef>.GetNamedSilentFail("HeadAttackTool");
        if (headAttackToolGroup == null)
        {
            return null;
        }

        for (int i = 0; i < parts.Count; i++)
        {
            BodyPartRecord part = parts[i];
            if (part?.groups != null
                && part.groups.Contains(headAttackToolGroup)
                && pawn.health?.hediffSet?.PartIsMissing(part) == false)
            {
                return part;
            }
        }

        return null;
    }

    private static string ModeLabel(DamageMode mode) =>
        mode switch
        {
            DamageMode.Precision => "Precision double-tap",
            DamageMode.LongbowAP => "Longbow AP",
            DamageMode.SkyArrow => "SkyArrow kinetic mapping",
            _ => "Vanilla bullet"
        };

    private static string ArmorLabel(DamageArmorKind kind) =>
        kind switch
        {
            DamageArmorKind.Blunt => "Blunt",
            DamageArmorKind.Heat => "Heat",
            _ => "Sharp"
        };

    private static Pawn CreateSimulationPawn(Pawn source)
    {
        XenotypeDef forcedXenotype = ModsConfig.BiotechActive ? source.genes?.Xenotype : null;
        CustomXenotype forcedCustomXenotype = ModsConfig.BiotechActive ? source.genes?.CustomXenotype : null;
        PawnGenerationRequest request = new(
            source.kindDef,
            null,
            PawnGenerationContext.NonPlayer,
            source.Tile >= 0 ? source.Tile : null,
            forceGenerateNewPawn: true,
            allowDead: false,
            allowDowned: true,
            canGeneratePawnRelations: false,
            mustBeCapableOfViolence: false,
            colonistRelationChanceFactor: 0f,
            forceAddFreeWarmLayerIfNeeded: false,
            allowGay: true,
            allowPregnant: false,
            allowFood: false,
            allowAddictions: false,
            inhabitant: false,
            certainlyBeenInCryptosleep: false,
            forceRedressWorldPawnIfFormerColonist: false,
            worldPawnFactionDoesntMatter: true,
            biocodeWeaponChance: 0f,
            biocodeApparelChance: 0f,
            extraPawnForExtraRelationChance: null,
            relationWithExtraPawnChanceFactor: 0f,
            validatorPreGear: null,
            validatorPostGear: null,
            forcedTraits: null,
            prohibitedTraits: null,
            minChanceToRedressWorldPawn: null,
            fixedBiologicalAge: source.ageTracker?.AgeBiologicalYearsFloat,
            fixedChronologicalAge: source.ageTracker?.AgeChronologicalYearsFloat,
            fixedGender: source.gender,
            fixedLastName: null,
            fixedBirthName: null,
            fixedTitle: null,
            fixedIdeo: null,
            forceNoIdeo: true,
            forceNoBackstory: false,
            forbidAnyTitle: true,
            forceDead: false,
            forcedXenogenes: null,
            forcedEndogenes: null,
            forcedXenotype: forcedXenotype,
            forcedCustomXenotype: forcedCustomXenotype,
            allowedXenotypes: null,
            forceBaselinerChance: 0f,
            developmentalStages: source.DevelopmentalStage,
            pawnKindDefGetter: null,
            excludeBiologicalAgeRange: null,
            biologicalAgeRange: null,
            forceRecruitable: false,
            dontGiveWeapon: true,
            onlyUseForcedBackstories: false,
            maximumAgeTraits: -1,
            minimumAgeTraits: 0,
            forceNoGear: true
        );

        Pawn pawn = PawnGenerator.GeneratePawn(request);
        if (pawn == null)
        {
            return null;
        }

        pawn.apparel?.DestroyAll();
        pawn.equipment?.DestroyAllEquipment();
        CopyApparel(source, pawn);
        CopyHediffs(source, pawn);
        pawn.health?.hediffSet?.DirtyCache();
        return pawn;
    }

    private static void CopyApparel(Pawn source, Pawn pawn)
    {
        if (source.apparel?.WornApparel == null || pawn.apparel == null)
        {
            return;
        }

        for (int i = 0; i < source.apparel.WornApparel.Count; i++)
        {
            Apparel sourceApparel = source.apparel.WornApparel[i];
            if (sourceApparel?.def == null)
            {
                continue;
            }

            Apparel copy = ThingMaker.MakeThing(sourceApparel.def, sourceApparel.Stuff) as Apparel;
            if (copy == null)
            {
                continue;
            }

            copy.HitPoints = Mathf.Clamp(sourceApparel.HitPoints, 1, copy.MaxHitPoints);
            CompQuality sourceQuality = sourceApparel.TryGetComp<CompQuality>();
            CompQuality copyQuality = copy.TryGetComp<CompQuality>();
            if (sourceQuality != null && copyQuality != null)
            {
                copyQuality.SetQuality(sourceQuality.Quality, ArtGenerationContext.Outsider);
            }

            pawn.apparel.Wear(copy, false);
        }
    }

    private static void CopyHediffs(Pawn source, Pawn pawn)
    {
        if (source.health?.hediffSet?.hediffs == null || pawn.health?.hediffSet == null)
        {
            return;
        }

        pawn.health.hediffSet.hediffs.Clear();
        List<Hediff> sourceHediffs = source.health.hediffSet.hediffs;
        for (int i = 0; i < sourceHediffs.Count; i++)
        {
            Hediff sourceHediff = sourceHediffs[i];
            if (sourceHediff?.def == null)
            {
                continue;
            }

            BodyPartRecord part = sourceHediff.Part;
            if (part != null && !pawn.health.hediffSet.HasBodyPart(part))
            {
                continue;
            }

            Hediff copy = HediffMaker.MakeHediff(sourceHediff.def, pawn, part);
            copy.CopyFrom(sourceHediff);
            pawn.health.hediffSet.AddDirect(copy);
        }
    }
}
