using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Framework.Localization;

namespace Framework.LocalizationSimple
{
    /// <summary>语言名映射提供者</summary>
    public class LangNameMappingProvider : LangNameMappingProviderBase
    {
        [Header("多对一映射")]
        [SerializeField]
        private List<LangNameMapping> _mappings;

        public override bool TryGetLangName(string mappingName, out string targetName)
        {
            targetName = string.Empty;

            // 先尝试直接匹配映射目标
            foreach (var map in _mappings)
            {
                if (map.targetName == mappingName)
                {
                    targetName = map.targetName;
                    return true;
                }
            }
            // 匹配不到映射目标，则尝试匹配映射名列表
            foreach (var map in _mappings)
            {
                if (TryGetLangName(map, mappingName, out string mappedName))
                {
                    targetName = mappedName;
                    return true;
                }
            }
            return false;
        }

        private bool TryGetLangName(LangNameMapping map, string mappingName, out string targetName)
        {
            targetName = string.Empty;
            if (map.mappingNames.Contains(mappingName))
            {
                targetName = map.targetName;
                return true;
            }
            return false;
        }
    }
}
