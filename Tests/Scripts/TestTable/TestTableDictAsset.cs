using System.Collections;
using System.Collections.Generic;
using Framework.Table;
using UnityEngine;

namespace Framework.Test
{
    [CreateAssetMenu(menuName = "Framework/Test/测试稀疏表格资产", fileName = "测试稀疏表格资产", order = 101)]
    public class TestTableDictAsset : TableDictAssetBase<TestTableData>
    {
        [SerializeField]
        DictionarySerializable<int, TableRowDict<int, TestTableData>> _datas;

        public override DictionarySerializable<int, TableRowDict<int, TestTableData>> datas { get => _datas; set => _datas = value; }

    }
}
