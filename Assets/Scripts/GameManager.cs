using NUnit.Framework;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GameManager : MonoBehaviour
{
    public static GameManager Instance {  get; private set; }

    public static event Action<int> OnLivesChanged;
    public static event Action<int> OnResourcesChanged;

    public int lives = 20;
    private int _resources = 175;
    public int curLevel;
    public int resources => _resources;

    public GameObject _hero;
    public GameObject _heroPortrait;


    [SerializeField] private List<GameObject> _levels = new List<GameObject>();

    private void Awake()
    {
        if(Instance != null && Instance!=this)
        {
            Destroy(gameObject);
        }
        else
        {
            Instance = this;
        }

        foreach (GameObject level in _levels)
        {
            level.SetActive(false);
        }

        curLevel = PlayerPrefs.GetInt("CurLevel", 0);

        if(curLevel <=1)
        {
            _heroPortrait.SetActive(false);
            _hero.SetActive(false);
        }

        _levels[curLevel].SetActive(true);

       
    }

    private void Start()
    {
        OnLivesChanged?.Invoke(lives);
        OnResourcesChanged?.Invoke(_resources);
    }

    private void OnEnable()
    {
        Enemy.OnEnemyReachedEnd += HandleEnemyReachedEnd;
        Enemy.OnEnemyDestroyed += HandleEnemyDestroyed;
        SceneManager.sceneLoaded += OnSceneLoaded;
    }
    private void OnDisable()
    {
        Enemy.OnEnemyReachedEnd -= HandleEnemyReachedEnd;
        Enemy.OnEnemyDestroyed -= HandleEnemyDestroyed;
        SceneManager.sceneLoaded -= OnSceneLoaded;
    }

    private void HandleEnemyReachedEnd(EnemyData data)
    {
        lives = Mathf.Max(0, lives - data.waveDamage);
        OnLivesChanged?.Invoke(lives);
    }

    private void HandleEnemyDestroyed( Enemy enemy )
    {
        AddResources(Mathf.RoundToInt(enemy.Data.resourceReward));
    }

    private void AddResources(int amount)
    {
        _resources += amount;   
        OnResourcesChanged?.Invoke(_resources);
    }

    public void SetTimeScale(float scale)
    {
        Time.timeScale = scale;
    }

    public void SpendResources(int amount)
    {
        if (_resources>=amount)
        {
            _resources -= amount;
            OnResourcesChanged?.Invoke(_resources);
        }
    }

    public void ResetGameState()
    {
        _resources = LevelManager.Instance.currentLevel.startingResources;
        OnResourcesChanged?.Invoke(_resources);

        Time.timeScale = 1;
    }

    private void OnSceneLoaded(Scene scene, LoadSceneMode mode)
    {
        ResetGameState();
    }
}
