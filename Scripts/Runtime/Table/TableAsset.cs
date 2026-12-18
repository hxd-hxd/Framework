using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Table
{
    /// <summary>表格资产</summary>
    public abstract partial class TableAsset : TableDictAssetBase<string>
    {
        [SerializeField]
        internal DictionarySerializable<int, DictionarySerializable<int, string>> _datas;

        public override DictionarySerializable<int, DictionarySerializable<int, string>> datas { get => _datas; set => _datas = value; }

    }
}
