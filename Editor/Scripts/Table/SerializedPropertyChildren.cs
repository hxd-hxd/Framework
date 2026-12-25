using System;
using System.Collections.Generic;
using UnityEditor;

namespace Framework.Editor
{
    /// <summary>
    /// 只在直接子字段里按名字查找，找不到就返回 null。
    /// 不使用按名字查找整棵序列化树的接口：字段已经删掉时，那个接口会把整份资源扫一遍。
    /// </summary>
    public static class SerializedPropertyChildren
    {
        public static SerializedProperty FindChild(this SerializedProperty parent, string name)
        {
            if (parent == null || string.IsNullOrEmpty(name))
                return null;

            // 用深度判断直接子字段。按路径比较会在每次滑动时分配大量字符串。
            SerializedProperty iterator = parent.Copy();
            int depth = parent.depth;
            bool enterChildren = true;
            while (iterator.Next(enterChildren))
            {
                enterChildren = false;
                if (iterator.depth <= depth)
                    break;
                if (iterator.depth > depth + 1)
                    continue;
                if (iterator.name == name)
                    return iterator.Copy();
            }

            return null;
        }

        public static List<SerializedProperty> CopyDirectChildren(SerializedProperty parent, bool visibleOnly)
        {
            if (parent == null)
                return new List<SerializedProperty>(8);

            List<SerializedProperty> children = CollectDirectChildren(parent, visibleOnly);
            // 字典格子在 HideInInspector 的 _entries 下面。NextVisible 看不到这些子字段，但字段本身是要画的。
            if (visibleOnly && children.Count == 0 && parent.hasChildren)
                children = CollectDirectChildren(parent, false);
            return children;
        }

        static List<SerializedProperty> CollectDirectChildren(SerializedProperty parent, bool visibleOnly)
        {
            List<SerializedProperty> children = new List<SerializedProperty>(8);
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
