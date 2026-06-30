using System;
using System.Collections.Generic;
using System.Linq;
using RimWorld;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY.Library;

internal static class FleckUtilities
{
    internal static void CreateConnectorFleck(
        Vector3 start,
        Vector3 end,
        FleckDef fleckDef,
        Map map,
        Color? color,
        float width = 1f,
        Vector3 scaleFactor = default,
        Vector3 localPivot = default
    )
    {
        scaleFactor = scaleFactor == default ? new Vector3(1f, 1f, 1f) : scaleFactor;
        color ??= Color.white;
        Vector3 vectorBetween = end - start;
        float AngleBetween = vectorBetween.AngleFlat();
        start = MEXY_Utilities.CalculatePivotedOffset(start, localPivot, AngleBetween);
        float distance = vectorBetween.MagnitudeHorizontal();
        FleckCreationData fleckData = FleckMaker.GetDataStatic(
            start + vectorBetween / 2f,
            map,
            fleckDef
        );
        fleckData.exactScale = new Vector3(
            width * scaleFactor.x,
            1f * scaleFactor.y,
            distance * scaleFactor.z
        );
        fleckData.instanceColor = color;
        fleckData.rotation = vectorBetween.AngleFlat();
        //fleckData.rotation = Mathf.Atan2(0f - vectorBetween.z, vectorBetween.x) * 57.29578f;
        map.flecks.CreateFleck(fleckData);
    }

    internal static void SpawnFleck(
        FleckDef fleckDef,
        Vector3 position,
        Map map,
        float angle = 0f,
        float speed = 0f,
        float rotation = 0f,
        float rotationRate = 0f,
        float scale = 1f,
        Color? colorOverride = null,
        int? ageTicksOverride = null,
        Vector3? exactScale = null
    )
    {
        if (
            map == null
            || fleckDef == null
            || !position.ShouldSpawnMotesAt(map, fleckDef.drawOffscreen)
        )
            return;

        map.flecks.CreateFleck(
            new FleckCreationData
            {
                def = fleckDef,
                spawnPosition = position,
                rotation = rotation,
                rotationRate = rotationRate,
                velocityAngle = angle,
                velocitySpeed = speed,
                exactScale = exactScale,
                scale = scale,
                instanceColor = colorOverride ?? Color.white,
                ageTicksOverride = ageTicksOverride ?? -1,
            }
        );
    }

    internal static void EmitDirectionalBurst(
        FleckDef fleckDef,
        Vector3 center,
        Map map,
        FloatRange angleRange,
        FloatRange speedRange,
        FloatRange scaleRange,
        FloatRange rotationRange,
        FloatRange rotationRateRange,
        FloatRange positionRadiusRange,
        bool fleckUsesAngleForVelocity,
        bool rotateTowardsCenter,
        int count,
        int ticksBetweenBursts // <— 新增参数：每隔多少 Tick 释放一次
    )
    {
        if (map == null || fleckDef == null)
            return;

        // —— 仅在当前刻数能被 ticksBetweenBursts 整除时才释放 ——
        if (ticksBetweenBursts <= 0 || Find.TickManager.TicksGame % ticksBetweenBursts != 0)
            return;

        for (int i = 0; i < count; i++)
        {
            // 随机位置（圆盘内）
            float rad = UnityEngine.Random.Range(positionRadiusRange.min, positionRadiusRange.max);
            float angPos = UnityEngine.Random.Range(0f, 360f);
            Vector3 spawnPos =
                center
                + new Vector3(
                    rad * Mathf.Cos(angPos * Mathf.Deg2Rad),
                    0f,
                    rad * Mathf.Sin(angPos * Mathf.Deg2Rad)
                );

            // 计算飞行方向
            float velocityAngle;
            if (rotateTowardsCenter)
                velocityAngle = (center - spawnPos).AngleFlat();
            else if (fleckUsesAngleForVelocity)
                velocityAngle = UnityEngine.Random.Range(angleRange.min, angleRange.max);
            else
                velocityAngle = 0f;

            // 速度、缩放、旋转与旋转速率
            float velocitySpeed = fleckUsesAngleForVelocity
                ? UnityEngine.Random.Range(speedRange.min, speedRange.max)
                : 0f;
            float scale = UnityEngine.Random.Range(scaleRange.min, scaleRange.max);
            float rotation = UnityEngine.Random.Range(rotationRange.min, rotationRange.max);
            float rotationRate = UnityEngine.Random.Range(
                rotationRateRange.min,
                rotationRateRange.max
            );

            // 调用已有 SpawnFleck
            SpawnFleck(
                fleckDef,
                spawnPos,
                map,
                angle: velocityAngle,
                speed: velocitySpeed,
                rotation: rotation,
                rotationRate: rotationRate,
                scale: scale
            );
        }
    }

    internal static void EmitDirectionalBurst(
        FleckDef fleckDef,
        Vector3 center,
        Map map,
        FloatRange angleRange,
        FloatRange speedRange,
        FloatRange scaleRange,
        FloatRange rotationRange,
        FloatRange rotationRateRange,
        FloatRange positionRadiusRange,
        bool fleckUsesAngleForVelocity,
        bool rotateTowardsCenter,
        int count,
        int ticksBetweenBursts,
        float direction // 面朝角度（0-360°）
    )
    {
        // 规范化到 [0,360)
        float dir = (direction % 360f + 360f) % 360f;

        // 判断是否需要水平镜像：当朝向朝左（180°–360°）时，我们把角度做镜像
        bool mirror = dir > 90f && dir < 270f;

        // 先将原始 range 平移到以 dir 为中心
        FloatRange shifted = new FloatRange(
            (angleRange.min + dir) % 360f,
            (angleRange.max + dir) % 360f
        );

        FloatRange finalRange;
        if (!mirror)
        {
            // 无需镜像，直接用平移后的
            finalRange = shifted;
        }
        else
        {
            // 水平镜像：对称于垂直轴 90°–270° 分界
            // newMin = 180° - shifted.max, newMax = 180° - shifted.min
            float min = (180f - shifted.max + 360f) % 360f;
            float max = (180f - shifted.min + 360f) % 360f;
            finalRange = new FloatRange(min, max);
        }

        // 调用原始方法
        EmitDirectionalBurst(
            fleckDef,
            center,
            map,
            finalRange,
            speedRange,
            scaleRange,
            rotationRange,
            rotationRateRange,
            positionRadiusRange,
            fleckUsesAngleForVelocity,
            rotateTowardsCenter,
            count,
            ticksBetweenBursts
        );
    }
}
