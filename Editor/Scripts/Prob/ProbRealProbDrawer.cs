using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;
using Framework.Prob;

namespace Framework.Editor
{
    /// <summary>
    /// 在 <see cref="ProbItem"/> / <see cref="ProbBranch"/>（含泛型）标题行始终显示真实概率。
    /// 按序列化树重算，不依赖运行时 <c>owner</c>。折叠后仍然可见。
    /// </summary>
    /// <remarks>
    /// 同级有效权重（启用且权重大于 0）作分母，最外层容器把占比换成百分比，下级再乘上级真实概率。
    /// 未启用或权重不大于 0 时显示 0，其下级也不再按这份无效权重换算。
    /// 单独放在组件上、没有更外层容器时，自身视为 100%。
    /// </remarks>
    [CustomPropertyDrawer(typeof(ProbItem), true)]
    [CustomPropertyDrawer(typeof(ProbItem<>), true)]
    [CustomPropertyDrawer(typeof(ProbBranch), true)]
    [CustomPropertyDrawer(typeof(ProbBranch<>), true)]
    public class ProbRealProbDrawer : PropertyDrawer
    {
        const string PercentTooltip = "真实概率 = 上级真实概率 × 本级权重 / 同级有效权重之和。灰色表示未启用或权重 ≤ 0，不参与抽取。";
        const string ArrayToken = ".Array.data[";

        static readonly GUIContent s_percentContent = new GUIContent(string.Empty, PercentTooltip);
        static readonly Dictionary<string, CachedNode> s_nodes = new Dictionary<string, CachedNode>(256);
        static readonly List<ListCache> s_lists = new List<ListCache>(32);

        static GUIStyle s_validStyle;
        static GUIStyle s_invalidStyle;
        static bool s_proSkin;
        static readonly int s_PercentHint = "ProbRealProbPercent".GetHashCode();

        static float s_percentWidth = -1f;
        static int s_dataStamp = int.MinValue;

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            EditorGUI.BeginProperty(position, label, property);

            float line = EditorGUIUtility.singleLineHeight;
            float spacing = EditorGUIUtility.standardVerticalSpacing;
            float percentWidth = Mathf.Min(GetPercentWidth(GetStyle(true)), Mathf.Max(72f, position.width * 0.62f));
            var header = new Rect(position.x, position.y, position.width, line);
            var foldRect = new Rect(header.x, header.y, Mathf.Max(0f, header.width - percentWidth), header.height);
            var percentRect = new Rect(foldRect.xMax, header.y, header.width - foldRect.width, header.height);

            property.isExpanded = EditorGUI.Foldout(foldRect, property.isExpanded, label, true);
            DrawPercent(percentRect, property);

            if (property.isExpanded)
            {
                EditorGUI.indentLevel++;
                float y = header.yMax;
                var end = property.GetEndProperty();
                var iterator = property.Copy();
                bool enterChildren = true;
                while (iterator.NextVisible(enterChildren) && !SerializedProperty.EqualContents(iterator, end))
                {
                    enterChildren = false;
                    y += spacing;
                    float height = EditorGUI.GetPropertyHeight(iterator, true);
                    var rect = new Rect(position.x, y, position.width, height);
                    EditorGUI.PropertyField(rect, iterator, true);
                    y += height;
                }
                EditorGUI.indentLevel--;
            }

            EditorGUI.EndProperty();
        }

        public override float GetPropertyHeight(SerializedProperty property, GUIContent label)
        {
            float height = EditorGUIUtility.singleLineHeight;
            if (!property.isExpanded)
                return height;

            float spacing = EditorGUIUtility.standardVerticalSpacing;
            var end = property.GetEndProperty();
            var iterator = property.Copy();
            bool enterChildren = true;
            while (iterator.NextVisible(enterChildren) && !SerializedProperty.EqualContents(iterator, end))
            {
                enterChildren = false;
                height += spacing + EditorGUI.GetPropertyHeight(iterator, true);
            }
            return height;
        }

