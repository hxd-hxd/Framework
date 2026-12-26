using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 左侧字段名固定列。列头标题为「字段名」，每行按单元格申报的字段名竖排。
    /// 方案一，或单元格不申报字段名时，本列不占位。
    /// </summary>
    public sealed class TableFieldNameColumn : TableFixedColumn
    {
        const float MinWidth = 52f;
        const float MaxWidth = 160f;
        const float PadX = 6f;

        static readonly GUIContent HeaderContent = new GUIContent("字段名");
        readonly List<GUIContent> _names = new List<GUIContent>(8);
        readonly List<float> _heights = new List<float>(8);
        GUIStyle _headerStyle;
        GUIStyle _cellStyle;
        TableView _view;

        public void Bind(TableView view)
        {
            _view = view;
        }

        public override bool Visible
        {
            get
            {
                if (_view == null || _view.ShowFieldNamesInCell || _view.ExpandFieldsByColumn)
                    return false;
                TableCellView cell = _view.Cell;
                return cell != null && cell.ProvidesRowFieldNames;
            }
        }

        public override float PreferredWidth(ITableModel model, int viewRowCount)
        {
            float widest = TableCellLayout.MeasureLabelWidth(HeaderContent);
            TableCellView cell = _view != null ? _view.Cell : null;
            if (cell != null)
            {
                int rows = viewRowCount > 0 ? viewRowCount : 1;
                for (int row = 0; row < rows; row++)
                {
                    cell.CopyRowFieldNames(row, _names);
                    for (int i = 0; i < _names.Count; i++)
                    {
                        float width = TableCellLayout.MeasureLabelWidth(_names[i]);
                        if (width > widest)
                            widest = width;
                    }
                }
            }

            float preferred = widest + PadX * 2f;
            if (preferred < MinWidth)
                preferred = MinWidth;
            if (preferred > MaxWidth)
                preferred = MaxWidth;
            return preferred;
        }

        public override void OnHeaderGUI(TableContext context)
        {
            if (context == null)
                return;
            EditorGUI.DrawRect(context.Rect, TableChrome.HeaderColor());
            GUI.Label(context.Rect, HeaderContent, HeaderStyle());
        }

        public override void OnGUI(TableContext context)
        {
            if (context == null)
                return;

            Rect rect = context.Rect;
            HeaderMark mark = context.Selection != null ? context.Selection.RowMark(context.Row) : HeaderMark.None;
            EditorGUI.DrawRect(rect, TableChrome.HeaderMarkColor(mark));

            TableCellView cell = context.View != null ? context.View.Cell : null;
            if (cell == null)
                return;

            cell.CopyRowFieldNames(context.Row, _names);
            if (_names.Count == 0)
                return;

            cell.CopyRowFieldHeights(context.Row, _heights);
            float line = EditorGUIUtility.singleLineHeight;
            float y = rect.y + cell.FieldNamePadTop;
            float x = rect.x + PadX;
            float width = Mathf.Max(0f, rect.width - PadX * 2f);
            GUIStyle style = CellStyle();
            GUI.BeginClip(rect);
            try
            {
                for (int i = 0; i < _names.Count; i++)
                {
                    GUIContent name = _names[i];
                    float block = i < _heights.Count && _heights[i] > 1f ? _heights[i] : line;
                    if (name != null && !string.IsNullOrEmpty(name.text))
                    {
                        Rect local = new Rect(x - rect.x, y - rect.y, width, line);
                        GUI.Label(local, name, style);
                    }

                    y += block + cell.FieldNameGap;
                }
            }
            finally
            {
                GUI.EndClip();
            }
        }

        GUIStyle HeaderStyle()
        {
            if (_headerStyle == null)
            {
                _headerStyle = new GUIStyle(EditorStyles.miniBoldLabel)
                {
                    alignment = TextAnchor.MiddleCenter
                };
            }

            return _headerStyle;
        }

        GUIStyle CellStyle()
        {
            if (_cellStyle == null)
            {
                _cellStyle = new GUIStyle(EditorStyles.label)
                {
                    clipping = TextClipping.Clip,
                    wordWrap = false,
                    alignment = TextAnchor.MiddleLeft
                };
            }

            return _cellStyle;
        }
    }
}
