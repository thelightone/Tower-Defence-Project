using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Башня-казарма, которая спавнит солдат на пути вместо стрельбы
/// </summary>
public class BarracksTower : Tower, ISoldierSpawner
{
    [Header("Barracks Settings")]
    [SerializeField] private SoldierData _soldierData;
    public SoldierData SoldierData => _soldierData;
    [SerializeField] private int _maxSoldiers = 3;
    [SerializeField] private float _soldierSpacing = 0.75f; // Уменьшено вдвое для более плотного размещения
    [SerializeField] private float _spawnInterval = 2f;
    
    private List<Soldier> _spawnedSoldiers;
    public System.Collections.Generic.List<Soldier> SpawnedSoldiers => _spawnedSoldiers;
    private ObjectPooler _soldierPool;
    private float _spawnTimer;
    private Vector3[] _soldierPositions;
    private bool _positionsInitialized;
    
    // Сохраняем позиции солдат для респавна на тех же местах
    private Dictionary<int, Vector3> _soldierSavedPositions; // Индекс -> Позиция
    
    // Таймеры респавна для каждого слота (индекс -> время респавна)
    private Dictionary<int, float> _respawnTimers; // Индекс -> время когда можно респавнить
    
    // Случайная точка для автоматического размещения солдат после спавна
    private Vector3 _autoAssignedPosition = Vector3.zero;

    public override void Start()
    {
        // Вызываем базовый Start для инициализации башни
        base.Start();
        
        _spawnedSoldiers = new List<Soldier>();
        _soldierPool = GetComponent<ObjectPooler>();
        _spawnTimer = 0f;
        _positionsInitialized = false;
        _soldierSavedPositions = new Dictionary<int, Vector3>();
        _respawnTimers = new Dictionary<int, float>();
        _autoAssignedPosition = Vector3.zero;
        
        // Инициализируем позиции солдат
        InitializeSoldierPositions();
        
        // Подписываемся на события смерти солдат
        Soldier.OnSoldierDeath += HandleSoldierDeath;
        
        // Подписываемся на события перемещения и объединения башен
        TowerMergeManager.OnTowerMoved += HandleTowerMoved;
        TowerMergeManager.OnTowerMerged += HandleTowerMerged;
    }

    private void OnEnable()
    {
        // Базовый OnEnable подпишется на Enemy.OnEnemyDestroyed автоматически
        Soldier.OnSoldierDeath += HandleSoldierDeath;
    }

    private void OnDisable()
    {
        // Базовый OnDisable отпишется от Enemy.OnEnemyDestroyed автоматически
        Soldier.OnSoldierDeath -= HandleSoldierDeath;
        TowerMergeManager.OnTowerMoved -= HandleTowerMoved;
        TowerMergeManager.OnTowerMerged -= HandleTowerMerged;
    }

    private float _buildStartTime;
    private bool _hasBuildTime;
    
    private static BarracksTower _selectedBarracks;
    
    public override void Update()
    {
        // Вызываем базовый Update для обработки строительства и выбора башни
        // HandleShooting в базовом классе не будет работать, так как у казармы нет врагов в радиусе
        base.Update();
        
        // Обрабатываем клики на радиус для перемещения солдат
        HandleRangeClick();
        
        // Проверяем, завершено ли строительство
        bool canSpawn = true;
        if (Data != null && Data.buildTime > 0)
        {
            if (!_hasBuildTime)
            {
                _buildStartTime = Time.time;
                _hasBuildTime = true;
            }
            
            // Ждем завершения строительства
            canSpawn = (Time.time - _buildStartTime) >= Data.buildTime;
        }
        
        // Обрабатываем спавн солдат вместо стрельбы
        if (canSpawn)
        {
            HandleSoldierSpawning();
        }
    }
    
    /// <summary>
    /// Обрабатывает клики на радиус для перемещения солдат
    /// </summary>
    private void HandleRangeClick()
    {
        // Проверяем, выбрана ли эта башня (индикатор показан)
        if (_selectedBarracks != this)
        {
            return;
        }
        
        // Проверяем условия для обработки клика
        if (Platform.towerPanelOpen || Time.timeScale == 0)
        {
            return;
        }
        
        var touch = Touchscreen.current?.primaryTouch;
        var mouse = Mouse.current;
        
        bool wasPressed = false;
        Vector2 screenPos = Vector2.zero;
        
        // Проверяем touch input (мобильные устройства)
        if (touch != null && touch.press.wasPressedThisFrame)
        {
            wasPressed = true;
            screenPos = touch.position.ReadValue();
        }
        // Проверяем mouse input (десктоп)
        else if (mouse != null && mouse.leftButton.wasPressedThisFrame)
        {
            wasPressed = true;
            screenPos = mouse.position.ReadValue();
        }
        
        if (!wasPressed)
        {
            return;
        }
        
        // Создаем луч от камеры
        Ray ray = Camera.main.ScreenPointToRay(screenPos);
        RaycastHit hit;
        
        // Проверяем клик на любую поверхность
        LayerMask clickableLayers = ~(1 << LayerMask.NameToLayer("EnemyRange"));
        if (Physics.Raycast(ray, out hit, Mathf.Infinity, clickableLayers))
        {
            // Игнорируем клики на саму башню
            if (hit.collider.transform == transform || hit.collider.transform.IsChildOf(transform))
            {
                // Если кликнули на башню, не перемещаем солдат
                return;
            }
            
            // Проверяем, кликнули ли в радиусе башни
            Vector3 hitPoint = hit.point;
            hitPoint.y = transform.position.y; // Выравниваем по Y башни
            float distanceToTower = Vector3.Distance(hitPoint, transform.position);
            
            if (distanceToTower <= Data.range)
            {
                // Получаем позицию клика на пути
                Vector3 clickPosition = GetClickPositionOnPath(hit.point);
                if (clickPosition != Vector3.zero)
                {
                    MoveSoldiersToPosition(clickPosition);
                }
            }
        }
    }
    
