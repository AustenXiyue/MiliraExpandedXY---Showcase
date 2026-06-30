using System;
using System.Collections.Generic;
using RimWorld;
using UnityEngine;
using Verse;
using Verse.AI;

namespace MiliraExpandedXY.Buildings;

[StaticConstructorOnStartup]
public class FusionReactor_ThingComp : ThingComp
{
    private const float TicksPerDay = GenDate.TicksPerDay;
    private const int TicksPerHour = GenDate.TicksPerHour;
    private const string EnergyOrbMaterialPath = "Assets/Material/ReactorCore.mat";
    private const string EnergyOrbMaterialName = "ReactorCore";
    private const string EnergyOrbShaderPath = "XiyueCustomShader/XiyueShaderPack";
    private const string EnergyOrbOverlayTexPath = "MiliraExpandedXY/Effect/Tex/fire";
    private const string EnergyOrbDistortionTexPath = "MiliraExpandedXY/Effect/Tex/seamlessNoise";
    private static readonly int EnergyOrbRenderQueue = MapMaterialRenderQueues.Gas;
    private static readonly int TopDeviceRenderQueue = EnergyOrbRenderQueue + 1;
    private const int EnergyOrbIgnitionTicks = 120;
    private const int EnergyOrbCycleHalfTicks = 120;
    private const int EnergyOrbCycleTicks = EnergyOrbCycleHalfTicks * 2;
    private const int EnergyOrbCollapseTicks = 60;
    private const int AutoIgnitionFuelCheckIntervalTicks = 500;
    private static readonly Material LightAnchorCenterCellMaterial =
        SolidColorMaterials.SimpleSolidColorMaterial(new Color(34f / 255f, 211f / 255f, 238f / 255f, 0.48f));

    private bool ignited;
    private float currentPowerW;
    private float targetPowerW;
    private int starvedShutdownTicksLeft = -1;
    private int energyOrbAnimationTicks;
    private int energyOrbCollapseTicksLeft = -1;
    private float energyOrbCollapseStartScale;
    private bool manualShutdownActive;
    private float manualShutdownStartPowerW;
    private int storedIgnitionFuel;
    private bool ignitionFuelLoadRequested;
    private int nextAutoIgnitionFuelCheckTick;
    private bool allowAutoLoadIgnitionFuel = true;
    private bool autoIgnitionFuelAvailable;
    private bool showLightAnchorCenterCell;
    private Thing lightAnchor;
    private Material energyOrbMaterial;
    private Material energyOrbGlowMaterial;
    private Material topDeviceMaterial;
    private Material topDeviceGlowMaterial;

    private CompPowerTrader PowerComp => parent.GetComp<CompPowerTrader>();
    private CompRefuelable RefuelComp => parent.GetComp<CompRefuelable>();
    private CompFlickable FlickComp => parent.GetComp<CompFlickable>();
    internal CompProperties_FusionReactor Props => (CompProperties_FusionReactor)props;
    private int IgnitionFuelCapacity => Mathf.Max(0, Props.ignitionFuelCapacity);
    private int IgnitionFuelSpace => Mathf.Max(0, IgnitionFuelCapacity - storedIgnitionFuel);
    internal bool CanAcceptIgnitionFuel => IgnitionFuelSpace > 0 && Props.ignitionFuelDef != null;
    internal bool HasPendingIgnitionFuelLoad =>
        allowAutoLoadIgnitionFuel && autoIgnitionFuelAvailable && CanAcceptIgnitionFuel;

    public override void PostSpawnSetup(bool respawningAfterLoad)
    {
        base.PostSpawnSetup(respawningAfterLoad);
        targetPowerW = Mathf.Max(Props.minPowerW, targetPowerW);
        if (!respawningAfterLoad)
        {
            currentPowerW = 0f;
        }
        storedIgnitionFuel = Mathf.Clamp(
            storedIgnitionFuel,
            0,
            IgnitionFuelCapacity
        );
        UpdatePowerOutput();
        UpdateLightAnchor();
    }

    public override void CompTick()
    {
        base.CompTick();
        UpdateAutoIgnitionFuelLoadAvailability();
        TickReactor();
        bool active = ignited
            && (FlickComp == null || FlickComp.SwitchIsOn || energyOrbCollapseTicksLeft >= 0);
        if (active)
        {
            energyOrbAnimationTicks++;
        }
        UpdatePowerOutput();
        UpdateLightAnchor();
    }

    public override void PostDraw()
    {
        base.PostDraw();
        EnsureDrawMaterials();
        Vector3 baseDrawOffset = parent.def.graphicData.DrawOffsetForRot(parent.Rotation);
        Vector3 topDeviceDrawPos = parent.DrawPos + baseDrawOffset;
        topDeviceDrawPos.y = AltitudeLayer.MoteOverhead.AltitudeFor();
        Matrix4x4 topDeviceMatrix = Matrix4x4.TRS(
            topDeviceDrawPos,
            Quaternion.Euler(0f, parent.Rotation.AsAngle, 0f),
            new Vector3(parent.def.graphicData.drawSize.x, 1f, parent.def.graphicData.drawSize.y)
        );

        bool active = ignited
            && (FlickComp == null || FlickComp.SwitchIsOn || energyOrbCollapseTicksLeft >= 0);
        if (active && energyOrbMaterial != null)
        {
            Vector3 energyOrbDrawOffset = float.IsNaN(Props.energyOrbDrawOffset.x)
                ? baseDrawOffset
                : Props.energyOrbDrawOffset;
            Vector2 energyOrbDrawSize =
                Props.energyOrbDrawSize == Vector2.zero
                    ? parent.def.graphicData.drawSize
                    : Props.energyOrbDrawSize;
            float energyOrbScale = CurrentEnergyOrbScale();
            Vector3 energyOrbDrawPos = parent.DrawPos + energyOrbDrawOffset;
            energyOrbDrawPos.y = AltitudeLayer.MoteOverheadLow.AltitudeFor();
            Matrix4x4 energyOrbMatrix = Matrix4x4.TRS(
                energyOrbDrawPos,
                Quaternion.Euler(0f, parent.Rotation.AsAngle, 0f),
                new Vector3(
                    energyOrbDrawSize.x * energyOrbScale,
                    1f,
                    energyOrbDrawSize.y * energyOrbScale
                )
            );
            Graphics.DrawMesh(MeshPool.plane10, energyOrbMatrix, energyOrbMaterial, 0);
            if (Props.drawEnergyOrbGlowOverlay && energyOrbGlowMaterial != null)
            {
                Graphics.DrawMesh(MeshPool.plane10, energyOrbMatrix, energyOrbGlowMaterial, 0);
            }
        }

        if (topDeviceMaterial != null)
        {
            Graphics.DrawMesh(MeshPool.plane10, topDeviceMatrix, topDeviceMaterial, 0);
        }

        if (active && Props.drawTopDeviceGlowOverlay && topDeviceGlowMaterial != null)
        {
            Graphics.DrawMesh(MeshPool.plane10, topDeviceMatrix, topDeviceGlowMaterial, 0);
        }

        if (showLightAnchorCenterCell && parent.Spawned)
        {
            IntVec3 centerCell = LightAnchorCell();
            if (centerCell.InBounds(parent.Map))
            {
                Vector3 drawPos = centerCell.ToVector3Shifted();
                drawPos.y = AltitudeLayer.MetaOverlays.AltitudeFor() + 0.08f;
                Matrix4x4 matrix = Matrix4x4.TRS(
                    drawPos,
                    Quaternion.identity,
                    new Vector3(0.92f, 1f, 0.92f)
                );
                Graphics.DrawMesh(MeshPool.plane10, matrix, LightAnchorCenterCellMaterial, 0);
            }
        }
    }

