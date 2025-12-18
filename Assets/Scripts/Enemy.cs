using System;
using System.Collections;
using System.Collections.Generic;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using Random = UnityEngine.Random;

public class Enemy : MonoBehaviour
{
    [SerializeField] private EnemyData _data;
    public EnemyData Data => _data;

    private Path _currentPath;
    private Vector3 _targetPosition;
    private int _currentWayPoint;
    private float _lives;
    private float _maxLives;

    public float CurrentLives => _lives;
    public float MaxLives => _maxLives;

    public static event Action<EnemyData> OnEnemyReachedEnd;
    public static event Action<Enemy> OnEnemyDestroyed;

    [SerializeField] private Transform _healthBar;
    private Vector3 _healthBarOriginalScale;
    private bool _hasBeenCounted = false;

    [SerializeField] private Animator _animator;
    [SerializeField] private GameObject _healEffect; // Эффект лечения (дочерний объект, назначается в инспекторе)
    private bool _dead;

    private float _pathDeviationRadius = 1f;
    private System.Collections.Generic.Dictionary<int, Vector3> _wayPointDeviations;
    
    // Механика остановки солдатами (как в Kingdom Rush)
    private Soldier _blockingSoldier;
    private Hero _blockingHero;
    private bool _isBlocked = false;
    private float _originalSpeed;
    
    // Механика атаки солдат и героев
    private Soldier _targetSoldier; // Солдат, которого атакует этот враг
    private Hero _targetHero; // Герой, которого атакует этот враг
    private float _soldierAttackTimer = 0f; // Таймер для атаки солдата/героя
    private SphereCollider _soldierDetectionCollider; // Коллайдер для обнаружения солдат и героев
    private float _soldierCheckTimer = 0f; // Таймер для периодической проверки солдат и героев
    
    // Механика лечения (для хилеров)
    private float _healTimer = 0f; // Таймер для каста лечения

    private void Awake()
    {
        _animator = GetComponent<Animator>();
        _currentPath = GameObject.FindAnyObjectByType<Path>();
        _healthBarOriginalScale = _healthBar.localScale;
        _wayPointDeviations = new System.Collections.Generic.Dictionary<int, Vector3>();
        
        // Создаем коллайдер для обнаружения солдат
        _soldierDetectionCollider = gameObject.AddComponent<SphereCollider>();
        _soldierDetectionCollider.isTrigger = true;
        _soldierDetectionCollider.enabled = true;
    }

    private void OnEnable()
    {
        _currentWayPoint = 0;
        _dead = false;
        _animator.SetBool("Die", false);
        _wayPointDeviations.Clear();
        _targetPosition = GetDeviatedPosition(_currentWayPoint);
        _isBlocked = false;
        _blockingSoldier = null;
        _blockingHero = null;
        _originalSpeed = _data.speed;
        _targetSoldier = null;
        _targetHero = null;
        _soldierAttackTimer = 0f;
        _soldierCheckTimer = 0f;
        _healTimer = 0f;
        
        // Деактивируем эффект лечения при активации врага
        if (_healEffect != null)
        {
            _healEffect.SetActive(false);
        }
        
        // Обновляем радиус коллайдера обнаружения солдат
        if (_soldierDetectionCollider != null && _data != null)
        {
            _soldierDetectionCollider.radius = _data.soldierDetectionRange > 0 ? _data.soldierDetectionRange : 3f;
        }
        
        // Инициализируем таймер лечения для хилера
        if (_data is EnemyHealerData healerData)
        {
            _healTimer = healerData.healInterval;
        }
    }

