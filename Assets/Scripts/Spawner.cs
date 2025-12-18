using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.UI;

public class Spawner : MonoBehaviour
{
    public static event Action<int> OnWaveChanged;
    public static event Action OnWin;

    [SerializeField] private WaveData[] waves;

    private int _currentWaveIndex = 0;
    private WaveData CurrentWave => waves[_currentWaveIndex];
    
    private int _currentSubWaveIndex = 0;
    private SubWaveData CurrentSubWave
    {
        get
        {
            if (CurrentWave.subWaves == null || _currentSubWaveIndex >= CurrentWave.subWaves.Count)
                return null;
            return CurrentWave.subWaves[_currentSubWaveIndex];
        }
    }
    
    // Переменные для дополнительной волны (второй путь)
    private int _currentAdditionalSubWaveIndex = 0;
    private SubWaveData CurrentAdditionalSubWave
    {
        get
        {
            if (CurrentWave.additionalSubWaves == null || _currentAdditionalSubWaveIndex >= CurrentWave.additionalSubWaves.Count)
                return null;
            return CurrentWave.additionalSubWaves[_currentAdditionalSubWaveIndex];
        }
    }

    private float _spawnTimer;
    private int _spawnCounter;
    private int _enemiesRemoved;
    private int _totalEnemiesInWave;

    private int _waveCounter;
    
    private float _dummyTimer;
    private bool _isProcessingDummy;
    
    // Таймеры и счетчики для дополнительной волны
    private float _additionalSpawnTimer;
    private int _additionalSpawnCounter;
    private float _additionalDummyTimer;
    private bool _isProcessingAdditionalDummy;

    private int _level;

    [SerializeField] private ObjectPooler _batPool;
    [SerializeField] private ObjectPooler _orcPool;
    [SerializeField] private ObjectPooler _mushroomPool;
    [SerializeField] private ObjectPooler _plantPool;
    [SerializeField] private ObjectPooler _beePool;
    [SerializeField] private ObjectPooler _nagaPool;
    [SerializeField] private ObjectPooler _crabPool;
    [SerializeField] private ObjectPooler _goblinPool;
    [SerializeField] private ObjectPooler _shamanPool;
    [SerializeField] private ObjectPooler _ogrPool;
    [SerializeField] private ObjectPooler _ratPool;
    [SerializeField] private ObjectPooler _darkKnightPool;

    private Dictionary<EnemyType, ObjectPooler> _poolDictionary;

    private Path _currentPath;
    private Path _additionalPath;
    private bool _hasTwoPaths = false;

    [SerializeField] private GameObject _waveIndicator;
    [SerializeField] private Image _waveIndicatorImage;
    private Button _waveIndicatorButton;
    
    private const float INDICATOR_DURATION = 20f;
    
    private float _indicatorTimer;
    private bool _isIndicatorActive;
    private bool _isWaitingForNextWave;
    private bool _isBetweenWaves;
    private bool _isGameStarted;
    private bool _hasWon = false;


    private void Awake()
    {
        _poolDictionary = new Dictionary<EnemyType, ObjectPooler>()
        {
            {EnemyType.Bat, _batPool },
            {EnemyType.Orc, _orcPool },
            {EnemyType.Mushroom, _mushroomPool },
            {EnemyType.Plant, _plantPool },
            {EnemyType.Bee, _beePool },
            {EnemyType.Naga, _nagaPool },
            {EnemyType.Crab, _crabPool },
            {EnemyType.Goblin, _goblinPool },
            {EnemyType.Shaman, _shamanPool },
            {EnemyType.Ogr, _ogrPool },
            {EnemyType.Rat, _ratPool },
            {EnemyType.DarkKnight, _darkKnightPool },
        };

        // Находим все Path объекты в сцене
        Path[] allPaths = FindObjectsByType<Path>(FindObjectsSortMode.None);
        if (allPaths != null && allPaths.Length > 0)
        {
            _currentPath = allPaths[0];
            if (allPaths.Length >= 2)
            {
                _additionalPath = allPaths[1];
                _hasTwoPaths = true;
            }
        }
        else
        {
            _currentPath = GameObject.FindAnyObjectByType<Path>();
        }

        _level = PlayerPrefs.GetInt("CurLevel", 0);
    }

    private void OnEnable()
    {
        Enemy.OnEnemyReachedEnd += HandleEnemyReachedEnd;
        Enemy.OnEnemyDestroyed += HandleEnemyDestroyed;
    }