    /// <summary>
    /// Получает позицию клика на пути (проецирует на ближайшую точку любого пути)
    /// </summary>
    private Vector3 GetClickPositionOnPath(Vector3 worldPosition)
    {
        Path[] allPaths = FindObjectsByType<Path>(FindObjectsSortMode.None);
        if (allPaths == null || allPaths.Length == 0)
        {
            return worldPosition; // Возвращаем исходную позицию, если пути не найдены
        }
        
        // Находим ближайшую точку на любом пути
        float minDistance = float.MaxValue;
        Vector3 nearestPoint = worldPosition;
        
        // Проходим по всем путям
        foreach (Path path in allPaths)
        {
            if (path == null || path.wayPoints == null || path.wayPoints.Length < 2)
            {
                continue;
            }
            
            // Проходим по всем сегментам пути
            for (int i = 0; i < path.wayPoints.Length - 1; i++)
            {
                if (path.wayPoints[i] == null || path.wayPoints[i + 1] == null)
                {
                    continue;
                }
                
                Vector3 start = path.wayPoints[i].transform.position;
                Vector3 end = path.wayPoints[i + 1].transform.position;
                
                // Находим ближайшую точку на сегменте
                Vector3 segmentDirection = (end - start).normalized;
                Vector3 toPoint = worldPosition - start;
                float projection = Vector3.Dot(toPoint, segmentDirection);
                projection = Mathf.Clamp(projection, 0f, Vector3.Distance(start, end));
                
                Vector3 pointOnSegment = start + segmentDirection * projection;
                float distance = Vector3.Distance(worldPosition, pointOnSegment);
                
                if (distance < minDistance)
                {
                    minDistance = distance;
                    nearestPoint = pointOnSegment;
                }
            }
        }
        
        return nearestPoint;
    }
    
    /// <summary>
    /// Перемещает всех активных солдат к указанной позиции
    /// </summary>
    private void MoveSoldiersToPosition(Vector3 targetPosition)
    {
        // Очищаем список от неактивных солдат
        _spawnedSoldiers.RemoveAll(soldier => soldier == null || !soldier.gameObject.activeInHierarchy);
        
        if (_spawnedSoldiers.Count == 0)
        {
            return;
        }
        
        // Если это ручное назначение позиции (не автоматическое), сбрасываем автоматическую точку
        // чтобы при следующем спавне генерировалась новая случайная точка
        if (_autoAssignedPosition != Vector3.zero)
        {
            _autoAssignedPosition = Vector3.zero;
        }
        
        // Распределяем солдат вокруг целевой позиции
        float spacing = 0.75f; // Расстояние между солдатами (уменьшено вдвое)
        int count = _spawnedSoldiers.Count;
        
        for (int i = 0; i < count; i++)
        {
            Vector3 soldierPosition = targetPosition;
            
            // Если солдат несколько, размещаем их в линию
            if (count > 1)
            {
                float offset = (i - (count - 1) / 2f) * spacing;
                // Находим направление пути в этой точке
                Vector3 pathDirection = GetPathDirectionAtPoint(targetPosition);
                Vector3 perpendicular = Vector3.Cross(pathDirection, Vector3.up).normalized;
                soldierPosition = targetPosition + perpendicular * offset;
            }
            
            // Проецируем позицию на путь для сохранения
            Vector3 savedPosition = GetClickPositionOnPath(soldierPosition);
            
            // Перемещаем солдата (HomePosition обновится в MoveToPosition)
            _spawnedSoldiers[i].MoveToPosition(soldierPosition);
        }
        
        Debug.Log($"BarracksTower: Moving {count} soldiers to position {targetPosition}");
    }
    
    /// <summary>
    /// Проверяет и ограничивает позицию радиусом башни
    /// Если позиция вне радиуса, находит ближайшую точку на пути в пределах радиуса
    /// </summary>
    private Vector3 ClampPositionToTowerRange(Vector3 position)
    {
        float towerRange = Data != null ? Data.range : 5f;
        Vector3 towerPosition = transform.position;
        
        // Проверяем расстояние до башни
        float distanceToTower = Vector3.Distance(position, towerPosition);
        
        // Если позиция в пределах радиуса, возвращаем её
        if (distanceToTower <= towerRange)
        {
            return position;
        }
        
        // Если позиция вне радиуса, проецируем на путь и ограничиваем радиусом
        Path[] allPaths = FindObjectsByType<Path>(FindObjectsSortMode.None);
        Vector3 clampedPosition = position;
        
        if (allPaths != null && allPaths.Length > 0)
        {
            // Проецируем позицию на путь
            clampedPosition = GetClickPositionOnPath(position);
        }
        
        // Проверяем расстояние до башни после проецирования
        distanceToTower = Vector3.Distance(clampedPosition, towerPosition);
        
        // Если всё ещё вне радиуса, перемещаем на границу радиуса
        if (distanceToTower > towerRange)
        {
            Vector3 direction = (clampedPosition - towerPosition).normalized;
            if (direction == Vector3.zero)
            {
                // Если направление нулевое, используем случайное направление
                direction = Vector3.forward;
            }
            clampedPosition = towerPosition + direction * towerRange;
            
            // Снова проецируем на путь
            if (allPaths != null && allPaths.Length > 0)
            {
                clampedPosition = GetClickPositionOnPath(clampedPosition);
                
                // Финальная проверка - если всё ещё вне радиуса, используем позицию башни
                distanceToTower = Vector3.Distance(clampedPosition, towerPosition);
                if (distanceToTower > towerRange)
                {
                    // Находим ближайшую точку на пути в пределах радиуса
                    clampedPosition = FindNearestPointOnPathInRange(towerPosition, towerRange);
                }
            }
        }
        
        return clampedPosition;
    }
    
