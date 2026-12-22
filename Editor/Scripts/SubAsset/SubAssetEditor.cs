using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>子资产检视面板。可修改 Project 中显示的名字。自定义 Inspector 可继承此类，或自行调用 <see cref="SubAssetUtility.Rename"/>。</summary>
    [CustomEditor(typeof(SubAssetBase), true)]
    public class SubAssetEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            var subAsset = (SubAssetBase)target;
            EditorGUI.BeginChangeCheck();
            string newName = EditorGUILayout.DelayedTextField("名称", subAsset.name);
            if (EditorGUI.EndChangeCheck())
                SubAssetUtility.Rename(subAsset, newName);

            DrawDefaultInspector();
        }
    }
}
