using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Table
{
    /// <summary>泛型表格资产</summary>
    public partial class TableAsset<T> : TableDictAssetBase<T>
    {
        [SerializeField]
        internal DictionarySerializable<int, TableRowDict<int, T>> _datas;

        public override DictionarySerializable<int, TableRowDict<int, T>> datas { get => _datas; set => _datas = value; }

    }
}