    /// <summary>
    /// Находит ближайшую точку на любом пути в пределах радиуса башни
    /// </summary>
    private Vector3 FindNearestPointOnPathInRange(Vector3 center, float range)
    {
        Path[] allPaths = FindObjectsByType<Path>(FindObjectsSortMode.None);
        if (allPaths == null || allPaths.Length == 0)
        {
            return center;
        }
        
        Vector3 bestPosition = center;
        float minDistance = float.MaxValue;
        
        // Проходим по всем путям
        foreach (Path path in allPaths)
        {
            if (path == null || path.wayPoints == null || path.wayPoints.Length < 2)
            {
                continue;
            }
            
            // Проходим по всем сегментам пути
            for (int i = 0; i < path.wayPoints.Length - 1; i++)
            {
                if (path.wayPoints[i] == null || path.wayPoints[i + 1] == null)
                {
                    continue;
                }
                
                Vector3 start = path.wayPoints[i].transform.position;
                Vector3 end = path.wayPoints[i + 1].transform.position;
                Vector3 segmentDirection = (end - start).normalized;
                float segmentLength = Vector3.Distance(start, end);
                
                // Проверяем точки вдоль сегмента с шагом
                int steps = Mathf.Max(1, Mathf.CeilToInt(segmentLength / 1f)); // Шаг 1 единица
                for (int j = 0; j <= steps; j++)
                {
                    float t = j / (float)steps;
                    Vector3 pointOnSegment = start + segmentDirection * (segmentLength * t);
                    float distanceToCenter = Vector3.Distance(pointOnSegment, center);
                    
                    // Если точка в пределах радиуса и ближе к центру, чем текущая лучшая
                    if (distanceToCenter <= range)
                    {
                        if (distanceToCenter < minDistance)
                        {
                            minDistance = distanceToCenter;
                            bestPosition = pointOnSegment;
                        }
                    }
                }
            }
        }
        
        // Если не нашли подходящую точку, используем позицию башни
        if (bestPosition == center)
        {
            return transform.position;
        }
        
        return bestPosition;
    }
    
    /// <summary>
    /// Получает направление пути в указанной точке (ищет на всех путях)
    /// </summary>
    private Vector3 GetPathDirectionAtPoint(Vector3 point, Path ignoredPath = null)
    {
        Path[] allPaths = FindObjectsByType<Path>(FindObjectsSortMode.None);
        if (allPaths == null || allPaths.Length == 0)
        {
            return Vector3.forward;
        }
        
        // Находим ближайший сегмент на любом пути
        float minDistance = float.MaxValue;
        Path nearestPath = null;
        int nearestSegmentIndex = 0;
        
        foreach (Path path in allPaths)
        {
            if (path == null || path.wayPoints == null || path.wayPoints.Length < 2)
            {
                continue;
            }
            
            for (int i = 0; i < path.wayPoints.Length - 1; i++)
            {
                if (path.wayPoints[i] == null || path.wayPoints[i + 1] == null)
                {
                    continue;
                }
                
                Vector3 start = path.wayPoints[i].transform.position;
                Vector3 end = path.wayPoints[i + 1].transform.position;
                Vector3 segmentDirection = (end - start).normalized;
                Vector3 toPoint = point - start;
                float projection = Vector3.Dot(toPoint, segmentDirection);
                projection = Mathf.Clamp(projection, 0f, Vector3.Distance(start, end));
                
                Vector3 pointOnSegment = start + segmentDirection * projection;
                float distance = Vector3.Distance(point, pointOnSegment);
                
                if (distance < minDistance)
                {
                    minDistance = distance;
                    nearestPath = path;
                    nearestSegmentIndex = i;
                }
            }
        }
        
        // Возвращаем направление найденного сегмента
        if (nearestPath != null && nearestSegmentIndex < nearestPath.wayPoints.Length - 1)
        {
            Vector3 start = nearestPath.wayPoints[nearestSegmentIndex].transform.position;
            Vector3 end = nearestPath.wayPoints[nearestSegmentIndex + 1].transform.position;
            return (end - start).normalized;
        }
        
        return Vector3.forward;
    }

    /// <summary>
    /// Сбрасывает состояние спавна солдат (для использования после перемещения/объединения)
    /// </summary>
    public void ResetSpawnState()
    {
        _spawnTimer = 0f;
        _positionsInitialized = false;
    }
    
