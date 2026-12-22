using System;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>给单行或单列填入专属行高或列宽。</summary>
    public sealed class TableSizeEditWindow : EditorWindow
    {
        string _label;
        float _value;
        float _min;
        float _max;
        Action<float> _apply;

        public static void Open(string title, string label, float current, float min, float max, Action<float> apply)
        {
            TableSizeEditWindow window = CreateInstance<TableSizeEditWindow>();
            window.titleContent = new GUIContent(title);
            window._label = label;
            window._value = current;
            window._min = min;
            window._max = max;
            window._apply = apply;
            window.minSize = new Vector2(240f, 78f);
            window.maxSize = new Vector2(240f, 78f);
            window.ShowUtility();
        }

        void OnGUI()
        {
            EditorGUILayout.Space(8f);
            _value = EditorGUILayout.FloatField(_label, _value);
            EditorGUILayout.Space(6f);
            EditorGUILayout.BeginHorizontal();
            GUILayout.FlexibleSpace();
            if (GUILayout.Button("取消", GUILayout.Width(64f)))
                Close();
            if (GUILayout.Button("确定", GUILayout.Width(64f)))
            {
                float value = Mathf.Clamp(_value, _min, _max);
                Action<float> apply = _apply;
                Close();
                if (apply != null)
                    apply(value);
            }

            EditorGUILayout.EndHorizontal();
        }
    }
}
