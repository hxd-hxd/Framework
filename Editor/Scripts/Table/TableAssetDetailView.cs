using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>默认表的格子详情。字段来自当前格子的序列化结果。属性名按最长的一条对齐，列宽不超过详情栏一半。字符串按内容增高。</summary>
    public sealed class TableAssetDetailView : TableDetailView
    {
        static readonly GUIContent ArraySizeContent = new GUIContent("Size");

        readonly TableAssetTableModel _model;
        float _stringFieldWidth;

        public TableAssetDetailView(TableAssetTableModel model)
        {
            _model = model;
        }

        protected override void DrawBeforeProperties(TableContext context)
        {
            if (_model == null || context == null || context.Selection == null)
                return;
            int row = context.Selection.FocusRow;
            int column = context.Selection.FocusColumn;
            if (row < 0 || column < 0)
                return;
            if (!_model.HasCell(row, column))
            {
                EditorGUILayout.HelpBox("这一格还没有数据。", MessageType.Info);
                return;
            }

            SerializedProperty cell = _model.GetCell(row, column);
            if (cell == null)
            {
                EditorGUILayout.HelpBox("这一格暂时不能在详情里编辑。", MessageType.Info);
                return;
            }

            float previousLabelWidth = EditorGUIUtility.labelWidth;
            float labelWidth = ResolveDetailLabelWidth(cell);
            if (labelWidth > 0f)
                EditorGUIUtility.labelWidth = labelWidth;
            try
            {
                EditorGUI.BeginChangeCheck();
                if (cell.propertyType == SerializedPropertyType.Generic && !cell.isArray)
                {
                    List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(cell, true);
                    for (int i = 0; i < children.Count; i++)
                        DrawDetailProperty(children[i], null);
                }
                else
                {
                    DrawDetailProperty(cell, GUIContent.none);
                }

                if (EditorGUI.EndChangeCheck())
                    CopyToSelection(context, cell, row, column);
            }
            finally
            {
                EditorGUIUtility.labelWidth = previousLabelWidth;
            }
        }

        float ResolveDetailLabelWidth(SerializedProperty cell)
        {
            float widest = 0f;
            if (cell != null && cell.propertyType == SerializedPropertyType.Generic && !cell.isArray)
            {
                List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(cell, true);
                for (int i = 0; i < children.Count; i++)
                    ConsiderVisibleLabelWidth(children[i], ref widest);
            }

            float panelWidth = PanelWidth > 1f ? PanelWidth : TableView.DetailDefaultWidth;
            return TableCellLayout.ResolveAlignedLabelWidth(widest, panelWidth);
        }

        static void ConsiderVisibleLabelWidth(SerializedProperty property, ref float widest)
        {
            if (property == null)
                return;

            float width = TableCellLayout.MeasureLabelWidth(LabelName(property));
            if (width > widest)
                widest = width;

            if (property.propertyType == SerializedPropertyType.String || !property.isExpanded)
                return;

            if (property.isArray)
            {
                float sizeWidth = TableCellLayout.MeasureLabelWidth(ArraySizeContent);
                if (sizeWidth > widest)
                    widest = sizeWidth;
                int count = property.arraySize;
                for (int i = 0; i < count; i++)
                    ConsiderVisibleLabelWidth(property.GetArrayElementAtIndex(i), ref widest);
                return;
            }

            if (property.propertyType != SerializedPropertyType.Generic || !property.hasVisibleChildren)
                return;

            List<SerializedProperty> children = SerializedPropertyChildren.CopyDirectChildren(property, true);
            for (int i = 0; i < children.Count; i++)
                ConsiderVisibleLabelWidth(children[i], ref widest);
        }

        static string LabelName(SerializedProperty property)
        {
            if (property == null)
                return string.Empty;
            string name = string.IsNullOrEmpty(property.displayName) ? property.name : property.displayName;
            return name ?? string.Empty;
        }

        void DrawDetailProperty(SerializedProperty property, GUIContent label)
        {
            if (property != null && property.propertyType == SerializedPropertyType.String)
            {
                DrawStringProperty(property, label);
                return;
            }

            if (label == null)
                EditorGUILayout.PropertyField(property, true);
            else
                EditorGUILayout.PropertyField(property, label, true);
        }

        void DrawStringProperty(SerializedProperty property, GUIContent label)
        {
            GUIContent shown = label;
            if (shown == null)
            {
                string name = string.IsNullOrEmpty(property.displayName) ? property.name : property.displayName;
                shown = string.IsNullOrEmpty(name) ? GUIContent.none : new GUIContent(name);
            }

            bool hasLabel = shown != null && !string.IsNullOrEmpty(shown.text);
            string text = property.stringValue ?? string.Empty;
            float line = EditorGUIUtility.singleLineHeight;
            float totalWidth = _stringFieldWidth > 1f
                ? _stringFieldWidth
                : Mathf.Max(80f, EditorGUIUtility.currentViewWidth - 40f);
            float fieldWidth = hasLabel
                ? Mathf.Max(40f, totalWidth - EditorGUIUtility.labelWidth)
                : totalWidth;
            GUIContent measure = new GUIContent(text.Length == 0 ? " " : text);
            float height = Mathf.Max(line, EditorStyles.textArea.CalcHeight(measure, fieldWidth));

            Rect rect = EditorGUILayout.GetControlRect(hasLabel, height);
            Rect fieldRect = hasLabel ? EditorGUI.PrefixLabel(rect, shown) : rect;
            string next = EditorGUI.TextArea(fieldRect, text);
            if (next != text)
            {
                property.stringValue = next ?? string.Empty;
                GUI.changed = true;
            }

            if (UnityEngine.Event.current.type == UnityEngine.EventType.Repaint)
                _stringFieldWidth = rect.width;
        }

        void CopyToSelection(TableContext context, SerializedProperty source, int sourceRow, int sourceColumn)
        {
            TableSelection selection = context.Selection;
            if (selection == null || selection.Count <= 1 || source == null)
                return;

            PropertySnapshot snapshot = PropertySnapshot.Capture(source);
            int rows = selection.ViewRowCount > 0 ? selection.ViewRowCount : _model.RowCount;
            int columns = selection.ViewColumnCount > 0 ? selection.ViewColumnCount : _model.ColumnCount;
            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    if (row == sourceRow && column == sourceColumn)
                        continue;
                    if (!selection.IsCellSelected(row, column) || !_model.HasCell(row, column))
                        continue;
                    SerializedProperty target = _model.GetCell(row, column);
                    if (target != null && snapshot.CanApplyTo(target))
                        snapshot.ApplyTo(target);
                }
            }
        }
    }
}
