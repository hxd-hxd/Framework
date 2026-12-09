using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Framework.Localization;

namespace Framework.LocalizationSimple
{
    /// <summary>语言名映射提供者基类</summary>
    public abstract class LangNameMappingProviderBase : MonoBehaviour, ILangNameMappingProvider
    {
        public abstract bool TryGetLangName(string mappingName, out string targetName);
    }
}
