using System;
using System.Collections;
using System.Collections.Generic;
using Framework.Extend;

namespace Framework.Table
{
    /// <summary>列表行</summary>
    [Serializable]
    public class TableRowList<T> : TableRow<List<T>>, IEnumerable<T>, IEnumerable
    {
        public T this[int index]
        {
            get => value[index];
            set => this.value[index] = value;
        }

        public int Count => value.Count;

        /// <summary>尝试获取对应索引的元素</summary>
        public bool TryIndex(int index, out T e)
        {
            return value.TryIndex(index, out e);
        }

        public void RemoveAt(int index)
        {
            value.RemoveAt(index);
        }

        public void Remove(T item)
        {
            value.Remove(item);
        }

        public void Add(T item)
        {
            value.Add(item);
        }

        public void Clear()
        {
            value.Clear();
        }

        IEnumerator<T> IEnumerable<T>.GetEnumerator()
        {
            return value.GetEnumerator();
        }

        IEnumerator IEnumerable.GetEnumerator()
        {
            return value.GetEnumerator();
        }
    }
}
