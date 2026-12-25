using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;

namespace Framework.Table
{
    /// <summary>
    /// 用表格已有的查改删来插入、删除、移动、复制行列。
    /// 不依赖某一种存储。键从 1 开始，缺键保持为空洞。
    /// 删除行列时丢掉该键上的格子，后面的键按删除数整体前移。
    /// </summary>
    public static class TableStructureOps
    {
        public static void InsertRow(TableAssetBase table, int rowKey) => Invoke(nameof(InsertRowOf), table, rowKey, 0, false);

        public static void InsertColumn(TableAssetBase table, int columnKey) => Invoke(nameof(InsertColumnOf), table, columnKey, 0, false);

        public static void DeleteRow(TableAssetBase table, int rowKey) => Invoke(nameof(DeleteRowOf), table, rowKey, 0, false);

        public static void DeleteColumn(TableAssetBase table, int columnKey) => Invoke(nameof(DeleteColumnOf), table, columnKey, 0, false);

        public static void MoveRow(TableAssetBase table, int fromKey, int toKey) => Invoke(nameof(MoveRowOf), table, fromKey, toKey, true);

        public static void MoveColumn(TableAssetBase table, int fromKey, int toKey) => Invoke(nameof(MoveColumnOf), table, fromKey, toKey, true);

        public static void DuplicateRow(TableAssetBase table, int rowKey) => Invoke(nameof(DuplicateRowOf), table, rowKey, 0, false);

        public static void DuplicateColumn(TableAssetBase table, int columnKey) => Invoke(nameof(DuplicateColumnOf), table, columnKey, 0, false);

        public static void CreateCell(TableAssetBase table, int rowKey, int columnKey) => Invoke(nameof(CreateCellOf), table, rowKey, columnKey, true);

        static void CreateCellOf<T>(TableAssetBase table, int rowKey, int columnKey)
        {
            TableAssetBase<T> typed = As<T>(table);
            if (typed == null || rowKey < 1 || columnKey < 1) return;
            typed.SetCellData(rowKey, columnKey, typed.CreateData());
        }

        static void InsertRowOf<T>(TableAssetBase table, int rowKey)
        {
            TableAssetBase<T> typed = As<T>(table);
            if (typed == null) return;
            if (rowKey < 1) rowKey = 1;

            List<CellSlot<T>> slots = Capture(typed);
            List<int> columns = CollectColumns(typed);
            ClearRows(typed);
            Write(typed, slots, rowKey, 0, true, false, true);
            if (columns.Count == 0)
                columns.Add(1);
            columns.Sort();
            for (int i = 0; i < columns.Count; i++)
                typed.SetCellData(rowKey, columns[i], typed.CreateData());
        }

        static void InsertColumnOf<T>(TableAssetBase table, int columnKey)
        {
            TableAssetBase<T> typed = As<T>(table);
            if (typed == null) return;
            if (columnKey < 1) columnKey = 1;

            List<CellSlot<T>> slots = Capture(typed);
            List<int> rows = CollectRows(typed);
            ClearRows(typed);
            Write(typed, slots, 0, columnKey, false, true, true);
            if (rows.Count == 0)
                rows.Add(1);
            rows.Sort();
            for (int i = 0; i < rows.Count; i++)
                typed.SetCellData(rows[i], columnKey, typed.CreateData());
        }

        static void DeleteRowOf<T>(TableAssetBase table, int rowKey)
        {
            TableAssetBase<T> typed = As<T>(table);
            if (typed == null || rowKey < 1) return;
            int max = typed.maxRow;
            if (max <= 0 || rowKey > max) return;

            List<CellSlot<T>> slots = Capture(typed);
            ClearRows(typed);
            WriteShiftBack(typed, slots, rowKey, 0, true, false);
        }

        static void DeleteColumnOf<T>(TableAssetBase table, int columnKey)
        {
            TableAssetBase<T> typed = As<T>(table);
            if (typed == null || columnKey < 1) return;
            int max = typed.maxColumn;
            if (max <= 0 || columnKey > max) return;

            List<CellSlot<T>> slots = Capture(typed);
            ClearRows(typed);
            WriteShiftBack(typed, slots, 0, columnKey, false, true);
        }