    private void OnDisable()
    {
        Enemy.OnEnemyReachedEnd -= HandleEnemyReachedEnd;
        Enemy.OnEnemyDestroyed -= HandleEnemyDestroyed;
        
        // Отписываемся от события кнопки
        if (_waveIndicatorButton != null)
        {
            _waveIndicatorButton.onClick.RemoveAllListeners();
        }
    }

    private void Start()
    {
        if (waves != null && waves.Length > 0)
        {
            _totalEnemiesInWave = CurrentWave.GetTotalEnemiesCount();
        }
        OnWaveChanged?.Invoke(_waveCounter);
        
        if (_waveIndicator != null)
        {
            // Автоматически получаем Image компонент, если не назначен
            if (_waveIndicatorImage == null)
            {
                _waveIndicatorImage = _waveIndicator.GetComponent<Image>();
            }
            
            // Получаем Button компонент
            if (_waveIndicatorButton == null)
            {
                _waveIndicatorButton = _waveIndicator.GetComponent<Button>();
            }
            
            // Показываем индикатор заполненным при старте
            _waveIndicator.SetActive(true);
            
            if (_waveIndicatorImage != null)
            {
                _waveIndicatorImage.fillAmount = 1f;
                _waveIndicatorImage.type = Image.Type.Filled;
            }
            
            // Подписываемся на событие нажатия кнопки
            if (_waveIndicatorButton != null)
            {
                _waveIndicatorButton.onClick.RemoveAllListeners();
                _waveIndicatorButton.onClick.AddListener(OnIndicatorButtonClicked);
            }
        }
        
        _isIndicatorActive = true;
        _isGameStarted = false;
        _isBetweenWaves = true; // Блокируем спавн до нажатия на индикатор

        if (_level ==0)
        {
            TutorManager.Instance.ShowScreen(0);
        }
        else if (_level == 1)
        {
            TutorManager.Instance.ShowScreen(8);
        }
        else if (_level == 2)
        {
            TutorManager.Instance.ShowScreen(11);
        }
    }

    private void Update()
    {
        // Обрабатываем индикатор только после начала игры
        if (_isGameStarted)
        {
            HandleIndicator();
        }
        
        if (!_isBetweenWaves)
        {
            ProcessCurrentSubWave();
            
            // Обрабатываем дополнительную волну для второго пути параллельно
            if (_hasTwoPaths && CurrentWave.additionalSubWaves != null && CurrentWave.additionalSubWaves.Count > 0)
            {
                ProcessAdditionalSubWave();
            }
        }
        else
        {
            // Если индикатор истек, начинаем следующую волну
            if (_isWaitingForNextWave && !_isIndicatorActive)
            {
                // Проверяем условие победы перед переходом к следующей волне
                CheckWinCondition();
                
                if (_hasWon)
                {
                    return;
                }

                StartNextWave();
            }
        }
    }
    
    private void HandleIndicator()
    {
        if (_isIndicatorActive)
        {
            _indicatorTimer -= Time.deltaTime;
            
            // Индикатор активен, заполняем Image от 0 до 1 за 20 секунд
            UpdateIndicatorFill();
            
            if (_indicatorTimer <= 0)
            {
                HideWaveIndicator();
                _isIndicatorActive = false;
            }
        }
    }
    
    private void UpdateIndicatorFill()
    {
        if (_waveIndicatorImage == null && _waveIndicator != null)
        {
            _waveIndicatorImage = _waveIndicator.GetComponent<Image>();
        }
        
        if (_waveIndicatorImage != null)
        {
            float elapsedTime = INDICATOR_DURATION - _indicatorTimer;
            float fillAmount = elapsedTime / INDICATOR_DURATION;
            _waveIndicatorImage.fillAmount = Mathf.Clamp01(fillAmount);
        }
    }
    
    private void ShowWaveIndicator()
    {
        if (_waveIndicator != null)
        {
            _waveIndicator.SetActive(true);
            
            // Получаем Image компонент, если не назначен
            if (_waveIndicatorImage == null)
            {
                _waveIndicatorImage = _waveIndicator.GetComponent<Image>();
            }
            
            // Получаем Button компонент, если не получен
            if (_waveIndicatorButton == null)
            {
                _waveIndicatorButton = _waveIndicator.GetComponent<Button>();
            }
            
            // Подписываемся на событие нажатия кнопки
            if (_waveIndicatorButton != null)
            {
                _waveIndicatorButton.onClick.RemoveAllListeners();
                _waveIndicatorButton.onClick.AddListener(OnIndicatorButtonClicked);
            }
        }
        
        if (_waveIndicatorImage != null)
        {
            _waveIndicatorImage.fillAmount = 0f;
            // Убеждаемся, что Image имеет тип Filled
            _waveIndicatorImage.type = Image.Type.Filled;
        }
    }
    