    private void Update()
    {
        HandleEnemyClick();
        
        if(_hasBeenCounted || _dead) 
        {
            return; 
        }

        // Логика лечения для хилеров
        if (_data is EnemyHealerData healerData)
        {
            _healTimer -= Time.deltaTime;
            if (_healTimer <= 0f)
            {
                CastHeal(healerData);
                _healTimer = healerData.healInterval;
            }
        }

        // Периодическая проверка наличия солдат и героев рядом (каждую секунду)
        _soldierCheckTimer -= Time.deltaTime;
        if (_soldierCheckTimer <= 0f)
        {
            CheckForNearbySoldiers();
            CheckForNearbyHeroes();
            _soldierCheckTimer = 1f; // Проверяем каждую секунду
        }

        // Если враг остановлен солдатом или героем, не двигаемся, но атакуем
        if (_isBlocked)
        {
            MonoBehaviour blocker = null;
            bool isDead = false;
            float attackRange = 0f;
            
            if (_blockingSoldier != null && _blockingSoldier.gameObject.activeInHierarchy)
            {
                blocker = _blockingSoldier;
                isDead = _blockingSoldier.IsDead;
                attackRange = _blockingSoldier.Data.attackRange;
            }
            else if (_blockingHero != null && _blockingHero.gameObject.activeInHierarchy)
            {
                blocker = _blockingHero;
                isDead = _blockingHero.IsDead;
                attackRange = _blockingHero.Data.attackRange;
            }
            else
            {
                ReleaseBlock();
                return;
            }
            
            if (isDead)
            {
                ReleaseBlock();
                return;
            }
            
            float distanceToBlocker = Vector3.Distance(transform.position, blocker.transform.position);
            if (distanceToBlocker > attackRange * 1.5f)
            {
                ReleaseBlock();
                return;
            }
            
            // Устанавливаем блокирующего как цель для атаки
            if (_blockingSoldier != null && _targetSoldier != _blockingSoldier)
            {
                if (_targetSoldier != null)
                {
                    _targetSoldier.ReleaseAttackingEnemy();
                }
                _targetSoldier = _blockingSoldier;
                _blockingSoldier.SetAttackingEnemy(this);
                _soldierAttackTimer = _data.attackInterval > 0 ? _data.attackInterval : 1f;
            }
            
            // Атакуем блокирующего
            _soldierAttackTimer -= Time.deltaTime;
            if (_soldierAttackTimer <= 0f)
            {
                AttackSoldier();
                if (_data.battleDamage > 0)
                {
                    if (_blockingSoldier != null)
                    {
                        _blockingSoldier.TakeDamage(_data.battleDamage);
                    }
                    else if (_blockingHero != null)
                    {
                        _blockingHero.TakeDamage(_data.battleDamage);
                    }
                }
                _soldierAttackTimer = _data.attackInterval > 0 ? _data.attackInterval : 1f;
            }
            
            Vector3 direction = (blocker.transform.position - transform.position).normalized;
            direction.y = 0;
            if (direction != Vector3.zero)
            {
                transform.rotation = Quaternion.LookRotation(direction);
            }
            
            return;
        }
        
        // Если враг атакует героя, обрабатываем атаку
        if (_targetHero != null && _targetHero.gameObject.activeInHierarchy && !_targetHero.IsDead)
        {
            float distanceToHero = Vector3.Distance(transform.position, _targetHero.transform.position);
            
            if (distanceToHero > _data.soldierDetectionRange)
            {
                ReleaseTargetHero();
            }
            else if (_targetHero.IsBeingAttacked && _targetHero.AttackingEnemy != this)
            {
                ReleaseTargetHero();
            }
            else
            {
                float attackRange = 1.5f;
                
                if (distanceToHero <= attackRange)
                {
                    _soldierAttackTimer -= Time.deltaTime;
                    
                    if (_soldierAttackTimer <= 0f)
                    {
                        AttackSoldier();
                        if (_data.battleDamage > 0)
                        {
                            _targetHero.TakeDamage(_data.battleDamage);
                        }
                        _soldierAttackTimer = _data.attackInterval > 0 ? _data.attackInterval : 1f;
                    }
                    
                    Vector3 direction = (_targetHero.transform.position - transform.position).normalized;
                    direction.y = 0;
                    if (direction != Vector3.zero)
                    {
                        transform.rotation = Quaternion.LookRotation(direction);
                    }
                    
                    return;
                }
                else
                {
                    Vector3 directionToHero = (_targetHero.transform.position - transform.position).normalized;
                    directionToHero.y = 0;
                    
                    transform.position = Vector3.MoveTowards(transform.position, _targetHero.transform.position, _data.speed * Time.deltaTime);
                    
                    if (directionToHero != Vector3.zero)
                    {
                        transform.rotation = Quaternion.LookRotation(directionToHero);
                    }
                    
                    return;
                }
            }
        }
        
        // Если враг атакует солдата, обрабатываем атаку
        if (_targetSoldier != null && _targetSoldier.gameObject.activeInHierarchy && !_targetSoldier.IsDead)
        {
            float distanceToSoldier = Vector3.Distance(transform.position, _targetSoldier.transform.position);
            
            // Если солдат вышел из радиуса обнаружения, прекращаем атаку
            if (distanceToSoldier > _data.soldierDetectionRange)
            {
                ReleaseTargetSoldier();
            }
            // Если солдат стал занят другим врагом, прекращаем атаку и продолжаем движение
            else if (_targetSoldier.IsBeingAttacked && _targetSoldier.AttackingEnemy != this)
            {
                // Солдат занят другим врагом, освобождаем его и продолжаем движение
                ReleaseTargetSoldier();
            }
            else
            {
                // Радиус атаки врага (расстояние, на котором враг может атаковать солдата)
                float attackRange = 1.5f; // Можно настроить в EnemyData при необходимости
                
                // Если враг достаточно близко к солдату, останавливаемся и атакуем
                if (distanceToSoldier <= attackRange)
                {
                    // Останавливаемся и атакуем солдата
                    _soldierAttackTimer -= Time.deltaTime;
                    
                    if (_soldierAttackTimer <= 0f)
                    {
                        // Атакуем солдата
                        AttackSoldier();
                        if (_data.battleDamage > 0)
                        {
                            _targetSoldier.TakeDamage(_data.battleDamage);
                        }
                        _soldierAttackTimer = _data.attackInterval > 0 ? _data.attackInterval : 1f;
                    }
                    
                    // Поворачиваемся к солдату
                    Vector3 direction = (_targetSoldier.transform.position - transform.position).normalized;
                    direction.y = 0;
                    if (direction != Vector3.zero)
                    {
                        transform.rotation = Quaternion.LookRotation(direction);
                    }
                    
                    return; // Не двигаемся, пока атакуем солдата
                }
                else
                {
                    // Враг не достаточно близко, двигаемся к солдату
                    Vector3 directionToSoldier = (_targetSoldier.transform.position - transform.position).normalized;
                    directionToSoldier.y = 0;
                    
                    // Двигаемся к солдату
                    transform.position = Vector3.MoveTowards(transform.position, _targetSoldier.transform.position, _data.speed * Time.deltaTime);
                    
                    // Поворачиваемся к солдату
                    if (directionToSoldier != Vector3.zero)
                    {
                        transform.rotation = Quaternion.LookRotation(directionToSoldier);
                    }
                    
                    return; // Не продолжаем движение по пути, пока идем к солдату
                }
            }
        }

        transform.position = Vector3.MoveTowards(transform.position, _targetPosition, _data.speed*Time.deltaTime);
        transform.LookAt(_targetPosition);
        float relativeDistance = (transform.position - _targetPosition).magnitude;
        if (relativeDistance<0.1)
        {
            if (_currentWayPoint < _currentPath.wayPoints.Length - 1)
            {
                _currentWayPoint++;
                _targetPosition = GetDeviatedPosition(_currentWayPoint);
            }
            else
            {
                AudioManager.Instance.PlayAlert();
                _hasBeenCounted = true;
                OnEnemyReachedEnd?.Invoke(_data);
                gameObject.SetActive(false);
            }
        }
    }
    
