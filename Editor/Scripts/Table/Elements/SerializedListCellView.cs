using UnityEditor;
using UnityEngine;

namespace Framework.Editor
{
    /// <summary>
    /// 列表表格的单元格外壳。正文仍由子类画。
    /// 虚格可以拖入类型匹配的资产来创建，右键可以粘贴整格；多选时粘贴写到全部选中格。点中字段时的属性菜单由子类先加。
    /// </summary>
    public abstract class SerializedListCellView : TableCellView
    {
        static readonly GUIContent DropHoleContent = new GUIContent("+", "再次点击已选中的虚格，按默认项创建。也可以把类型匹配的资产拖到这里");

        protected SerializedListCellView(ISerializedTableViewModel model, SerializedTableClipboard clipboard)
        {
            Model = model;
            Clipboard = clipboard;
        }

        protected ISerializedTableViewModel Model { get; private set; }

        protected SerializedTableClipboard Clipboard { get; private set; }

        public override bool PopulateMenu(GenericMenu menu, TableContext context)
        {
            if (Clipboard == null || menu == null || context == null)
                return false;

            if (menu.GetItemCount() > 0)
                menu.AddSeparator("");
            Clipboard.AddCellMenuItems(menu, context.Row, context.Column, context.Exists, context.Session);
            return true;
        }

        public override void OnGUIEmpty(TableContext context)
        {
            bool showPlus = context == null || context.FieldIndex <= 0;
            DrawHole(context, showPlus ? DropHoleContent : null);
            HandleHoleDrag(context);
        }

        void HandleHoleDrag(TableContext context)
        {
            if (Model == null || context == null || !Model.CanCreateCell)
                return;

            Rect rect = context.Rect;
            UnityEngine.Event current = UnityEngine.Event.current;
            if (current == null || !rect.Contains(current.mousePosition))
                return;
            if (current.type != UnityEngine.EventType.DragUpdated && current.type != UnityEngine.EventType.DragPerform)
                return;

            UnityEngine.Object dragged = FindPersistentDrag();
            if (dragged == null)
                return;

            string fieldName = Model.FieldNameForObject(dragged);
            if (fieldName == null)
                return;

            DragAndDrop.visualMode = DragAndDropVisualMode.Copy;
            if (current.type == UnityEngine.EventType.DragPerform)
            {
                DragAndDrop.AcceptDrag();
                UnityEngine.Object assign = dragged;
                string assignField = fieldName;
                int row = context.Row;
                int column = context.Column;
                TableEditSession session = context.Session;
                TableSelection selection = context.Selection;
                ISerializedTableViewModel model = Model;
                if (session != null)
                {
                    session.Commit("放置到格子", () =>
                    {
                        model.CreateCell(row, column);
                        SerializedProperty cell = model.GetCell(row, column);
                        SerializedProperty property = cell != null ? cell.FindChild(assignField) : null;
                        if (property != null && property.propertyType == SerializedPropertyType.ObjectReference)
                            property.objectReferenceValue = assign;
                        if (selection != null)
                            selection.SetOnlyCell(row, column);
                    });
                }
            }

            current.Use();
        }

        static UnityEngine.Object FindPersistentDrag()
        {
            UnityEngine.Object[] refs = DragAndDrop.objectReferences;
            for (int i = 0; i < refs.Length; i++)
            {
                UnityEngine.Object candidate = refs[i];
                if (candidate != null && EditorUtility.IsPersistent(candidate))
                    return candidate;
            }

            return null;
        }
    }
}
