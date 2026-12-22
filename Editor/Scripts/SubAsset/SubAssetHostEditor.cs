using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>子资产宿主检视面板。先补齐缺失子资产的创建按钮，再画默认字段。</summary>
    public class SubAssetHostEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            SubAssetUtility.DrawInspector(target as ScriptableObject, serializedObject);
            DrawDefaultInspector();
        }
    }
}