    /// <summary>
    /// Останавливает врага (вызывается солдатом)
    /// </summary>
    public void Block(Soldier soldier)
    {
        if (_isBlocked || _dead || _hasBeenCounted)
        {
            return;
        }
        
        _blockingSoldier = soldier;
        _blockingHero = null;
        _isBlocked = true;
        
        if (_animator != null)
        {
            _animator.SetBool("Stop", true);
        }
    }
    
    /// <summary>
    /// Останавливает врага (вызывается героем)
    /// </summary>
    public void Block(Hero hero)
    {
        if (_isBlocked || _dead || _hasBeenCounted)
        {
            return;
        }
        
        _blockingHero = hero;
        _blockingSoldier = null;
        _isBlocked = true;
        
        if (_animator != null)
        {
            _animator.SetBool("Stop", true);
        }
    }
    
    /// <summary>
    /// Освобождает врага (разблокирует)
    /// </summary>
    public void ReleaseBlock()
    {
        _isBlocked = false;
        _blockingSoldier = null;
        _blockingHero = null;
        
        if (_animator != null)
        {
            _animator.SetBool("Stop", false);
        }
    }
    
    /// <summary>
    /// Проверяет, заблокирован ли враг
    /// </summary>
    public bool IsBlocked => _isBlocked;
    
    /// <summary>
    /// Получает солдата, который блокирует этого врага
    /// </summary>
    public Soldier BlockingSoldier => _blockingSoldier;
    
    /// <summary>
    /// Получает героя, который блокирует этого врага
    /// </summary>
    public Hero BlockingHero => _blockingHero;
    
    /// <summary>
    /// Проверяет, мертв ли враг
    /// </summary>
    public bool IsDead => _dead;
    
