using System;
using System.Collections.Generic;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Effects;

public class AnimatedFrameMoteExtension : DefModExtension
{
    public string texPathPrefix;
    public int startIndex = 1;
    public int frameCount = 1;
    public int digits = 2;
    public int ticksPerFrame = 1;
    public float spawnScale = 1f;
}

public class AnimatedFrame_Mote : Mote
{
    private static readonly Dictionary<ThingDef, Material[]> MaterialsByDef = new();

    private readonly MaterialPropertyBlock propertyBlock = new();
    private int ageTicks;
    private bool useFrameSchedule;
    private int scheduleFirstEndFrame;
    private int scheduleFirstPhaseTicks;
    private int scheduleHoldTicks;
    private int scheduleFinalFrame;
    private int scheduleSecondPhaseTicks;
    private bool externalFrameLocked;
    private int externalFrame;
    private Action<AnimatedFrame_Mote> beforeDestroyCallback;
    private bool beforeDestroyCallbackInvoked;
    private Action<AnimatedFrame_Mote> timedCallback;
    private int timedCallbackTriggerTick = -1;
    private bool timedCallbackInvoked;
    private bool mirrorHorizontal;

    private AnimatedFrameMoteExtension Extension => def.GetModExtension<AnimatedFrameMoteExtension>();

    protected override bool EndOfLife
    {
        get
        {
            AnimatedFrameMoteExtension ext = Extension;
            if (ext == null)
            {
                return base.EndOfLife;
            }

            if (externalFrameLocked)
            {
                return false;
            }

            if (useFrameSchedule)
            {
                return ageTicks
                    >= scheduleFirstPhaseTicks
                        + scheduleHoldTicks
                        + scheduleSecondPhaseTicks
                        + Mathf.CeilToInt(Mathf.Max(0f, def.mote.fadeOutTime) * 60f);
            }

            return ageTicks
                >= Mathf.Max(1, ext.frameCount) * Mathf.Max(1, ext.ticksPerFrame)
                    + Mathf.CeilToInt(Mathf.Max(0f, def.mote.fadeOutTime) * 60f);
        }
    }

    internal void InitializeFrameSchedule(
        int firstEndFrame,
        int firstPhaseTicks,
        int holdTicks,
        int finalFrame,
        int secondPhaseTicks
    )
    {
        useFrameSchedule = true;
        scheduleFirstEndFrame = Mathf.Max(0, firstEndFrame);
        scheduleFirstPhaseTicks = Mathf.Max(1, firstPhaseTicks);
        scheduleHoldTicks = Mathf.Max(0, holdTicks);
        scheduleFinalFrame = Mathf.Max(scheduleFirstEndFrame, finalFrame);
        scheduleSecondPhaseTicks = Mathf.Max(1, secondPhaseTicks);
        externalFrameLocked = false;
        ageTicks = 0;
    }

    internal void LockFrame(int frame)
    {
        AnimatedFrameMoteExtension ext = Extension;
        externalFrameLocked = true;
        externalFrame = Mathf.Clamp(frame, 0, Mathf.Max(0, (ext?.frameCount ?? 1) - 1));
    }

    internal void UnlockFrame()
    {
        AnimatedFrameMoteExtension ext = Extension;
        externalFrameLocked = false;
        useFrameSchedule = false;
        ageTicks = externalFrame * Mathf.Max(1, ext?.ticksPerFrame ?? 1);
    }

    internal void RegisterBeforeDestroyCallback(Action<AnimatedFrame_Mote> callback)
    {
        beforeDestroyCallback = callback;
        beforeDestroyCallbackInvoked = false;
    }

    internal void RegisterTimedCallback(int triggerTick, Action<AnimatedFrame_Mote> callback)
    {
        timedCallbackTriggerTick = Mathf.Max(0, triggerTick);
        timedCallback = callback;
        timedCallbackInvoked = false;
    }

    internal void SetMirrorHorizontal(bool mirror)
    {
        mirrorHorizontal = mirror;
    }

    protected override void Tick()
    {
        if (!externalFrameLocked)
        {
            ageTicks++;
        }

        if (!timedCallbackInvoked && timedCallbackTriggerTick >= 0 && ageTicks >= timedCallbackTriggerTick)
        {
            timedCallbackInvoked = true;
            timedCallback?.Invoke(this);
        }

        base.Tick();
    }

    public override void Destroy(DestroyMode mode = DestroyMode.Vanish)
    {
        if (!beforeDestroyCallbackInvoked)
        {
            beforeDestroyCallbackInvoked = true;
            beforeDestroyCallback?.Invoke(this);
        }

        base.Destroy(mode);
    }

