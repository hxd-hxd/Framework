using Framework.Table;
using UnityEditor;

namespace Framework.Editor
{
    /// <summary>表格设置子资产检视面板。可修改 Project 中显示的名字。</summary>
    [CustomEditor(typeof(TableSettingsAsset), true)]
    public class TableSettingsAssetEditor : SubAssetEditor
    {
    }
}
