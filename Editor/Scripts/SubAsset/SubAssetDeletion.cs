using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>在 Project 窗口用 Delete 键或右键菜单删除受管子资产。</summary>
    [InitializeOnLoad]
    static class SubAssetDeletion
    {
        static bool _deleteQueued;

        static SubAssetDeletion()
        {
            EditorApplication.projectWindowItemInstanceOnGUI += OnProjectWindowItem;
        }

        static void OnProjectWindowItem(int instanceID, Rect selectionRect)
        {
            UnityEngine.Event evt = UnityEngine.Event.current;
            if (evt.type != EventType.KeyDown || evt.keyCode != KeyCode.Delete)
                return;
            if (!SubAssetUtility.IsDeletableSelection(Selection.objects))
                return;

            evt.Use();
            if (_deleteQueued)
                return;

            _deleteQueued = true;
            Object[] objects = Selection.objects;
            EditorApplication.delayCall += () =>
            {
                _deleteQueued = false;
                SubAssetUtility.Delete(objects);
            };
        }

        [MenuItem("Assets/删除子资产", false, 20)]
        static void DeleteMenu()
        {
            SubAssetUtility.Delete(Selection.objects);
        }

        [MenuItem("Assets/删除子资产", true)]
        static bool ValidateDeleteMenu()
        {
            return SubAssetUtility.IsDeletableSelection(Selection.objects);
        }
    }
}
