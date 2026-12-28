using System;
using System.Collections;
using System.Collections.Generic;

namespace Framework.Table
{
    /// <summary>字典行</summary>
    [Serializable]
    public class TableRowDict<TKey, TValue> : TableRow<DictionarySerializable<TKey, TValue>>, IEnumerable<KeyValuePair<TKey, TValue>>, IEnumerable
    {
        public TValue this[TKey key]
        {
            get => value[key];
            set => this.value[key] = value;
        }

        public int Count => value.Count;

        public bool TryGetValue(TKey key, out TValue value) 
            => this.value.TryGetValue(key, out value);

        public bool ContainsKey(TKey key) 
            => value.ContainsKey(key);

        public bool Remove(TKey key) 
            => value.Remove(key);

        public void Add(TKey key, TValue value) 
            => this.value.Add(key, value);

        public void Clear() 
            => value.Clear();

        //public Dictionary<TKey, TValue>.Enumerator GetEnumerator() => value.GetEnumerator();

        IEnumerator<KeyValuePair<TKey, TValue>> IEnumerable<KeyValuePair<TKey, TValue>>.GetEnumerator() 
            => value.GetEnumerator();

        IEnumerator IEnumerable.GetEnumerator()
            => value.GetEnumerator();
    }
}