    private void OnIndicatorButtonClicked()
    {
        // Если игра еще не началась, начинаем первую волну
        if (!_isGameStarted)
        {
            StartFirstWave();
            return;
        }
        
        // Сбрасываем заполнение
        if (_waveIndicatorImage != null)
        {
            _waveIndicatorImage.fillAmount = 0f;
        }
        
        // Выключаем объект индикатора
        if (_waveIndicator != null)
        {
            _waveIndicator.SetActive(false);
        }
        
        // Сбрасываем флаги и таймеры
        _isIndicatorActive = false;
        _indicatorTimer = 0f;
        
        // Проверяем условие победы перед переходом к следующей волне
        CheckWinCondition();
        
        if (_hasWon)
        {
            return;
        }
        
        // Начинаем новую волну
        StartNextWave();
    }
    
    private void StartFirstWave()
    {
        _isGameStarted = true;
        AudioManager.Instance.PlayWaveStart();
        // Сбрасываем заполнение
        if (_waveIndicatorImage != null)
        {
            _waveIndicatorImage.fillAmount = 0f;
        }
        
        // Выключаем объект индикатора
        if (_waveIndicator != null)
        {
            _waveIndicator.SetActive(false);
        }
        
        // Сбрасываем флаги и таймеры
        _isIndicatorActive = false;
        _isBetweenWaves = false;
        
        // Начинаем первую волну
        if (waves != null && waves.Length > 0)
        {
            _totalEnemiesInWave = CurrentWave.GetTotalEnemiesCount();
            if (_hasTwoPaths && CurrentWave.additionalSubWaves != null && CurrentWave.additionalSubWaves.Count > 0)
            {
                _totalEnemiesInWave += CurrentWave.GetAdditionalEnemiesCount();
            }
        }
    }
    
    private void HideWaveIndicator()
    {
        if (_waveIndicator != null)
        {
            _waveIndicator.SetActive(false);
        }
        
        if (_waveIndicatorImage != null)
        {
            _waveIndicatorImage.fillAmount = 0f;
        }
    }

    private void StartNextWave()
    {
        AudioManager.Instance.PlayWaveStart();
        _currentWaveIndex = (_currentWaveIndex + 1) % waves.Length;
        _waveCounter++;
        OnWaveChanged?.Invoke(_waveCounter);

        _currentSubWaveIndex = 0;
        _spawnCounter = 0;
        _enemiesRemoved = 0;
        _totalEnemiesInWave = CurrentWave.GetTotalEnemiesCount();
        
        // Сбрасываем счетчики для дополнительной волны
        _currentAdditionalSubWaveIndex = 0;
        _additionalSpawnCounter = 0;
        _additionalSpawnTimer = 0;
        _isProcessingAdditionalDummy = false;
        _additionalDummyTimer = 0;
        
        // Если есть второй путь и дополнительная волна, добавляем врагов из неё
        if (_hasTwoPaths && CurrentWave.additionalSubWaves != null && CurrentWave.additionalSubWaves.Count > 0)
        {
            _totalEnemiesInWave += CurrentWave.GetAdditionalEnemiesCount();
        }
        
        _isBetweenWaves = false;
        _isWaitingForNextWave = false;
        _spawnTimer = 0;
        _isProcessingDummy = false;
        _dummyTimer = 0;
        
        // Индикатор будет показан только после завершения спавна всех монстров
        _isIndicatorActive = false;

        if (_level == 0)
        {
            if (_currentWaveIndex == 2)
            {
                TutorManager.Instance.ShowScreen(4);
            }
            if (_currentWaveIndex == 4)
            {
                TutorManager.Instance.ShowScreen(5);
            }
            if (_currentWaveIndex == 5)
            {
                TutorManager.Instance.ShowScreen(6);
            }
            if (_currentWaveIndex == 6)
            {
                TutorManager.Instance.ShowScreen(7);
            }
        }
        else if (_level == 1)
        {
            if (_currentWaveIndex == 1)
            {
                TutorManager.Instance.ShowScreen(9);
            }
        }
        else if (_level == 2)
        {
            if (_currentWaveIndex == 6)
            {
                TutorManager.Instance.ShowScreen(10);
            }
        }
    }