    protected override void DrawAt(Vector3 drawLoc, bool flip = false)
    {
        AnimatedFrameMoteExtension ext = Extension;
        if (ext == null || ext.frameCount <= 0 || string.IsNullOrEmpty(ext.texPathPrefix))
        {
            base.DrawAt(drawLoc, flip);
            return;
        }

        EnsureMaterialsLoaded(ext);
        Material[] materials = MaterialsByDef.TryGetValue(def, out Material[] cached)
            ? cached
            : null;
        int frame;
        if (externalFrameLocked)
        {
            frame = externalFrame;
        }
        else if (useFrameSchedule)
        {
            if (ageTicks <= scheduleFirstPhaseTicks)
            {
                frame = Mathf.RoundToInt(
                    Mathf.Lerp(
                        0f,
                        scheduleFirstEndFrame,
                        Mathf.Clamp01(ageTicks / (float)scheduleFirstPhaseTicks)
                    )
                );
            }
            else if (ageTicks <= scheduleFirstPhaseTicks + scheduleHoldTicks)
            {
                frame = scheduleFirstEndFrame;
            }
            else
            {
                int finalPhaseTick = ageTicks - scheduleFirstPhaseTicks - scheduleHoldTicks;
                int remainingFrames = Mathf.Max(1, scheduleFinalFrame - scheduleFirstEndFrame);
                frame =
                    scheduleSecondPhaseTicks <= 1
                        ? scheduleFinalFrame
                        : scheduleFirstEndFrame
                            + 1
                            + Mathf.FloorToInt(
                                (finalPhaseTick - 1)
                                    * (remainingFrames - 1f)
                                    / (scheduleSecondPhaseTicks - 1f)
                            );
            }
        }
        else
        {
            frame = ageTicks / Mathf.Max(1, ext.ticksPerFrame);
        }

        frame = Mathf.Clamp(frame, 0, ext.frameCount - 1);
        Material material = materials != null && frame < materials.Length
            ? materials[frame]
            : null;
        material ??= Graphic.MatSingleFor(this);

        Color color = Graphic?.color ?? Color.white;
        color.a *= Alpha;
        int animationTicks = useFrameSchedule
            ? scheduleFirstPhaseTicks + scheduleHoldTicks + scheduleSecondPhaseTicks
            : Mathf.Max(1, ext.frameCount) * Mathf.Max(1, ext.ticksPerFrame);
        int fadeOutTicks = Mathf.CeilToInt(Mathf.Max(0f, def.mote.fadeOutTime) * 60f);
        if (!externalFrameLocked && fadeOutTicks > 0 && ageTicks >= animationTicks)
        {
            color.a *= 1f - Mathf.Clamp01((ageTicks - animationTicks) / (float)fadeOutTicks);
        }
        propertyBlock.SetColor(ShaderPropertyIDs.Color, color);

        drawLoc.y = def.Altitude;
        Vector3 drawScale = new Vector3(
            def.graphicData.drawSize.x * linearScale.x,
            1f,
            def.graphicData.drawSize.y * linearScale.z
        );
        Matrix4x4 matrix = Matrix4x4.TRS(
            drawLoc,
            Quaternion.Euler(0f, exactRotation, 0f),
            drawScale
        );
        Graphics.DrawMesh(
            mirrorHorizontal ? MeshPool.plane10Flip : MeshPool.plane10,
            matrix,
            material,
            0,
            null,
            0,
            propertyBlock
        );
    }

    private void EnsureMaterialsLoaded(AnimatedFrameMoteExtension ext)
    {
        if (MaterialsByDef.ContainsKey(def))
        {
            return;
        }

        int frameCount = Mathf.Max(1, ext.frameCount);
        int digits = Mathf.Max(0, ext.digits);
        Material[] materials = new Material[frameCount];
        Material fallback = Graphic.MatSingleFor(this);
        Shader shader = fallback.shader;
        Color color = Graphic?.color ?? Color.white;
        int renderQueue = fallback.renderQueue;

        for (int i = 0; i < frameCount; i++)
        {
            string path = ext.texPathPrefix + (ext.startIndex + i).ToString("D" + digits);
            if (ContentFinder<Texture2D>.Get(path, reportFailure: false) != null)
            {
                materials[i] = MaterialPool.MatFrom(path, shader, color, renderQueue);
            }
        }

        MaterialsByDef[def] = materials;
    }

    public override void ExposeData()
    {
        base.ExposeData();
        Scribe_Values.Look(ref ageTicks, "ageTicks", 0);
        Scribe_Values.Look(ref useFrameSchedule, "useFrameSchedule", false);
        Scribe_Values.Look(ref scheduleFirstEndFrame, "scheduleFirstEndFrame", 0);
        Scribe_Values.Look(ref scheduleFirstPhaseTicks, "scheduleFirstPhaseTicks", 1);
        Scribe_Values.Look(ref scheduleHoldTicks, "scheduleHoldTicks", 0);
        Scribe_Values.Look(ref scheduleFinalFrame, "scheduleFinalFrame", 0);
        Scribe_Values.Look(ref scheduleSecondPhaseTicks, "scheduleSecondPhaseTicks", 1);
        Scribe_Values.Look(ref externalFrameLocked, "externalFrameLocked", false);
        Scribe_Values.Look(ref externalFrame, "externalFrame", 0);
        Scribe_Values.Look(ref beforeDestroyCallbackInvoked, "beforeDestroyCallbackInvoked", false);
        Scribe_Values.Look(ref timedCallbackTriggerTick, "timedCallbackTriggerTick", -1);
        Scribe_Values.Look(ref timedCallbackInvoked, "timedCallbackInvoked", false);
        Scribe_Values.Look(ref mirrorHorizontal, "mirrorHorizontal", false);
    }
}
