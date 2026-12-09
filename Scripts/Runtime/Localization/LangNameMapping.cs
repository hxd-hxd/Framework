using System;
using System.Collections;
using System.Collections.Generic;

namespace Framework.Localization
{
    /// <summary>语言名称映射</summary>
    [Serializable]
    public class LangNameMapping
    {
        /// <summary>映射名列表</summary>
        public List<string> mappingNames = new List<string>();

        /// <summary>映射目标</summary>
        public string targetName;
    }
}
