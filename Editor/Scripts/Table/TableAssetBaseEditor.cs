using Framework.Table;
using UnityEditor;

namespace Framework.Editor
{
    /// <summary>表格资产检视面板。已有资产缺少子资产时提供创建按钮。</summary>
    [CustomEditor(typeof(TableAssetBase), true)]
    public class TableAssetBaseEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            OnSettingsAsset();

            DrawDefaultInspector();
        }

        public void OnSettingsAsset()
        {
            TableSubAssetUtility.DrawInspector((TableAssetBase)target, serializedObject);
        }
    }
}
