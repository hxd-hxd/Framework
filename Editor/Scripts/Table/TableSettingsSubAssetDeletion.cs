using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>在 Project 窗口用 Delete 键或右键菜单删除表格设置子资产。</summary>
    [InitializeOnLoad]
    static class TableSettingsSubAssetDeletion
    {
        static bool _deleteQueued;

        static TableSettingsSubAssetDeletion()
        {
            EditorApplication.projectWindowItemInstanceOnGUI += OnProjectWindowItem;
        }

        static void OnProjectWindowItem(int instanceID, Rect selectionRect)
        {
            UnityEngine.Event evt = UnityEngine.Event.current;
            if (evt.type != EventType.KeyDown || evt.keyCode != KeyCode.Delete)
                return;
            if (!TableSettingsAssetUtility.IsDeletableSelection(Selection.objects))
                return;

            evt.Use();
            if (_deleteQueued)
                return;

            _deleteQueued = true;
            Object[] objects = Selection.objects;
            EditorApplication.delayCall += () =>
            {
                _deleteQueued = false;
                TableSettingsAssetUtility.Delete(objects);
            };
        }

        [MenuItem("Assets/删除子资产", false, 20)]
        static void DeleteMenu()
        {
            TableSettingsAssetUtility.Delete(Selection.objects);
        }

        [MenuItem("Assets/删除子资产", true)]
        static bool ValidateDeleteMenu()
        {
            return TableSettingsAssetUtility.IsDeletableSelection(Selection.objects);
        }
    }
}
