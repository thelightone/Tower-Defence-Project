using NUnit.Framework;
using System.Collections;
using System.Collections.Generic;
using System.Security.Cryptography;
using UnityEngine;

public class TutorManager : MonoBehaviour
{
    public static TutorManager Instance;
    public List<GameObject> tutorScreens = new List<GameObject>();

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
        }
        else
        {
            Instance = this;
        }
    }

    public void ShowScreen(int id)
    {
        tutorScreens[id].SetActive(true);
        StartCoroutine(StopTime());
    }

    public void StartTime()
    {
        Time.timeScale = 1;
    }

    private IEnumerator StopTime()
    {
        yield return new WaitForSeconds(0.5f);
        Time.timeScale = 0;
    }
}
