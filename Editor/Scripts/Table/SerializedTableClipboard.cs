using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    enum TableClipboardKind
    {
        None,
        Cell,
        Property,
    }

    /// <summary>
    /// 任意序列化属性的值快照。叶子用 boxedValue，数组按元素保存，这样以后新增字段不用再改复制菜单。
    /// </summary>
    public sealed class PropertySnapshot
    {
        public string childName;
        public SerializedPropertyType propertyType;
        public string typeName;
        public bool isArray;
        public int arraySize;
        public bool usesChildren;
        public object value;
        public List<PropertySnapshot> children;

        public static PropertySnapshot Capture(SerializedProperty property)
        {
            PropertySnapshot snapshot = new PropertySnapshot
            {
                childName = property.name,
                propertyType = property.propertyType,
                typeName = property.type,
                isArray = property.isArray
            };

            if (property.isArray)
            {
                snapshot.arraySize = property.arraySize;
                snapshot.children = new List<PropertySnapshot>(property.arraySize);
                for (int i = 0; i < property.arraySize; i++)
                    snapshot.children.Add(Capture(property.GetArrayElementAtIndex(i)));
                return snapshot;
            }

            object boxed;
            if (property.propertyType != SerializedPropertyType.Generic && TryReadBoxed(property, out boxed))
            {
                snapshot.value = CloneClipboardValue(boxed);
                return snapshot;
            }

            snapshot.usesChildren = true;
            snapshot.children = new List<PropertySnapshot>();
            SerializedProperty iterator = property.Copy();
            SerializedProperty end = iterator.GetEndProperty(true);
            bool enterChildren = true;
            while (iterator.Next(enterChildren) && !SerializedProperty.EqualContents(iterator, end))
            {
                enterChildren = false;
                snapshot.children.Add(Capture(iterator.Copy()));
            }

            return snapshot;
        }

        public bool CanApplyTo(SerializedProperty property)
        {
            return property != null &&
                property.isArray == isArray &&
                property.propertyType == propertyType &&
                property.type == typeName;
        }

        public void ApplyTo(SerializedProperty property)
        {
            if (!CanApplyTo(property))
                return;

            if (isArray)
            {
                property.arraySize = arraySize;
                int count = children != null ? children.Count : 0;
                for (int i = 0; i < count && i < property.arraySize; i++)
                    children[i].ApplyTo(property.GetArrayElementAtIndex(i));
                return;
            }

            if (usesChildren)
            {
                if (children == null)
                    return;
                for (int i = 0; i < children.Count; i++)
                {
                    SerializedProperty child = property.FindChild(children[i].childName);
                    if (child != null)
                        children[i].ApplyTo(child);
                }
                return;
            }

            property.boxedValue = CloneClipboardValue(value);
        }

        static bool TryReadBoxed(SerializedProperty property, out object boxed)
        {
            try
            {
                boxed = property.boxedValue;
                return true;
            }
            catch (NotSupportedException)
            {
            }
            catch (InvalidOperationException)
            {
            }
            catch (InvalidCastException)
            {
            }

            boxed = null;
            return false;
        }

        static object CloneClipboardValue(object source)
        {
            AnimationCurve curve = source as AnimationCurve;
            if (curve != null)
            {
                return new AnimationCurve(curve.keys)
                {
                    preWrapMode = curve.preWrapMode,
                    postWrapMode = curve.postWrapMode
                };
            }

            Gradient gradient = source as Gradient;
            if (gradient != null)
            {
                Gradient copy = new Gradient();
                copy.SetKeys(gradient.colorKeys, gradient.alphaKeys);
                copy.mode = gradient.mode;
                return copy;
            }

            return source;
        }
    }

    /// <summary>
    /// 把属性写成 Unity 检视面板使用的剪贴板格式，粘贴时也按这个格式读回来。
    /// UnityEditor.Clipboard 是内部类型，这里用反射调用，格式和右键 Copy / Paste 保持一致。
    /// </summary>
    static class UnityPropertyClipboard
    {
        const BindingFlags Flags = BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic;

        static readonly Type ClipboardType = typeof(UnityEditor.Editor).Assembly.GetType("UnityEditor.Clipboard");
        static readonly Dictionary<string, PropertyInfo> Properties = new Dictionary<string, PropertyInfo>();
        static readonly Dictionary<string, MethodInfo> Methods = new Dictionary<string, MethodInfo>();

        public static bool Copy(SerializedProperty property)
        {
            if (property == null || ClipboardType == null)
                return false;

            try
            {
                switch (property.propertyType)
                {
                    case SerializedPropertyType.Integer:
                        return CopyInteger(property);
                    case SerializedPropertyType.Boolean:
                        return Set("boolValue", property.boolValue);
                    case SerializedPropertyType.Float:
                        return Set("floatValue", property.floatValue);
                    case SerializedPropertyType.String:
                        return Set("stringValue", property.stringValue);
                    case SerializedPropertyType.Color:
                        return Set("colorValue", property.colorValue);
                    case SerializedPropertyType.ObjectReference:
                        return Set("objectValue", property.objectReferenceValue);
                    case SerializedPropertyType.LayerMask:
                        return Set("layerMaskValue", (LayerMask)property.intValue);
                    case SerializedPropertyType.Enum:
                        return Invoke("SetEnumProperty", property);
                    case SerializedPropertyType.Vector2:
                        return Set("vector2Value", property.vector2Value);
                    case SerializedPropertyType.Vector3:
                        return Set("vector3Value", property.vector3Value);
                    case SerializedPropertyType.Vector4:
                        return Set("vector4Value", property.vector4Value);
                    case SerializedPropertyType.Rect:
                        return Set("rectValue", property.rectValue);
                    case SerializedPropertyType.Character:
                        return Set("stringValue", ((char)property.intValue).ToString());
                    case SerializedPropertyType.AnimationCurve:
                        return Set("animationCurveValue", property.animationCurveValue);
                    case SerializedPropertyType.Bounds:
                        return Set("boundsValue", property.boundsValue);
                    case SerializedPropertyType.Gradient:
                        return Set("gradientValue", property.gradientValue);
                    case SerializedPropertyType.Quaternion:
                        return Set("quaternionValue", property.quaternionValue);
                    case SerializedPropertyType.Vector2Int:
                        return Set("vector2Value", (Vector2)property.vector2IntValue);
                    case SerializedPropertyType.Vector3Int:
                        return Set("vector3Value", (Vector3)property.vector3IntValue);
                    case SerializedPropertyType.RectInt:
                        RectInt rect = property.rectIntValue;
                        return Set("rectValue", new Rect(rect.x, rect.y, rect.width, rect.height));
                    case SerializedPropertyType.BoundsInt:
                        return CopyBoundsInt(property);
                    case SerializedPropertyType.Hash128:
                        return Set("hash128Value", property.hash128Value);
                    default:
                        return Invoke("SetSerializedProperty", property);
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool CanPaste(SerializedProperty property)
        {
            if (property == null || ClipboardType == null)
                return false;

            try
            {
                switch (property.propertyType)
                {
                    case SerializedPropertyType.Integer:
                        return CanPasteInteger(property);
                    case SerializedPropertyType.Boolean:
                        return Has("hasBool");
                    case SerializedPropertyType.Float:
                        return Has("hasFloat");
                    case SerializedPropertyType.String:
                        return Has("hasString");
                    case SerializedPropertyType.Color:
                        return Has("hasColor");
                    case SerializedPropertyType.ObjectReference:
                        return CanPasteObject();
                    case SerializedPropertyType.LayerMask:
                        return Has("hasLayerMask");
                    case SerializedPropertyType.Enum:
                        return InvokeBool("HasEnumProperty", property);
                    case SerializedPropertyType.Vector2:
                    case SerializedPropertyType.Vector2Int:
                        return Has("hasVector2");
                    case SerializedPropertyType.Vector3:
                    case SerializedPropertyType.Vector3Int:
                        return Has("hasVector3");
                    case SerializedPropertyType.Vector4:
                        return Has("hasVector4");
                    case SerializedPropertyType.Rect:
                    case SerializedPropertyType.RectInt:
                        return Has("hasRect");
                    case SerializedPropertyType.Character:
                        return Has("hasString") && EditorGUIUtility.systemCopyBuffer != null && EditorGUIUtility.systemCopyBuffer.Length == 1;
                    case SerializedPropertyType.AnimationCurve:
                        return Has("hasAnimationCurve");
                    case SerializedPropertyType.Bounds:
                    case SerializedPropertyType.BoundsInt:
                        return Has("hasBounds");
                    case SerializedPropertyType.Gradient:
                        return Has("hasGradient");
                    case SerializedPropertyType.Quaternion:
                        return Has("hasQuaternion") || Has("hasVector3");
                    case SerializedPropertyType.Hash128:
                        return Has("hasHash128");
                    default:
                        return HasGenericProperty();
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool Paste(SerializedProperty property)
        {
            if (!CanPaste(property))
                return false;

            try
            {
                switch (property.propertyType)
                {
                    case SerializedPropertyType.Integer:
                        return PasteInteger(property);
                    case SerializedPropertyType.Boolean:
                        property.boolValue = (bool)Get("boolValue");
                        return true;
                    case SerializedPropertyType.Float:
                        property.floatValue = (float)Get("floatValue");
                        return true;
                    case SerializedPropertyType.String:
                        property.stringValue = EditorGUIUtility.systemCopyBuffer;
                        return true;
                    case SerializedPropertyType.Color:
                        property.colorValue = (Color)Get("colorValue");
                        return true;
                    case SerializedPropertyType.ObjectReference:
                        return PasteObject(property);
                    case SerializedPropertyType.LayerMask:
                        property.intValue = (LayerMask)Get("layerMaskValue");
                        return true;
                    case SerializedPropertyType.Enum:
                        return Invoke("GetEnumProperty", property);
                    case SerializedPropertyType.Vector2:
                        property.vector2Value = (Vector2)Get("vector2Value");
                        return true;
                    case SerializedPropertyType.Vector3:
                        property.vector3Value = (Vector3)Get("vector3Value");
                        return true;
                    case SerializedPropertyType.Vector4:
                        property.vector4Value = (Vector4)Get("vector4Value");
                        return true;
                    case SerializedPropertyType.Rect:
                        property.rectValue = (Rect)Get("rectValue");
                        return true;
                    case SerializedPropertyType.Character:
                        property.intValue = EditorGUIUtility.systemCopyBuffer[0];
                        return true;
                    case SerializedPropertyType.AnimationCurve:
                        property.animationCurveValue = (AnimationCurve)Get("animationCurveValue");
                        return true;
                    case SerializedPropertyType.Bounds:
                        property.boundsValue = (Bounds)Get("boundsValue");
                        return true;
                    case SerializedPropertyType.Gradient:
                        property.gradientValue = (Gradient)Get("gradientValue");
                        return true;
                    case SerializedPropertyType.Quaternion:
                        property.quaternionValue = Has("hasQuaternion")
                            ? (Quaternion)Get("quaternionValue")
                            : Quaternion.Euler((Vector3)Get("vector3Value"));
                        return true;
                    case SerializedPropertyType.Vector2Int:
                        Vector2 vector2 = (Vector2)Get("vector2Value");
                        property.vector2IntValue = new Vector2Int((int)vector2.x, (int)vector2.y);
                        return true;
                    case SerializedPropertyType.Vector3Int:
                        Vector3 vector3 = (Vector3)Get("vector3Value");
                        property.vector3IntValue = new Vector3Int((int)vector3.x, (int)vector3.y, (int)vector3.z);
                        return true;
                    case SerializedPropertyType.RectInt:
                        Rect rectValue = (Rect)Get("rectValue");
                        property.rectIntValue = new RectInt((int)rectValue.x, (int)rectValue.y, (int)rectValue.width, (int)rectValue.height);
                        return true;
                    case SerializedPropertyType.BoundsInt:
                        return PasteBoundsInt(property);
                    case SerializedPropertyType.Hash128:
                        property.hash128Value = (Hash128)Get("hash128Value");
                        return true;
                    default:
                        return PasteGeneric(property);
                }
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool HasGenericProperty()
        {
            if (ClipboardType == null)
                return false;
            try
            {
                MethodInfo method = Method("HasSerializedProperty", 0);
                return method != null && (bool)method.Invoke(null, null);
            }
            catch (Exception)
            {
                return false;
            }
        }

        public static bool PasteGeneric(SerializedProperty property)
        {
            return property != null && HasGenericProperty() && Invoke("GetSerializedProperty", property);
        }

        static bool CopyInteger(SerializedProperty property)
        {
            switch (property.numericType)
            {
                case SerializedPropertyNumericType.Int64:
                    return Set("longValue", property.longValue);
                case SerializedPropertyNumericType.UInt64:
                    return Set("uLongValue", property.ulongValue);
                case SerializedPropertyNumericType.UInt32:
                    return Set("uIntValue", property.uintValue);
                case SerializedPropertyNumericType.UInt16:
                    return Set("uIntValue", (uint)(ushort)property.uintValue);
                case SerializedPropertyNumericType.UInt8:
                    return Set("uIntValue", (uint)(byte)property.uintValue);
                case SerializedPropertyNumericType.Int16:
                    return Set("integerValue", (int)(short)property.intValue);
                case SerializedPropertyNumericType.Int8:
                    return Set("integerValue", (int)(byte)property.intValue);
                default:
                    return Set("integerValue", property.intValue);
            }
        }

        static bool CanPasteInteger(SerializedProperty property)
        {
            switch (property.numericType)
            {
                case SerializedPropertyNumericType.Int64:
                    return Has("hasLong");
                case SerializedPropertyNumericType.UInt64:
                    return Has("hasUlong");
                case SerializedPropertyNumericType.UInt32:
                case SerializedPropertyNumericType.UInt16:
                case SerializedPropertyNumericType.UInt8:
                    return Has("hasUint");
                default:
                    return Has("hasInteger");
            }
        }

        static bool PasteInteger(SerializedProperty property)
        {
            switch (property.numericType)
            {
                case SerializedPropertyNumericType.Int64:
                    property.longValue = (long)Get("longValue");
                    return true;
                case SerializedPropertyNumericType.UInt64:
                    property.ulongValue = (ulong)Get("uLongValue");
                    return true;
                case SerializedPropertyNumericType.UInt32:
                    property.uintValue = (uint)Get("uIntValue");
                    return true;
                case SerializedPropertyNumericType.UInt16:
                    property.uintValue = (ushort)(uint)Get("uIntValue");
                    return true;
                case SerializedPropertyNumericType.UInt8:
                    property.uintValue = (byte)(uint)Get("uIntValue");
                    return true;
                case SerializedPropertyNumericType.Int16:
                    property.intValue = (ushort)(int)Get("integerValue");
                    return true;
                case SerializedPropertyNumericType.Int8:
                    property.intValue = (byte)(int)Get("integerValue");
                    return true;
                default:
                    property.intValue = (int)Get("integerValue");
                    return true;
            }
        }

        static bool CopyBoundsInt(SerializedProperty property)
        {
            BoundsInt value = property.boundsIntValue;
            Vector3 center = value.position;
            Vector3 size = value.size * 2;
            return Set("boundsValue", new Bounds(center, size));
        }

        static bool PasteBoundsInt(SerializedProperty property)
        {
            Bounds bounds = (Bounds)Get("boundsValue");
            Vector3 center = bounds.center;
            Vector3 size = bounds.size;
            Vector3Int position = new Vector3Int((int)center.x, (int)center.y, (int)center.z);
            Vector3Int extents = new Vector3Int((int)(size.x / 2f), (int)(size.y / 2f), (int)(size.z / 2f));
            property.boundsIntValue = new BoundsInt(position, extents);
            return true;
        }

        static bool CanPasteObject()
        {
            if (Has("hasObject") || Has("hasGuid"))
                return true;
            string text = EditorGUIUtility.systemCopyBuffer;
            return !string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(text));
        }

        static bool PasteObject(SerializedProperty property)
        {
            if (Has("hasObject"))
            {
                property.objectReferenceValue = Get("objectValue") as UnityEngine.Object;
                return true;
            }

            if (Has("hasGuid"))
            {
                object raw = Get("guidValue");
                string guid = raw != null ? raw.ToString() : null;
                string path = string.IsNullOrEmpty(guid) ? null : AssetDatabase.GUIDToAssetPath(guid);
                if (!string.IsNullOrEmpty(path))
                {
                    property.objectReferenceValue = AssetDatabase.LoadMainAssetAtPath(path);
                    return true;
                }
            }

            string text = EditorGUIUtility.systemCopyBuffer;
            if (!string.IsNullOrEmpty(text) && !string.IsNullOrEmpty(AssetDatabase.AssetPathToGUID(text)))
            {
                property.objectReferenceValue = AssetDatabase.LoadMainAssetAtPath(text);
                return true;
            }

            return false;
        }

        static bool Has(string name)
        {
            try
            {
                PropertyInfo property = Property(name);
                if (property == null)
                    return false;
                object current = property.GetValue(null, null);
                return current is bool && (bool)current;
            }
            catch (Exception)
            {
                return false;
            }
        }

        static object Get(string name)
        {
            return Property(name).GetValue(null, null);
        }

        static bool Set(string name, object value)
        {
            PropertyInfo property = Property(name);
            if (property == null)
                return false;
            property.SetValue(null, value, null);
            return true;
        }

        static PropertyInfo Property(string name)
        {
            if (ClipboardType == null)
                return null;

            PropertyInfo property;
            if (!Properties.TryGetValue(name, out property))
            {
                property = ClipboardType.GetProperty(name, Flags);
                Properties.Add(name, property);
            }

            return property;
        }

        static bool Invoke(string name, SerializedProperty property)
        {
            try
            {
                MethodInfo method = Method(name, 1);
                if (method == null)
                    return false;
                method.Invoke(null, new object[] { property });
                return true;
            }
            catch (Exception)
            {
                return false;
            }
        }

        static bool InvokeBool(string name, SerializedProperty property)
        {
            try
            {
                MethodInfo method = Method(name, 1);
                return method != null && (bool)method.Invoke(null, new object[] { property });
            }
            catch (Exception)
            {
                return false;
            }
        }

        static MethodInfo Method(string name, int parameterCount)
        {
            if (ClipboardType == null)
                return null;

            string key = name + "#" + parameterCount;
            MethodInfo method;
            if (!Methods.TryGetValue(key, out method))
            {
                MethodInfo[] methods = ClipboardType.GetMethods(Flags);
                for (int i = 0; i < methods.Length; i++)
                {
                    if (methods[i].Name == name && methods[i].GetParameters().Length == parameterCount)
                    {
                        method = methods[i];
                        break;
                    }
                }

                Methods.Add(key, method);
            }

            return method;
        }
    }

    /// <summary>
    /// 序列化格子的复制粘贴。快照是静态的，检视面板和独立窗口可以互贴；
    /// 同时写入 Unity 剪贴板，才能和字段右键的 Copy / Paste 互通。
    /// 虚格可以粘贴整格：先按模型创建这一格，再写入剪贴板内容。
    /// </summary>
    public sealed class SerializedTableClipboard : ITableClipboard, ITableCellTransfer
    {
        static TableClipboardKind _kind;
        static PropertySnapshot _propertySnapshot;
        static string _propertyRelativePath;
        static string _clipboardBuffer;

        readonly ISerializedCellSource _model;
        readonly ITableModel _table;
        readonly TableSelection _selection;
        string _editedRelativePath;
        bool _detailFieldActive;

        public SerializedTableClipboard(ISerializedCellSource model, TableSelection selection)
        {
            _model = model;
            _table = model as ITableModel;
            _selection = selection;
        }

        public string EditedPath
        {
            get { return _editedRelativePath; }
        }

        /// <summary>详情栏字段正在接受键盘时，Ctrl+C / Ctrl+V 交给该属性，不复制整格。</summary>
        public bool DetailFieldActive
        {
            get { return _detailFieldActive; }
        }

        public void RememberEdited(SerializedProperty root, SerializedProperty property)
        {
            _editedRelativePath = root != null ? RelativePath(root, property) : null;
            _detailFieldActive = false;
        }

        public void RememberEditedPath(string relativePath)
        {
            _editedRelativePath = relativePath;
            _detailFieldActive = false;
        }

        public void RememberDetailEdited(SerializedProperty root, SerializedProperty property)
        {
            _editedRelativePath = root != null ? RelativePath(root, property) : null;
            _detailFieldActive = !string.IsNullOrEmpty(_editedRelativePath);
        }

        public void ClearDetailField()
        {
            _detailFieldActive = false;
        }

        public bool CanCopy(int row, int column)
        {
            return _model != null && _model.HasCell(row, column);
        }

        public void Copy(int row, int column)
        {
            CopyCell(row, column);
        }

        public bool CanPaste(int row, int column, out string undoName)
        {
            bool cell;
            if (!TryDescribePaste(row, column, out cell))
            {
                undoName = null;
                return false;
            }

            undoName = cell ? "粘贴格子" : "粘贴属性";
            return true;
        }

        public void Paste(int row, int column)
        {
            bool cell;
            if (!TryDescribePaste(row, column, out cell))
                return;

            if (cell)
            {
                PasteCell(row, column);
                return;
            }

            string path = ClipboardUntouched ? _propertyRelativePath : _editedRelativePath;
            PastePropertyAt(row, column, path);
        }

        public bool CopyCell(int row, int column)
        {
            SerializedProperty cell = _model.GetCell(row, column);
            if (cell == null)
                return false;

            StoreClipboard(cell, TableClipboardKind.Cell, null);
            return true;
        }

        public bool CanTransfer(int row, int column)
        {
            return _model != null && _model.HasCell(row, column) && _model.GetCell(row, column) != null;
        }

        public object Capture(int row, int column)
        {
            if (_model == null || !_model.HasCell(row, column))
                return null;
            SerializedProperty cell = _model.GetCell(row, column);
            if (cell == null)
                return null;
            return PropertySnapshot.Capture(cell);
        }

        public void Apply(int row, int column, object snapshot)
        {
            PropertySnapshot captured = snapshot as PropertySnapshot;
            if (captured == null || _model == null || !_model.HasCell(row, column))
                return;
            SerializedProperty cell = _model.GetCell(row, column);
            if (cell == null)
                return;
            captured.ApplyTo(cell);
        }

        public bool CopyRelative(int row, int column, string relativePath)
        {
            SerializedProperty cell = _model.GetCell(row, column);
            SerializedProperty property = FindRelative(cell, relativePath);
            if (property == null)
                return false;

            StoreClipboard(property, TableClipboardKind.Property, relativePath);
            return true;
        }

        public bool CanPasteCell()
        {
            if (ClipboardUntouched)
                return _kind == TableClipboardKind.Cell && _propertySnapshot != null;
            return UnityPropertyClipboard.HasGenericProperty();
        }

        public bool CanPasteProperty(SerializedProperty property)
        {
            if (property == null)
                return false;
            if (ClipboardUntouched)
                return _kind == TableClipboardKind.Property && _propertySnapshot != null && _propertySnapshot.CanApplyTo(property);
            return UnityPropertyClipboard.CanPaste(property);
        }

        public void PasteCell(int row, int column)
        {
            if (!EnsureCell(row, column))
                return;

            if (_selection != null)
                _selection.SetOnlyCell(row, column);

            SerializedProperty cell = _model.GetCell(row, column);
            if (cell == null)
                return;

            if (ClipboardUntouched && _kind == TableClipboardKind.Cell && _propertySnapshot != null && _propertySnapshot.CanApplyTo(cell))
            {
                _propertySnapshot.ApplyTo(cell);
                return;
            }

            UnityPropertyClipboard.PasteGeneric(cell);
        }

        public void PastePropertyAt(int row, int column, string relativePath)
        {
            if (string.IsNullOrEmpty(relativePath) || !_model.HasCell(row, column))
                return;

            if (_selection != null)
                _selection.SetOnlyCell(row, column);

            SerializedProperty cell = _model.GetCell(row, column);
            SerializedProperty property = FindRelative(cell, relativePath);
            if (property == null)
                return;

            if (ClipboardUntouched && _kind == TableClipboardKind.Property && _propertySnapshot != null && _propertySnapshot.CanApplyTo(property))
            {
                _propertySnapshot.ApplyTo(property);
                return;
            }

            UnityPropertyClipboard.Paste(property);
        }

        public void AddCellMenuItems(GenericMenu menu, int row, int column, bool exists, TableEditSession session)
        {
            if (menu == null)
                return;

            if (exists)
                menu.AddItem(new GUIContent("复制格子 %c"), false, () => { CopyCell(row, column); });
            else
                menu.AddDisabledItem(new GUIContent("复制格子 %c"));

            if (CanPasteCellTo(row, column, exists))
            {
                menu.AddItem(new GUIContent("粘贴格子 %v"), false, () =>
                {
                    if (session != null)
                        session.Defer("粘贴格子", () => PasteCell(row, column));
                    else
                        PasteCell(row, column);
                });
            }
            else
            {
                menu.AddDisabledItem(new GUIContent("粘贴格子 %v"));
            }
        }

        public void AddPropertyMenuItems(GenericMenu menu, SerializedProperty property, int row, int column, TableEditSession session)
        {
            SerializedProperty cell = _model.GetCell(row, column);
            string relativePath = cell != null ? RelativePath(cell, property) : property.propertyPath;
            int copyRow = row;
            int copyColumn = column;
            string copyPath = relativePath;
            menu.AddItem(new GUIContent("复制属性"), false, () => CopyRelative(copyRow, copyColumn, copyPath));

            if (CanPasteProperty(property))
            {
                int pasteRow = row;
                int pasteColumn = column;
                string pastePath = relativePath;
                menu.AddItem(new GUIContent("粘贴属性"), false, () =>
                {
                    if (session != null)
                        session.Defer("粘贴属性", () => PastePropertyAt(pasteRow, pasteColumn, pastePath));
                    else
                        PastePropertyAt(pasteRow, pasteColumn, pastePath);
                });
            }
            else
            {
                menu.AddDisabledItem(new GUIContent("粘贴属性"));
            }
        }

        static bool ClipboardUntouched
        {
            get { return _clipboardBuffer != null && EditorGUIUtility.systemCopyBuffer == _clipboardBuffer; }
        }

        bool TryDescribePaste(int row, int column, out bool cell)
        {
            cell = false;
            if (_model == null)
                return false;

            if (!_model.HasCell(row, column))
            {
                if (!CanCreateCell())
                    return false;
                if (!CanPasteCell())
                    return false;
                cell = true;
                return true;
            }

            if (ClipboardUntouched)
            {
                if (_kind == TableClipboardKind.None)
                    return false;
                cell = _kind == TableClipboardKind.Cell;
                return true;
            }

            if (_detailFieldActive && !string.IsNullOrEmpty(_editedRelativePath))
            {
                SerializedProperty edited = FindRelative(_model.GetCell(row, column), _editedRelativePath);
                if (edited != null && UnityPropertyClipboard.CanPaste(edited))
                    return true;
            }

            if (UnityPropertyClipboard.HasGenericProperty())
            {
                cell = true;
                return true;
            }

            return false;
        }

        bool CanPasteCellTo(int row, int column, bool exists)
        {
            if (!CanPasteCell())
                return false;
            if (exists || (_model != null && _model.HasCell(row, column)))
                return true;
            return CanCreateCell();
        }

        bool CanCreateCell()
        {
            return _table != null && _table.CanCreateCell;
        }

        bool EnsureCell(int row, int column)
        {
            if (_model == null)
                return false;
            if (_model.HasCell(row, column))
                return true;
            if (!CanCreateCell())
                return false;

            _table.CreateCell(row, column);
            return _model.HasCell(row, column);
        }

        static void StoreClipboard(SerializedProperty property, TableClipboardKind kind, string relativePath)
        {
            _propertySnapshot = PropertySnapshot.Capture(property);
            _propertyRelativePath = relativePath;
            _kind = kind;
            UnityPropertyClipboard.Copy(property.Copy());
            _clipboardBuffer = EditorGUIUtility.systemCopyBuffer;
        }

        public static string RelativePath(SerializedProperty root, SerializedProperty property)
        {
            if (root == null || property == null)
                return property != null ? property.name : null;

            string rootPath = root.propertyPath;
            string path = property.propertyPath;
            if (path.Length > rootPath.Length && path.StartsWith(rootPath) && path[rootPath.Length] == '.')
                return path.Substring(rootPath.Length + 1);
            return property.name;
        }

        public static SerializedProperty FindRelative(SerializedProperty root, string relativePath)
        {
            if (root == null || string.IsNullOrEmpty(relativePath))
                return null;

            SerializedProperty current = root;
            string[] parts = relativePath.Split('.');
            for (int i = 0; i < parts.Length; i++)
            {
                string part = parts[i];
                if (part == "Array")
                {
                    if (i + 1 >= parts.Length)
                        return null;
                    i++;
                    string data = parts[i];
                    if (!data.StartsWith("data[") || !data.EndsWith("]"))
                        return null;
                    int index;
                    if (!int.TryParse(data.Substring(5, data.Length - 6), out index))
                        return null;
                    if (!current.isArray || index < 0 || index >= current.arraySize)
                        return null;
                    current = current.GetArrayElementAtIndex(index);
                    continue;
                }

                current = current.FindChild(part);
                if (current == null)
                    return null;
            }

            return current;
        }
    }
}