    /// <summary>
    /// Вызывается когда враг атакует солдата
    /// </summary>
    public void AttackSoldier()
    {
        // Запускаем анимацию атаки
        if (_animator != null)
        {
            _animator.SetTrigger("Attack");
        }
    }

    public void TakeDamage(float damage, bool isFromAimedTower = false)
    {
        if (_hasBeenCounted)
        {
            return;
        }

        // Применяем броню только если урон не от башни Aimed
        if (!isFromAimedTower && _data.armor > 0f)
        {
            float armorMultiplier = 1f - (_data.armor / 100f);
            damage = damage * armorMultiplier;
        }
        
        // Применяем сопротивление магическому урону только если урон от башни Aimed
        if (isFromAimedTower && _data.magicResistance > 0f)
        {
            float magicResistanceMultiplier = 1f - (_data.magicResistance / 100f);
            damage = damage * magicResistanceMultiplier;
        }

        _lives -= damage;
        _lives = Mathf.Max(0, _lives);
        UpdateHealthBar();

        if(_lives<=0)
        {
            Death();
        }
    }

    private void Death()
    {
        _dead = true;
        // Освобождаем солдата/героя при смерти
        ReleaseBlock();
        // Освобождаем атакуемого солдата
        ReleaseTargetSoldier();
        // Освобождаем атакуемого героя
        ReleaseTargetHero();
        _animator.SetBool("Die",true);
        _hasBeenCounted = true;
        OnEnemyDestroyed?.Invoke(this);
        StartCoroutine(DeathCor());
    }

    private IEnumerator DeathCor()
    {
        // Воспроизводим звук смерти сразу
        if (_data.deathSound != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayDeath(_data.deathSound);
        }
        
        // Ждем 1 секунду перед деактивацией объекта
        yield return new WaitForSeconds(1f);
        gameObject.SetActive(false);
    }

    private void UpdateHealthBar()
    {
        float healthPercent = _lives / _maxLives;
        Vector3 scale = _healthBarOriginalScale;
        scale.x = healthPercent * _healthBarOriginalScale.x;
        _healthBar.localScale = scale;
    }

    public void Initialize(float healthMultiplier, Path path = null)
    {
        _hasBeenCounted = false;
        _maxLives = _data.lives * healthMultiplier;
        _lives = _maxLives;
        UpdateHealthBar();
        
        // Если передан путь, используем его, иначе используем найденный
        if (path != null)
        {
            _currentPath = path;
        }
        else if (_currentPath == null)
        {
            _currentPath = GameObject.FindAnyObjectByType<Path>();
        }
    }

    private Vector3 GetDeviatedPosition(int wayPointIndex)
    {
        Vector3 basePosition = _currentPath.GetPosition(wayPointIndex);
        
        if (!_wayPointDeviations.ContainsKey(wayPointIndex))
        {
            Vector3 deviation = GenerateDeviationForWayPoint(wayPointIndex);
            _wayPointDeviations[wayPointIndex] = deviation;
        }
        
        return basePosition + _wayPointDeviations[wayPointIndex];
    }

    private Vector3 GenerateDeviationForWayPoint(int wayPointIndex)
    {
        Vector3 basePosition = _currentPath.GetPosition(wayPointIndex);
        Vector3 direction = Vector3.zero;
        
        if (wayPointIndex > 0)
        {
            Vector3 previousPosition = _currentPath.GetPosition(wayPointIndex - 1);
            direction = (basePosition - previousPosition).normalized;
        }
        else if (wayPointIndex < _currentPath.wayPoints.Length - 1)
        {
            Vector3 nextPosition = _currentPath.GetPosition(wayPointIndex + 1);
            direction = (nextPosition - basePosition).normalized;
        }
        else
        {
            direction = Vector3.forward;
        }
        
        Vector3 perpendicular = Vector3.Cross(direction, Vector3.up).normalized;
        if (perpendicular.magnitude < 0.1f)
        {
            perpendicular = Vector3.Cross(direction, Vector3.right).normalized;
        }
        
        // Случайное смещение только в сторону (влево или вправо) от направления движения
        float sideMultiplier = Random.Range(0, 2) == 0 ? -1f : 1f; // -1 для левой стороны, 1 для правой
        float distance = Random.Range(0f, _pathDeviationRadius);
        
        Vector3 deviation = perpendicular * sideMultiplier * distance;
        
        return deviation;
    }
    
