using Framework;
using UnityEngine;

namespace Framework.Test
{
    /// <summary>测试用通用子资产，不依赖表格类型。</summary>
    public class TestGenericSubAsset : SubAssetBase
    {
        public override string DefaultSubAssetName => "通用设置";

        public string note;
    }

    /// <summary>不继承 TableAssetBase 的子资产宿主，用来验证通用层。</summary>
    [CreateAssetMenu(fileName = nameof(TestGenericSubAssetHost), menuName = "Framework/测试通用子资产宿主", order = 101)]
    public class TestGenericSubAssetHost : ScriptableObject
    {
        [SerializeField]
        TestGenericSubAsset _extraSettings;

        public TestGenericSubAsset extraSettings { get => _extraSettings; set => _extraSettings = value; }
    }
}