    private void EnsureDrawMaterials()
    {
        if (energyOrbMaterial == null && !string.IsNullOrEmpty(Props.energyOrbTexPath))
        {
            energyOrbMaterial = CreateEnergyOrbMaterial();
        }

        if (
            Props.drawEnergyOrbGlowOverlay
            && energyOrbGlowMaterial == null
            && !string.IsNullOrEmpty(Props.energyOrbTexPath)
        )
        {
            energyOrbGlowMaterial = MaterialPool.MatFrom(
                Props.energyOrbTexPath,
                ShaderDatabase.MoteGlow,
                Props.energyOrbGlowOverlayColor,
                renderQueue: EnergyOrbRenderQueue + Props.energyOrbGlowRenderQueueOffset
            );
        }

        if (topDeviceMaterial == null && !string.IsNullOrEmpty(Props.topDeviceTexPath))
        {
            topDeviceMaterial = MaterialPool.MatFrom(
                Props.topDeviceTexPath,
                ShaderDatabase.CutoutComplex,
                Color.white,
                renderQueue: TopDeviceRenderQueue
            );
        }

        if (
            Props.drawTopDeviceGlowOverlay
            && topDeviceGlowMaterial == null
            && !string.IsNullOrEmpty(Props.topDeviceTexPath)
        )
        {
            topDeviceGlowMaterial = MaterialPool.MatFrom(
                Props.topDeviceTexPath,
                ShaderDatabase.MoteGlow,
                Props.topDeviceGlowOverlayColor,
                renderQueue: TopDeviceRenderQueue + Props.topDeviceGlowRenderQueueOffset
            );
        }
    }

    private Material CreateEnergyOrbMaterial()
    {
        Material template =
            GravityWellLoader.FindMaterialInModBundles(EnergyOrbMaterialPath)
            ?? GravityWellLoader.FindMaterialInModBundles(EnergyOrbMaterialName);
        Texture2D mainTex = ContentFinder<Texture2D>.Get(Props.energyOrbTexPath, reportFailure: false);
        if (template != null)
        {
            Material templateMaterial = new Material(template)
            {
                name = "MEXY_FusionReactor_EnergyOrb",
                renderQueue = EnergyOrbRenderQueue + Props.energyOrbRenderQueueOffset
            };
            if (mainTex != null)
            {
                templateMaterial.SetTexture("_MainTex", mainTex);
            }

            return templateMaterial;
        }

        Shader shader = global::MiliraExpandedXY.GravityWellLoader.FindShaderInModBundles(EnergyOrbShaderPath);
        if (shader == null || mainTex == null)
        {
            return MaterialPool.MatFrom(
                Props.energyOrbTexPath,
                ShaderDatabase.MoteGlow,
                Color.white,
                renderQueue: EnergyOrbRenderQueue + Props.energyOrbRenderQueueOffset
            );
        }

        Material material = new Material(shader)
        {
            name = "MEXY_FusionReactor_EnergyOrb",
            renderQueue = EnergyOrbRenderQueue + Props.energyOrbRenderQueueOffset
        };
        material.SetTexture("_MainTex", mainTex);
        material.SetColor("_Color", Color.white);
        material.SetFloat("_Alpha", 1f);

        Texture2D overlayTex = ContentFinder<Texture2D>.Get(EnergyOrbOverlayTexPath, reportFailure: false);
        if (overlayTex != null)
        {
            material.EnableKeyword("OVERLAY_ON");
            material.DisableKeyword("OVERLAYMULT_ON");
            material.SetTexture("_OverlayTex", overlayTex);
            material.SetTextureScale("_OverlayTex", Vector2.one);
            material.SetTextureOffset("_OverlayTex", Vector2.zero);
            material.SetColor("_OverlayColor", Color.white);
            material.SetFloat("_OverlayGlow", 0.7f);
            material.SetFloat("_OverlayBlend", 0.343f);
            material.SetFloat("_OverlayTextureScrollXSpeed", 0.02f);
            material.SetFloat("_OverlayTextureScrollYSpeed", 0.06f);
        }

        Texture2D distortionTex = ContentFinder<Texture2D>.Get(EnergyOrbDistortionTexPath, reportFailure: false);
        if (distortionTex != null)
        {
            material.EnableKeyword("DISTORT_ON");
            material.SetTexture("_DistortTex", distortionTex);
            material.SetTextureScale("_DistortTex", Vector2.one);
            material.SetTextureOffset("_DistortTex", Vector2.zero);
            material.SetFloat("_DistortAmount", 0.06f);
            material.SetFloat("_DistortTexXSpeed", 1f);
            material.SetFloat("_DistortTexYSpeed", 1f);
        }

        return material;
    }

    private float CurrentEnergyOrbScale()
    {
        if (energyOrbCollapseTicksLeft >= 0)
        {
            float collapseProgress = Mathf.Clamp01(
                energyOrbCollapseTicksLeft / (float)EnergyOrbCollapseTicks
            );
            return energyOrbCollapseStartScale
                * (
                    manualShutdownActive
                        ? collapseProgress
                        : EasingUtility.EaseOutQuad(collapseProgress)
                );
        }

        if (energyOrbAnimationTicks < EnergyOrbIgnitionTicks)
        {
            return EasingUtility.EaseOutQuad(
                Mathf.Clamp01(energyOrbAnimationTicks / (float)EnergyOrbIgnitionTicks)
            );
        }

        int cycleTick = (energyOrbAnimationTicks - EnergyOrbIgnitionTicks) % EnergyOrbCycleTicks;
        float minScale = 0.8f;
        float maxScale = 1f;
        if (starvedShutdownTicksLeft >= 0)
        {
            float starvedTicksTotal = Mathf.Max(1, Props.starvedShutdownHours * TicksPerHour);
            float starvedProgress = Mathf.Clamp01(
                (starvedTicksTotal - starvedShutdownTicksLeft) / starvedTicksTotal
            );
            starvedProgress = EasingUtility.EaseOutQuad(starvedProgress);
            minScale = Mathf.Lerp(0.8f, 0.3f, starvedProgress);
            maxScale = Mathf.Lerp(1f, 0.5f, starvedProgress);
        }

        if (cycleTick < EnergyOrbCycleHalfTicks)
        {
            float cycleProgress = EasingUtility.EaseInOutQuad(
                cycleTick / (float)EnergyOrbCycleHalfTicks
            );
            return Mathf.Lerp(maxScale, minScale, cycleProgress);
        }

        float cycleReturnProgress = EasingUtility.EaseInOutQuad(
            (cycleTick - EnergyOrbCycleHalfTicks) / (float)EnergyOrbCycleHalfTicks
        );
        return Mathf.Lerp(
            minScale,
            maxScale,
            cycleReturnProgress
        );
    }

    public override string CompInspectStringExtra()
    {
        List<string> lines = new List<string>();
        lines.Add("MEXY_FusionReactor_CurrentPower".Translate(Mathf.RoundToInt(currentPowerW)));
        lines.Add("MEXY_FusionReactor_CurrentEfficiency".Translate(CurrentEfficiencyWdPerUnit.ToString("F0")));
        lines.Add("MEXY_FusionReactor_EstimatedDepletion".Translate(GetEstimatedFuelTimeText()));
        lines.Add(
            "MEXY_FusionReactor_IgnitionFuelStored".Translate(
                storedIgnitionFuel,
                IgnitionFuelCapacity
            )
        );
        lines.Add(
            manualShutdownActive
                ? "MEXY_FusionReactor_ShuttingDown".Translate()
                : ignited
                ? "MEXY_FusionReactor_StateIgnited".Translate()
                : "MEXY_FusionReactor_StateOffline".Translate()
        );

        if (ignited && starvedShutdownTicksLeft >= 0)
        {
            lines.Add(
                "MEXY_FusionReactor_StarvedCountdown".Translate(
                    starvedShutdownTicksLeft.ToStringTicksToPeriod()
                )
            );
        }

        return string.Join("\n", lines);
    }

