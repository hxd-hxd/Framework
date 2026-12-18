using Framework.Table;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>表格资产检视面板。已有资产缺少设置子资产时提供创建按钮。</summary>
    [CustomEditor(typeof(TableAssetBase), true)]
    public class TableAssetBaseEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var table = (TableAssetBase)target;
            TableSettingsAssetUtility.RevealInProject(table.settingsAsset);
            if (table.settingsAsset == null && GUILayout.Button(TableSettingsAssetUtility.CreateCommandName))
            {
                TableSettingsAssetUtility.Ensure(table, true);
                serializedObject.Update();
            }

            DrawDefaultInspector();
        }
    }
}
