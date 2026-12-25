using System.Collections;
using System.Collections.Generic;
using Framework.Table;
using UnityEngine;

namespace Framework.Test
{
    [CreateAssetMenu(menuName = "Framework/Test/测试稠密表格资产", fileName = "测试稠密表格资产", order = 101)]
    public class TestTableListAsset : TableListAssetBase<TestTableData>
    {
        [SerializeField]
        List<TableRowList<TestTableData>> _datas;

        public override List<TableRowList<TestTableData>> datas { get => _datas; set => _datas = value; }
    }
}