    public override IEnumerable<Gizmo> CompGetGizmosExtra()
    {
        foreach (Gizmo gizmo in base.CompGetGizmosExtra())
        {
            yield return gizmo;
        }

        yield return new Gizmo_FusionReactorPanel(this);
        if (Prefs.DevMode)
        {
            yield return new Command_Toggle
            {
                defaultLabel = "MEXY_FusionReactor_ToggleLightAnchorCenterLabel".Translate(),
                defaultDesc = "MEXY_FusionReactor_ToggleLightAnchorCenterDesc".Translate(),
                icon = TexCommand.DesirePower,
                isActive = () => showLightAnchorCenterCell,
                toggleAction = delegate { showLightAnchorCenterCell = !showLightAnchorCenterCell; }
            };
        }
    }

    public override void PostExposeData()
    {
        base.PostExposeData();
        Scribe_Values.Look(ref ignited, "ignited", false);
        Scribe_Values.Look(ref currentPowerW, "currentPowerW", 0f);
        Scribe_Values.Look(ref targetPowerW, "targetPowerW", 0f);
        Scribe_Values.Look(ref starvedShutdownTicksLeft, "starvedShutdownTicksLeft", -1);
        Scribe_Values.Look(ref energyOrbAnimationTicks, "energyOrbAnimationTicks", 0);
        Scribe_Values.Look(ref energyOrbCollapseTicksLeft, "energyOrbCollapseTicksLeft", -1);
        Scribe_Values.Look(ref energyOrbCollapseStartScale, "energyOrbCollapseStartScale", 0f);
        Scribe_Values.Look(ref manualShutdownActive, "manualShutdownActive", false);
        Scribe_Values.Look(ref manualShutdownStartPowerW, "manualShutdownStartPowerW", 0f);
        Scribe_Values.Look(ref storedIgnitionFuel, "storedIgnitionFuel", 0);
        Scribe_Values.Look(ref ignitionFuelLoadRequested, "ignitionFuelLoadRequested", false);
        Scribe_Values.Look(ref nextAutoIgnitionFuelCheckTick, "nextAutoIgnitionFuelCheckTick", 0);
        Scribe_Values.Look(ref allowAutoLoadIgnitionFuel, "allowAutoLoadIgnitionFuel", true);
        Scribe_Values.Look(ref autoIgnitionFuelAvailable, "autoIgnitionFuelAvailable", false);
        Scribe_Values.Look(ref showLightAnchorCenterCell, "showLightAnchorCenterCell", false);
        Scribe_References.Look(ref lightAnchor, "lightAnchor");
        if (Scribe.mode == LoadSaveMode.PostLoadInit)
        {
            storedIgnitionFuel = Mathf.Clamp(
                storedIgnitionFuel,
                0,
                IgnitionFuelCapacity
            );
            ignitionFuelLoadRequested = false;
        }
    }

    public override void PostDeSpawn(Map map, DestroyMode mode = DestroyMode.Vanish)
    {
        base.PostDeSpawn(map, mode);
        DestroyLightAnchor();
    }

    private void TickReactor()
    {
        if (!ignited)
        {
            currentPowerW = 0f;
            return;
        }

        if (energyOrbCollapseTicksLeft >= 0)
        {
            if (manualShutdownActive)
            {
                float collapseProgress = Mathf.Clamp01(
                    energyOrbCollapseTicksLeft / (float)EnergyOrbCollapseTicks
                );
                currentPowerW = manualShutdownStartPowerW * collapseProgress;
            }
            else
            {
                currentPowerW = 0f;
            }
            energyOrbCollapseTicksLeft--;
            if (energyOrbCollapseTicksLeft <= 0)
            {
                Extinguish(!manualShutdownActive);
            }
            return;
        }

        if (FlickComp is { SwitchIsOn: false })
        {
            return;
        }

        float runtimeTargetPower = Mathf.Max(Props.minPowerW, targetPowerW);
        bool hasStandardFuel = RefuelComp is { HasFuel: true };

        if (!hasStandardFuel)
        {
            runtimeTargetPower = Props.minPowerW;
            if (starvedShutdownTicksLeft < 0)
            {
                starvedShutdownTicksLeft = Props.starvedShutdownHours * TicksPerHour;
            }
            else
            {
                starvedShutdownTicksLeft--;
                if (starvedShutdownTicksLeft <= 0)
                {
                    currentPowerW = 0f;
                    energyOrbCollapseStartScale = CurrentEnergyOrbScale();
                    energyOrbCollapseTicksLeft = EnergyOrbCollapseTicks;
                    manualShutdownActive = false;
                    manualShutdownStartPowerW = 0f;
                    starvedShutdownTicksLeft = -1;
                    return;
                }
            }
        }
        else
        {
            starvedShutdownTicksLeft = -1;
            energyOrbCollapseTicksLeft = -1;
            energyOrbCollapseStartScale = 0f;
        }

        if (energyOrbAnimationTicks < EnergyOrbIgnitionTicks)
        {
            float ignitionProgress = Mathf.Clamp01(
                (energyOrbAnimationTicks + 1) / (float)EnergyOrbIgnitionTicks
            );
            currentPowerW = Props.minPowerW * EasingUtility.EaseOutQuad(ignitionProgress);
        }
        else
        {
            float maxChangePerTick = Mathf.Max(0.0001f, Props.powerChangePerDayW / TicksPerDay);
            currentPowerW = Mathf.MoveTowards(currentPowerW, runtimeTargetPower, maxChangePerTick);
        }

        if (hasStandardFuel)
        {
            float fuelNeedThisTick = GetFuelUsePerTick(currentPowerW);
            if (fuelNeedThisTick > 0f)
            {
                RefuelComp.ConsumeFuel(Mathf.Min(fuelNeedThisTick, RefuelComp.Fuel));
            }
        }
    }

    private void UpdatePowerOutput()
    {
        if (PowerComp == null)
        {
            return;
        }

        bool switchedOn = FlickComp == null || FlickComp.SwitchIsOn;
        PowerComp.PowerOutput = ignited && switchedOn ? currentPowerW : 0f;
    }

    private float CurrentEfficiencyWdPerUnit => ignited ? GetEfficiencyWdPerUnit(currentPowerW) : 0f;

    private float GetEfficiencyWdPerUnit(float powerW)
    {
        float clamped = Mathf.Max(Props.minPowerW, powerW);
        float exponent = -Props.efficiencyCurveK * (clamped - Props.minPowerW);
        return Props.maxEfficiencyWdPerUnit
            - (Props.maxEfficiencyWdPerUnit - Props.minEfficiencyWdPerUnit) * Mathf.Exp(exponent);
    }

    private float GetFuelUsePerTick(float powerW)
    {
        float efficiency = Mathf.Max(1f, GetEfficiencyWdPerUnit(powerW));
        float conversionFactor = Mathf.Max(0.0001f, Props.fuelConversionFactor);
        return powerW / (TicksPerDay * efficiency * conversionFactor);
    }

    private string GetEstimatedFuelTimeText()
    {
        if (RefuelComp == null || RefuelComp.Fuel <= 0f)
        {
            return "MEXY_FusionReactor_NoFuel".Translate();
        }

        float perTick = GetFuelUsePerTick(Mathf.Max(currentPowerW, Props.minPowerW));
        if (perTick <= 0f)
        {
            return "MEXY_FusionReactor_Infinite".Translate();
        }

        int ticks = Mathf.Max(1, Mathf.RoundToInt(RefuelComp.Fuel / perTick));
        return ticks.ToStringTicksToPeriod();
    }

