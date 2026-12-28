using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 模板折页。新建格子时抄这里的内容。折页本身不进表格外壳，调用方画在表的上方。
    /// </summary>
    public sealed class TableTemplateView
    {
        static readonly GUIContent Content = new GUIContent("默认项内容", "新建的空格子会填入这里的内容。配置项以后新增的字段也会一起带上");

        public void Draw(ISerializedTableViewModel model)
        {
            if (model == null)
                return;

            SerializedProperty defaults = model.GetTemplate();
            if (defaults == null)
                return;

            defaults.isExpanded = EditorGUILayout.Foldout(defaults.isExpanded, Content, true);
            if (defaults.isExpanded)
            {
                List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(defaults, true);
                EditorGUI.indentLevel++;
                try
                {
                    for (int i = 0; i < children.Count; i++)
                        EditorGUILayout.PropertyField(children[i], true);
                }
                finally
                {
                    EditorGUI.indentLevel--;
                    TypePool.root.Return(children);
                }
            }

            EditorGUILayout.Space(2f);
        }
    }
}
