using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Test
{
    public class TestListSerializable : MonoBehaviour
    {
        public List<Test> list;

        void Start()
        {
        
        }

        [Serializable]
        public class Test
        {
            public int num;
        }
    }
}