        static void DuplicateRowOf<T>(TableAssetBase table, int rowKey)
        {
            TableAssetBase<T> typed = As<T>(table);
            if (typed == null || rowKey < 1) return;

            List<CellSlot<T>> slots = Capture(typed);
            ClearRows(typed);
            Write(typed, slots, rowKey, 0, true, false, false);
            for (int i = 0; i < slots.Count; i++)
            {
                CellSlot<T> slot = slots[i];
                if (slot.Row != rowKey) continue;
                typed.SetCellData(rowKey + 1, slot.Column, CopyValue(typed, slot.Value));
            }
        }

        static void DuplicateColumnOf<T>(TableAssetBase table, int columnKey)
        {
            TableAssetBase<T> typed = As<T>(table);
            if (typed == null || columnKey < 1) return;

            List<CellSlot<T>> slots = Capture(typed);
            ClearRows(typed);
            Write(typed, slots, 0, columnKey, false, true, false);
            for (int i = 0; i < slots.Count; i++)
            {
                CellSlot<T> slot = slots[i];
                if (slot.Column != columnKey) continue;
                typed.SetCellData(slot.Row, columnKey + 1, CopyValue(typed, slot.Value));
            }
        }

        static void MoveRowOf<T>(TableAssetBase table, int fromKey, int toKey)
        {
            TableAssetBase<T> typed = As<T>(table);
            if (typed == null || fromKey == toKey || fromKey < 1 || toKey < 1) return;
            int max = typed.maxRow;
            if (max <= 0 || fromKey > max || toKey > max) return;

            List<CellSlot<T>> slots = Capture(typed);
            var lines = new List<List<CellSlot<T>>>(max);
            for (int i = 0; i < max; i++)
                lines.Add(new List<CellSlot<T>>());
            for (int i = 0; i < slots.Count; i++)
            {
                int index = slots[i].Row - 1;
                if (index >= 0 && index < max)
                    lines[index].Add(slots[i]);
            }

            List<CellSlot<T>> moved = lines[fromKey - 1];
            lines.RemoveAt(fromKey - 1);
            lines.Insert(toKey - 1, moved);
            ClearRows(typed);
            for (int r = 0; r < lines.Count; r++)
                WriteLine(typed, lines[r], r + 1, true);
        }

        static void MoveColumnOf<T>(TableAssetBase table, int fromKey, int toKey)
        {
            TableAssetBase<T> typed = As<T>(table);
            if (typed == null || fromKey == toKey || fromKey < 1 || toKey < 1) return;
            int max = typed.maxColumn;
            if (max <= 0 || fromKey > max || toKey > max) return;

            List<CellSlot<T>> slots = Capture(typed);
            List<int> rows = CollectRows(typed);
            int rowMax = typed.maxRow;
            if (rowMax > 0)
            {
                for (int key = 1; key <= rowMax; key++)
                {
                    if (!rows.Contains(key))
                        rows.Add(key);
                }
            }

            ClearRows(typed);
            for (int r = 0; r < rows.Count; r++)
            {
                int row = rows[r];
                var line = new List<CellSlot<T>>(max);
                for (int c = 0; c < max; c++)
                    line.Add(default);
                var filled = new bool[max];
                for (int i = 0; i < slots.Count; i++)
                {
                    CellSlot<T> slot = slots[i];
                    if (slot.Row != row || slot.Column < 1 || slot.Column > max) continue;
                    line[slot.Column - 1] = slot;
                    filled[slot.Column - 1] = true;
                }

                CellSlot<T> moved = line[fromKey - 1];
                bool movedFilled = filled[fromKey - 1];
                line.RemoveAt(fromKey - 1);
                var filledList = new List<bool>(filled);
                filledList.RemoveAt(fromKey - 1);
                line.Insert(toKey - 1, moved);
                filledList.Insert(toKey - 1, movedFilled);
                for (int c = 0; c < line.Count; c++)
                {
                    if (!filledList[c]) continue;
                    typed.SetCellData(row, c + 1, line[c].Value);
                }
            }
        }

        static void Write<T>(TableAssetBase<T> table, List<CellSlot<T>> slots, int rowKey, int columnKey, bool shiftRow, bool shiftColumn, bool includeKey)
        {
            slots.Sort((left, right) => CompareSlot(left, right));
            for (int i = 0; i < slots.Count; i++)
            {
                CellSlot<T> slot = slots[i];
                int row = slot.Row;
                int column = slot.Column;
                if (shiftRow && (includeKey ? row >= rowKey : row > rowKey))
                    row++;
                if (shiftColumn && (includeKey ? column >= columnKey : column > columnKey))
                    column++;
                table.SetCellData(row, column, slot.Value);
            }
        }

