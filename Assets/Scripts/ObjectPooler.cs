using NUnit.Framework;
using System;
using System.Collections.Generic;
using UnityEngine;

public class ObjectPooler : MonoBehaviour
{
    [SerializeField] private GameObject _prefab;
    [SerializeField] private int _poolSize = 5;
    private List<GameObject> _pool;

    private void Start()
    {
       _pool = new List<GameObject>();
        for (int i = 0; i < _poolSize; i++)
        {
            CreateNewObject();
        }
    }

    private GameObject CreateNewObject()
    {
        GameObject obj = Instantiate(_prefab,transform);
        obj.SetActive(false);
        _pool.Add(obj);
        return obj;
    }

    public GameObject GetPooledObject()
    {
        foreach(GameObject obj in _pool)
        {
            if(!obj.activeSelf)
            {
                return obj;
            }
        }
        return CreateNewObject();
    }
}