        static void DrawPercent(Rect rect, SerializedProperty property)
        {
            // 布局、点击、重绘都要取同一个号。只在重绘时取号会让后面的输入框焦点错一位。
            GUIUtility.GetControlID(s_PercentHint, FocusType.Passive, rect);

            var evt = UnityEngine.Event.current;
            if (evt != null && evt.type != UnityEngine.EventType.Repaint)
                return;

            string text;
            bool participates;
            if (IsMixed(property))
            {
                text = "真实概率 —";
                participates = false;
            }
            else
            {
                EnsureDataFresh(property.serializedObject);
                var cached = GetOrCompute(property, property.propertyPath, 0);
                text = cached.text;
                participates = cached.participates;
            }

            s_percentContent.text = text;
            if (evt != null && rect.Contains(evt.mousePosition))
                GUI.tooltip = PercentTooltip;

            var style = GetStyle(participates);
            style.Draw(rect, s_percentContent, false, false, false, false);
        }

        /// <summary>
        /// 同一层权重只累加一次。结果保留到对象被改过；同一次重绘里后面的条目直接复用。
        /// </summary>
        static void EnsureDataFresh(SerializedObject so)
        {
            int stamp = DataStamp(so);
            if (stamp == s_dataStamp)
                return;
            s_dataStamp = stamp;
            s_nodes.Clear();
            s_lists.Clear();
        }

        static int DataStamp(SerializedObject so)
        {
            unchecked
            {
                int stamp = 17;
                if (so == null)
                    return stamp;

                if (so.isEditingMultipleObjects)
                {
                    var targets = so.targetObjects;
                    for (int i = 0; i < targets.Length; i++)
                    {
                        var target = targets[i];
                        if (target == null)
                            continue;
                        stamp = (stamp * 31) ^ target.GetInstanceID();
                        stamp = (stamp * 31) ^ EditorUtility.GetDirtyCount(target);
                    }
                }
                else if (so.targetObject != null)
                {
                    stamp = (stamp * 31) ^ so.targetObject.GetInstanceID();
                    stamp = (stamp * 31) ^ EditorUtility.GetDirtyCount(so.targetObject);
                }

                return stamp;
            }
        }

        static CachedNode GetOrCompute(SerializedProperty node, string path, int depth)
        {
            if (node == null || depth > 32 || string.IsNullOrEmpty(path))
                return InvalidNode();
            if (s_nodes.TryGetValue(path, out var cached))
                return cached;

            cached = Evaluate(node, path, depth);
            s_nodes[path] = cached;
            return cached;
        }

        /// <summary>
        /// 从当前节点沿 <c>_items</c> / <c>_branchs</c> 向上累乘，得到相对整棵树的百分比。
        /// </summary>
        static CachedNode Evaluate(SerializedProperty node, string path, int depth)
        {
            var so = node.serializedObject;
            var list = GetOrCreateList(so, path);
            float weight;
            bool enable;
            bool hasWeight = list != null
                ? TryGetCachedWeight(so, list, path, out weight, out enable)
                : TryGetWeight(node, out weight, out enable);

            // 未启用或权重不大于 0 的项不参与抽取。若仍用自身权重除以有效项总和，百分比会失真，直接显示 0。
            bool participates = !hasWeight || (enable && (list == null || weight > 0f));

            float value = 0f;
            if (participates && hasWeight && list == null)
            {
                value = 100f;
            }
            else if (participates && hasWeight)
            {
                float sum = GetSum(so, list);
                if (sum > 0f)
                {
                    float ratio = weight / sum;
                    float basis = list.parentPath == path ? 100f : GetBase(so, list, depth);
                    value = ratio * basis;
                }
            }

            return new CachedNode
            {
                value = value,
                participates = participates,
                text = FormatValue(value)
            };
        }

