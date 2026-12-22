using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 格子里属性名列宽。按当前显示文字收紧，同一格子里对齐到最宽的那一条。
    /// 默认表格按单元格宽度的一半封顶；关卡表仍夹在最小和最大宽度之间。
    /// 全部标签为空时返回 0，整格留给输入框。
    /// </summary>
    public static class TableCellLayout
    {
        public const float MinLabelWidth = 52f;
        public const float MaxLabelWidth = 80f;

        /// <summary>属性名和内容之间的空隙。算进属性名列，整列仍不超过单元格一半。</summary>
        public const float LabelGap = 2f;

        static readonly GUIContent MeasureContent = new GUIContent();

        /// <summary>单条标签的文字宽度。空标签返回 0。</summary>
        public static float MeasureLabelWidth(GUIContent label)
        {
            if (label == null || string.IsNullOrEmpty(label.text))
                return 0f;
            return EditorStyles.label.CalcSize(label).x;
        }

        /// <summary>单条标签文字的宽度。空文字返回 0。</summary>
        public static float MeasureLabelWidth(string text)
        {
            if (string.IsNullOrEmpty(text))
                return 0f;
            MeasureContent.text = text;
            return EditorStyles.label.CalcSize(MeasureContent).x;
        }

        /// <summary>把已经量到的最宽标签收成格子里用的列宽。</summary>
        public static float ClampLabelWidth(float widest)
        {
            if (widest <= 0f)
                return 0f;
            return Mathf.Clamp(widest, MinLabelWidth, MaxLabelWidth);
        }

        /// <summary>同一格子里多条标签对齐后的列宽。全部为空时返回 0。</summary>
        public static float ResolveLabelWidth(IList<GUIContent> labels)
        {
            float widest = 0f;
            if (labels != null)
            {
                for (int i = 0; i < labels.Count; i++)
                {
                    float width = MeasureLabelWidth(labels[i]);
                    if (width > widest)
                        widest = width;
                }
            }

            return ClampLabelWidth(widest);
        }

        /// <summary>
        /// 同一格子对齐到最长属性名，再加上名字和内容之间的空隙。
        /// 列宽不超过单元格宽度的一半。全部为空时返回 0。
        /// </summary>
        public static float ResolveAlignedLabelWidth(float widest, float cellWidth)
        {
            if (widest <= 0f)
                return 0f;

            float width = widest + LabelGap;
            float maxWidth = Mathf.Max(0f, cellWidth * 0.5f);
            if (width > maxWidth)
                width = maxWidth;
            return width;
        }
    }
}
