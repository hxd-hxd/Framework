using System;

namespace Framework
{
    /// <summary>列表行</summary>
    [Serializable]
    public class TableRow<T>
    {
        public T value = Activator.CreateInstance<T>();
    }
}
