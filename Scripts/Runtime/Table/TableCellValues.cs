using System;
using System.Reflection;
using UnityEngine;

namespace Framework.Table
{
    /// <summary>按类型创建格子空值。字符串用空串，没有无参构造的类型用默认值。</summary>
    public static class TableCellValues
    {
        public static T CreateEmpty<T>()
        {
            Type type = typeof(T);
            if (type == typeof(string))
                return (T)(object)string.Empty;
            if (type.IsValueType)
                return default;
            if (typeof(UnityEngine.Object).IsAssignableFrom(type) || type.IsAbstract || type.IsInterface)
                return default;

            ConstructorInfo ctor = type.GetConstructor(Type.EmptyTypes);
            if (ctor == null)
                return default;

            try
            {
                return (T)ctor.Invoke(null);
            }
            catch (Exception)
            {
                return default;
            }
        }
    }
}
