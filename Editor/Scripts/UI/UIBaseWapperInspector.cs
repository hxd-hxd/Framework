using UnityEditor;

namespace Framework.Editor
{
    /// <summary>
    /// <see cref="UIBaseWapper"/> 检视面板：绘制脚本引用和 <see cref="UIBaseWapper.target"/>，忽略基类字段。
    /// </summary>
    [CustomEditor(typeof(UIBaseWapper))]
    [CanEditMultipleObjects]
    public class UIBaseWapperInspector : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            using (new EditorGUI.DisabledScope(true))
                EditorGUILayout.PropertyField(serializedObject.FindProperty("m_Script"));

            SerializedProperty target = serializedObject.FindProperty("_target");
            if (target != null)
                EditorGUILayout.PropertyField(target);

            serializedObject.ApplyModifiedProperties();
        }
    }
}