    private void TryIgnite()
    {
        if (ignited)
        {
            return;
        }

        if (storedIgnitionFuel < Props.ignitionFuelRequired)
        {
            Messages.Message(
                "MEXY_FusionReactor_NoIgnitionFuel".Translate(),
                parent,
                MessageTypeDefOf.RejectInput,
                false
            );
            return;
        }

        storedIgnitionFuel -= Props.ignitionFuelRequired;
        ignited = true;
        currentPowerW = 0f;
        targetPowerW = Mathf.Max(Props.minPowerW, targetPowerW);
        starvedShutdownTicksLeft = -1;
        energyOrbAnimationTicks = 0;
        energyOrbCollapseTicksLeft = -1;
        energyOrbCollapseStartScale = 0f;
        manualShutdownActive = false;
        manualShutdownStartPowerW = 0f;

        Messages.Message(
            "MEXY_FusionReactor_IgnitedMessage".Translate(),
            parent,
            MessageTypeDefOf.PositiveEvent,
            false
        );
        UpdateLightAnchor();
    }

    private void StartManualShutdown()
    {
        if (!ignited || manualShutdownActive)
        {
            return;
        }

        manualShutdownActive = true;
        manualShutdownStartPowerW = currentPowerW;
        energyOrbCollapseStartScale = CurrentEnergyOrbScale();
        energyOrbCollapseTicksLeft = EnergyOrbCollapseTicks;
        starvedShutdownTicksLeft = -1;
    }

    private void Extinguish(bool starved = true)
    {
        ignited = false;
        currentPowerW = 0f;
        starvedShutdownTicksLeft = -1;
        energyOrbAnimationTicks = 0;
        energyOrbCollapseTicksLeft = -1;
        energyOrbCollapseStartScale = 0f;
        manualShutdownActive = false;
        manualShutdownStartPowerW = 0f;
        Messages.Message(
            (
                starved
                    ? "MEXY_FusionReactor_ExtinguishedMessage"
                    : "MEXY_FusionReactor_ShutdownMessage"
            ).Translate(),
            parent,
            starved ? MessageTypeDefOf.NegativeEvent : MessageTypeDefOf.NeutralEvent,
            false
        );
        UpdatePowerOutput();
        DestroyLightAnchor();
    }

    private void UpdateLightAnchor()
    {
        bool active = ignited
            && (FlickComp == null || FlickComp.SwitchIsOn || energyOrbCollapseTicksLeft >= 0);
        if (!Props.lightAnchorEnabled || !active || !parent.Spawned || Props.lightAnchorThingDef == null)
        {
            DestroyLightAnchor();
            return;
        }

        Map map = parent.Map;
        IntVec3 targetCell = LightAnchorCell();
        if (!targetCell.InBounds(map))
        {
            DestroyLightAnchor();
            return;
        }

        bool anchorReady = lightAnchor is { Destroyed: false, Spawned: true }
            && lightAnchor.Map == map
            && lightAnchor.Position == targetCell;
        if (!anchorReady)
        {
            DestroyLightAnchor();
            lightAnchor = ThingMaker.MakeThing(Props.lightAnchorThingDef);
            GenSpawn.Spawn(lightAnchor, targetCell, map);
        }

        CompGlower glower = lightAnchor.TryGetComp<CompGlower>();
        if (glower != null
            && Props.lightAnchorGlowRadius >= 0f
            && !Mathf.Approximately(glower.GlowRadius, Props.lightAnchorGlowRadius))
        {
            glower.GlowRadius = Props.lightAnchorGlowRadius;
            glower.ForceRegister(map);
        }
    }

    private void DestroyLightAnchor()
    {
        if (lightAnchor is { Destroyed: false })
        {
            lightAnchor.Destroy();
        }
        lightAnchor = null;
    }

    private IntVec3 LightAnchorCell()
    {
        Vector3 baseDrawOffset = parent.def.graphicData.DrawOffsetForRot(parent.Rotation);
        Vector3 energyOrbDrawOffset = float.IsNaN(Props.energyOrbDrawOffset.x)
            ? baseDrawOffset
            : Props.energyOrbDrawOffset;
        IntVec3 cell = (parent.DrawPos + energyOrbDrawOffset).ToIntVec3();
        return cell + Props.lightAnchorCellOffset;
    }

    private void UpdateAutoIgnitionFuelLoadAvailability()
    {
        if (!allowAutoLoadIgnitionFuel)
        {
            autoIgnitionFuelAvailable = false;
            return;
        }

        int ticksGame = Find.TickManager?.TicksGame ?? 0;
        if (ticksGame < nextAutoIgnitionFuelCheckTick)
        {
            return;
        }

        nextAutoIgnitionFuelCheckTick =
            ticksGame
            + AutoIgnitionFuelCheckIntervalTicks
            + parent.thingIDNumber % AutoIgnitionFuelCheckIntervalTicks;
        autoIgnitionFuelAvailable = false;
        Map map = parent.MapHeld;
        if (IgnitionFuelSpace <= 0 || map == null || Props.ignitionFuelDef == null)
        {
            return;
        }

        List<Thing> stacks = map.listerThings.ThingsOfDef(Props.ignitionFuelDef);
        for (int i = 0; i < stacks.Count; i++)
        {
            Thing t = stacks[i];
            if (t.Destroyed || t.stackCount <= 0)
            {
                continue;
            }

            autoIgnitionFuelAvailable = true;
            return;
        }
    }

    private void ToggleAutoLoadIgnitionFuel()
    {
        allowAutoLoadIgnitionFuel = !allowAutoLoadIgnitionFuel;
        if (!allowAutoLoadIgnitionFuel)
        {
            autoIgnitionFuelAvailable = false;
        }
        else
        {
            nextAutoIgnitionFuelCheckTick = 0;
        }
    }

    private void ToggleAutoLoadStandardFuel()
    {
        if (RefuelComp != null)
        {
            RefuelComp.allowAutoRefuel = !RefuelComp.allowAutoRefuel;
        }
    }

    private void TryUnloadIgnitionFuelStorage()
    {
        if (storedIgnitionFuel <= 0 || parent.MapHeld == null || Props.ignitionFuelDef == null)
        {
            return;
        }

        ignitionFuelLoadRequested = false;
        int count = storedIgnitionFuel;
        Thing fuel = ThingMaker.MakeThing(Props.ignitionFuelDef);
        fuel.stackCount = count;
        IntVec3 dropCell = parent.InteractionCell.IsValid ? parent.InteractionCell : parent.PositionHeld;
        if (GenPlace.TryPlaceThing(fuel, dropCell, parent.MapHeld, ThingPlaceMode.Near))
        {
            storedIgnitionFuel = 0;
            Messages.Message(
                "MEXY_FusionReactor_UnloadIgnitionFuelSuccess".Translate(count),
                parent,
                MessageTypeDefOf.PositiveEvent,
                false
            );
        }
        else
        {
            Messages.Message(
                "MEXY_FusionReactor_UnloadIgnitionFuelFailed".Translate(),
                parent,
                MessageTypeDefOf.RejectInput,
                false
            );
        }
    }

    private void TryUnloadStandardFuel()
    {
        if (RefuelComp == null || RefuelComp.Fuel < 1f || parent.MapHeld == null)
        {
            Messages.Message(
                "MEXY_FusionReactor_UnloadStandardFuelNoFuel".Translate(),
                parent,
                MessageTypeDefOf.RejectInput,
                false
            );
            return;
        }

        ThingDef fuelDef = null;
        foreach (ThingDef allowedDef in RefuelComp.Props.fuelFilter.AllowedThingDefs)
        {
            fuelDef = allowedDef;
            break;
        }

        if (fuelDef == null)
        {
            Messages.Message(
                "MEXY_FusionReactor_UnloadStandardFuelFailed".Translate(),
                parent,
                MessageTypeDefOf.RejectInput,
                false
            );
            return;
        }

        int remaining = Mathf.FloorToInt(RefuelComp.Fuel);
        int placed = 0;
        int stackLimit = Mathf.Max(1, fuelDef.stackLimit);
        IntVec3 dropCell = parent.InteractionCell.IsValid ? parent.InteractionCell : parent.PositionHeld;
        while (remaining > 0)
        {
            int stackCount = Mathf.Min(remaining, stackLimit);
            Thing fuel = ThingMaker.MakeThing(fuelDef);
            fuel.stackCount = stackCount;
            if (!GenPlace.TryPlaceThing(fuel, dropCell, parent.MapHeld, ThingPlaceMode.Near))
            {
                break;
            }

            placed += stackCount;
            remaining -= stackCount;
        }

        if (placed <= 0)
        {
            Messages.Message(
                "MEXY_FusionReactor_UnloadStandardFuelFailed".Translate(),
                parent,
                MessageTypeDefOf.RejectInput,
                false
            );
            return;
        }

        RefuelComp.ConsumeFuel(Mathf.Min(placed, RefuelComp.Fuel));
        Messages.Message(
            "MEXY_FusionReactor_UnloadStandardFuelSuccess".Translate(placed),
            parent,
            MessageTypeDefOf.PositiveEvent,
            false
        );
    }

