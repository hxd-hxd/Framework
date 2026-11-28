using System;
using System.Collections;
using System.Collections.Generic;

namespace Framework.Core
{
    /// <summary>处理枚举相关的实用程序</summary>
    public class EnumUtility
    {
        private static Dictionary<Type, Array> _enumVaues = new Dictionary<Type, Array>();

        /// <summary>从缓存获取对应枚举的所有值，如果没有就从 <see cref="Enum.GetValues(Type)"/> 获取并缓存
        /// <para>推荐使用 <see cref="GetValues{T}()"/>，以避免装箱操作</para>
        /// </summary>
        public static Array GetValues(Type enumType)
        {
            if (!_enumVaues.TryGetValue(enumType, out var array))
            {
                array = GetValuesNew(enumType);
            }
            return array;
        }

        /// <summary>从 <see cref="Enum.GetValues(Type)"/> 获取并缓存
        /// <para>推荐使用 <see cref="GetValuesNew{T}()"/>，以避免装箱操作</para>
        /// </summary>
        public static Array GetValuesNew(Type enumType)
        {
            var array = Enum.GetValues(enumType);
            _enumVaues[enumType] = array;
            return array;
        }

        /// <summary>从缓存获取对应枚举的所有值，如果没有就从 <see cref="Enum.GetValues(Type)"/> 获取并缓存</summary>
        public static List<T> GetValues<T>() where T : Enum
        {
            return EnumValus<T>.Instance.GetValues();
        }

        /// <summary>从 <see cref="Enum.GetValues(Type)"/> 获取并缓存</summary>
        public static List<T> GetValuesNew<T>() where T : Enum
        {
            return EnumValus<T>.Instance.GetValuesNew();
        }

        private class EnumValus<T> : Singleton<EnumValus<T>> where T : Enum
        {
            private List<T> _values;

            public Type valueType => typeof(T);

            public List<T> GetValues()
            {
                _values ??= new List<T>();
                if (_values.Count <= 0)
                {
                    InternalGetValues();
                }
                return _values;
            }

            public List<T> GetValuesNew()
            {
                _values ??= new List<T>();
                _values.Clear();
                InternalGetValues();
                return _values;
            }

            private void InternalGetValues()
            {
                var array = Enum.GetValues(valueType);
                foreach (var item in array)
                {
                    if (item is T eValue)
                    {
                        _values.Add(eValue);
                    }
                }
            }
        }
    }
}