    /// <summary>
    /// Обработка входа в триггер (для обнаружения солдат и героев)
    /// </summary>
    private void OnTriggerEnter(Collider other)
    {
        if (_dead || _hasBeenCounted)
        {
            return;
        }
        
        // Проверяем наличие компонента Hero
        Hero hero = other.GetComponent<Hero>();
        if (hero != null && !hero.IsDead && !hero.IsBeingAttacked && _targetHero == null)
        {
            _targetHero = hero;
            hero.SetAttackingEnemy(this);
            _soldierAttackTimer = _data.attackInterval > 0 ? _data.attackInterval : 1f;
            return;
        }
        
        // Проверяем наличие компонента Soldier
        Soldier soldier = other.GetComponent<Soldier>();
        if (soldier != null && !soldier.IsDead && !soldier.IsBeingAttacked && _targetSoldier == null)
        {
            _targetSoldier = soldier;
            soldier.SetAttackingEnemy(this);
            _soldierAttackTimer = _data.attackInterval > 0 ? _data.attackInterval : 1f;
        }
    }
    
    /// <summary>
    /// Обработка выхода из триггера
    /// </summary>
    private void OnTriggerExit(Collider other)
    {
        Hero hero = other.GetComponent<Hero>();
        if (hero == _targetHero)
        {
            ReleaseTargetHero();
            return;
        }
        
        Soldier soldier = other.GetComponent<Soldier>();
        if (soldier == _targetSoldier)
        {
            ReleaseTargetSoldier();
        }
    }
    
    /// <summary>
    /// Освобождает атакуемого солдата
    /// </summary>
    private void ReleaseTargetSoldier()
    {
        if (_targetSoldier != null)
        {
            _targetSoldier.ReleaseAttackingEnemy();
            _targetSoldier = null;
        }
    }
    
    /// <summary>
    /// Освобождает атакуемого героя
    /// </summary>
    private void ReleaseTargetHero()
    {
        if (_targetHero != null)
        {
            _targetHero.ReleaseAttackingEnemy();
            _targetHero = null;
        }
    }
    
    /// <summary>
    /// Проверяет, атакует ли враг солдата
    /// </summary>
    public bool IsAttackingSoldier => _targetSoldier != null;
    
    /// <summary>
    /// Проверяет, атакует ли враг героя
    /// </summary>
    public bool IsAttackingHero => _targetHero != null;
    
    /// <summary>
    /// Периодически проверяет наличие солдат рядом и начинает атаку при необходимости
    /// </summary>
    private void CheckForNearbySoldiers()
    {
        if (_dead || _hasBeenCounted || _targetSoldier != null)
        {
            return;
        }
        
        float detectionRange = _data.soldierDetectionRange > 0 ? _data.soldierDetectionRange : 3f;
        Collider[] colliders = Physics.OverlapSphere(transform.position, detectionRange);
        
        Soldier closestSoldier = null;
        float closestDistance = float.MaxValue;
        
        foreach (Collider collider in colliders)
        {
            Soldier soldier = collider.GetComponent<Soldier>();
            if (soldier != null && !soldier.IsDead && !soldier.IsBeingAttacked)
            {
                float distance = Vector3.Distance(transform.position, soldier.transform.position);
                if (distance <= detectionRange && distance < closestDistance)
                {
                    closestSoldier = soldier;
                    closestDistance = distance;
                }
            }
        }
        
        if (closestSoldier != null)
        {
            _targetSoldier = closestSoldier;
            closestSoldier.SetAttackingEnemy(this);
            _soldierAttackTimer = _data.attackInterval > 0 ? _data.attackInterval : 1f;
        }
    }
    
    /// <summary>
    /// Периодически проверяет наличие героев рядом и начинает атаку при необходимости
    /// </summary>
    private void CheckForNearbyHeroes()
    {
        if (_dead || _hasBeenCounted || _targetHero != null)
        {
            return;
        }
        
        float detectionRange = _data.soldierDetectionRange > 0 ? _data.soldierDetectionRange : 3f;
        Collider[] colliders = Physics.OverlapSphere(transform.position, detectionRange);
        
        Hero closestHero = null;
        float closestDistance = float.MaxValue;
        
        foreach (Collider collider in colliders)
        {
            Hero hero = collider.GetComponent<Hero>();
            if (hero != null && !hero.IsDead && !hero.IsBeingAttacked)
            {
                float distance = Vector3.Distance(transform.position, hero.transform.position);
                if (distance <= detectionRange && distance < closestDistance)
                {
                    closestHero = hero;
                    closestDistance = distance;
                }
            }
        }
        
        if (closestHero != null)
        {
            _targetHero = closestHero;
            closestHero.SetAttackingEnemy(this);
            _soldierAttackTimer = _data.attackInterval > 0 ? _data.attackInterval : 1f;
        }
    }