    internal Job PendingIgnitionFuelLoadJobFor(Pawn pawn, bool forced = false)
    {
        if (!HasPendingIgnitionFuelLoad || parent.MapHeld == null || parent.IsForbidden(pawn))
        {
            return null;
        }

        if (!pawn.CanReserveAndReach(parent, PathEndMode.InteractionCell, Danger.Deadly, 1, -1, null, forced))
        {
            return null;
        }

        List<Thing> stacks = parent.MapHeld.listerThings.ThingsOfDef(Props.ignitionFuelDef);
        for (int i = 0; i < stacks.Count; i++)
        {
            Thing fuel = stacks[i];
            if (fuel.Destroyed || fuel.stackCount <= 0 || fuel.IsForbidden(pawn))
            {
                continue;
            }

            int count = Math.Min(IgnitionFuelSpace, fuel.stackCount);
            if (count <= 0)
            {
                break;
            }

            if (!pawn.CanReserveAndReach(fuel, PathEndMode.ClosestTouch, Danger.Deadly, 1, count, null, forced))
            {
                continue;
            }

            Job job = JobMaker.MakeJob(
                global::MiliraExpandedXY.Defof_MEXY.MEXY_LoadIgnitionFuelToFusionReactor,
                fuel,
                parent
            );
            job.count = count;
            return job;
        }

        return null;
    }

    internal bool TryAcceptIgnitionFuel(Thing fuel)
    {
        if (fuel == null || fuel.Destroyed || fuel.def != Props.ignitionFuelDef)
        {
            return false;
        }

        int accepted = Math.Min(IgnitionFuelSpace, fuel.stackCount);
        if (accepted <= 0)
        {
            ignitionFuelLoadRequested = false;
            return false;
        }

        storedIgnitionFuel += accepted;
        if (accepted >= fuel.stackCount)
        {
            fuel.Destroy();
        }
        else
        {
            fuel.stackCount -= accepted;
        }

        if (IgnitionFuelSpace <= 0)
        {
            ignitionFuelLoadRequested = false;
        }
        return true;
    }

