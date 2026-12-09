using System.Collections;
using System.Collections.Generic;
using UnityEngine;

namespace Framework.Test
{
    [ExecuteInEditMode]
    public class TestLocalizationAnim : MonoBehaviour
    {
        int _animType = -1;
        float _scaleT = 1;

        void Start()
        {
        
        }

        void Update()
        {
            if (_animType == 0)
            {
                _scaleT += Time.deltaTime;
                transform.localScale = Vector3.Lerp(Vector3.one, Vector3.one * 1.5f, Mathf.PingPong(_scaleT, 1));
            }
            else if (_animType == 1)
            {
                transform.Rotate(new Vector3(0, 0, 1), 10 * Time.deltaTime);
            }
        }

        public void PlayScale()
        {
            _animType = 0;
        }

        public void PlayRotate()
        {
            _animType = 1;
        }
    }
}
