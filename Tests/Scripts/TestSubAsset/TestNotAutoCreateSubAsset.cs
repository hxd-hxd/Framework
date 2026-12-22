using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Test
{
    public class TestNotAutoCreateSubAsset : SubAssetBase
    {
        public string str = "6";

        public override bool AutoCreateWithHost => false;
    }
}