    [StaticConstructorOnStartup]
    private sealed class Gizmo_FusionReactorPanel : Gizmo
    {
        private const float Width = 560f;
        private const float PanelHeight = Gizmo.Height;
        private const float Padding = 6f;
        private const float EdgeGap = 4f;
        private const float ButtonStackHeight = 67f;
        private const float ButtonWidth = 86f;
        private const float ButtonHeight = 20f;
        private const float ButtonGap = (ButtonStackHeight - ButtonHeight * 3f) / 2f;
        private const float BarHeight = ButtonHeight;
        private static readonly Color ColorPanelBorder = new(51f / 255f, 65f / 255f, 85f / 255f, 0.55f);
        private static readonly Color ColorPanelFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.72f);
        private static readonly Color ColorToolbarFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.55f);
        private static readonly Color ColorBorderHover = new(31f / 255f, 190f / 255f, 214f / 255f, 0.5f);
        private static readonly Color ColorCornerTrim = new(31f / 255f, 190f / 255f, 214f / 255f, 0.6f);
        private static readonly Color ColorHeaderAccent = new(34f / 255f, 211f / 255f, 238f / 255f, 1f);
        private static readonly Color ColorHeaderSubtitle = new(144f / 255f, 161f / 255f, 185f / 255f, 1f);
        private static readonly Color ColorSelectedFill = new(34f / 255f, 211f / 255f, 238f / 255f, 0.2f);
        private static readonly Color ColorSliderTrackFill = new(2f / 255f, 6f / 255f, 23f / 255f, 0.65f);
        private static readonly Color ColorSliderThumbFill = new(34f / 255f, 211f / 255f, 238f / 255f, 0.35f);
        private static readonly Color ColorIgnitionFuelFill = new(248f / 255f, 113f / 255f, 113f / 255f, 0.58f);
        private static readonly Color ColorStandardFuelFill = new(250f / 255f, 204f / 255f, 21f / 255f, 0.58f);
        private static readonly Texture2D EfficiencyFillTex = SolidColorMaterials.NewSolidColorTexture(new Color(34f / 255f, 211f / 255f, 238f / 255f, 0.62f));
        private static readonly Texture2D IgnitionFuelFillTex = SolidColorMaterials.NewSolidColorTexture(ColorIgnitionFuelFill);
        private static readonly Texture2D StandardFuelFillTex = SolidColorMaterials.NewSolidColorTexture(ColorStandardFuelFill);
        private static readonly Texture2D EmptyBarTex = SolidColorMaterials.NewSolidColorTexture(new Color(2f / 255f, 6f / 255f, 23f / 255f, 0.9f));
        private readonly FusionReactor_ThingComp comp;

        public Gizmo_FusionReactorPanel(FusionReactor_ThingComp comp)
        {
            this.comp = comp;
            Order = -9999f;
        }

        public override float GetWidth(float maxWidth) => Width;

        public override GizmoResult GizmoOnGUI(Vector2 top, float maxWidth, GizmoRenderParms parms)
        {
            Rect panel = new(top.x, top.y, GetWidth(maxWidth), PanelHeight);
            DrawCodexFrame(panel, ColorPanelFill, ColorPanelBorder, ColorCornerTrim, 14f, 2f);

            GameFont oldFont = Text.Font;
            TextAnchor oldAnchor = Text.Anchor;
            Color oldColor = GUI.color;

            float buttonX = panel.x + EdgeGap;
            Rect ignitionButton = new(buttonX, panel.y + EdgeGap, ButtonWidth, ButtonHeight);
            if (DrawCodexButton(ignitionButton, IgnitionButtonLabel, comp.ignited))
            {
                if (comp.ignited)
                {
                    comp.StartManualShutdown();
                }
                else
                {
                    comp.TryIgnite();
                }
            }
            TooltipHandler.TipRegion(ignitionButton, IgnitionButtonTooltip);

            Rect powerButton = new(buttonX, ignitionButton.yMax + ButtonGap, ButtonWidth, ButtonHeight);
            if (DrawCodexButton(powerButton, "MEXY_FusionReactor_PowerMenuLabel".Translate(), false))
            {
                OpenPowerDialog();
            }
            TooltipHandler.TipRegion(powerButton, "MEXY_FusionReactor_PowerMenuDesc".Translate(Mathf.RoundToInt(comp.targetPowerW)));

            Rect fuelButton = new(buttonX, powerButton.yMax + ButtonGap, ButtonWidth, ButtonHeight);
            if (DrawCodexButton(fuelButton, "MEXY_FusionReactor_UnloadButtonLabel".Translate(), false))
            {
                OpenUnloadFloatMenu();
            }
            TooltipHandler.TipRegion(fuelButton, "MEXY_FusionReactor_UnloadButtonDesc".Translate());

            float contentX = buttonX + ButtonWidth + Padding;
            Rect content = new(contentX, panel.y + Padding, panel.xMax - contentX - Padding, panel.height - Padding * 2f);

            Text.Font = GameFont.Tiny;
            Text.Anchor = TextAnchor.UpperLeft;
            GUI.color = ColorHeaderAccent;
            float headerY = ignitionButton.center.y - 9f;
            float headerWidth = Mathf.Min(190f, content.width * 0.48f);
            Widgets.Label(new Rect(content.x, headerY, headerWidth, 18f), HeaderText);
            GUI.color = ColorHeaderSubtitle;
            Widgets.Label(new Rect(content.x + headerWidth + Padding, headerY, content.width - headerWidth - Padding, 18f), PowerText);

            Rect efficiencyBarRect = new(content.x, powerButton.center.y - BarHeight * 0.5f, content.width, BarHeight);
            DrawProgressBar(
                efficiencyBarRect,
                EfficiencyFill,
                EfficiencyLabel,
                EfficiencyFillTex
            );

            float splitBarWidth = (content.width - ButtonGap) * 0.5f;
            Rect ignitionFuelBarRect = new(content.x, fuelButton.center.y - BarHeight * 0.5f, splitBarWidth, BarHeight);
            Rect standardFuelBarRect = new(ignitionFuelBarRect.xMax + ButtonGap, ignitionFuelBarRect.y, splitBarWidth, BarHeight);
            if (DrawToggleProgressBar(
                ignitionFuelBarRect,
                IgnitionFuelFill,
                IgnitionFuelLabel,
                IgnitionFuelFillTex,
                comp.allowAutoLoadIgnitionFuel
            ))
            {
                comp.ToggleAutoLoadIgnitionFuel();
            }
            TooltipHandler.TipRegion(
                ignitionFuelBarRect,
                "MEXY_FusionReactor_AutoLoadIgnitionFuelTooltip".Translate(
                    comp.allowAutoLoadIgnitionFuel
                        ? "MEXY_FusionReactor_AutoLoadAllowed".Translate()
                        : "MEXY_FusionReactor_AutoLoadForbidden".Translate()
                )
            );
            if (DrawToggleProgressBar(
                standardFuelBarRect,
                StandardFuelFill,
                StandardFuelLabel,
                StandardFuelFillTex,
                StandardFuelAutoLoadAllowed
            ))
            {
                comp.ToggleAutoLoadStandardFuel();
            }
            TooltipHandler.TipRegion(
                standardFuelBarRect,
                "MEXY_FusionReactor_AutoLoadStandardFuelTooltip".Translate(
                    StandardFuelAutoLoadAllowed
                        ? "MEXY_FusionReactor_AutoLoadAllowed".Translate()
                        : "MEXY_FusionReactor_AutoLoadForbidden".Translate()
                )
            );

            TooltipHandler.TipRegion(content, TooltipText);
            Text.Font = oldFont;
            Text.Anchor = oldAnchor;
            GUI.color = oldColor;
            return new GizmoResult(GizmoState.Clear);
        }

        private string IgnitionButtonLabel =>
            comp.ignited
                ? "MEXY_FusionReactor_ShutdownLabel".Translate()
                : "MEXY_FusionReactor_IgniteButtonLabel".Translate();

        private string IgnitionButtonTooltip =>
            comp.ignited
                ? "MEXY_FusionReactor_ShutdownDesc".Translate()
                : "MEXY_FusionReactor_IgniteDesc".Translate(
                    comp.Props.ignitionFuelRequired,
                    comp.storedIgnitionFuel,
                    comp.IgnitionFuelCapacity
                );

        private string HeaderText
        {
            get
            {
                if (comp.manualShutdownActive)
                {
                    return "MEXY_FusionReactor_ShuttingDown".Translate();
                }
                if (comp.FlickComp is { SwitchIsOn: false })
                {
                    return "MEXY_FusionReactor_SwitchedOff".Translate();
                }
                if (comp.energyOrbCollapseTicksLeft >= 0)
                {
                    return "MEXY_FusionReactor_StateOffline".Translate();
                }
                if (!comp.ignited)
                {
                    return "MEXY_FusionReactor_StateOffline".Translate();
                }
                if (comp.starvedShutdownTicksLeft >= 0)
                {
                    return "MEXY_FusionReactor_StarvedCountdown".Translate(comp.starvedShutdownTicksLeft.ToStringTicksToPeriod());
                }
                if (comp.energyOrbAnimationTicks < EnergyOrbIgnitionTicks)
                {
                    return "MEXY_FusionReactor_IgniteLabel".Translate() + " " + Mathf.Clamp01(comp.energyOrbAnimationTicks / (float)EnergyOrbIgnitionTicks).ToStringPercent();
                }
                return "MEXY_FusionReactor_StateIgnited".Translate();
            }
        }

        private string PowerText =>
            "MEXY_FusionReactor_PowerCompact".Translate(
                Mathf.RoundToInt(comp.currentPowerW),
                Mathf.RoundToInt(comp.targetPowerW)
            );

        private float EfficiencyFill =>
            Mathf.InverseLerp(2000f, 9000f, comp.CurrentEfficiencyWdPerUnit);

        private string EfficiencyLabel =>
            "MEXY_FusionReactor_EfficiencyBar".Translate(
                Mathf.RoundToInt(comp.CurrentEfficiencyWdPerUnit)
            );

        private float IgnitionFuelFill =>
            comp.IgnitionFuelCapacity > 0
                ? Mathf.Clamp01(comp.storedIgnitionFuel / (float)comp.IgnitionFuelCapacity)
                : 0f;

        private string IgnitionFuelLabel =>
            "MEXY_FusionReactor_IgnitionFuelCompact".Translate(
                comp.storedIgnitionFuel,
                comp.IgnitionFuelCapacity
            );

        private float StandardFuelFill =>
            comp.RefuelComp?.Props?.fuelCapacity > 0f
                ? Mathf.Clamp01(comp.RefuelComp.Fuel / comp.RefuelComp.Props.fuelCapacity)
                : 0f;

        private string StandardFuelLabel =>
            "MEXY_FusionReactor_StandardFuelCompact".Translate(
                comp.RefuelComp != null ? Mathf.FloorToInt(comp.RefuelComp.Fuel) : 0,
                comp.RefuelComp != null ? Mathf.RoundToInt(comp.RefuelComp.Props.fuelCapacity) : 0
            );

        private bool StandardFuelAutoLoadAllowed => comp.RefuelComp?.allowAutoRefuel == true;

        private void OpenPowerDialog()
        {
            Find.WindowStack.Add(new Dialog_FusionReactorPower(comp));
        }

        private void OpenUnloadFloatMenu()
        {
            int standardFuelCount = comp.RefuelComp != null
                ? Mathf.FloorToInt(comp.RefuelComp.Fuel)
                : 0;
            List<FloatMenuOption> options = new()
            {
                new FloatMenuOption(
                    "MEXY_FusionReactor_UnloadStandardFuelOption".Translate(standardFuelCount),
                    standardFuelCount > 0 ? comp.TryUnloadStandardFuel : null
                ),
                new FloatMenuOption(
                    "MEXY_FusionReactor_UnloadIgnitionFuelOption".Translate(comp.storedIgnitionFuel),
                    comp.storedIgnitionFuel > 0 ? comp.TryUnloadIgnitionFuelStorage : null
                )
            };
            Find.WindowStack.Add(new FloatMenu(options));
        }

        private string TooltipText =>
            "MEXY_FusionReactor_StatusDesc".Translate(
                Mathf.RoundToInt(comp.currentPowerW),
                Mathf.RoundToInt(comp.targetPowerW),
                comp.CurrentEfficiencyWdPerUnit.ToString("F0"),
                comp.GetEstimatedFuelTimeText(),
                comp.storedIgnitionFuel,
                comp.IgnitionFuelCapacity
            );

        private static bool DrawCodexButton(Rect rect, string label, bool selected)
        {
            DrawCodexFrame(
                rect,
                selected ? ColorSelectedFill : ColorToolbarFill,
                Mouse.IsOver(rect) ? ColorBorderHover : ColorPanelBorder,
                selected ? ColorHeaderAccent : ColorCornerTrim,
                8f,
                2f
            );
            Text.Anchor = TextAnchor.MiddleCenter;
            Text.Font = GameFont.Tiny;
            GUI.color = selected ? ColorHeaderAccent : Color.white;
            Widgets.Label(rect, label);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            return Widgets.ButtonInvisible(rect);
        }

        private static void DrawProgressBar(Rect rect, float fill, string label, Texture2D fillTex)
        {
            CodexUIUtility.DrawFlatProgressBar(rect, fill, label, fillTex, EmptyBarTex);
        }

        private static bool DrawToggleProgressBar(Rect rect, float fill, string label, Texture2D fillTex, bool enabled)
        {
            float checkSize = rect.height;
            const float checkGap = 3f;
            Rect barRect = new(rect.x, rect.y, Mathf.Max(0f, rect.width - checkSize - checkGap), rect.height);
            Rect checkRect = new(barRect.xMax + checkGap, rect.y, checkSize, checkSize);
            CodexUIUtility.DrawFlatProgressBar(barRect, fill, label, fillTex, EmptyBarTex);
            DrawBarCheck(checkRect, enabled);
            GUI.color = Color.white;
            Text.Anchor = TextAnchor.UpperLeft;
            return Widgets.ButtonInvisible(rect);
        }

        private static void DrawBarCheck(Rect rect, bool enabled)
        {
            const float borderThickness = 2f;
            Color border = ColorHeaderAccent;
            border.a = 0.95f;
            Color fill = enabled
                ? new Color(ColorHeaderAccent.r, ColorHeaderAccent.g, ColorHeaderAccent.b, 0.72f)
                : new Color(0f, 0f, 0f, 0.92f);
            Widgets.DrawRectFast(rect.ContractedBy(borderThickness), fill);
            Widgets.DrawRectFast(new Rect(rect.x, rect.y, rect.width, borderThickness), border);
            Widgets.DrawRectFast(new Rect(rect.x, rect.yMax - borderThickness, rect.width, borderThickness), border);
            Widgets.DrawRectFast(new Rect(rect.x, rect.y, borderThickness, rect.height), border);
            Widgets.DrawRectFast(new Rect(rect.xMax - borderThickness, rect.y, borderThickness, rect.height), border);
            if (!enabled)
            {
                return;
            }

            Color tick = new(0.02f, 0.06f, 0.08f, 1f);
            float unit = rect.height / 20f;
            DrawRotatedRect(new Rect(rect.x + 4f * unit, rect.y + 10f * unit, 6f * unit, 2f * unit), 42f, tick);
            DrawRotatedRect(new Rect(rect.x + 8f * unit, rect.y + 9f * unit, 9f * unit, 2f * unit), -45f, tick);
        }

        private static void DrawRotatedRect(Rect rect, float angle, Color color)
        {
            Matrix4x4 oldMatrix = GUI.matrix;
            GUIUtility.RotateAroundPivot(angle, rect.center);
            Widgets.DrawRectFast(rect, color);
            GUI.matrix = oldMatrix;
        }

        private sealed class Dialog_FusionReactorPower : Window
        {
            private const float DialogWidth = 500f;
            private const float DialogHeight = 260f;
            private const float MinTargetPowerW = 2000f;
            private const float MaxTargetPowerW = 100000f;
            private const float DialogPadding = 18f;
            private const float ButtonGap = 8f;
            private const float ButtonHeight = 28f;
            private readonly FusionReactor_ThingComp comp;
            private bool draggingSlider;

            public Dialog_FusionReactorPower(FusionReactor_ThingComp comp)
            {
                this.comp = comp;
                doCloseX = false;
                doWindowBackground = false;
                absorbInputAroundWindow = true;
                closeOnClickedOutside = true;
            }

            public override Vector2 InitialSize => new(DialogWidth, DialogHeight);

            public override void DoWindowContents(Rect inRect)
            {
                comp.targetPowerW = Mathf.Clamp(comp.targetPowerW, MinTargetPowerW, MaxTargetPowerW);
                DrawCodexFrame(inRect, ColorPanelFill, ColorPanelBorder, ColorCornerTrim, 18f, 2f);

                GameFont oldFont = Text.Font;
                TextAnchor oldAnchor = Text.Anchor;
                Color oldColor = GUI.color;

                Rect content = inRect.ContractedBy(DialogPadding);
                Text.Anchor = TextAnchor.UpperLeft;
                Text.Font = GameFont.Small;
                GUI.color = ColorHeaderAccent;
                Widgets.Label(new Rect(content.x, content.y, 120f, 24f), "MEXY_FusionReactor_PowerMenuLabel".Translate());
                GUI.color = ColorHeaderSubtitle;
                Widgets.Label(
                    new Rect(content.x + 126f, content.y + 1f, content.width - 126f, 24f),
                    "MEXY_FusionReactor_PowerMenuCurrent".Translate(Mathf.RoundToInt(comp.targetPowerW))
                );
                Text.Font = GameFont.Tiny;
                GUI.color = ColorHeaderSubtitle;
                Widgets.Label(
                    new Rect(content.x, content.y + 26f, content.width, 18f),
                    "MEXY_FusionReactor_PowerSliderSnapHint".Translate()
                );

                Rect sliderRect = new(content.x + 16f, content.y + 58f, content.width - 32f, 34f);
                const float sliderTrackInset = 10f;
                Rect trackRect = new(
                    sliderRect.x + sliderTrackInset,
                    sliderRect.center.y - 3f,
                    sliderRect.width - sliderTrackInset * 2f,
                    6f
                );
                Event evt = Event.current;
                if (evt != null)
                {
                    if (evt.type == EventType.MouseDown && evt.button == 0 && sliderRect.Contains(evt.mousePosition))
                    {
                        draggingSlider = true;
                        float t = Mathf.Clamp01((evt.mousePosition.x - trackRect.x) / Mathf.Max(1f, trackRect.width));
                        float targetPower = Mathf.Round(Mathf.Lerp(MinTargetPowerW, MaxTargetPowerW, t));
                        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                        {
                            targetPower = Mathf.Round(targetPower / 100f) * 100f;
                        }

                        comp.targetPowerW = Mathf.Clamp(targetPower, MinTargetPowerW, MaxTargetPowerW);
                        evt.Use();
                    }
                    else if (evt.type == EventType.MouseDrag && evt.button == 0 && draggingSlider)
                    {
                        float t = Mathf.Clamp01((evt.mousePosition.x - trackRect.x) / Mathf.Max(1f, trackRect.width));
                        float targetPower = Mathf.Round(Mathf.Lerp(MinTargetPowerW, MaxTargetPowerW, t));
                        if (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift))
                        {
                            targetPower = Mathf.Round(targetPower / 100f) * 100f;
                        }

                        comp.targetPowerW = Mathf.Clamp(targetPower, MinTargetPowerW, MaxTargetPowerW);
                        evt.Use();
                    }
                    else if (evt.type == EventType.MouseUp && evt.button == 0 && draggingSlider)
                    {
                        draggingSlider = false;
                        evt.Use();
                    }
                }

                float sliderT = Mathf.InverseLerp(MinTargetPowerW, MaxTargetPowerW, comp.targetPowerW);
                Widgets.DrawRectFast(trackRect, ColorSliderTrackFill);
                float thumbW = 12f;
                Rect thumbRect = new(
                    Mathf.Lerp(trackRect.x, trackRect.xMax, sliderT) - thumbW * 0.5f,
                    sliderRect.center.y - 9f,
                    thumbW,
                    18f
                );
                float filledWidth = Mathf.Max(0f, thumbRect.x - trackRect.x);
                if (filledWidth > 0f)
                {
                    Widgets.DrawRectFast(new Rect(trackRect.x, trackRect.y, filledWidth, trackRect.height), ColorSliderThumbFill);
                }

                DrawRectStroke(trackRect, ColorPanelBorder);
                Widgets.DrawRectFast(thumbRect, ColorSliderThumbFill);
                DrawRectStroke(thumbRect, ColorHeaderAccent);

                int[] adjustments =
                {
                    -100,
                    -1000,
                    -5000,
                    -10000,
                    100,
                    1000,
                    5000,
                    10000
                };
                float buttonWidth = (content.width - ButtonGap * 3f) / 4f;
                float buttonY = sliderRect.yMax + 30f;
                for (int i = 0; i < adjustments.Length; i++)
                {
                    int adjustment = adjustments[i];
                    int row = i / 4;
                    int column = i % 4;
                    Rect buttonRect = new(
                        content.x + column * (buttonWidth + ButtonGap),
                        buttonY + row * (ButtonHeight + ButtonGap),
                        buttonWidth,
                        ButtonHeight
                    );
                    string label = adjustment > 0 ? "+" + adjustment : adjustment.ToString();
                    if (DrawCodexButton(buttonRect, "MEXY_FusionReactor_AdjustPower".Translate(label), false))
                    {
                        comp.targetPowerW = Mathf.Clamp(comp.targetPowerW + adjustment, MinTargetPowerW, MaxTargetPowerW);
                    }
                }

                Text.Font = oldFont;
                Text.Anchor = oldAnchor;
                GUI.color = oldColor;
            }
        }

        private static void DrawCodexFrame(Rect rect, Color fill, Color border, Color corner, float cornerLength, float cornerThickness)
        {
            CodexUIUtility.DrawCodexFrame(rect, fill, border, corner, cornerLength, cornerThickness);
        }

        private static void DrawRectStroke(Rect rect, Color color)
        {
            Widgets.DrawRectFast(new Rect(rect.x, rect.y, rect.width, 1f), color);
            Widgets.DrawRectFast(new Rect(rect.x, rect.yMax - 1f, rect.width, 1f), color);
            Widgets.DrawRectFast(new Rect(rect.x, rect.y, 1f, rect.height), color);
            Widgets.DrawRectFast(new Rect(rect.xMax - 1f, rect.y, 1f, rect.height), color);
        }
    }
}