        static CachedNode InvalidNode()
        {
            return new CachedNode
            {
                value = 0f,
                participates = false,
                text = "真实概率 —"
            };
        }

        static string FormatValue(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
                return "真实概率 —";
            return "真实概率 " + value.ToString("0.##", CultureInfo.InvariantCulture) + "%";
        }

        static bool IsMixed(SerializedProperty node)
        {
            if (node == null || !node.serializedObject.isEditingMultipleObjects)
                return false;

            var prob = node.FindPropertyRelative("_probValue");
            var enable = node.FindPropertyRelative("_enable");
            return (prob != null && prob.hasMultipleDifferentValues)
                || (enable != null && enable.hasMultipleDifferentValues);
        }

        static bool TryGetWeight(SerializedProperty node, out float weight, out bool enable)
        {
            weight = 0f;
            enable = false;
            if (node == null)
                return false;

            var prob = node.FindPropertyRelative("_probValue");
            var enableProp = node.FindPropertyRelative("_enable");
            if (prob == null || enableProp == null || prob.propertyType != SerializedPropertyType.Float)
                return false;

            weight = prob.floatValue;
            enable = enableProp.propertyType == SerializedPropertyType.Boolean && enableProp.boolValue;
            return true;
        }

        static bool TryGetCachedWeight(SerializedObject so, ListCache list, string path, out float weight, out bool enable)
        {
            weight = 0f;
            enable = false;
            GetSum(so, list);
            if (list.weights != null && TryGetIndex(path, list.listPath, out int index) && index < list.weights.Length)
            {
                weight = list.weights[index];
                enable = list.enables[index];
                return list.hasWeight[index];
            }

            return TryGetWeight(so.FindProperty(path), out weight, out enable);
        }

        static bool TryGetIndex(string path, string listPath, out int index)
        {
            index = 0;
            int start = listPath.Length + ArrayToken.Length;
            if (string.IsNullOrEmpty(path) || start >= path.Length)
                return false;

            for (int i = start; i < path.Length; i++)
            {
                char c = path[i];
                if (c == ']')
                    return i == path.Length - 1;
                if (c < '0' || c > '9')
                    return false;
                index = index * 10 + (c - '0');
            }
            return false;
        }

        static float GetSum(SerializedObject so, ListCache list)
        {
            if (list.sumReady)
                return list.sum;

            if (list.officialPool)
            {
                list.sum = SumPath(so, list.itemsPath, list.itemsPath == list.listPath, list)
                         + SumPath(so, list.branchsPath, list.branchsPath == list.listPath, list);
            }
            else
            {
                list.sum = SumPath(so, list.listPath, true, list);
            }

            list.sumReady = true;
            return list.sum;
        }

        /// <summary>
        /// 父级已是最外层时基准为 100；否则用上级真实概率。同一层只解析一次。
        /// </summary>
        static float GetBase(SerializedObject so, ListCache list, int depth)
        {
            if (list.baseReady)
                return list.basePercent;
            if (list.resolvingBase)
                return 100f;

            float value = 100f;
            if (list.officialPool && list.parentIsBranch && !string.IsNullOrEmpty(list.parentPath))
            {
                list.resolvingBase = true;
                var parent = so.FindProperty(list.parentPath);
                if (parent != null)
                {
                    if (GetOrCreateList(so, list.parentPath) != null)
                        value = GetOrCompute(parent, list.parentPath, depth + 1).value;
                    else if (TryGetWeight(parent, out float parentWeight, out bool parentEnable) && (!parentEnable || parentWeight <= 0f))
                        value = 0f;
                }
                list.resolvingBase = false;
            }

            list.basePercent = value;
            list.baseReady = true;
            return value;
        }

        static float SumPath(SerializedObject so, string path, bool storeWeights, ListCache store)
        {
            if (string.IsNullOrEmpty(path))
                return 0f;
            return SumList(so.FindProperty(path), storeWeights ? store : null);
        }