    private void ProcessCurrentSubWave()
    {
        if (CurrentWave.subWaves == null || CurrentWave.subWaves.Count == 0)
        {
            // Проверяем, завершена ли дополнительная волна перед показом индикатора
            if (!_hasTwoPaths || CurrentWave.additionalSubWaves == null || CurrentWave.additionalSubWaves.Count == 0 || 
                _currentAdditionalSubWaveIndex >= CurrentWave.additionalSubWaves.Count)
            {
                StartWaveCooldown();
            }
            return;
        }

        if (_currentSubWaveIndex >= CurrentWave.subWaves.Count)
        {
            // Основная волна завершена, проверяем дополнительную
            if (!_hasTwoPaths || CurrentWave.additionalSubWaves == null || CurrentWave.additionalSubWaves.Count == 0 || 
                _currentAdditionalSubWaveIndex >= CurrentWave.additionalSubWaves.Count)
            {
                // Все враги заспавнены, показываем индикатор следующей волны
                // Проверяем условие победы перед переходом к следующей волне
                CheckWinCondition();
                
                // Показываем индикатор сразу после завершения спавна всех врагов
                StartWaveCooldown();
            }
            return;
        }

        SubWaveData currentSubWave = CurrentSubWave;
        if (currentSubWave == null)
        {
            _currentSubWaveIndex++;
            return;
        }

        // Обработка пустышки
        if (currentSubWave.isDummy)
        {
            if (!_isProcessingDummy)
            {
                _isProcessingDummy = true;
                _dummyTimer = currentSubWave.delayTime;
            }

            _dummyTimer -= Time.deltaTime;
            if (_dummyTimer <= 0)
            {
                _isProcessingDummy = false;
                _currentSubWaveIndex++;
                _spawnTimer = 0;
            }
            return;
        }

        // Обработка обычной мини-волны
        _spawnTimer -= Time.deltaTime;
        if (_spawnTimer < 0 && _spawnCounter < currentSubWave.enemiesPerWave)
        {
            _spawnTimer = currentSubWave.spawnInterval;
            SpawnEnemy(currentSubWave);
            _spawnCounter++;
        }
        else if (_spawnCounter >= currentSubWave.enemiesPerWave)
        {
            _currentSubWaveIndex++;
            _spawnCounter = 0;
            _spawnTimer = 0;
        }
    }
    
    private void ProcessAdditionalSubWave()
    {
        if (CurrentWave.additionalSubWaves == null || CurrentWave.additionalSubWaves.Count == 0)
        {
            return;
        }

        if (_currentAdditionalSubWaveIndex >= CurrentWave.additionalSubWaves.Count)
        {
            // Дополнительная волна завершена, проверяем основную
            if (CurrentWave.subWaves == null || CurrentWave.subWaves.Count == 0 || 
                _currentSubWaveIndex >= CurrentWave.subWaves.Count)
            {
                // Все враги заспавнены, показываем индикатор следующей волны
                CheckWinCondition();
                StartWaveCooldown();
            }
            return;
        }

        SubWaveData currentAdditionalSubWave = CurrentAdditionalSubWave;
        if (currentAdditionalSubWave == null)
        {
            _currentAdditionalSubWaveIndex++;
            return;
        }

        // Обработка пустышки
        if (currentAdditionalSubWave.isDummy)
        {
            if (!_isProcessingAdditionalDummy)
            {
                _isProcessingAdditionalDummy = true;
                _additionalDummyTimer = currentAdditionalSubWave.delayTime;
            }

            _additionalDummyTimer -= Time.deltaTime;
            if (_additionalDummyTimer <= 0)
            {
                _isProcessingAdditionalDummy = false;
                _currentAdditionalSubWaveIndex++;
                _additionalSpawnTimer = 0;
            }
            return;
        }

        // Обработка обычной мини-волны для второго пути
        _additionalSpawnTimer -= Time.deltaTime;
        if (_additionalSpawnTimer < 0 && _additionalSpawnCounter < currentAdditionalSubWave.enemiesPerWave)
        {
            _additionalSpawnTimer = currentAdditionalSubWave.spawnInterval;
            SpawnEnemy(currentAdditionalSubWave, _additionalPath);
            _additionalSpawnCounter++;
        }
        else if (_additionalSpawnCounter >= currentAdditionalSubWave.enemiesPerWave)
        {
            _currentAdditionalSubWaveIndex++;
            _additionalSpawnCounter = 0;
            _additionalSpawnTimer = 0;
        }
    }