public class JobDriver_LoadIgnitionFuelToFusionReactor : JobDriver
{
    private Thing Fuel => job.targetA.Thing;
    private FusionReactor_ThingComp ReactorComp =>
        (job.targetB.Thing as ThingWithComps)?.GetComp<FusionReactor_ThingComp>();

    public override bool TryMakePreToilReservations(bool errorOnFailed)
    {
        return pawn.Reserve(job.targetA, job, 1, job.count, null, errorOnFailed)
            && pawn.Reserve(job.targetB, job, 1, -1, null, errorOnFailed);
    }

    protected override IEnumerable<Toil> MakeNewToils()
    {
        if (job.count < 1)
        {
            job.count = 1;
        }

        this.FailOnDestroyedOrNull(TargetIndex.A);
        this.FailOnDespawnedOrNull(TargetIndex.B);
        this.FailOn(() => ReactorComp == null || !ReactorComp.CanAcceptIgnitionFuel);
        this.FailOn(() =>
            ReactorComp == null || Fuel == null || Fuel.def != ReactorComp.Props.ignitionFuelDef
        );
        yield return Toils_Goto.GotoThing(TargetIndex.A, PathEndMode.ClosestTouch)
            .FailOnSomeonePhysicallyInteracting(TargetIndex.A);
        yield return Toils_Haul.StartCarryThing(TargetIndex.A);
        yield return Toils_Goto.GotoThing(TargetIndex.B, PathEndMode.InteractionCell);
        Toil load = Toils_General.Wait(30);
        load.FailOnCannotTouch(TargetIndex.B, PathEndMode.InteractionCell);
        load.WithProgressBarToilDelay(TargetIndex.B);
        yield return load;
        yield return Toils_General.Do(() =>
        {
            Thing carried = pawn.carryTracker.CarriedThing ?? Fuel;
            bool accepted = ReactorComp != null && ReactorComp.TryAcceptIgnitionFuel(carried);
            if (pawn.carryTracker.CarriedThing is { Destroyed: false })
            {
                pawn.carryTracker.TryDropCarriedThing(pawn.Position, ThingPlaceMode.Near, out _, null);
            }

            if (!accepted && ReactorComp != null)
            {
                Messages.Message(
                    "MEXY_FusionReactor_LoadIgnitionFuelFailed".Translate(),
                    job.targetB.Thing,
                    MessageTypeDefOf.RejectInput,
                    false
                );
            }
        });
    }
}