        static float SumList(SerializedProperty list, ListCache store)
        {
            if (list == null || !list.isArray)
                return 0f;

            int count = list.arraySize;
            if (count <= 0)
            {
                if (store != null)
                    PrepareWeightBuffers(store, 0);
                return 0f;
            }

            PrepareWeightBuffers(store, count);
            float sum = 0f;
            var element = list.GetArrayElementAtIndex(0);
            for (int i = 0; i < count; i++)
            {
                bool has = TryGetWeight(element, out float weight, out bool enable);
                WriteWeight(store, i, has, weight, enable);
                if (has && enable && weight > 0f)
                    sum += weight;
                if (i + 1 < count && !element.Next(false))
                    return SumListByIndex(list, store);
            }
            return sum;
        }

        static float SumListByIndex(SerializedProperty list, ListCache store)
        {
            int count = list.arraySize;
            PrepareWeightBuffers(store, count);
            float sum = 0f;
            for (int i = 0; i < count; i++)
            {
                bool has = TryGetWeight(list.GetArrayElementAtIndex(i), out float weight, out bool enable);
                WriteWeight(store, i, has, weight, enable);
                if (has && enable && weight > 0f)
                    sum += weight;
            }
            return sum;
        }

        static void PrepareWeightBuffers(ListCache store, int count)
        {
            if (store == null)
                return;
            if (store.weights == null || store.weights.Length != count)
            {
                store.weights = new float[count];
                store.enables = new bool[count];
                store.hasWeight = new bool[count];
            }
        }

        static void WriteWeight(ListCache store, int index, bool has, float weight, bool enable)
        {
            if (store == null || store.weights == null || index < 0 || index >= store.weights.Length)
                return;
            store.hasWeight[index] = has;
            store.weights[index] = weight;
            store.enables[index] = enable;
        }

        static ListCache GetOrCreateList(SerializedObject so, string nodePath)
        {
            var found = FindList(nodePath);
            if (found != null)
                return found;
            if (!TrySplitListPath(nodePath, out string listPath, out string containerPath, out string listName))
                return null;

            var created = CreateList(so, listPath, containerPath, listName);
            if (created == null)
                return null;
            s_lists.Insert(0, created);
            return created;
        }

        static ListCache FindList(string nodePath)
        {
            for (int i = 0; i < s_lists.Count; i++)
            {
                var list = s_lists[i];
                if (!IsDirectElement(nodePath, list.listPath))
                    continue;
                if (i > 0)
                {
                    s_lists.RemoveAt(i);
                    s_lists.Insert(0, list);
                }
                return list;
            }
            return null;
        }

        static ListCache CreateList(SerializedObject so, string listPath, string containerPath, string listName)
        {
            var listProp = FindByPath(so, listPath);
            if (listProp == null || !listProp.isArray)
                return null;

            bool official = listName == "_items" || listName == "_branchs";
            return new ListCache
            {
                listPath = listPath,
                officialPool = official,
                parentIsBranch = HasProbValue(so, containerPath),
                parentPath = string.IsNullOrEmpty(containerPath) ? null : containerPath,
                itemsPath = ChildPath(containerPath, "_items"),
                branchsPath = ChildPath(containerPath, "_branchs")
            };
        }

        static bool HasProbValue(SerializedObject so, string containerPath)
        {
            SerializedProperty prob = string.IsNullOrEmpty(containerPath)
                ? so.FindProperty("_probValue")
                : so.FindProperty(containerPath)?.FindPropertyRelative("_probValue");
            return prob != null && prob.propertyType == SerializedPropertyType.Float;
        }

        static SerializedProperty FindByPath(SerializedObject so, string path)
        {
            if (so == null || string.IsNullOrEmpty(path))
                return null;
            return so.FindProperty(path);
        }

