using NUnit.Framework;
using System.Collections.Generic;
using Unity.Android.Gradle.Manifest;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class Tower : MonoBehaviour
{
    [SerializeField] private TowerData _data;
    [SerializeField] private Transform _rotatingPart; // Объект, который будет поворачиваться к цели (например, ствол или верхняя часть башни)
    private SphereCollider _sphereCollider;

    private List<Enemy> _enemiesInRange;
    private ObjectPooler _projectilePool;

    private float _shootTimer;
    private GameObject _rangeIndicator;
    private GameObject _shootEffect;
    
    private static Tower _selectedTower;
    private static bool _isClickHandlingEnabled = true;
    
    private TowerDragHandler _dragHandler;
    
    // Логика строительства башни
    private bool _isBuilding;
    private float _buildTimer;
    private float _buildTime;
    private GameObject _buildingModel;
    private GameObject _towerModel;
    private Slider _buildProgressSlider;
    
    /// <summary>
    /// Платформа, на которой установлена башня
    /// </summary>
    public Platform Platform { get; set; }
    
    /// <summary>
    /// Данные башни (публичное свойство для доступа из других классов)
    /// </summary>
    public TowerData Data => _data;

    private void OnEnable()
    {
        Enemy.OnEnemyDestroyed += HandleEnemyDestroyed;
    }

    private void OnDisable()
    {
        Enemy.OnEnemyDestroyed -= HandleEnemyDestroyed;
    }

    public virtual void Start()
    {
        SphereCollider sphereCollider = GetComponent<SphereCollider>();
        sphereCollider.radius = _data.range;
        _enemiesInRange = new List<Enemy>();
        _projectilePool = GetComponent<ObjectPooler>();
        _shootTimer = _data.shootInterval;
        _dragHandler = GetComponent<TowerDragHandler>();
        
        FindBuildProgressSlider();
        InitializeBuilding();
        CreateRangeIndicator();
        FindShootEffect();
    }
    
    public virtual void Update()
    {
        HandleBuilding();
        // Постоянно обновляем список врагов в радиусе (особенно важно для Regular снарядов)
        UpdateEnemiesInRange();
        HandleShooting();
        HandleTowerSelection();
        HandleRotation();
    }
    
    private void HandleTowerSelection()
    {
        if (!_isClickHandlingEnabled || Platform.towerPanelOpen || Time.timeScale == 0)
        {
            return;
        }
        
        // Не обрабатываем выбор, если башня перетаскивается
        if (_dragHandler != null && _dragHandler.IsDragging)
        {
            return;
        }

        var touch = Touchscreen.current?.primaryTouch;
        var mouse = Mouse.current;
        
        bool wasReleased = false;
        Vector2 screenPos = Vector2.zero;
        
        // Проверяем touch input (мобильные устройства) - обрабатываем при отпускании
        if (touch != null && touch.press.wasReleasedThisFrame)
        {
            wasReleased = true;
            screenPos = touch.position.ReadValue();
        }
        // Проверяем mouse input (десктоп) - обрабатываем при отпускании
        else if (mouse != null && mouse.leftButton.wasReleasedThisFrame)
        {
            wasReleased = true;
            screenPos = mouse.position.ReadValue();
        }
        
        if (!wasReleased)
        {
            return;
        }

        Ray ray = Camera.main.ScreenPointToRay(screenPos);
        RaycastHit hit;
        
        // Получаем LayerMask, исключая слой EnemyRange
        LayerMask clickableLayers = ~(1 << LayerMask.NameToLayer("EnemyRange"));
        
        // Проверяем, кликнули ли на башню (через коллайдер первого дочернего объекта)
        if (Physics.Raycast(ray, out hit, Mathf.Infinity, clickableLayers))
        {
            Tower clickedTower = GetTowerFromFirstChildCollider(hit.collider);
            
            if (clickedTower != null)
            {
                // Проверяем, не перетаскивается ли эта башня
                TowerDragHandler clickedDragHandler = clickedTower.GetComponent<TowerDragHandler>();
                if (clickedDragHandler == null || !clickedDragHandler.IsDragging)
                {
                    // Кликнули на башню - показываем индикатор и панель информации сразу
                    SelectTower(clickedTower);
                    
                    // Если это BarracksTower, панель информации показывается в ShowRangeIndicator
                    // Иначе показываем обычную панель башни
                    if (!(clickedTower is BarracksTower))
                    {
                        ShowTowerInfo(clickedTower);
                    }
                }
            }
            else
            {
                // Кликнули не на башню - скрываем индикатор и панель информации
                DeselectTower();
                HideTowerInfo();
                HideBarracksInfo();
            }
        }
        else
        {
            // Кликнули в пустое место - скрываем индикатор и панель информации
            DeselectTower();
            HideTowerInfo();
            HideBarracksInfo();
        }
    }
    
    private static void SelectTower(Tower tower)
    {
        // Не выбираем башню, если она перетаскивается
        TowerDragHandler dragHandler = tower.GetComponent<TowerDragHandler>();
        if (dragHandler != null && dragHandler.IsDragging)
        {
            return;
        }
        
        // Скрываем предыдущую выбранную башню
        if (_selectedTower != null && _selectedTower != tower)
        {
            _selectedTower.HideRangeIndicator();
        }
        
        // Показываем индикатор новой башни
        _selectedTower = tower;
        tower.ShowRangeIndicator();
    }
    
    /// <summary>
    /// Публичный статический метод для выбора башни (используется TowerDragHandler)
    /// </summary>
    public static void SelectTowerStatic(Tower tower)
    {
        SelectTower(tower);
    }
    
    /// <summary>
    /// Вызывается при начале перетаскивания башни (может быть переопределен в наследниках)
    /// </summary>
    public virtual void OnDragStart()
    {
        // Базовая реализация пустая, может быть переопределена в наследниках
    }
    
    private static void DeselectTower()
    {
        if (_selectedTower != null)
        {
            _selectedTower.HideRangeIndicator();
            _selectedTower = null;
        }
    }
    
    public virtual void ShowRangeIndicator()
    {
        if (_rangeIndicator != null)
        {
            _rangeIndicator.SetActive(true);
        }
    }
    
    public virtual void HideRangeIndicator()
    {
        if (_rangeIndicator != null)
        {
            _rangeIndicator.SetActive(false);
        }
    }
    
    private void CreateRangeIndicator()
    {
        // Создаем дочерний объект для индикатора радиуса
        _rangeIndicator = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        _rangeIndicator.name = "RangeIndicator";
        _rangeIndicator.transform.SetParent(transform);
        _rangeIndicator.transform.localPosition = new Vector3(0, 0.2f, 0);
        
        // Настраиваем размер цилиндра: радиус = range башни, высота маленькая для плоского вида
        float range = _data.range;
        // Цилиндр по умолчанию имеет радиус 0.5 и высоту 2
        // Чтобы получить нужный радиус, scale по X и Z должен быть range * 2
        // Высота делаем очень маленькой (0.05)
        _rangeIndicator.transform.localScale = new Vector3(range * 2f, 0.05f, range * 2f);
        
        // Удаляем коллайдер, так как он не нужен для визуального индикатора
        Collider collider = _rangeIndicator.GetComponent<Collider>();
        if (collider != null)
        {
            Destroy(collider);
        }
        
        // Настраиваем материал для визуализации (полупрозрачный) для URP
        Renderer renderer = _rangeIndicator.GetComponent<Renderer>();
        if (renderer != null)
        {
            // Используем URP Unlit шейдер для простоты
            Shader shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (shader == null)
            {
                // Fallback на стандартный URP Lit, если Unlit не найден
                shader = Shader.Find("Universal Render Pipeline/Lit");
            }
            
            if (shader == null)
            {
                Debug.LogError("URP shader not found! Make sure Universal Render Pipeline is installed.");
                return;
            }
            
            Material material = new Material(shader);
            
            // Для URP настраиваем прозрачность
            // Устанавливаем Surface Type = Transparent
            if (material.HasProperty("_Surface"))
            {
                material.SetFloat("_Surface", 1f); // 1 = Transparent
            }
            
            // Включаем ключевое слово для прозрачности
            material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            material.SetFloat("_Blend", 0f); // Alpha blend mode
            
            // Настраиваем blend режимы
            material.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
            material.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
            material.SetInt("_ZWrite", 0);
            
            // Устанавливаем render queue для прозрачных объектов
            material.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
            
            // Устанавливаем цвет (синий с прозрачностью)
            Color color = new Color(0f, 0.5f, 1f, 0.3f);
            if (material.HasProperty("_BaseColor"))
            {
                material.SetColor("_BaseColor", color);
            }
            else if (material.HasProperty("_Color"))
            {
                material.SetColor("_Color", color);
            }
            
            // Убеждаемся, что альфа канал включен
            if (material.HasProperty("_AlphaClip"))
            {
                material.SetFloat("_AlphaClip", 0f);
            }
            
            renderer.material = material;

            _rangeIndicator.SetActive(false);
        }
    }

    /// <summary>
    /// Постоянно обновляет список врагов в радиусе башни
    /// </summary>
    private void UpdateEnemiesInRange()
    {
        // Не обновляем, если башня перетаскивается или строится
        if (_dragHandler != null && _dragHandler.IsDragging)
        {
            return;
        }
        
        if (_isBuilding)
        {
            return;
        }
        
        // Используем OverlapSphere для поиска всех врагов в радиусе
        Collider[] colliders = Physics.OverlapSphere(transform.position, _data.range);
        HashSet<Enemy> enemiesFound = new HashSet<Enemy>();
        
        // Собираем всех активных врагов в радиусе
        foreach (Collider col in colliders)
        {
            if (col.CompareTag("Enemy"))
            {
                Enemy enemy = col.GetComponent<Enemy>();
                if (enemy != null && enemy.gameObject.activeInHierarchy)
                {
                    // Проверяем точное расстояние
                    Vector3 enemyPosition = enemy.transform.position;
                    Vector3 towerPosition = transform.position;
                    enemyPosition.y = towerPosition.y;
                    float distance = Vector3.Distance(enemyPosition, towerPosition);
                    
                    if (distance <= _data.range)
                    {
                        enemiesFound.Add(enemy);
                    }
                }
            }
        }
        
        // Обновляем список: добавляем новых врагов и удаляем тех, кто вышел из радиуса
        // Удаляем врагов, которых больше нет в радиусе
        _enemiesInRange.RemoveAll(enemy => {
            if (enemy == null || !enemy.gameObject.activeInHierarchy)
            {
                return true;
            }
            return !enemiesFound.Contains(enemy);
        });
        
        // Добавляем новых врагов
        foreach (Enemy enemy in enemiesFound)
        {
            if (!_enemiesInRange.Contains(enemy))
            {
                _enemiesInRange.Add(enemy);
            }
        }
    }
    
    private void HandleRotation()
    {
        // Не поворачиваем, если нет объекта для поворота
        if (_rotatingPart == null)
        {
            return;
        }
        
        // Не поворачиваем, если башня перетаскивается или строится
        if (_dragHandler != null && _dragHandler.IsDragging)
        {
            return;
        }
        
        // Не поворачиваем во время строительства
        if (_isBuilding)
        {
            return;
        }
        
        // Если есть враги в радиусе, поворачиваем к первому
        if (_enemiesInRange.Count > 0 && _enemiesInRange[0] != null)
        {
            Vector3 targetPosition = _enemiesInRange[0].transform.position;
            // Используем позицию башни, а не rotatingPart, для правильного расчета направления
            Vector3 direction = targetPosition - transform.position;
            
            // Обнуляем Y компонент направления, чтобы поворот был только по оси Y
            direction.y = 0;
            
            // Если направление не нулевое, поворачиваем
            if (direction != Vector3.zero)
            {
                // Инвертируем направление, чтобы объект смотрел в правильную сторону
                // Добавляем поворот на 180 градусов по оси Y
                Quaternion targetRotation = Quaternion.LookRotation(-direction) * Quaternion.Euler(0, 180, 0);
                _rotatingPart.rotation = Quaternion.Slerp(_rotatingPart.rotation, targetRotation, Time.deltaTime * 5f);
            }
        }
    }
    
    private void HandleShooting()
    {
        // Не стреляем, если тип снаряда None
        if (_data.projectileType == TowerData.ProjectileType.None)
        {
            return;
        }
        
        // Не стреляем, если башня перетаскивается или строится
        if (_dragHandler != null && _dragHandler.IsDragging)
        {
            return;
        }
        
        // Не стреляем во время строиства
        if (_isBuilding)
        {
            return;
        }
        
        _shootTimer -= Time.deltaTime;
        if (_shootTimer <= 0)
        {
            _shootTimer = _data.shootInterval;
            Shoot();
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag("Enemy"))
        {
            Enemy enemy = other.GetComponent<Enemy>();
            _enemiesInRange.Add(enemy);
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Enemy"))
        {
            Enemy enemy = other.GetComponent<Enemy>();
            if (_enemiesInRange.Contains(enemy))
            {
                _enemiesInRange.Remove(enemy);
            }
        }
    }

    private void Shoot()
    {
        // Не стреляем, если тип снаряда None
        if (_data.projectileType == TowerData.ProjectileType.None)
        {
            return;
        }
        
        // Удаляем уничтоженных врагов и проверяем расстояние до оставшихся
        _enemiesInRange.RemoveAll(enemy => {
            if (enemy == null || !enemy.gameObject.activeInHierarchy)
            {
                return true;
            }
            
            // Проверяем, находится ли враг в пределах радиуса
            Vector3 enemyPosition = enemy.transform.position;
            Vector3 towerPosition = transform.position;
            // Выравниваем по Y для правильного расчета расстояния
            enemyPosition.y = towerPosition.y;
            float distance = Vector3.Distance(enemyPosition, towerPosition);
            
            // Удаляем врага, если он вне радиуса
            if (distance > _data.range)
            {
                return true;
            }
            
            return false;
        });
        
        if (_enemiesInRange.Count > 0)
        {
            // Дополнительная проверка расстояния перед выстрелом
            Enemy targetEnemy = _enemiesInRange[0];
            if (targetEnemy != null && targetEnemy.gameObject.activeInHierarchy)
            {
                Vector3 enemyPosition = targetEnemy.transform.position;
                Vector3 towerPosition = transform.position;
                enemyPosition.y = towerPosition.y;
                float distance = Vector3.Distance(enemyPosition, towerPosition);
                
                // Не стреляем, если враг вне радиуса
                if (distance > _data.range)
                {
                    return;
                }
            }
            
            // Активируем эффект выстрела
            ActivateShootEffect();
            
            GameObject projectile = _projectilePool.GetPooledObject();
            // Используем настраиваемую высоту точки выстрела из TowerData
            Vector3 shootPosition = transform.position + Vector3.up * _data.shootHeight;
            projectile.transform.position = shootPosition;
            projectile.SetActive(true);
            
            Projectile projectileScript = projectile.GetComponent<Projectile>();
            
            // Выбираем метод стрельбы в зависимости от типа снаряда
            if (_data.projectileType == TowerData.ProjectileType.Aimed)
            {
                projectileScript.ShootAimed(_data, _enemiesInRange[0]);
            }
            else if (_data.projectileType == TowerData.ProjectileType.Explosive)
            {
                Vector3 targetPosition = _enemiesInRange[0].transform.position;
                projectileScript.ShootExplosive(_data, targetPosition);
            }
            else if (_data.projectileType == TowerData.ProjectileType.Regular)
            {
                projectileScript.Shoot(_data, _enemiesInRange[0]);
            }
            // ProjectileType.None уже обработан выше

            AudioManager.Instance.PlayShoot(_data.shootClip);
        }
    }

    private void HandleEnemyDestroyed(Enemy enemy)
    {
        _enemiesInRange.Remove(enemy);
    }
    
    /// <summary>
    /// Инициализирует процесс строительства башни
    /// </summary>
    private void InitializeBuilding()
    {
        // Если есть префаб строящейся башни, начинаем строительство
        if (_data.buildingPrefab != null && _data.buildTime > 0)
        {
            AudioManager.Instance.PlayConstr();
            _isBuilding = true;
            _buildTime = 2f; // Фиксированное время строительства 2 секунды
            _buildTimer = _buildTime;
            
            // Находим основную модель башни (первый дочерний объект с рендерером или сам объект)
            _towerModel = GetTowerModel();
            
            // Создаем модель строящейся башни
            _buildingModel = Instantiate(_data.buildingPrefab, transform.position, transform.rotation, transform);
            _buildingModel.transform.localScale = Vector3.one * 0.3f;
            
            // Скрываем основную модель башни
            if (_towerModel != null)
            {
                SetModelVisibility(_towerModel, false);
            }
            
            // Включаем и инициализируем слайдер
            if (_buildProgressSlider != null)
            {
                _buildProgressSlider.gameObject.SetActive(true);
                _buildProgressSlider.value = 0f;
            }
        }
        else
        {
            _isBuilding = false;
            // Выключаем слайдер, если строительство не требуется
            if (_buildProgressSlider != null)
            {
                _buildProgressSlider.gameObject.SetActive(false);
            }
        }
    }
    
    /// <summary>
    /// Обрабатывает процесс строительства башни
    /// </summary>
    private void HandleBuilding()
    {
        if (!_isBuilding)
        {
            return;
        }
        
        _buildTimer -= Time.deltaTime;
        
        // Обновляем значение слайдера
        if (_buildProgressSlider != null && _buildProgressSlider.gameObject.activeSelf)
        {
            float progress = 1f - (_buildTimer / _buildTime);
            _buildProgressSlider.value = Mathf.Clamp01(progress);
        }
        
        if (_buildTimer <= 0)
        {
            CompleteBuilding();
        }
    }
    
    /// <summary>
    /// Завершает строительство башни
    /// </summary>
    private void CompleteBuilding()
    {
        _isBuilding = false;
        
        // Удаляем модель строящейся башни
        if (_buildingModel != null)
        {
            Destroy(_buildingModel);
            _buildingModel = null;
        }
        
        // Показываем основную модель башни
        if (_towerModel != null)
        {
            SetModelVisibility(_towerModel, true);
        }
        
        // Выключаем слайдер после завершения строительства
        if (_buildProgressSlider != null)
        {
            _buildProgressSlider.gameObject.SetActive(false);
        }
    }
    
    /// <summary>
    /// Находит основную модель башни (объект с рендерером)
    /// </summary>
    private GameObject GetTowerModel()
    {
        // Сначала проверяем сам объект
        Renderer renderer = GetComponent<Renderer>();
        if (renderer != null)
        {
            return gameObject;
        }
        
        // Ищем первый дочерний объект с рендерером
        foreach (Transform child in transform)
        {
            // Пропускаем служебные объекты
            if (child.name == "RangeIndicator" || child.GetComponent<Tower>() != null)
            {
                continue;
            }
            
            Renderer childRenderer = child.GetComponent<Renderer>();
            if (childRenderer != null)
            {
                return child.gameObject;
            }
        }
        
        // Если не нашли, возвращаем сам объект
        return gameObject;
    }
    
    /// <summary>
    /// Устанавливает видимость модели (включает/выключает рендереры)
    /// </summary>
    private void SetModelVisibility(GameObject model, bool visible)
    {
        if (model == null)
        {
            return;
        }
        
        // Включаем/выключаем все рендереры в объекте и его дочерних объектах
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>();
        foreach (Renderer renderer in renderers)
        {
            renderer.enabled = visible;
        }
    }
    
    /// <summary>
    /// Получает башню из коллайдера, если коллайдер принадлежит первому дочернему объекту башни
    /// </summary>
    private static Tower GetTowerFromFirstChildCollider(Collider collider)
    {
        if (collider == null)
        {
            return null;
        }
        
        // Проверяем, является ли коллайдер частью первого дочернего объекта башни
        Transform colliderTransform = collider.transform;
        Transform parent = colliderTransform.parent;
        
        if (parent == null)
        {
            return null;
        }
        
        // Проверяем, есть ли компонент Tower у родителя
        Tower tower = parent.GetComponent<Tower>();
        if (tower == null)
        {
            return null;
        }
        
        // Находим первый дочерний объект башни (исключая служебные объекты)
        Transform firstChild = GetFirstChildTowerModel(parent);
        if (firstChild == null)
        {
            return null;
        }
        
        // Проверяем, является ли коллайдер частью первого дочернего объекта или его дочерних объектов
        if (colliderTransform == firstChild || colliderTransform.IsChildOf(firstChild))
        {
            return tower;
        }
        
        return null;
    }
    
    /// <summary>
    /// Получает первый дочерний объект башни (исключая служебные объекты)
    /// </summary>
    private static Transform GetFirstChildTowerModel(Transform towerTransform)
    {
        if (towerTransform == null || towerTransform.childCount == 0)
        {
            return null;
        }
        
        // Ищем первый дочерний объект, который не является служебным
        foreach (Transform child in towerTransform)
        {
            // Пропускаем служебные объекты
            if (child.name == "RangeIndicator" || child.GetComponent<Tower>() != null)
            {
                continue;
            }
            
            return child;
        }
        
        return null;
    }
    
    /// <summary>
    /// Находит слайдер прогресса строительства среди дочерних объектов
    /// </summary>
    private void FindBuildProgressSlider()
    {
        _buildProgressSlider = GetComponentInChildren<Slider>();
        
        if (_buildProgressSlider == null)
        {
            Debug.LogWarning($"Build progress slider not found in children of {gameObject.name}");
        }
    }
    
    /// <summary>
    /// Находит эффект выстрела среди дочерних объектов башни
    /// </summary>
    private void FindShootEffect()
    {
        // Ищем дочерний объект с именем, содержащим "ShootEffect" или "MuzzleFlash" или подобным
        // Также можно искать по тегу или другому признаку
        foreach (Transform child in transform)
        {
            // Пропускаем служебные объекты
            if (child.name == "RangeIndicator" || 
                child.GetComponent<Tower>() != null ||
                child.GetComponent<Slider>() != null)
            {
                continue;
            }
            
            // Проверяем имя на наличие ключевых слов эффекта выстрела
            string childName = child.name.ToLower();
            if (childName.Contains("shoot") || 
                childName.Contains("muzzle") || 
                childName.Contains("flash") ||
                childName.Contains("effect"))
            {
                // Проверяем наличие ParticleSystem или других компонентов эффекта
                if (child.GetComponent<ParticleSystem>() != null || 
                    child.GetComponentInChildren<ParticleSystem>() != null)
                {
                    _shootEffect = child.gameObject;
                    // Изначально деактивируем эффект
                    _shootEffect.SetActive(false);
                    return;
                }
            }
        }
        
        // Если не нашли по имени, ищем любой дочерний объект с ParticleSystem
        if (_shootEffect == null)
        {
            ParticleSystem[] particleSystems = GetComponentsInChildren<ParticleSystem>();
            foreach (ParticleSystem ps in particleSystems)
            {
                // Пропускаем эффекты, которые не являются дочерними напрямую
                if (ps.transform.parent == transform)
                {
                    _shootEffect = ps.gameObject;
                    _shootEffect.SetActive(false);
                    return;
                }
            }
        }
    }
    
    /// <summary>
    /// Показывает информацию о башне
    /// </summary>
    private void ShowTowerInfo(Tower tower)
    {
        if (TowerInfoPanel.Instance != null)
        {
            TowerInfoPanel.Instance.ShowTowerInfo(tower);
        }
    }

    /// <summary>
    /// Скрывает панель информации о башне
    /// </summary>
    private static void HideTowerInfo()
    {
        if (TowerInfoPanel.Instance != null)
        {
            TowerInfoPanel.Instance.HidePanel();
        }
    }

    /// <summary>
    /// Скрывает панель информации о бараках
    /// </summary>
    private static void HideBarracksInfo()
    {
        if (BarracksInfoPanel.Instance != null)
        {
            BarracksInfoPanel.Instance.HidePanel();
        }
    }

    /// <summary>
    /// Активирует эффект выстрела
    /// </summary>
    private void ActivateShootEffect()
    {
        if (_shootEffect == null)
        {
            return;
        }
        
        // Активируем объект эффекта
        _shootEffect.SetActive(true);
        
        // Если это ParticleSystem, запускаем его
        ParticleSystem particleSystem = _shootEffect.GetComponent<ParticleSystem>();
        if (particleSystem != null)
        {
            particleSystem.Play();
        }
        else
        {
            // Если ParticleSystem находится в дочерних объектах
            ParticleSystem childParticleSystem = _shootEffect.GetComponentInChildren<ParticleSystem>();
            if (childParticleSystem != null)
            {
                childParticleSystem.Play();
            }
        }
    }
}
