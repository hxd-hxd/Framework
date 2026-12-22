using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>子资产的创建、显示、改名和删除。自定义子资产继承 <see cref="SubAssetBase"/> 并在主资产上声明字段后即可使用。</summary>
    public static class SubAssetUtility
    {
        public const string CreateCommandName = "创建子资产";
        public const string RenameCommandName = "重命名子资产";
        public const string DeleteCommandName = "删除子资产";

        static readonly HashSet<string> _skipEnsure = new HashSet<string>();
        static readonly Dictionary<Type, FieldInfo[]> _fields = new Dictionary<Type, FieldInfo[]>();
        static readonly Dictionary<Type, bool> _autoCreate = new Dictionary<Type, bool>();
        static readonly Dictionary<Type, string> _defaultNames = new Dictionary<Type, string>();

        /// <summary>主资产上是否还有允许自动创建、但当前为空的子资产字段。</summary>
        public static bool HasMissingAutoCreate(ScriptableObject host)
        {
            if (host == null)
                return false;

            foreach (FieldInfo field in CollectFields(host.GetType()))
            {
                if (GetValue(host, field) != null)
                    continue;
                Type createType = GetCreateType(host, field);
                if (createType != null && ShouldAutoCreate(createType))
                    return true;
            }

            return false;
        }

        /// <summary>主资产已在磁盘上时，补齐所有允许自动创建且当前为空的子资产字段。</summary>
        public static bool EnsureAll(ScriptableObject host, bool recordUndo = false)
        {
            return EnsureMissing(host, recordUndo, true);
        }

        /// <summary>创建指定字段对应的子资产。字段已有引用时直接返回。</summary>
        public static SubAssetBase EnsureField(ScriptableObject host, string fieldName, bool recordUndo = false)
        {
            return EnsureField(host, fieldName, recordUndo, null);
        }

        /// <summary>创建指定字段对应的子资产。字段已有引用时直接返回。</summary>
        public static SubAssetBase EnsureField(ScriptableObject host, string fieldName, bool recordUndo, string undoName)
        {
            if (host == null || string.IsNullOrEmpty(fieldName))
                return null;

            FieldInfo field = FindField(host.GetType(), fieldName);
            if (field == null)
                return null;

            SubAssetBase existing = GetValue(host, field);
            if (existing != null)
                return existing;

            if (!TryGetAssetPath(host, out string path))
                return null;

            SubAssetBase created = CreateAndBind(host, field, recordUndo, undoName);
            if (created == null)
                return null;

            SaveAndImport(path);
            return created;
        }

        /// <summary>清掉 HideInHierarchy，让已经创建的子资产在 Project 窗口展开。</summary>
        public static void RevealInProject(SubAssetBase subAsset)
        {
            if (subAsset == null || (subAsset.hideFlags & HideFlags.HideInHierarchy) == 0)
                return;

            subAsset.hideFlags &= ~HideFlags.HideInHierarchy;
            EditorUtility.SetDirty(subAsset);
            string path = AssetDatabase.GetAssetPath(subAsset);
            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(path))
                AssetDatabase.ImportAsset(path);
        }

        /// <summary>清掉主资产上所有已创建子资产的 HideInHierarchy。</summary>
        public static void RevealAll(ScriptableObject host)
        {
            if (host == null)
                return;

            bool changed = false;
            string path = null;
            foreach (FieldInfo field in CollectFields(host.GetType()))
            {
                SubAssetBase subAsset = GetValue(host, field);
                if (subAsset == null || (subAsset.hideFlags & HideFlags.HideInHierarchy) == 0)
                    continue;

                subAsset.hideFlags &= ~HideFlags.HideInHierarchy;
                EditorUtility.SetDirty(subAsset);
                changed = true;
                path = AssetDatabase.GetAssetPath(subAsset);
            }

            if (!changed)
                return;

            AssetDatabase.SaveAssets();
            if (!string.IsNullOrEmpty(path))
                AssetDatabase.ImportAsset(path);
        }

        /// <summary>修改子资产在 Project 窗口中显示的名字。</summary>
        public static void Rename(SubAssetBase subAsset, string newName)
        {
            if (subAsset == null || string.IsNullOrEmpty(newName) || newName == subAsset.name)
                return;

            Undo.RecordObject(subAsset, RenameCommandName);
            ObjectNames.SetNameSmart(subAsset, newName);
            EditorUtility.SetDirty(subAsset);
            AssetDatabase.SaveAssets();
            string path = AssetDatabase.GetAssetPath(subAsset);
            if (!string.IsNullOrEmpty(path))
                AssetDatabase.ImportAsset(path);
        }

        /// <summary>对象是否是主资产下的受管子资产。</summary>
        public static bool IsManagedSubAsset(UnityEngine.Object obj)
        {
            if (!(obj is SubAssetBase) || !AssetDatabase.IsSubAsset(obj))
                return false;

            string path = AssetDatabase.GetAssetPath(obj);
            if (string.IsNullOrEmpty(path))
                return false;

            return AssetDatabase.LoadMainAssetAtPath(path) is ScriptableObject;
        }

        /// <summary>当前选中项是否全部是可删除的受管子资产。</summary>
        public static bool IsDeletableSelection(UnityEngine.Object[] objects)
        {
            if (objects == null || objects.Length == 0)
                return false;

            foreach (UnityEngine.Object obj in objects)
            {
                if (!IsManagedSubAsset(obj))
                    return false;
            }

            return true;
        }

        /// <summary>这次导入是删除子资产触发的，不要立刻再创建。</summary>
        internal static bool ShouldSkipEnsure(string path)
        {
            return _skipEnsure.Contains(path);
        }

        /// <summary>删除选中的子资产。确认后从主资产文件里移除。</summary>
        public static void Delete(UnityEngine.Object[] objects, bool confirm = true)
        {
            if (!IsDeletableSelection(objects))
                return;

            var names = new string[objects.Length];
            for (int i = 0; i < objects.Length; i++)
                names[i] = objects[i].name;

            if (confirm && !EditorUtility.DisplayDialog(DeleteCommandName + "？", string.Join("\n", names) + "\n\n此操作不能撤销。", "删除", "取消"))
                return;

            var paths = new HashSet<string>();
            foreach (UnityEngine.Object obj in objects)
            {
                var subAsset = (SubAssetBase)obj;
                string path = AssetDatabase.GetAssetPath(subAsset);
                var host = AssetDatabase.LoadMainAssetAtPath(path) as ScriptableObject;
                if (host != null)
                    ClearReferences(host, subAsset);

                AssetDatabase.RemoveObjectFromAsset(subAsset);
                UnityEngine.Object.DestroyImmediate(subAsset, true);
                if (!string.IsNullOrEmpty(path))
                    paths.Add(path);
            }

            foreach (string path in paths)
            {
                var host = AssetDatabase.LoadMainAssetAtPath(path) as ScriptableObject;
                if (host != null)
                    RebindEmptyFields(host, path);
            }

            _skipEnsure.UnionWith(paths);
            try
            {
                AssetDatabase.SaveAssets();
                foreach (string path in paths)
                    AssetDatabase.ImportAsset(path);
            }
            finally
            {
                _skipEnsure.Clear();
            }
        }

        /// <summary>在主资产检视面板上显示已有子资产，并为缺失字段提供创建按钮。</summary>
        public static void DrawInspector(ScriptableObject host, SerializedObject serializedObject)
        {
            DrawInspector(host, serializedObject, null);
        }

        /// <summary>在主资产检视面板上显示已有子资产，并为缺失字段提供创建按钮。</summary>
        public static void DrawInspector(ScriptableObject host, SerializedObject serializedObject, Func<string, string> createButtonName)
        {
            if (host == null)
                return;

            RevealAll(host);
            foreach (FieldInfo field in CollectFields(host.GetType()))
            {
                if (GetValue(host, field) != null)
                    continue;

                Type createType = GetCreateType(host, field);
                if (createType == null)
                    continue;

                if (!GUILayout.Button(CreateButtonName(field, createType, createButtonName)))
                    continue;

                EnsureField(host, field.Name, true, CreateButtonName(field, createType, createButtonName));
                if (serializedObject != null)
                    serializedObject.Update();
            }
        }

        static bool EnsureMissing(ScriptableObject host, bool recordUndo, bool autoOnly)
        {
            if (host == null)
                return false;
            if (!TryGetAssetPath(host, out string path))
                return false;

            bool created = false;
            foreach (FieldInfo field in CollectFields(host.GetType()))
            {
                if (GetValue(host, field) != null)
                    continue;

                Type createType = GetCreateType(host, field);
                if (createType == null)
                    continue;
                if (autoOnly && !ShouldAutoCreate(createType))
                    continue;

                if (CreateAndBind(host, field, recordUndo, null) != null)
                    created = true;
            }

            if (!created)
                return false;

            SaveAndImport(path);
            return true;
        }

        static SubAssetBase CreateAndBind(ScriptableObject host, FieldInfo field, bool recordUndo, string undoName)
        {
            Type createType = GetCreateType(host, field);
            if (createType == null)
                return null;

            var subAsset = ScriptableObject.CreateInstance(createType) as SubAssetBase;
            if (subAsset == null)
                return null;

            InitializeCreated(subAsset);
            AssetDatabase.AddObjectToAsset(subAsset, host);

            if (string.IsNullOrEmpty(undoName))
                undoName = CreateButtonName(field, createType, null);
            if (recordUndo)
            {
                Undo.RegisterCreatedObjectUndo(subAsset, undoName);
                Undo.RecordObject(host, undoName);
            }

            SetValue(host, field, subAsset);
            EditorUtility.SetDirty(subAsset);
            EditorUtility.SetDirty(host);
            return subAsset;
        }

        static void InitializeCreated(SubAssetBase subAsset)
        {
            string defaultName = subAsset.DefaultSubAssetName;
            if (string.IsNullOrEmpty(defaultName))
                defaultName = subAsset.GetType().Name;
            subAsset.name = defaultName;
            subAsset.OnCreated();
        }

        static void ClearReferences(ScriptableObject host, SubAssetBase subAsset)
        {
            bool changed = false;
            foreach (FieldInfo field in CollectFields(host.GetType()))
            {
                if (GetValue(host, field) != subAsset)
                    continue;

                SetValue(host, field, null);
                changed = true;
            }

            if (changed)
                EditorUtility.SetDirty(host);
        }

        static void RebindEmptyFields(ScriptableObject host, string path)
        {
            FieldInfo[] fields = CollectFields(host.GetType());
            var used = new HashSet<UnityEngine.Object>();
            foreach (FieldInfo field in fields)
            {
                SubAssetBase current = GetValue(host, field);
                if (current != null)
                    used.Add(current);
            }

            UnityEngine.Object[] assets = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (FieldInfo field in fields)
            {
                if (GetValue(host, field) != null)
                    continue;

                Type expected = GetCreateType(host, field);
                foreach (UnityEngine.Object asset in assets)
                {
                    if (asset == null || used.Contains(asset))
                        continue;
                    if (!(asset is SubAssetBase subAsset))
                        continue;
                    if (expected != null && !expected.IsInstanceOfType(subAsset) && !field.FieldType.IsInstanceOfType(subAsset))
                        continue;
                    if (expected == null && !field.FieldType.IsInstanceOfType(subAsset))
                        continue;

                    SetValue(host, field, subAsset);
                    used.Add(subAsset);
                    EditorUtility.SetDirty(host);
                    break;
                }
            }
        }

        static FieldInfo[] CollectFields(Type hostType)
        {
            if (hostType == null)
                return Array.Empty<FieldInfo>();

            FieldInfo[] cached;
            if (_fields.TryGetValue(hostType, out cached))
                return cached;

            var list = new List<FieldInfo>();
            for (Type type = hostType; type != null && type != typeof(ScriptableObject) && type != typeof(object); type = type.BaseType)
            {
                FieldInfo[] declared = type.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);
                for (int i = 0; i < declared.Length; i++)
                {
                    if (IsSubAssetField(declared[i]))
                        list.Add(declared[i]);
                }
            }

            cached = list.ToArray();
            _fields[hostType] = cached;
            return cached;
        }

        static FieldInfo FindField(Type hostType, string fieldName)
        {
            foreach (FieldInfo field in CollectFields(hostType))
            {
                if (field.Name == fieldName)
                    return field;
            }

            return null;
        }

        static bool IsSubAssetField(FieldInfo field)
        {
            if (field == null || field.IsStatic)
                return false;

            Type fieldType = field.FieldType;
            if (fieldType.IsArray || fieldType.IsAbstract)
                return false;
            if (!typeof(SubAssetBase).IsAssignableFrom(fieldType))
                return false;
            if (field.GetCustomAttribute<NonSerializedAttribute>() != null)
                return false;
            if (!field.IsPublic && field.GetCustomAttribute<SerializeField>() == null)
                return false;
            return true;
        }

        static Type GetCreateType(ScriptableObject host, FieldInfo field)
        {
            Type fieldType = field.FieldType;
            Type overrideType = null;
            if (host is ISubAssetHost subHost)
                overrideType = subHost.GetSubAssetCreateType(field.Name);

            Type createType = overrideType ?? fieldType;
            if (createType == null || createType.IsAbstract || !typeof(SubAssetBase).IsAssignableFrom(createType))
                return null;
            if (!fieldType.IsAssignableFrom(createType))
            {
                Debug.LogWarning(host.name + " 的字段 " + field.Name + " 创建类型无效，改用 " + fieldType.Name + "。");
                if (fieldType.IsAbstract || !typeof(SubAssetBase).IsAssignableFrom(fieldType))
                    return null;
                return fieldType;
            }

            return createType;
        }

        static SubAssetBase GetValue(ScriptableObject host, FieldInfo field)
        {
            if (host == null || field == null)
                return null;
            return field.GetValue(host) as SubAssetBase;
        }

        static void SetValue(ScriptableObject host, FieldInfo field, SubAssetBase value)
        {
            if (host == null || field == null)
                return;
            field.SetValue(host, value);
        }

        static bool ShouldAutoCreate(Type createType)
        {
            bool cached;
            if (_autoCreate.TryGetValue(createType, out cached))
                return cached;

            Probe(createType);
            return _autoCreate[createType];
        }

        static string GetDefaultName(Type createType)
        {
            string cached;
            if (_defaultNames.TryGetValue(createType, out cached))
                return cached;

            Probe(createType);
            return _defaultNames[createType];
        }

        static void Probe(Type createType)
        {
            var probe = ScriptableObject.CreateInstance(createType) as SubAssetBase;
            if (probe == null)
                throw new InvalidOperationException("无法创建子资产类型 " + createType.FullName);

            try
            {
                _autoCreate[createType] = probe.AutoCreateWithHost;
                string defaultName = probe.DefaultSubAssetName;
                _defaultNames[createType] = string.IsNullOrEmpty(defaultName) ? createType.Name : defaultName;
            }
            finally
            {
                UnityEngine.Object.DestroyImmediate(probe);
            }
        }

        static string CreateButtonName(FieldInfo field, Type createType, Func<string, string> createButtonName)
        {
            if (createButtonName != null)
            {
                string custom = createButtonName(field.Name);
                if (!string.IsNullOrEmpty(custom))
                    return custom;
            }

            return "创建" + GetDefaultName(createType);
        }

        static bool TryGetAssetPath(ScriptableObject host, out string path)
        {
            path = AssetDatabase.GetAssetPath(host);
            return !string.IsNullOrEmpty(path);
        }

        static void SaveAndImport(string path)
        {
            AssetDatabase.SaveAssets();
            AssetDatabase.ImportAsset(path);
        }
    }
}