        static void WriteShiftBack<T>(TableAssetBase<T> table, List<CellSlot<T>> slots, int rowKey, int columnKey, bool shiftRow, bool shiftColumn)
        {
            slots.Sort((left, right) => CompareSlot(left, right));
            for (int i = 0; i < slots.Count; i++)
            {
                CellSlot<T> slot = slots[i];
                if (shiftRow && slot.Row == rowKey) continue;
                if (shiftColumn && slot.Column == columnKey) continue;
                int row = slot.Row;
                int column = slot.Column;
                if (shiftRow && row > rowKey)
                    row--;
                if (shiftColumn && column > columnKey)
                    column--;
                table.SetCellData(row, column, slot.Value);
            }
        }

        static void WriteLine<T>(TableAssetBase<T> table, List<CellSlot<T>> line, int row, bool rows)
        {
            line.Sort((left, right) => CompareSlot(left, right));
            for (int i = 0; i < line.Count; i++)
            {
                CellSlot<T> slot = line[i];
                if (rows)
                    table.SetCellData(row, slot.Column, slot.Value);
                else
                    table.SetCellData(slot.Row, row, slot.Value);
            }
        }

        static int CompareSlot<T>(CellSlot<T> left, CellSlot<T> right)
        {
            int row = left.Row.CompareTo(right.Row);
            if (row != 0) return row;
            return left.Column.CompareTo(right.Column);
        }

        static List<CellSlot<T>> Capture<T>(TableAssetBase<T> table)
        {
            var slots = new List<CellSlot<T>>();
            List<int> rows = CollectRows(table);
            var columns = new List<int>();
            for (int r = 0; r < rows.Count; r++)
            {
                columns.Clear();
                table.CollectColumnKeys(rows[r], columns);
                for (int c = 0; c < columns.Count; c++)
                {
                    T value = default;
                    bool hasValue = table.TryGetCellData(rows[r], columns[c], out value);
                    slots.Add(new CellSlot<T>
                    {
                        Row = rows[r],
                        Column = columns[c],
                        Value = hasValue ? value : default
                    });
                }
            }
            return slots;
        }

        static void ClearRows<T>(TableAssetBase<T> table)
        {
            List<int> rows = CollectRows(table);
            rows.Sort();
            for (int i = rows.Count - 1; i >= 0; i--)
                table.RemoveRow(rows[i]);
        }

        static List<int> CollectRows<T>(TableAssetBase<T> table)
        {
            var rows = new List<int>();
            table.CollectRowKeys(rows);
            return rows;
        }

        static List<int> CollectColumns<T>(TableAssetBase<T> table)
        {
            var columns = new List<int>();
            List<int> rows = CollectRows(table);
            var rowColumns = new List<int>();
            for (int r = 0; r < rows.Count; r++)
            {
                rowColumns.Clear();
                table.CollectColumnKeys(rows[r], rowColumns);
                for (int c = 0; c < rowColumns.Count; c++)
                {
                    if (!columns.Contains(rowColumns[c]))
                        columns.Add(rowColumns[c]);
                }
            }
            return columns;
        }

        static T CopyValue<T>(TableAssetBase<T> table, T value)
        {
            if (value == null || typeof(T).IsValueType || typeof(T) == typeof(string))
                return value;
            if (typeof(UnityEngine.Object).IsAssignableFrom(typeof(T)))
                return value;

            T copy = table.CreateData();
            if (copy == null)
                return value;
            try
            {
                JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(value), copy);
                return copy;
            }
            catch (Exception)
            {
                return value;
            }
        }

        static TableAssetBase<T> As<T>(TableAssetBase table)
        {
            return table as TableAssetBase<T>;
        }

        static void Invoke(string method, TableAssetBase table, int a, int b, bool two)
        {
            if (table == null || table.CellType == null)
                return;

            MethodInfo open = typeof(TableStructureOps).GetMethod(method, BindingFlags.Static | BindingFlags.NonPublic);
            if (open == null)
                return;

            object[] args = two ? new object[] { table, a, b } : new object[] { table, a };
            open.MakeGenericMethod(table.CellType).Invoke(null, args);
        }

        struct CellSlot<T>
        {
            public int Row;
            public int Column;
            public T Value;
        }
    }
}
