using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Test
{
    [CreateAssetMenu(menuName = "Framework/Test/测试替换子资产", fileName = "测试替换子资产")]
    public class TestReplaceMainAsset : TestMainAsset, ISubAssetHost
    {
        public Type GetSubAssetCreateType(string fieldName)
        {
            if (fieldName == "_subAsset") return typeof(TestReplaceSubAsset);
            return null;
        }
    }
}
