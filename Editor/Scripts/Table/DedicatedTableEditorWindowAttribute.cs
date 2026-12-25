using System;

namespace Framework.Editor
{
    /// <summary>
    /// 标在专用表格编辑窗口上，声明该窗口认领的资产类型。
    /// 通用表格窗口不会打开已被认领的表。
    /// </summary>
    [AttributeUsage(AttributeTargets.Class, Inherited = false, AllowMultiple = false)]
    public sealed class DedicatedTableEditorWindowAttribute : Attribute
    {
        /// <summary>该专用窗口处理的资产类型。</summary>
        public Type AssetType { get; }

        public DedicatedTableEditorWindowAttribute(Type assetType)
        {
            AssetType = assetType;
        }
    }
}
