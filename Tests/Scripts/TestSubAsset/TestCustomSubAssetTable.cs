using System;
using Framework.Table;
using UnityEngine;

namespace Framework.Test
{
    /// <summary>测试用设置子类，用来替换内置表格设置资产。</summary>
    public class TestCustomTableSettings : TableSettingsAsset
    {
        public bool highlightEmptyCells;
    }

    /// <summary>测试用扩展设置子资产。</summary>
    public class TestCustomTableExtraSettings : TableSubAssetBase
    {
        public override string DefaultSubAssetName => "扩展设置";

        public string note;
    }

    /// <summary>带额外子资产、并替换设置类型的测试表格。</summary>
    [CreateAssetMenu(fileName = nameof(TestCustomSubAssetTable), menuName = "Framework/测试自定义子资产表格", order = 100)]
    public class TestCustomSubAssetTable : TableDictAssetBase<string>
    {
        [SerializeField]
        internal DictionarySerializable<int, TableRowDict<int, string>> _datas;

        [SerializeField]
        TestCustomTableExtraSettings _extraSettings;

        public override DictionarySerializable<int, TableRowDict<int, string>> datas { get => _datas; set => _datas = value; }

        public override Type SettingsAssetType => typeof(TestCustomTableSettings);

        public TestCustomTableExtraSettings extraSettings { get => _extraSettings; set => _extraSettings = value; }
    }
}