    /// <summary>
    /// Инициализирует позиции для размещения солдат
    /// </summary>
    public void InitializeSoldierPositions()
    {
        if (_positionsInitialized)
        {
            return;
        }
        
        // Проверяем наличие SoldierData
        if (_soldierData == null)
        {
            Debug.LogError($"BarracksTower: SoldierData is not assigned on {gameObject.name}!");
            return;
        }
        
        if (_soldierData.prefab == null)
        {
            Debug.LogError($"BarracksTower: Soldier prefab is not assigned in SoldierData!");
            return;
        }
        
        // Получаем позиции на пути через PathPositionManager
        PathPositionManager positionManager = PathPositionManager.Instance;
        if (positionManager == null)
        {
            Debug.LogError($"BarracksTower: PathPositionManager instance is null!");
            return;
        }
        
        Vector3[] rawPositions = positionManager.GetAvailablePositions(_maxSoldiers, _soldierSpacing);
        
        if (rawPositions == null || rawPositions.Length == 0)
        {
            Debug.LogWarning($"BarracksTower: Could not find positions for soldiers on path! Found {(rawPositions?.Length ?? 0)} positions.");
            return;
        }
        
        // Ограничиваем все позиции радиусом башни
        _soldierPositions = new Vector3[rawPositions.Length];
        for (int i = 0; i < rawPositions.Length; i++)
        {
            _soldierPositions[i] = ClampPositionToTowerRange(rawPositions[i]);
        }
        
        Debug.Log($"BarracksTower: Initialized {_soldierPositions.Length} soldier positions.");
        _positionsInitialized = true;
        
        // Спавним первого солдата сразу, если позиции готовы
        if (_soldierPositions.Length > 0 && _soldierData != null && _soldierData.prefab != null)
        {
            _spawnTimer = 0f; // Устанавливаем таймер в 0, чтобы спавн произошел сразу
        }
    }

    /// <summary>
    /// Обрабатывает спавн солдат
    /// </summary>
    private void HandleSoldierSpawning()
    {
        // Проверяем инициализацию
        if (!_positionsInitialized)
        {
            InitializeSoldierPositions();
            return;
        }
        
        // Проверяем наличие позиций
        if (_soldierPositions == null || _soldierPositions.Length == 0)
        {
            return;
        }
        
        // Проверяем SoldierData
        if (_soldierData == null || _soldierData.prefab == null)
        {
            return;
        }
        
        // Проверяем, есть ли слоты, готовые к респавну (прошло 10 секунд после смерти)
        float currentTime = Time.time;
        List<int> readyToRespawn = new List<int>();
        
        foreach (var kvp in _respawnTimers)
        {
            if (currentTime >= kvp.Value)
            {
                readyToRespawn.Add(kvp.Key);
            }
        }
        
        // Удаляем готовые таймеры
        foreach (int slotIndex in readyToRespawn)
        {
            _respawnTimers.Remove(slotIndex);
        }
        
        // Если есть готовые к респавну слоты, спавним их
        if (readyToRespawn.Count > 0)
        {
            // Сортируем по индексу для правильного порядка
            readyToRespawn.Sort();
            
            // Спавним первого готового солдата
            int slotIndex = readyToRespawn[0];
            SpawnSoldierAtSlot(slotIndex);
            return;
        }
        
        // Проверяем, нужно ли заспавнить солдат
        // Учитываем не только активных солдат, но и ожидающие респавна слоты
        int activeSoldiers = GetActiveSoldierCount();
        int waitingRespawns = _respawnTimers.Count;
        int totalSoldiers = activeSoldiers + waitingRespawns;
        
        if (totalSoldiers >= _maxSoldiers)
        {
            return;
        }
        
        // Если есть ожидающие респавна слоты (но они еще не готовы), не спавним новых солдат
        if (waitingRespawns > 0)
        {
            return;
        }
        
        // Если нет ожидающих респавна, используем обычную логику спавна
        // Обновляем таймер
        _spawnTimer -= Time.deltaTime;
        
        if (_spawnTimer <= 0f)
        {
            // Пытаемся заспавнить солдата
            SpawnNextSoldier();
            _spawnTimer = _spawnInterval;
        }
    }

    /// <summary>
    /// Спавнит следующего солдата
    /// </summary>
    private void SpawnNextSoldier()
    {
        if (_soldierData == null || _soldierData.prefab == null)
        {
            Debug.LogWarning("BarracksTower: SoldierData or prefab is null!");
            return;
        }
        
        if (_soldierPositions == null || _soldierPositions.Length == 0)
        {
            Debug.LogWarning("BarracksTower: No soldier positions available!");
            return;
        }
        
        // Очищаем список от неактивных солдат перед подсчетом
        int beforeCleanup = _spawnedSoldiers.Count;
        _spawnedSoldiers.RemoveAll(soldier => soldier == null || !soldier.gameObject.activeInHierarchy);
        int afterCleanup = _spawnedSoldiers.Count;
        
        if (beforeCleanup != afterCleanup)
        {
            Debug.Log($"BarracksTower: Cleaned up {beforeCleanup - afterCleanup} inactive soldiers. Active: {afterCleanup}");
        }
        
        // Проверяем, есть ли свободные позиции
        int activeCount = _spawnedSoldiers.Count;
        Debug.Log($"BarracksTower: Attempting to spawn. Current active soldiers: {activeCount}/{_maxSoldiers}");
        
        if (activeCount >= _maxSoldiers || activeCount >= _soldierPositions.Length)
        {
            Debug.LogWarning($"BarracksTower: All positions are occupied! ({activeCount}/{_maxSoldiers})");
            return;
        }
        
        // Определяем позицию для спавна
        // Используем индекс активных солдат как индекс слота (0, 1, 2...)
        int slotIndex = activeCount;
        Vector3 spawnPosition;
        
        // Проверяем, есть ли сохраненная позиция (последняя указанная игроком)
        if (_soldierSavedPositions.ContainsKey(slotIndex) && _soldierSavedPositions[slotIndex] != Vector3.zero)
        {
            // Используем сохраненную позицию (последняя указанная игроком)
            spawnPosition = _soldierSavedPositions[slotIndex];
            // Ограничиваем позицию радиусом башни
            spawnPosition = ClampPositionToTowerRange(spawnPosition);
            Debug.Log($"BarracksTower: Respawning soldier at saved position slot {slotIndex}, position: {spawnPosition}");
        }
        else if (slotIndex < _soldierPositions.Length)
        {
            // Используем первую точку спавна (если игрок не указывал позицию)
            spawnPosition = _soldierPositions[slotIndex];
            // Ограничиваем позицию радиусом башни
            spawnPosition = ClampPositionToTowerRange(spawnPosition);
            // Сохраняем первую позицию для будущего респавна
            _soldierSavedPositions[slotIndex] = spawnPosition;
            Debug.Log($"BarracksTower: Spawning soldier at initial position slot {slotIndex}, position: {spawnPosition}");
        }
        else
        {
            // Если нет позиций, генерируем случайную позицию в радиусе башни
            spawnPosition = GetRandomSpawnPositionNearSoldiers(slotIndex);
            // Ограничиваем позицию радиусом башни (на всякий случай)
            spawnPosition = ClampPositionToTowerRange(spawnPosition);
            // Сохраняем позицию для будущего респавна
            _soldierSavedPositions[slotIndex] = spawnPosition;
            Debug.Log($"BarracksTower: Spawning soldier at random position slot {slotIndex}, position: {spawnPosition}");
        }
        
        // Спавним солдата
        Soldier soldier = SpawnSoldier(spawnPosition);
        if (soldier != null)
        {
            // Проверяем активность перед добавлением
            bool isActive = soldier.gameObject.activeInHierarchy;
            Debug.Log($"BarracksTower: Soldier spawned. IsActive: {isActive}, Soldier object: {soldier.gameObject.name}");
            
            if (isActive)
            {
                _spawnedSoldiers.Add(soldier);
                Debug.Log($"BarracksTower: Successfully added soldier to list. Total: {_spawnedSoldiers.Count}/{_maxSoldiers}");
            }
            else
            {
                Debug.LogError($"BarracksTower: Soldier is not active after spawn! Reactivating...");
                soldier.gameObject.SetActive(true);
                _spawnedSoldiers.Add(soldier);
            }
        }
        else
        {
            Debug.LogError($"BarracksTower: Failed to spawn soldier! SpawnSoldier returned null.");
        }
    }

