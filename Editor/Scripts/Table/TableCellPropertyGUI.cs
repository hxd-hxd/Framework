using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 默认表格子里的单值字段。TextArea、Multiline、Range 按表格左右标签自绘，其余走 PropertyField。
    /// 高度按字段内容和特性计算，标签不另占一行。
    /// </summary>
    static class TableCellPropertyGUI
    {
        const float SliderMinWidth = 50f;
        const float SliderSpacing = 5f;
        const float MinFieldWidth = 20f;
        const float PrefixPadding = 2f;

        static readonly Dictionary<FieldInfo, FieldAttributes> AttributeCache = new Dictionary<FieldInfo, FieldAttributes>();
        static MethodInfo s_getFieldInfo;
        static bool s_fieldInfoLookupFailed;

        struct FieldAttributes
        {
            public TextAreaAttribute TextArea;
            public MultilineAttribute Multiline;
            public RangeAttribute Range;
        }

        /// <summary>字段在格子里占用的高度。controlWidth 是去掉标签后的控件宽度。</summary>
        public static float GetHeight(SerializedProperty property, float controlWidth)
        {
            float line = EditorGUIUtility.singleLineHeight;
            if (property == null)
                return line;

            FieldAttributes attributes = GetAttributes(property);
            if (attributes.TextArea != null && property.propertyType == SerializedPropertyType.String)
                return TextAreaHeight(property, attributes.TextArea, controlWidth);
            if (attributes.Multiline != null && property.propertyType == SerializedPropertyType.String)
                return Mathf.Max(1, attributes.Multiline.lines) * line;

            float height = EditorGUI.GetPropertyHeight(property, GUIContent.none, false);
            return height > line ? height : line;
        }

        /// <summary>只读格是否按多行文本换行显示。</summary>
        public static bool IsWrappedText(SerializedProperty property)
        {
            if (property == null || property.propertyType != SerializedPropertyType.String)
                return false;

            FieldAttributes attributes = GetAttributes(property);
            return attributes.TextArea != null || attributes.Multiline != null;
        }

        /// <summary>按表格左右标签绘制。label 为空时整段矩形都给控件。</summary>
        public static void Draw(Rect rect, SerializedProperty property, GUIContent label)
        {
            if (property == null)
                return;

            FieldAttributes attributes = GetAttributes(property);
            if (attributes.TextArea != null && property.propertyType == SerializedPropertyType.String)
            {
                DrawTextArea(rect, property, label);
                return;
            }

            if (attributes.Multiline != null && property.propertyType == SerializedPropertyType.String)
            {
                DrawTextArea(rect, property, label);
                return;
            }

            if (attributes.Range != null
                && (property.propertyType == SerializedPropertyType.Integer
                    || property.propertyType == SerializedPropertyType.Float))
            {
                DrawRange(rect, property, label, attributes.Range);
                return;
            }

            EditorGUI.PropertyField(rect, property, label ?? GUIContent.none, false);
        }

        static void DrawTextArea(Rect rect, SerializedProperty property, GUIContent label)
        {
            Rect fieldRect = Prefix(rect, label);
            EditorGUI.BeginChangeCheck();
            string next = EditorGUI.TextArea(fieldRect, property.stringValue ?? string.Empty);
            if (EditorGUI.EndChangeCheck())
                property.stringValue = next ?? string.Empty;
        }

        static void DrawRange(Rect rect, SerializedProperty property, GUIContent label, RangeAttribute range)
        {
            Rect fieldRect = Prefix(rect, label);
            float previousFieldWidth = EditorGUIUtility.fieldWidth;
            float need = SliderMinWidth + SliderSpacing + previousFieldWidth;
            if (fieldRect.width < need && fieldRect.width > SliderMinWidth + SliderSpacing + MinFieldWidth)
                EditorGUIUtility.fieldWidth = Mathf.Max(MinFieldWidth, fieldRect.width - SliderMinWidth - SliderSpacing);

            try
            {
                if (property.propertyType == SerializedPropertyType.Integer)
                {
                    EditorGUI.BeginChangeCheck();
                    int next = EditorGUI.IntSlider(fieldRect, property.intValue, Mathf.RoundToInt(range.min), Mathf.RoundToInt(range.max));
                    if (EditorGUI.EndChangeCheck())
                        property.intValue = next;
                    return;
                }

                EditorGUI.BeginChangeCheck();
                float nextFloat = EditorGUI.Slider(fieldRect, property.floatValue, range.min, range.max);
                if (EditorGUI.EndChangeCheck())
                    property.floatValue = nextFloat;
            }
            finally
            {
                EditorGUIUtility.fieldWidth = previousFieldWidth;
            }
        }

        static Rect Prefix(Rect rect, GUIContent label)
        {
            if (label == null || string.IsNullOrEmpty(label.text))
                return rect;

            float labelWidth = EditorGUIUtility.labelWidth;
            if (labelWidth <= 0f)
                return rect;

            Rect labelRect = new Rect(rect.x, rect.y, Mathf.Max(0f, labelWidth - TableCellLayout.LabelGap), EditorGUIUtility.singleLineHeight);
            EditorGUI.LabelField(labelRect, label);
            float fieldX = rect.x + labelWidth + PrefixPadding;
            return new Rect(fieldX, rect.y, Mathf.Max(0f, rect.xMax - fieldX), rect.height);
        }

        static float TextAreaHeight(SerializedProperty property, TextAreaAttribute textArea, float controlWidth)
        {
            float line = EditorGUIUtility.singleLineHeight;
            int minLines = Mathf.Max(1, textArea.minLines);
            int maxLines = Mathf.Max(minLines, textArea.maxLines);
            float width = Mathf.Max(40f, controlWidth);
            string text = property.stringValue ?? string.Empty;
            GUIContent measure = new GUIContent(text.Length == 0 ? " " : text);
            float content = EditorStyles.textArea.CalcHeight(measure, width);
            return Mathf.Clamp(content, minLines * line, maxLines * line);
        }

        static FieldAttributes GetAttributes(SerializedProperty property)
        {
            FieldInfo field = FindField(property);
            if (field == null)
                return default(FieldAttributes);

            FieldAttributes cached;
            if (AttributeCache.TryGetValue(field, out cached))
                return cached;

            cached = new FieldAttributes
            {
                TextArea = field.GetCustomAttribute<TextAreaAttribute>(),
                Multiline = field.GetCustomAttribute<MultilineAttribute>(),
                Range = field.GetCustomAttribute<RangeAttribute>()
            };
            AttributeCache[field] = cached;
            return cached;
        }

        static FieldInfo FindField(SerializedProperty property)
        {
            if (property == null)
                return null;

            try
            {
                if (s_getFieldInfo == null && !s_fieldInfoLookupFailed)
                {
                    Type utility = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.ScriptAttributeUtility");
                    s_getFieldInfo = utility != null
                        ? utility.GetMethod(
                            "GetFieldInfoFromProperty",
                            BindingFlags.Static | BindingFlags.NonPublic,
                            null,
                            new[] { typeof(SerializedProperty), typeof(Type).MakeByRefType() },
                            null)
                        : null;
                    s_fieldInfoLookupFailed = s_getFieldInfo == null;
                }

                if (s_getFieldInfo == null)
                    return null;

                object[] args = { property, null };
                return s_getFieldInfo.Invoke(null, args) as FieldInfo;
            }
            catch (Exception)
            {
                return null;
            }
        }
    }
}
