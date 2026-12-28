using System;
using System.Collections.Generic;
using Framework.Table;
using UnityEditor;
using UnityEditor.Callbacks;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>默认表格的独立编辑窗口。打开带格子类型、且未被专用窗口认领的表格资产。每张资产各用一扇窗口。</summary>
    public class TableAssetEditorWindow : TableAssetEditorWindowBase
    {
        const string MenuPath = "Tools/Framework/表格";

        static Type[] s_dedicatedAssetTypes;

        TableAssetEditorView _view;

        TableAssetBase TableAsset => WindowAsset as TableAssetBase;

        protected override Type AssetFieldType => typeof(TableAssetBase);

        protected override string EmptyHelpText => "在 Project 中双击表格资产打开本窗口。";

        public static bool IsEditing(UnityEngine.Object asset)
        {
            return IsEditingInWindow<TableAssetEditorWindowBase>(asset);
        }

        public static void FocusOpen(TableAssetBase asset)
        {
            TableAssetEditorWindowBase existing = FindBoundWindow<TableAssetEditorWindowBase>(asset);
            if (existing != null)
            {
                existing.Focus();
                return;
            }

            Open(asset);
        }

        public static void Open(TableAssetBase asset)
        {
            if (!CanOpenDefault(asset))
                asset = null;
            OpenWindow<TableAssetEditorWindow>(asset);
        }

        [MenuItem(MenuPath, false, 100)]
        static void OpenFromMenu()
        {
            Open(Selection.activeObject as TableAssetBase);
        }

        [OnOpenAsset]
        static bool OnOpenAsset(int instanceID, int line)
        {
            TableAssetBase asset = EditorUtility.InstanceIDToObject(instanceID) as TableAssetBase;
            if (!CanOpenDefault(asset))
                return false;
            Open(asset);
            return true;
        }

        protected override bool CanBindAsset(UnityEngine.Object asset)
        {
            return CanOpenDefault(asset as TableAssetBase);
        }

        static bool CanOpenDefault(TableAssetBase asset)
        {
            return asset != null && asset.CellType != null && !HasDedicatedEditorWindow(asset.GetType());
        }

        static bool HasDedicatedEditorWindow(Type assetType)
        {
            Type[] dedicatedTypes = DedicatedAssetTypes;
            for (int i = 0; i < dedicatedTypes.Length; i++)
            {
                if (dedicatedTypes[i].IsAssignableFrom(assetType))
                    return true;
            }

            return false;
        }

        static Type[] DedicatedAssetTypes
        {
            get
            {
                if (s_dedicatedAssetTypes != null)
                    return s_dedicatedAssetTypes;

                TypeCache.TypeCollection windowTypes = TypeCache.GetTypesWithAttribute<DedicatedTableEditorWindowAttribute>();
                List<Type> claimed = TypePool.root.GetList<Type>();
                try
                {
                    for (int i = 0; i < windowTypes.Count; i++)
                    {
                        Type windowType = windowTypes[i];
                        if (windowType == null || windowType.IsAbstract)
                            continue;
                        if (!typeof(TableAssetEditorWindowBase).IsAssignableFrom(windowType))
                            continue;

                        object[] attributes = windowType.GetCustomAttributes(typeof(DedicatedTableEditorWindowAttribute), false);
                        for (int j = 0; j < attributes.Length; j++)
                        {
                            DedicatedTableEditorWindowAttribute attribute = attributes[j] as DedicatedTableEditorWindowAttribute;
                            Type claimedType = attribute != null ? attribute.AssetType : null;
                            if (claimedType != null && typeof(TableAssetBase).IsAssignableFrom(claimedType))
                                claimed.Add(claimedType);
                        }
                    }

                    s_dedicatedAssetTypes = claimed.ToArray();
                    return s_dedicatedAssetTypes;
                }
                finally
                {
                    TypePool.root.Return(claimed);
                }
            }
        }

        protected override void OnAssetBound()
        {
            if (_view == null)
                _view = new TableAssetEditorView();
            _view.ClearSelection();
            _view.NotifyContentChanged();
        }

        protected override void OnUndoRedoAsset()
        {
            if (_view != null)
                _view.NotifyContentChanged();
        }

        protected override void DrawAssetContent()
        {
            if (_view == null)
                _view = new TableAssetEditorView();

            TableAssetBase table = TableAsset;
            SerializedObject serializedObject = WindowSerializedObject;
            if (table == null || serializedObject == null)
                return;

            TableSubAssetUtility.DrawInspector(table, serializedObject);
            EditorGUILayout.BeginVertical(GUILayout.ExpandWidth(true), GUILayout.ExpandHeight(true));
            _view.Draw(table, serializedObject, position.width, true, Repaint);
            if (ApplyWindowProperties())
                _view.NotifyContentChanged();
            EditorGUILayout.EndVertical();
        }
    }
}
