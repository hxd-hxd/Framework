using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Table
{
    /// <summary>表格资产</summary>
    [CreateAssetMenu(fileName = nameof(TableAsset), menuName = "Framework/表格资产", order = 0)]
    public partial class TableAsset : TableDictAssetBase<string>
    {
        [SerializeField]
        internal DictionarySerializable<int, TableRowDict<int, string>> _datas;

        public override DictionarySerializable<int, TableRowDict<int, string>> datas { get => _datas; set => _datas = value; }

    }
}
