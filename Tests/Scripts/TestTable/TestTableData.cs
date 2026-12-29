using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using Framework.Prob;

namespace Framework.Test
{
    [Serializable]
    public class TestTableData
    {
        [TextArea]
        public string _value;

        [Range(0, 11)]
        public int a;
        public int b;

        public int[] _intArray;

        public List<int> _ints;

        public DictionarySerializable<int, int> _intDict;

        public ProbDevice _probDevice;

        public ProbDevice<int> _probDevice_int;
    }
}