    /// <summary>
    /// Спавнит солдата в указанном слоте (для респавна после смерти)
    /// </summary>
    private void SpawnSoldierAtSlot(int slotIndex)
    {
        if (_soldierData == null || _soldierData.prefab == null)
        {
            Debug.LogWarning("BarracksTower: SoldierData or prefab is null!");
            return;
        }
        
        if (_soldierPositions == null || _soldierPositions.Length == 0)
        {
            Debug.LogWarning("BarracksTower: No soldier positions available!");
            return;
        }
        
        // Очищаем список от неактивных солдат перед подсчетом
        _spawnedSoldiers.RemoveAll(soldier => soldier == null || !soldier.gameObject.activeInHierarchy);
        
        // Проверяем, не превышен ли лимит
        int activeCount = _spawnedSoldiers.Count;
        if (activeCount >= _maxSoldiers)
        {
            Debug.LogWarning($"BarracksTower: Cannot respawn - max soldiers reached! ({activeCount}/{_maxSoldiers})");
            return;
        }
        
        Vector3 spawnPosition;
        
        // Проверяем, есть ли сохраненная позиция для этого слота
        if (_soldierSavedPositions.ContainsKey(slotIndex) && _soldierSavedPositions[slotIndex] != Vector3.zero)
        {
            // Используем сохраненную позицию (последняя указанная игроком)
            spawnPosition = _soldierSavedPositions[slotIndex];
            // Ограничиваем позицию радиусом башни
            spawnPosition = ClampPositionToTowerRange(spawnPosition);
            Debug.Log($"BarracksTower: Respawning soldier at saved position slot {slotIndex}, position: {spawnPosition}");
        }
        else if (slotIndex < _soldierPositions.Length)
        {
            // Используем первую точку спавна (если игрок не указывал позицию)
            spawnPosition = _soldierPositions[slotIndex];
            // Ограничиваем позицию радиусом башни
            spawnPosition = ClampPositionToTowerRange(spawnPosition);
            // Сохраняем первую позицию для будущего респавна
            _soldierSavedPositions[slotIndex] = spawnPosition;
            Debug.Log($"BarracksTower: Respawning soldier at initial position slot {slotIndex}, position: {spawnPosition}");
        }
        else
        {
            // Если нет позиций, генерируем случайную позицию в радиусе башни
            spawnPosition = GetRandomSpawnPositionNearSoldiers(slotIndex);
            // Ограничиваем позицию радиусом башни (на всякий случай)
            spawnPosition = ClampPositionToTowerRange(spawnPosition);
            // Сохраняем позицию для будущего респавна
            _soldierSavedPositions[slotIndex] = spawnPosition;
            Debug.Log($"BarracksTower: Respawning soldier at random position slot {slotIndex}, position: {spawnPosition}");
        }
        
        // Спавним солдата
        Soldier soldier = SpawnSoldier(spawnPosition);
        if (soldier != null)
        {
            // Проверяем активность перед добавлением
            bool isActive = soldier.gameObject.activeInHierarchy;
            Debug.Log($"BarracksTower: Soldier respawned. IsActive: {isActive}, Soldier object: {soldier.gameObject.name}");
            
            if (isActive)
            {
                _spawnedSoldiers.Add(soldier);
                Debug.Log($"BarracksTower: Successfully added respawned soldier to list. Total: {_spawnedSoldiers.Count}/{_maxSoldiers}");
            }
            else
            {
                Debug.LogError($"BarracksTower: Soldier is not active after respawn! Reactivating...");
                soldier.gameObject.SetActive(true);
                _spawnedSoldiers.Add(soldier);
            }
        }
        else
        {
            Debug.LogError($"BarracksTower: Failed to respawn soldier! SpawnSoldier returned null.");
        }
    }