public class WorkGiver_LoadFusionReactorIgnitionFuel : WorkGiver_Scanner
{
    public override ThingRequest PotentialWorkThingRequest =>
        ThingRequest.ForDef(global::MiliraExpandedXY.Defof_MEXY.MiliraExpandedXY_FusionReactor);
    public override PathEndMode PathEndMode => PathEndMode.InteractionCell;

    public override Danger MaxPathDanger(Pawn pawn)
    {
        return Danger.Deadly;
    }

    public override bool ShouldSkip(Pawn pawn, bool forced = false)
    {
        List<Thing> reactors = pawn.Map?.listerThings?.ThingsOfDef(
            global::MiliraExpandedXY.Defof_MEXY.MiliraExpandedXY_FusionReactor
        );
        if (reactors == null)
        {
            return true;
        }

        for (int i = 0; i < reactors.Count; i++)
        {
            FusionReactor_ThingComp comp = (reactors[i] as ThingWithComps)
                ?.GetComp<FusionReactor_ThingComp>();
            if (comp is { HasPendingIgnitionFuelLoad: true })
            {
                return false;
            }
        }

        return true;
    }

    public override bool HasJobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        return JobOnThing(pawn, t, forced) != null;
    }

    public override Job JobOnThing(Pawn pawn, Thing t, bool forced = false)
    {
        return (t as ThingWithComps)?.GetComp<FusionReactor_ThingComp>()
            ?.PendingIgnitionFuelLoadJobFor(pawn, forced);
    }
}

public class CompProperties_FusionReactor : CompProperties
{
    public ThingDef ignitionFuelDef;
    public int ignitionFuelRequired = 1;
    public int ignitionFuelCapacity = 10;
    public string energyOrbTexPath;
    public Vector2 energyOrbDrawSize = Vector2.zero;
    public Vector3 energyOrbDrawOffset = new Vector3(float.NaN, float.NaN, float.NaN);
    public string topDeviceTexPath;
    public bool lightAnchorEnabled = true;
    public ThingDef lightAnchorThingDef;
    public IntVec3 lightAnchorCellOffset = IntVec3.Zero;
    public float lightAnchorGlowRadius = -1f;
    public int energyOrbRenderQueueOffset = 0;
    public bool drawEnergyOrbGlowOverlay = true;
    public Color energyOrbGlowOverlayColor = Color.white;
    public int energyOrbGlowRenderQueueOffset = 1;
    public bool drawTopDeviceGlowOverlay = true;
    public Color topDeviceGlowOverlayColor = Color.white;
    public int topDeviceGlowRenderQueueOffset = 1;

    public float minPowerW = 2000f;
    public float powerChangePerDayW = 2000f;

    public float minEfficiencyWdPerUnit = 2000f;
    public float maxEfficiencyWdPerUnit = 6000f;
    public float efficiencyCurveK = 0.0000959f;
    public float fuelConversionFactor = 1f;

    public int starvedShutdownHours = 2;

    public CompProperties_FusionReactor()
    {
        compClass = typeof(FusionReactor_ThingComp);
    }
}