    private void SpawnEnemy(SubWaveData subWave, Path path = null)
    {
        if (subWave == null) return;

        if (_poolDictionary.TryGetValue(subWave.enemyType, out var pool))
        {
            GameObject spawnedObject = pool.GetPooledObject();
            
            // Определяем путь для спавна
            Path spawnPath = path != null ? path : _currentPath;
            
            // Спавним врага в первой точке пути
            Vector3 spawnPosition = transform.position; // Fallback на позицию Spawner
            if (spawnPath != null && spawnPath.wayPoints != null && spawnPath.wayPoints.Length > 0 && spawnPath.wayPoints[0] != null)
            {
                spawnPosition = spawnPath.wayPoints[0].transform.position;
            }
            
            spawnedObject.transform.position = spawnPosition;

            float healthMultiplier = 1f;
            Enemy enemy = spawnedObject.GetComponent<Enemy>();
            // Используем перегрузку с двумя параметрами, передавая null если путь не указан
            enemy.Initialize(healthMultiplier, spawnPath);

            spawnedObject.SetActive(true);
        }
    }

    private void HandleEnemyReachedEnd(EnemyData data)
    {
        _enemiesRemoved++;
        CheckWinCondition();
    }

    private void HandleEnemyDestroyed(Enemy enemy)
    {
        _enemiesRemoved++;
        CheckWinCondition();
    }
    
    private void CheckWinCondition()
    {
        // Если победа уже обработана, не проверяем снова
        if (_hasWon)
        {
            return;
        }
        
        // Проверяем, что мы на последней волне
        bool isLastWave = _waveCounter + 1 >= LevelManager.Instance.currentLevel.waveToWin;
        
        if (!isLastWave)
        {
            return;
        }
        
        // Проверяем, что все враги заспавнены (все подволны обработаны)
        bool allSubWavesProcessed = CurrentWave.subWaves == null || 
                                    _currentSubWaveIndex >= CurrentWave.subWaves.Count;
        
        // Если есть второй путь, проверяем дополнительную волну
        if (_hasTwoPaths && CurrentWave.additionalSubWaves != null && CurrentWave.additionalSubWaves.Count > 0)
        {
            allSubWavesProcessed = allSubWavesProcessed && 
                                   _currentAdditionalSubWaveIndex >= CurrentWave.additionalSubWaves.Count;
        }
        
        if (!allSubWavesProcessed)
        {
            return;
        }
        
        // Проверяем, что на поле нет активных врагов
        // Это гарантирует, что все враги (включая из предыдущих волн) уничтожены
        Enemy[] activeEnemies = FindObjectsOfType<Enemy>();
        int activeEnemiesCount = 0;
        
        foreach (Enemy enemy in activeEnemies)
        {
            // Учитываем только активных врагов, которые еще не были подсчитаны
            if (enemy != null && enemy.gameObject.activeInHierarchy && !enemy.IsDead)
            {
                activeEnemiesCount++;
            }
        }
        
        // Победа только если все враги заспавнены и на поле нет активных врагов
        if (activeEnemiesCount == 0)
        {
            _hasWon = true;
            StartCoroutine(DelayedWin());
        }
    }
    
    private IEnumerator DelayedWin()
    {
        yield return new WaitForSeconds(3f);
        OnWin?.Invoke();
    }
    
    private void StartWaveCooldown()
    {
        // Проверяем условие победы перед переходом к следующей волне
        CheckWinCondition();
        
        // Если победа уже обработана, выходим
        if (_hasWon)
        {
            return;
        }
        
        // Проверяем, является ли следующая волна последней
        bool isNextWaveLast = _waveCounter + 1 >= LevelManager.Instance.currentLevel.waveToWin;
        
        // Если следующая волна последняя, не показываем индикатор
        if (isNextWaveLast)
        {
            return;
        }
        
        _isBetweenWaves = true;
        _isWaitingForNextWave = true;
        
        // Показываем индикатор следующей волны, так как все монстры заспавнены
        if (!_isIndicatorActive)
        {
            ShowWaveIndicator();
            _isIndicatorActive = true;
            _indicatorTimer = INDICATOR_DURATION;
        }
    }
}