    /// <summary>
    /// Спавнит солдата на указанной позиции
    /// </summary>
    public Soldier SpawnSoldier(Vector3 pathPosition)
    {
        if (_soldierData == null || _soldierData.prefab == null)
        {
            Debug.LogError("BarracksTower: Cannot spawn soldier - SoldierData or prefab is null!");
            return null;
        }
        
        // ВАЖНО: Не используем пул объектов для солдат, так как пул может быть настроен на другие объекты (снаряды)
        // Всегда создаем новый объект из префаба солдата
        
        // Проверяем, что префаб содержит компонент Soldier
        if (_soldierData.prefab.GetComponent<Soldier>() == null)
        {
            Debug.LogError($"BarracksTower: Prefab {_soldierData.prefab.name} does not have Soldier component! Please add Soldier component to the prefab.");
            return null;
        }
        
        GameObject soldierObject = Instantiate(_soldierData.prefab);
        if (soldierObject == null)
        {
            Debug.LogError("BarracksTower: Failed to instantiate soldier prefab!");
            return null;
        }
        
        // Активируем объект перед получением компонента
        soldierObject.SetActive(true);
        
        // Получаем компонент Soldier (он должен быть на префабе)
        Soldier soldier = soldierObject.GetComponent<Soldier>();
        if (soldier == null)
        {
            Debug.LogError($"BarracksTower: Soldier component not found on instantiated object {soldierObject.name}! This should not happen.");
            Destroy(soldierObject);
            return null;
        }
        
        Debug.Log($"BarracksTower: Successfully instantiated soldier from prefab {_soldierData.prefab.name}, object: {soldierObject.name}");
        
        // Получаем позицию башни для спавна солдата
        Vector3 spawnPosition = transform.position;
        // Можно добавить небольшое смещение вверх, чтобы солдат появлялся на уровне башни
        spawnPosition.y = transform.position.y;
        
        // Инициализируем солдата с плавным перемещением к позиции на пути
        soldier.Initialize(_soldierData, spawnPosition, pathPosition);
        
        // Устанавливаем ссылку на казарму для солдата
        soldier.SetBarracks(this);
        
        // Назначаем случайную точку всем солдатам после спавна (используем корутину для задержки на один кадр)
        StartCoroutine(AssignRandomPositionToAllSoldiersAfterSpawn());
        
        // Проверяем, что солдат остался активным после инициализации
        if (!soldierObject.activeInHierarchy)
        {
            Debug.LogWarning("BarracksTower: Soldier was deactivated after initialization! Reactivating...");
            soldierObject.SetActive(true);
        }
        
        return soldier;
    }

    /// <summary>
    /// Проверяет, можно ли заспавнить солдата
    /// </summary>
    public bool CanSpawnSoldier()
    {
        return GetActiveSoldierCount() < _maxSoldiers;
    }

    /// <summary>
    /// Получает количество активных солдат
    /// </summary>
    public int GetActiveSoldierCount()
    {
        // Удаляем неактивных солдат из списка
        int beforeCount = _spawnedSoldiers.Count;
        _spawnedSoldiers.RemoveAll(soldier => 
        {
            if (soldier == null)
            {
                return true;
            }
            bool isActive = soldier.gameObject.activeInHierarchy;
            if (!isActive)
            {
                Debug.Log($"BarracksTower: Removing inactive soldier from list. Total before: {beforeCount}");
            }
            return !isActive;
        });
        
        int afterCount = _spawnedSoldiers.Count;
        if (beforeCount != afterCount)
        {
            Debug.Log($"BarracksTower: Active soldier count changed from {beforeCount} to {afterCount}");
        }
        
        return afterCount;
    }

    /// <summary>
    /// Корутина для назначения случайной позиции всем солдатам после спавна (с задержкой на один кадр)
    /// Все солдаты идут к одной точке и выстраиваются вокруг неё, как при ручном клике
    /// </summary>
    private System.Collections.IEnumerator AssignRandomPositionToAllSoldiersAfterSpawn()
    {
        // Ждем один кадр, чтобы солдат успел полностью инициализироваться
        yield return null;
        
        // Очищаем список от неактивных солдат
        _spawnedSoldiers.RemoveAll(soldier => soldier == null || !soldier.gameObject.activeInHierarchy);
        
        // Если случайная позиция еще не назначена, генерируем новую
        if (_autoAssignedPosition == Vector3.zero)
        {
            _autoAssignedPosition = GetRandomPositionInTowerRange();
        }
        
        // Если нет активных солдат, выходим
        if (_spawnedSoldiers.Count == 0)
        {
            yield break;
        }
        
        // Используем тот же функционал, что и при ручном назначении - все солдаты идут к одной точке
        // Но не сбрасываем _autoAssignedPosition, так как это автоматическое назначение
        float spacing = 0.75f; // Расстояние между солдатами (уменьшено вдвое)
        int count = _spawnedSoldiers.Count;
        
        for (int i = 0; i < count; i++)
        {
            Vector3 soldierPosition = _autoAssignedPosition;
            
            // Если солдат несколько, размещаем их в линию
            if (count > 1)
            {
                float offset = (i - (count - 1) / 2f) * spacing;
                // Находим направление пути в этой точке
                Vector3 pathDirection = GetPathDirectionAtPoint(_autoAssignedPosition);
                Vector3 perpendicular = Vector3.Cross(pathDirection, Vector3.up).normalized;
                soldierPosition = _autoAssignedPosition + perpendicular * offset;
            }
            
            // Проецируем позицию на путь для сохранения
            Vector3 savedPosition = GetClickPositionOnPath(soldierPosition);
            
            // Перемещаем солдата (HomePosition обновится в MoveToPosition)
            _spawnedSoldiers[i].MoveToPosition(soldierPosition);
        }
        
        Debug.Log($"BarracksTower: Auto-assigned {count} soldiers to position {_autoAssignedPosition}");
    }
    
