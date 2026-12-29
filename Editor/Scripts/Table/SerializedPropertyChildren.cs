using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 只在直接子字段里按名字查找，找不到就返回 null。
    /// 不使用按名字查找整棵序列化树的接口：字段已经删掉时，那个接口会把整份资源扫一遍。
    /// </summary>
    public static class SerializedPropertyChildren
    {
        static MethodInfo s_getFieldInfo;
        static bool s_fieldInfoLookupFailed;

        public static SerializedProperty FindChild(this SerializedProperty parent, string name)
        {
            if (parent == null || string.IsNullOrEmpty(name))
                return null;

            SerializedProperty cached;
            if (TableSerializedLookupCache.TryFindChild(parent, name, out cached))
                return cached;

            // 用深度判断直接子字段。按路径比较会在每次滑动时分配大量字符串。
            SerializedProperty found = null;
            SerializedProperty iterator = parent.Copy();
            int depth = parent.depth;
            bool enterChildren = true;
            var collected = TypePool.root.GetList<SerializedProperty>();
            while (iterator.Next(enterChildren))
            {
                enterChildren = false;
                if (iterator.depth <= depth)
                    break;
                if (iterator.depth > depth + 1)
                    continue;

                SerializedProperty child = iterator.Copy();
                collected.Add(child);
                if (found == null && iterator.name == name)
                    found = child.Copy();
            }

            TableSerializedLookupCache.StoreChildren(parent, false, collected);
            TypePool.root.Return(collected);
            return found;
        }

        /// <summary>
        /// 复制直接子字段。返回的列表来自 <see cref="TypePool.root"/>，调用方用完必须 <c>TypePool.root.Return</c>。
        /// 缓存里另存一份，不要把本方法返回的列表放进长期字段。
        /// </summary>
        public static List<SerializedProperty> CopyDirectChildren(SerializedProperty parent, bool visibleOnly)
        {
            if (parent == null)
                return TypePool.root.GetList<SerializedProperty>();

            List<SerializedProperty> cached;
            if (TableSerializedLookupCache.TryGetChildren(parent, visibleOnly, out cached))
                return cached;

            var children = CollectDirectChildren(parent, visibleOnly);
            // 字典格子在 HideInInspector 的 _entries 下面。NextVisible 看不到这些子字段，但字段本身是要画的。
            // 回退时仍去掉字段自己带 HideInInspector 的项，避免把字典内部列表当成可绘制子字段。
            if (visibleOnly && children.Count == 0 && parent.hasChildren)
            {
                TypePool.root.Return(children);
                List<SerializedProperty> all = CollectDirectChildren(parent, false);
                TableSerializedLookupCache.StoreChildren(parent, false, all);
                children = WithoutHiddenChildren(all);
                TypePool.root.Return(all);
            }

            TableSerializedLookupCache.StoreChildren(parent, visibleOnly, children);
            return children;
        }

        static List<SerializedProperty> WithoutHiddenChildren(List<SerializedProperty> children)
        {
            var visible = TypePool.root.GetList<SerializedProperty>();
            if (children == null)
                return visible;

            for (int i = 0; i < children.Count; i++)
            {
                SerializedProperty child = children[i];
                if (child != null && !IsHiddenInInspector(child))
                    visible.Add(child.Copy());
            }

            return visible;
        }

        static bool IsHiddenInInspector(SerializedProperty property)
        {
            FieldInfo field = FindField(property);
            return field != null && field.IsDefined(typeof(HideInInspector), true);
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

        static List<SerializedProperty> CollectDirectChildren(SerializedProperty parent, bool visibleOnly)
        {
            var children = TypePool.root.GetList<SerializedProperty>();
            SerializedProperty iterator = parent.Copy();
            int depth = parent.depth;
            bool enterChildren = true;
            while (visibleOnly ? iterator.NextVisible(enterChildren) : iterator.Next(enterChildren))
            {
                enterChildren = false;
                if (iterator.depth <= depth)
                    break;
                if (iterator.depth > depth + 1)
                    continue;

                children.Add(iterator.Copy());
            }

            return children;
        }

        /// <summary>0 是直接子字段，1 是更深的后代，-1 表示已经离开这个字段。</summary>
        public static int RelationTo(SerializedProperty parent, SerializedProperty candidate)
        {
            if (parent == null || candidate == null)
                return -1;

            string parentPath = parent.propertyPath;
            string path = candidate.propertyPath;
            if (string.IsNullOrEmpty(parentPath) || string.IsNullOrEmpty(path) || path.Length <= parentPath.Length)
                return -1;
            if (!path.StartsWith(parentPath, StringComparison.Ordinal) || path[parentPath.Length] != '.')
                return -1;

            string relative = path.Substring(parentPath.Length + 1);
            if (relative.IndexOf('.') >= 0 || relative.IndexOf('[') >= 0)
                return 1;
            return 0;
        }
    }
}
