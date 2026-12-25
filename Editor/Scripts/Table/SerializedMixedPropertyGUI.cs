using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 多选详情里的叶子绘制和快照比较。
    /// PropertyField 会改掉 showMixedValue，单资产上横杠画不出来，所以这些叶子自己画。
    /// </summary>
    static class SerializedMixedPropertyGUI
    {
        static readonly Dictionary<string, Type> ObjectTypes = new Dictionary<string, Type>();

        public static void DrawMixedDash(Rect rect)
        {
            EditorGUI.showMixedValue = true;
            bool enabled = GUI.enabled;
            GUI.enabled = false;
            int indent = EditorGUI.indentLevel;
            EditorGUI.indentLevel = 0;
            try
            {
                EditorGUI.BeginChangeCheck();
                EditorGUI.TextField(rect, GUIContent.none, string.Empty);
                EditorGUI.EndChangeCheck();
            }
            finally
            {
                EditorGUI.indentLevel = indent;
                GUI.enabled = enabled;
                EditorGUI.showMixedValue = false;
            }
        }

        public static bool DrawLeafControl(Rect rect, SerializedProperty property, GUIContent label)
        {
            if (property == null)
                return false;

            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer:
                    return DrawInteger(rect, property, label);
                case SerializedPropertyType.Boolean:
                    return AssignBool(rect, property, label);
                case SerializedPropertyType.Float:
                    return DrawFloat(rect, property, label);
                case SerializedPropertyType.String:
                    return AssignString(rect, property, label);
                case SerializedPropertyType.Color:
                    return AssignColor(rect, property, label);
                case SerializedPropertyType.ObjectReference:
                    return AssignObject(rect, property, label);
                case SerializedPropertyType.Enum:
                    return AssignEnum(rect, property, label);
                case SerializedPropertyType.LayerMask:
                    return AssignInt(rect, property, label);
                case SerializedPropertyType.Character:
                    return AssignCharacter(rect, property, label);
                case SerializedPropertyType.AnimationCurve:
                    return AssignCurve(rect, property, label);
                case SerializedPropertyType.Gradient:
                    return AssignGradient(rect, property, label);
                case SerializedPropertyType.Hash128:
                    return AssignHash(rect, property, label);
                default:
                    EditorGUI.BeginChangeCheck();
                    EditorGUI.PropertyField(rect, property, label, true);
                    return EditorGUI.EndChangeCheck();
            }
        }

        public static float LeafHeight(SerializedProperty property, GUIContent label)
        {
            if (property == null)
                return EditorGUIUtility.singleLineHeight;

            switch (property.propertyType)
            {
                case SerializedPropertyType.Integer:
                case SerializedPropertyType.Boolean:
                case SerializedPropertyType.Float:
                case SerializedPropertyType.String:
                case SerializedPropertyType.Color:
                case SerializedPropertyType.ObjectReference:
                case SerializedPropertyType.Enum:
                case SerializedPropertyType.LayerMask:
                case SerializedPropertyType.Character:
                case SerializedPropertyType.AnimationCurve:
                case SerializedPropertyType.Gradient:
                case SerializedPropertyType.Hash128:
                    return EditorGUIUtility.singleLineHeight;
                default:
                    return Mathf.Max(EditorGUIUtility.singleLineHeight, EditorGUI.GetPropertyHeight(property, label, true));
            }
        }

        public static bool SameSnapshot(PropertySnapshot left, PropertySnapshot right)
        {
            if (left == null || right == null)
                return left == right;
            if (left.isArray != right.isArray || left.propertyType != right.propertyType || left.typeName != right.typeName || left.usesChildren != right.usesChildren)
                return false;
            if (left.isArray && left.arraySize != right.arraySize)
                return false;
            if (left.isArray || left.usesChildren)
                return SameChildren(left.children, right.children);
            return ValueEquals(left.value, right.value);
        }

        static bool DrawInteger(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            switch (property.numericType)
            {
                case SerializedPropertyNumericType.Int64:
                {
                    long value = EditorGUI.LongField(rect, label, property.longValue);
                    if (!EditorGUI.EndChangeCheck())
                        return false;
                    property.longValue = value;
                    return true;
                }
                case SerializedPropertyNumericType.UInt64:
                {
                    string text = EditorGUI.TextField(rect, label, property.ulongValue.ToString());
                    if (!EditorGUI.EndChangeCheck())
                        return false;
                    ulong value;
                    if (!ulong.TryParse(text, out value))
                        return false;
                    property.ulongValue = value;
                    return true;
                }
                case SerializedPropertyNumericType.UInt32:
                case SerializedPropertyNumericType.UInt16:
                case SerializedPropertyNumericType.UInt8:
                {
                    long current = property.numericType == SerializedPropertyNumericType.UInt32
                        ? property.uintValue
                        : property.intValue;
                    long value = EditorGUI.LongField(rect, label, current);
                    if (!EditorGUI.EndChangeCheck())
                        return false;
                    if (value < 0)
                        value = 0;
                    if (property.numericType == SerializedPropertyNumericType.UInt32)
                    {
                        if (value > uint.MaxValue)
                            value = uint.MaxValue;
                        property.uintValue = (uint)value;
                    }
                    else if (property.numericType == SerializedPropertyNumericType.UInt16)
                    {
                        if (value > ushort.MaxValue)
                            value = ushort.MaxValue;
                        property.intValue = (int)value;
                    }
                    else
                    {
                        if (value > byte.MaxValue)
                            value = byte.MaxValue;
                        property.intValue = (int)value;
                    }
                    return true;
                }
                default:
                {
                    int value = EditorGUI.IntField(rect, label, property.intValue);
                    if (!EditorGUI.EndChangeCheck())
                        return false;
                    property.intValue = value;
                    return true;
                }
            }
        }

        static bool DrawFloat(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            if (property.numericType == SerializedPropertyNumericType.Double)
            {
                double value = EditorGUI.DoubleField(rect, label, property.doubleValue);
                if (!EditorGUI.EndChangeCheck())
                    return false;
                property.doubleValue = value;
                return true;
            }

            float valueFloat = EditorGUI.FloatField(rect, label, property.floatValue);
            if (!EditorGUI.EndChangeCheck())
                return false;
            property.floatValue = valueFloat;
            return true;
        }

        static bool AssignBool(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            bool value = EditorGUI.Toggle(rect, label, property.boolValue);
            if (!EditorGUI.EndChangeCheck())
                return false;
            property.boolValue = value;
            return true;
        }

        static bool AssignString(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            string value = EditorGUI.TextField(rect, label, property.stringValue ?? string.Empty);
            if (!EditorGUI.EndChangeCheck())
                return false;
            property.stringValue = value ?? string.Empty;
            return true;
        }

        static bool AssignColor(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            Color value = EditorGUI.ColorField(rect, label, property.colorValue);
            if (!EditorGUI.EndChangeCheck())
                return false;
            property.colorValue = value;
            return true;
        }

        static bool AssignObject(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            UnityEngine.Object value = EditorGUI.ObjectField(
                rect,
                label,
                property.objectReferenceValue,
                FindObjectType(property),
                AllowSceneObjects(property));
            if (!EditorGUI.EndChangeCheck())
                return false;
            property.objectReferenceValue = value;
            return true;
        }

        static bool AssignEnum(Rect rect, SerializedProperty property, GUIContent label)
        {
            string[] names = property.enumDisplayNames;
            if (names == null || names.Length == 0)
                return false;

            GUIContent[] options = new GUIContent[names.Length];
            for (int i = 0; i < names.Length; i++)
                options[i] = new GUIContent(names[i]);

            EditorGUI.BeginChangeCheck();
            int index = EditorGUI.Popup(rect, label, property.enumValueIndex, options);
            if (!EditorGUI.EndChangeCheck())
                return false;
            if (index < 0 || index >= names.Length)
                return false;
            property.enumValueIndex = index;
            return true;
        }

        static bool AssignInt(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            int value = EditorGUI.IntField(rect, label, property.intValue);
            if (!EditorGUI.EndChangeCheck())
                return false;
            property.intValue = value;
            return true;
        }

        static bool AssignCharacter(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            string value = EditorGUI.TextField(rect, label, ((char)property.intValue).ToString());
            if (!EditorGUI.EndChangeCheck())
                return false;
            if (string.IsNullOrEmpty(value))
                return false;
            property.intValue = value[0];
            return true;
        }

        static bool AssignCurve(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            AnimationCurve value = EditorGUI.CurveField(rect, label, property.animationCurveValue);
            if (!EditorGUI.EndChangeCheck())
                return false;
            property.animationCurveValue = value;
            return true;
        }

        static bool AssignGradient(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            Gradient value = EditorGUI.GradientField(rect, label, property.gradientValue);
            if (!EditorGUI.EndChangeCheck())
                return false;
            property.gradientValue = value;
            return true;
        }

        static bool AssignHash(Rect rect, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginChangeCheck();
            string value = EditorGUI.TextField(rect, label, property.hash128Value.ToString());
            if (!EditorGUI.EndChangeCheck())
                return false;
            try
            {
                property.hash128Value = Hash128.Parse(value);
            }
            catch (ArgumentException)
            {
                return false;
            }

            return true;
        }

        static bool SameChildren(List<PropertySnapshot> left, List<PropertySnapshot> right)
        {
            int leftCount = left != null ? left.Count : 0;
            int rightCount = right != null ? right.Count : 0;
            if (leftCount != rightCount)
                return false;
            for (int i = 0; i < leftCount; i++)
            {
                if (left[i].childName != right[i].childName)
                    return false;
                if (!SameSnapshot(left[i], right[i]))
                    return false;
            }

            return true;
        }

        static bool ValueEquals(object left, object right)
        {
            if (IsUnset(left) && IsUnset(right))
                return true;
            if (IsUnset(left) || IsUnset(right))
                return false;

            AnimationCurve curve = left as AnimationCurve;
            if (curve != null || right is AnimationCurve)
                return CurveEquals(curve, right as AnimationCurve);

            Gradient gradient = left as Gradient;
            if (gradient != null || right is Gradient)
                return GradientEquals(gradient, right as Gradient);

            return left.Equals(right);
        }

        static bool IsUnset(object value)
        {
            if (value == null)
                return true;
            if (!(value is UnityEngine.Object))
                return false;
            return (UnityEngine.Object)value == null;
        }

        static bool CurveEquals(AnimationCurve left, AnimationCurve right)
        {
            if (left == null || right == null)
                return left == null && right == null;
            if (left.preWrapMode != right.preWrapMode || left.postWrapMode != right.postWrapMode || left.length != right.length)
                return false;

            Keyframe[] leftKeys = left.keys;
            Keyframe[] rightKeys = right.keys;
            for (int i = 0; i < leftKeys.Length; i++)
            {
                if (leftKeys[i].time != rightKeys[i].time || leftKeys[i].value != rightKeys[i].value)
                    return false;
                if (leftKeys[i].inTangent != rightKeys[i].inTangent || leftKeys[i].outTangent != rightKeys[i].outTangent)
                    return false;
                if (leftKeys[i].inWeight != rightKeys[i].inWeight || leftKeys[i].outWeight != rightKeys[i].outWeight)
                    return false;
                if (leftKeys[i].weightedMode != rightKeys[i].weightedMode)
                    return false;
            }

            return true;
        }

        static bool GradientEquals(Gradient left, Gradient right)
        {
            if (left == null || right == null)
                return left == null && right == null;
            if (left.mode != right.mode)
                return false;

            GradientColorKey[] leftColors = left.colorKeys;
            GradientColorKey[] rightColors = right.colorKeys;
            if (leftColors.Length != rightColors.Length)
                return false;
            for (int i = 0; i < leftColors.Length; i++)
            {
                if (leftColors[i].time != rightColors[i].time || !leftColors[i].color.Equals(rightColors[i].color))
                    return false;
            }

            GradientAlphaKey[] leftAlpha = left.alphaKeys;
            GradientAlphaKey[] rightAlpha = right.alphaKeys;
            if (leftAlpha.Length != rightAlpha.Length)
                return false;
            for (int i = 0; i < leftAlpha.Length; i++)
            {
                if (leftAlpha[i].time != rightAlpha[i].time || leftAlpha[i].alpha != rightAlpha[i].alpha)
                    return false;
            }

            return true;
        }

        static Type FindObjectType(SerializedProperty property)
        {
            string name = UnwrapPPtr(property != null ? property.type : null);
            if (string.IsNullOrEmpty(name))
                return typeof(UnityEngine.Object);

            Type cached;
            if (ObjectTypes.TryGetValue(name, out cached))
                return cached;

            Type resolved = ResolveObjectType(name);
            if (resolved == null)
                resolved = typeof(UnityEngine.Object);
            ObjectTypes[name] = resolved;
            return resolved;
        }

        static string UnwrapPPtr(string propertyType)
        {
            if (string.IsNullOrEmpty(propertyType))
                return null;

            const string prefix = "PPtr<$";
            if (propertyType.StartsWith(prefix, StringComparison.Ordinal) && propertyType.EndsWith(">", StringComparison.Ordinal))
                return propertyType.Substring(prefix.Length, propertyType.Length - prefix.Length - 1);

            const string alt = "PPtr<";
            if (propertyType.StartsWith(alt, StringComparison.Ordinal) && propertyType.EndsWith(">", StringComparison.Ordinal))
                return propertyType.Substring(alt.Length, propertyType.Length - alt.Length - 1);

            return propertyType;
        }

        static Type ResolveObjectType(string name)
        {
            Assembly[] assemblies = AppDomain.CurrentDomain.GetAssemblies();
            for (int i = 0; i < assemblies.Length; i++)
            {
                Type direct = assemblies[i].GetType(name);
                if (direct != null && typeof(UnityEngine.Object).IsAssignableFrom(direct))
                    return direct;
            }

            for (int i = 0; i < assemblies.Length; i++)
            {
                Type[] types = SafeTypes(assemblies[i]);
                for (int t = 0; t < types.Length; t++)
                {
                    Type type = types[t];
                    if (type == null || !typeof(UnityEngine.Object).IsAssignableFrom(type))
                        continue;
                    if (type.FullName == name || type.Name == name)
                        return type;
                }
            }

            return null;
        }

        static Type[] SafeTypes(Assembly assembly)
        {
            try
            {
                return assembly.GetTypes();
            }
            catch (ReflectionTypeLoadException exception)
            {
                return exception.Types ?? new Type[0];
            }
            catch (Exception)
            {
                return new Type[0];
            }
        }

        static bool AllowSceneObjects(SerializedProperty property)
        {
            UnityEngine.Object target = property != null && property.serializedObject != null
                ? property.serializedObject.targetObject
                : null;
            return target != null && !EditorUtility.IsPersistent(target);
        }
    }
}