    /// <summary>
    /// Получает случайную позицию в радиусе башни на пути (используется для автоматического назначения точки после спавна)
    /// </summary>
    private Vector3 GetRandomPositionInTowerRange()
    {
        float towerRange = Data != null ? Data.range : 5f;
        Vector3 towerPosition = transform.position;
        
        // Генерируем случайную точку в круге вокруг башни
        float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
        float distance = Random.Range(0f, towerRange);
        
        Vector3 offset = new Vector3(
            Mathf.Cos(angle) * distance,
            0f,
            Mathf.Sin(angle) * distance
        );
        
        Vector3 randomPosition = towerPosition + offset;
        
        // Проецируем на путь (используем тот же функционал, что и при ручном назначении)
        randomPosition = GetClickPositionOnPath(randomPosition);
        
        // Ограничиваем позицию радиусом башни
        randomPosition = ClampPositionToTowerRange(randomPosition);
        
        return randomPosition;
    }
    
    /// <summary>
    /// Генерирует случайную позицию для спавна в радиусе башни рядом с другими солдатами
    /// </summary>
    private Vector3 GetRandomSpawnPositionNearSoldiers(int slotIndex)
    {
        Vector3 basePosition = transform.position;
        float towerRange = Data != null ? Data.range : 5f;
        
        // Если есть сохраненная позиция, используем её как базовую точку
        if (_soldierSavedPositions.ContainsKey(slotIndex))
        {
            basePosition = _soldierSavedPositions[slotIndex];
        }
        // Если есть другие солдаты, используем их среднюю позицию как базовую
        else if (_spawnedSoldiers.Count > 0)
        {
            Vector3 averagePosition = Vector3.zero;
            int validSoldiers = 0;
            
            foreach (var soldier in _spawnedSoldiers)
            {
                if (soldier != null && soldier.gameObject.activeInHierarchy)
                {
                    averagePosition += soldier.transform.position;
                    validSoldiers++;
                }
            }
            
            if (validSoldiers > 0)
            {
                basePosition = averagePosition / validSoldiers;
            }
        }
        
        // Генерируем случайную позицию в радиусе башни
        int attempts = 0;
        const int maxAttempts = 20;
        Vector3 randomPosition = basePosition;
        
        while (attempts < maxAttempts)
        {
            // Генерируем случайную точку в круге вокруг башни
            float angle = Random.Range(0f, 360f) * Mathf.Deg2Rad;
            float distance = Random.Range(0f, towerRange);
            
            Vector3 offset = new Vector3(
                Mathf.Cos(angle) * distance,
                0f,
                Mathf.Sin(angle) * distance
            );
            
            randomPosition = transform.position + offset;
            
            // Проецируем на путь
            randomPosition = GetClickPositionOnPath(randomPosition);
            
            // Проверяем, что позиция в радиусе башни
            float distanceToTower = Vector3.Distance(randomPosition, transform.position);
            if (distanceToTower > towerRange)
            {
                attempts++;
                continue;
            }
            
            // Проверяем, не слишком ли близко к другим солдатам
            bool tooClose = false;
            float minDistance = _soldierSpacing * 0.8f; // Минимальное расстояние между солдатами
            
            foreach (var soldier in _spawnedSoldiers)
            {
                if (soldier != null && soldier.gameObject.activeInHierarchy)
                {
                    float distanceToSoldier = Vector3.Distance(randomPosition, soldier.transform.position);
                    if (distanceToSoldier < minDistance)
                    {
                        tooClose = true;
                        break;
                    }
                }
            }
            
            // Если позиция подходит, используем её
            if (!tooClose)
            {
                break;
            }
            
            attempts++;
        }
        
        // Если не нашли подходящую позицию, используем базовую позицию
        if (attempts >= maxAttempts)
        {
            randomPosition = basePosition;
        }
        
        return randomPosition;
    }
    
    /// <summary>
    /// Обрабатывает смерть солдата
    /// </summary>
    private void HandleSoldierDeath(Soldier soldier)
    {
        if (_spawnedSoldiers.Contains(soldier))
        {
            // Находим индекс солдата в списке перед удалением
            int listIndex = _spawnedSoldiers.IndexOf(soldier);
            
            // Определяем слот солдата (позицию в порядке спавна)
            // Это индекс, который будет использован при респавне
            int slotIndex = listIndex;
            
            // Сохраняем позицию для респавна:
            // Используем последнюю указанную игроком позицию (HomePosition солдата)
            // Если игрок не указывал позицию, используем первую точку спавна
            if (slotIndex >= 0)
            {
                Vector3 lastPlayerPosition = soldier.HomePosition;
                
                // Если есть последняя указанная игроком позиция, сохраняем её
                if (lastPlayerPosition != Vector3.zero)
                {
                    _soldierSavedPositions[slotIndex] = lastPlayerPosition;
                    Debug.Log($"BarracksTower: Saved last player position for slot {slotIndex}: {lastPlayerPosition}");
                }
                // Если нет указанной позиции, используем первую точку спавна
                else if (slotIndex < _soldierPositions.Length)
                {
                    _soldierSavedPositions[slotIndex] = _soldierPositions[slotIndex];
                    Debug.Log($"BarracksTower: Saved initial spawn position for slot {slotIndex}: {_soldierPositions[slotIndex]}");
                }
                
                // Устанавливаем таймер респавна на 10 секунд
                _respawnTimers[slotIndex] = Time.time + 10f;
                Debug.Log($"BarracksTower: Scheduled respawn for slot {slotIndex} in 10 seconds");
            }
            
            _spawnedSoldiers.Remove(soldier);
            
            // Освобождаем позицию в PathPositionManager (но сохраняем для респавна)
            if (soldier.PathPosition != Vector3.zero)
            {
                PathPositionManager.Instance.ReleasePosition(soldier.PathPosition);
            }
            
            // Если все солдаты умерли, сбрасываем автоматическую точку для следующего спавна
            if (_spawnedSoldiers.Count == 0)
            {
                _autoAssignedPosition = Vector3.zero;
            }
        }
    }