        static string ChildPath(string containerPath, string name)
        {
            if (string.IsNullOrEmpty(containerPath))
                return name;
            return containerPath + "." + name;
        }

        static bool TrySplitListPath(string path, out string listPath, out string containerPath, out string listName)
        {
            listPath = null;
            containerPath = null;
            listName = null;
            if (string.IsNullOrEmpty(path))
                return false;

            int mark = path.LastIndexOf(ArrayToken, StringComparison.Ordinal);
            if (mark < 0 || !IsIndexSuffix(path, mark + ArrayToken.Length))
                return false;

            listPath = path.Substring(0, mark);
            int dot = listPath.LastIndexOf('.');
            if (dot >= 0)
            {
                listName = listPath.Substring(dot + 1);
                containerPath = listPath.Substring(0, dot);
            }
            else
            {
                listName = listPath;
                containerPath = string.Empty;
            }
            return true;
        }

        static bool IsDirectElement(string path, string listPath)
        {
            if (string.IsNullOrEmpty(listPath) || string.IsNullOrEmpty(path) || path.Length <= listPath.Length)
                return false;
            if (!path.StartsWith(listPath, StringComparison.Ordinal))
                return false;
            if (string.CompareOrdinal(path, listPath.Length, ArrayToken, 0, ArrayToken.Length) != 0)
                return false;
            return IsIndexSuffix(path, listPath.Length + ArrayToken.Length);
        }

        static bool IsIndexSuffix(string path, int indexStart)
        {
            if (indexStart >= path.Length || !char.IsDigit(path[indexStart]))
                return false;
            int i = indexStart;
            while (i < path.Length && char.IsDigit(path[i]))
                i++;
            return i == path.Length - 1 && path[i] == ']';
        }

        struct CachedNode
        {
            public float value;
            public bool participates;
            public string text;
        }

        sealed class ListCache
        {
            public string listPath;
            public bool officialPool;
            public bool parentIsBranch;
            public string parentPath;
            public string itemsPath;
            public string branchsPath;
            public bool sumReady;
            public float sum;
            public bool baseReady;
            public float basePercent;
            public bool resolvingBase;
            public float[] weights;
            public bool[] enables;
            public bool[] hasWeight;
        }

        static GUIStyle GetStyle(bool valid)
        {
            bool pro = EditorGUIUtility.isProSkin;
            if (s_validStyle == null || s_proSkin != pro)
            {
                s_proSkin = pro;
                s_percentWidth = -1f;

                s_validStyle = new GUIStyle(EditorStyles.label)
                {
                    alignment = TextAnchor.MiddleRight,
                    clipping = TextClipping.Clip,
                    fontStyle = FontStyle.Normal
                };
                SetTextColor(s_validStyle, pro
                    ? new Color(0.75f, 0.9f, 1f)
                    : new Color(0.05f, 0.25f, 0.55f));

                s_invalidStyle = new GUIStyle(s_validStyle)
                {
                    alignment = TextAnchor.MiddleRight,
                    clipping = TextClipping.Clip,
                    fontStyle = FontStyle.Normal
                };
                SetTextColor(s_invalidStyle, pro
                    ? new Color(0.62f, 0.62f, 0.62f)
                    : new Color(0.42f, 0.42f, 0.42f));
            }

            return valid ? s_validStyle : s_invalidStyle;
        }

        static void SetTextColor(GUIStyle style, Color color)
        {
            style.normal.textColor = color;
            style.hover.textColor = color;
            style.active.textColor = color;
            style.focused.textColor = color;
            style.onNormal.textColor = color;
            style.onHover.textColor = color;
            style.onActive.textColor = color;
            style.onFocused.textColor = color;
        }

        static float GetPercentWidth(GUIStyle style)
        {
            if (s_percentWidth < 0f)
                s_percentWidth = Mathf.Ceil(style.CalcSize(new GUIContent("真实概率 100.00%")).x) + 6f;
            return s_percentWidth;
        }
    }
}