    /// <summary>
    /// Обрабатывает клик на врага
    /// </summary>
    private void HandleEnemyClick()
    {
        if (_dead || _hasBeenCounted || Time.timeScale == 0)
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

        // Проверяем, не кликнули ли на UI элемент
        if (UnityEngine.EventSystems.EventSystem.current != null &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }

        // Создаем луч от камеры
        Camera mainCamera = Camera.main;
        if (mainCamera == null)
        {
            return;
        }

        Ray ray = mainCamera.ScreenPointToRay(screenPos);
        RaycastHit hit;

        // Получаем LayerMask, исключая слой EnemyRange (коллайдер радиуса башни)
        LayerMask clickableLayers = ~(1 << LayerMask.NameToLayer("EnemyRange"));

        // Проверяем, кликнули ли на этого врага
        if (Physics.Raycast(ray, out hit, Mathf.Infinity, clickableLayers))
        {
            Enemy clickedEnemy = hit.collider.GetComponent<Enemy>();
            if (clickedEnemy == this)
            {
                ShowEnemyInfo();
            }
        }
    }

    /// <summary>
    /// Показывает информацию о враге
    /// </summary>
    private void ShowEnemyInfo()
    {
        if (EnemyInfoPanel.Instance != null)
        {
            EnemyInfoPanel.Instance.ShowEnemyInfo(this);
        }
    }
    
    /// <summary>
    /// Восстанавливает здоровье врага
    /// </summary>
    public void Heal(float amount)
    {
        if (_dead || _hasBeenCounted)
        {
            return;
        }
        
        _lives = Mathf.Min(_lives + amount, _maxLives);
        UpdateHealthBar();
    }
    
    /// <summary>
    /// Активирует эффект лечения (дочерний объект)
    /// </summary>
    public void ActivateHealEffect(float lifetime)
    {
        if (_healEffect == null || _dead || _hasBeenCounted)
        {
            return;
        }
        
        _healEffect.SetActive(true);
        
        // Если это ParticleSystem, запускаем его
        ParticleSystem particleSystem = _healEffect.GetComponent<ParticleSystem>();
        if (particleSystem != null)
        {
            particleSystem.Play();
        }
        else
        {
            // Если ParticleSystem находится в дочерних объектах
            ParticleSystem childParticleSystem = _healEffect.GetComponentInChildren<ParticleSystem>();
            if (childParticleSystem != null)
            {
                childParticleSystem.Play();
            }
        }
        
        // Деактивируем эффект через заданное время
        StartCoroutine(DeactivateHealEffectCoroutine(lifetime));
    }
    
    /// <summary>
    /// Корутина для деактивации эффекта лечения
    /// </summary>
    private IEnumerator DeactivateHealEffectCoroutine(float lifetime)
    {
        yield return new WaitForSeconds(lifetime);
        
        if (_healEffect != null)
        {
            _healEffect.SetActive(false);
        }
    }
    
    /// <summary>
    /// Кастует заклинание лечения на всех врагов в радиусе
    /// </summary>
    private void CastHeal(EnemyHealerData healerData)
    {
        if (_dead || _hasBeenCounted)
        {
            return;
        }
        
        // Активируем визуальный эффект каста на хилере (тот же эффект, что и на лечащихся)
        ActivateHealEffect(healerData.castingEffectLifetime);
        
        // Находим всех врагов в радиусе лечения
        Collider[] colliders = Physics.OverlapSphere(transform.position, healerData.healRadius);
        
        // Используем HashSet для отслеживания уже пролеченных врагов (чтобы избежать двойного лечения)
        HashSet<Enemy> healedEnemies = new HashSet<Enemy>();
        
        foreach (Collider collider in colliders)
        {
            Enemy enemy = collider.GetComponent<Enemy>();
            if (enemy != null && !enemy.IsDead && enemy != this && !healedEnemies.Contains(enemy))
            {
                // Лечим врага
                enemy.Heal(healerData.healAmount);
                
                // Активируем визуальный эффект лечения на лечащемся враге (дочерний объект)
                enemy.ActivateHealEffect(healerData.healEffectLifetime);
                
                // Добавляем врага в HashSet, чтобы не лечить его повторно
                healedEnemies.Add(enemy);
            }
        }
    }
}