    /// <summary>
    /// Переопределяем показ индикатора радиуса для башни-казармы
    /// </summary>
    public override void ShowRangeIndicator()
    {
        // Вызываем базовый метод для показа индикатора радиуса
        base.ShowRangeIndicator();
        // Запоминаем выбранную башню-казарму
        _selectedBarracks = this;
        // Показываем панель информации о солдатах
        ShowBarracksInfo();
    }
    
    /// <summary>
    /// Показывает информацию о солдатах бараков
    /// </summary>
    private void ShowBarracksInfo()
    {
        if (BarracksInfoPanel.Instance != null)
        {
            BarracksInfoPanel.Instance.ShowBarracksInfo(this);
        }
    }
    
    /// <summary>
    /// Переопределяем скрытие индикатора радиуса
    /// </summary>
    public override void HideRangeIndicator()
    {
        // Вызываем базовый метод для скрытия индикатора радиуса
        base.HideRangeIndicator();
        // Сбрасываем выбранную башню
        if (_selectedBarracks == this)
        {
            _selectedBarracks = null;
        }
        // Скрываем панель информации о солдатах
        HideBarracksInfo();
    }
    
    /// <summary>
    /// Скрывает панель информации о солдатах
    /// </summary>
    private static void HideBarracksInfo()
    {
        if (BarracksInfoPanel.Instance != null)
        {
            BarracksInfoPanel.Instance.HidePanel();
        }
    }
    
    /// <summary>
    /// Вызывается при начале перетаскивания башни - уничтожаем всех солдат
    /// </summary>
    public override void OnDragStart()
    {
        base.OnDragStart();
        // Уничтожаем всех солдат при начале перетаскивания
        DestroyAllSoldiers();
    }

    private void OnDestroy()
    {
        // Освобождаем все позиции при уничтожении башни
        if (_soldierPositions != null)
        {
            foreach (var position in _soldierPositions)
            {
                PathPositionManager.Instance.ReleasePosition(position);
            }
        }
        
        // Отписываемся от событий
        TowerMergeManager.OnTowerMoved -= HandleTowerMoved;
        TowerMergeManager.OnTowerMerged -= HandleTowerMerged;
    }
    
    /// <summary>
    /// Уничтожает всех солдат башни
    /// </summary>
    public void DestroyAllSoldiers()
    {
        if (_spawnedSoldiers == null)
        {
            return;
        }
        
        // Создаем копию списка, так как мы будем изменять оригинальный список
        List<Soldier> soldiersToDestroy = new List<Soldier>(_spawnedSoldiers);
        
        foreach (Soldier soldier in soldiersToDestroy)
        {
            if (soldier != null && soldier.gameObject != null)
            {
                // Освобождаем позицию
                if (soldier.PathPosition != Vector3.zero)
                {
                    PathPositionManager.Instance.ReleasePosition(soldier.PathPosition);
                }
                
                // Уничтожаем солдата
                Destroy(soldier.gameObject);
            }
        }
        
        // Очищаем список
        _spawnedSoldiers.Clear();
        _soldierSavedPositions.Clear();
        _respawnTimers.Clear();
        
        // Сбрасываем автоматическую точку
        _autoAssignedPosition = Vector3.zero;
    }
    
    /// <summary>
    /// Обработчик события перемещения башни
    /// </summary>
    private void HandleTowerMoved(Tower tower, Platform oldPlatform, Platform newPlatform)
    {
        // Проверяем, что это наша башня
        if (tower == this)
        {
            // Уничтожаем всех солдат при перемещении
            DestroyAllSoldiers();
            
            // Сбрасываем состояние спавна и переинициализируем позиции
            ResetSpawnState();
            InitializeSoldierPositions();
        }
    }
    
    /// <summary>
    /// Обработчик события объединения башен
    /// </summary>
    private void HandleTowerMerged(Platform platform)
    {
        // Проверяем, что на платформе установлена башня-казарма (после объединения)
        Tower towerOnPlatform = platform.GetTower();
        if (towerOnPlatform is BarracksTower newBarracksTower)
        {
            // Если это наша башня (старая, которая будет уничтожена), уничтожаем солдат
            if (newBarracksTower == this)
            {
                DestroyAllSoldiers();
            }
            else
            {
                // Это новая башня после объединения - уничтожаем её солдат (если есть) и респавним
                newBarracksTower.DestroyAllSoldiers();
                newBarracksTower._spawnTimer = 0f;
                newBarracksTower._positionsInitialized = false;
                newBarracksTower.InitializeSoldierPositions();
            }
        }
    }
}

