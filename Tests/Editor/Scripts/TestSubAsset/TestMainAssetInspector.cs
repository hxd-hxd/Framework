using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using Framework.Editor;
using Framework.Test;

namespace FrameworkTestEditor
{
    [CustomEditor(typeof(TestMainAsset), true)]
    public class TestMainAssetInspector : SubAssetHostEditor
    {
        
    }
}
