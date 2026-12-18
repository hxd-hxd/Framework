using System;
using System.Collections;
using System.Collections.Generic;

namespace Framework.Prob
{
    partial class BaseContainer<TValue, TProbBranch, TProbItem>
    {
        [Obsolete("使用 GetRandomDirectlyItem() 替代")]
        public TProbItem GetRandmoDirectlyItem() => GetRandomDirectlyItem();

        [Obsolete("使用 GetRandomDirectlyBranch() 替代")]
        public TProbBranch GetRandmoDirectlyBranch() => GetRandomDirectlyBranch();

        [Obsolete("使用 GetRandomDirectlyBranchItem() 替代")]
        public TProbItem GetRandmoDirectlyBranchItem() => GetRandomDirectlyBranchItem();

        [Obsolete("使用 GetRandomBranch() 替代")]
        public TProbBranch GetRandmoBranch() => GetRandomBranch();

    }
}
