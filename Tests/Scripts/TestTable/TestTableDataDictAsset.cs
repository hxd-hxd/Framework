using System.Collections;
using System.Collections.Generic;
using Framework.Table;
using UnityEngine;

namespace Framework.Test
{
    [CreateAssetMenu(menuName = "Framework/Test/测试字典数据表格资产", fileName = "测试字典数据表格资产", order = 102)]
    public class TestTableDataDictAsset : TableAsset<DictionarySerializable<string, TestTableData>>
    {
        
    }
}
