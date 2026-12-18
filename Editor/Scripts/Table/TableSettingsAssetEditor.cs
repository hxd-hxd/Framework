using Framework.Table;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>表格设置子资产检视面板。可修改 Project 中显示的名字。</summary>
    [CustomEditor(typeof(TableSettingsAsset))]
    public class TableSettingsAssetEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var settings = (TableSettingsAsset)target;
            EditorGUI.BeginChangeCheck();
            string newName = EditorGUILayout.DelayedTextField("名称", settings.name);
            if (EditorGUI.EndChangeCheck())
                TableSettingsAssetUtility.Rename(settings, newName);

            DrawDefaultInspector();
        }
    }
}
