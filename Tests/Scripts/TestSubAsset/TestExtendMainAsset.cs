using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Test
{
    [CreateAssetMenu(menuName = "Framework/Test/测试扩展子资产", fileName = "测试扩展子资产")]
    public class TestExtendMainAsset : TestMainAsset
    {
        public TestExtendSubAsset _extendSubAsset;
    }
}
