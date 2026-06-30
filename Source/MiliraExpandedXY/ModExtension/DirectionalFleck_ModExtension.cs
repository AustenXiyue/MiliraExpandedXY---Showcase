using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Verse;

namespace MiliraExpandedXY
{
    // 1. 配置项结构体
    public class FleckConfig
    {
        public string tag;
        public FleckDef fleckDef;
        public float offsetLength = 0f;
        public FloatRange angleRange = new FloatRange(0f, 360f);
        public FloatRange speedRange = new FloatRange(0f, 1f);
        public FloatRange scaleRange = new FloatRange(1f, 1f);
        public FloatRange rotationRange = new FloatRange(0f, 360f);
        public FloatRange rotationRateRange = new FloatRange(0f, 360f);
        public FloatRange positionRadiusRange = new FloatRange(0f, 1f);
        public bool fleckUsesAngleForVelocity = false;
        public bool rotateTowardsCenter = false;
        public int count = 1;
        public int ticksBetweenBursts = 5;
    }

    // 2. 把原来单一的扩展，变成一个带多个配置项的扩展
    public class DirectionalFleck_ModExtension : DefModExtension
    {
        public List<FleckConfig> fleckConfigs = new List<FleckConfig>();

        // 运行时快速查表
        private Dictionary<string, FleckConfig> _dict;
        public Dictionary<string, FleckConfig> FleckConfigDict
        {
            get
            {
                if (_dict == null)
                    _dict = fleckConfigs.ToDictionary(c => c.tag);
                return _dict;
            }
        }
    }
}
