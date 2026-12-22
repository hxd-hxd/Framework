using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Test
{
    [CreateAssetMenu(menuName = "Framework/Test/测试子资产", fileName = "测试子资产")]
    public class TestMainAsset : ScriptableObject
    {
        public TestSubAsset _subAsset;

        public TestNotAutoCreateSubAsset _notAutoCreateSubAsset;
    }
}
