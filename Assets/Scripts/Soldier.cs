using System;
using UnityEngine;

/// <summary>
/// Класс солдата, который стоит на пути и сражается с врагами
/// </summary>
public class Soldier : MonoBehaviour
{
    [SerializeField] private SoldierData _data;
    private float _currentHealth;
    private float _attackTimer;
    private Enemy _targetEnemy;
    private Path _path;
    private Vector3 _pathPosition;
    private bool _isDead;
    private bool _isDying = false; // Флаг для состояния "умирает" (2 секунды перед исчезновением)
    private Animator _animator;
    private SphereCollider _attackRangeCollider;
    
    [SerializeField] private Transform _healthBar;
    private Vector3 _healthBarOriginalScale;
    
    private bool _isMovingToPosition = false;
    private bool _isMovingToEnemy = false; // Флаг движения к врагу
    private Vector3 _targetPosition;
    private Vector3 _homePosition; // Домашняя позиция солдата на пути
    
    // Для получения урона от врагов
    private float _enemyAttackTimer = 0f;
    
    // Коллайдер для обнаружения врагов
    private SphereCollider _detectionCollider;
    
    // Враг, который атакует этого солдата
    private Enemy _attackingEnemy;
    
    // Таймер для периодической проверки врагов
    private float _enemyCheckTimer = 0f;
    
    // Ссылка на казарму, которая создала этого солдата
    private BarracksTower _barracks;
    
    public static event Action<Soldier> OnSoldierDeath;
    
    /// <summary>
    /// Данные солдата
    /// </summary>
    public SoldierData Data => _data;
    
    /// <summary>
    /// Позиция на пути, где стоит солдат
    /// </summary>
    public Vector3 PathPosition => _pathPosition;
    
    /// <summary>
    /// Текущее здоровье
    /// </summary>
    public float CurrentHealth => _currentHealth;
    
    /// <summary>
    /// Максимальное здоровье
    /// </summary>
    public float MaxHealth => _data.health;
    
    /// <summary>
    /// Проверяет, мертв ли солдат
    /// </summary>
    public bool IsDead => _isDead || _isDying;
    
    /// <summary>
    /// Проверяет, атакует ли этого солдата какой-то враг
    /// </summary>
    public bool IsBeingAttacked => _attackingEnemy != null && _attackingEnemy.gameObject.activeInHierarchy && !_attackingEnemy.IsDead;
    
    /// <summary>
    /// Получает врага, который атакует этого солдата
    /// </summary>
    public Enemy AttackingEnemy => _attackingEnemy;
    
    /// <summary>
    /// Получает последнюю указанную игроком позицию (домашнюю позицию)
    /// </summary>
    public Vector3 HomePosition => _homePosition;

    private void Awake()
    {
        _animator = GetComponent<Animator>();
        _path = FindFirstObjectByType<Path>();
        
        // Сохраняем оригинальный scale слайдера здоровья
        if (_healthBar != null)
        {
            _healthBarOriginalScale = _healthBar.localScale;
        }
        
        // Создаем коллайдер для радиуса атаки
        // НЕ устанавливаем радиус здесь, так как _data еще не инициализирован
        // Радиус будет установлен в Initialize()
        _attackRangeCollider = gameObject.AddComponent<SphereCollider>();
        _attackRangeCollider.isTrigger = true;
        _attackRangeCollider.enabled = false; // Отключаем до инициализации
        
        // Создаем коллайдер для обнаружения врагов
        _detectionCollider = gameObject.AddComponent<SphereCollider>();
        _detectionCollider.isTrigger = true;
        _detectionCollider.enabled = false; // Отключаем до инициализации
        // Радиус будет установлен в Initialize(), когда _data будет доступен
    }

    private void OnEnable()
    {
        Enemy.OnEnemyDestroyed += HandleEnemyDestroyed;
        _isDead = false;
        _isDying = false;
        _attackTimer = 0f;
        _targetEnemy = null;
        _attackingEnemy = null;
        _enemyCheckTimer = 0f;
        
        // Убеждаемся, что аниматор инициализирован
        if (_animator == null)
        {
            _animator = GetComponent<Animator>();
        }
        
        // Сбрасываем анимации при активации
        if (_animator != null)
        {
            _animator.SetBool("Move", false);
            // Триггеры сбрасываются автоматически при деактивации объекта
        }
    }

    private void OnDisable()
    {
        Enemy.OnEnemyDestroyed -= HandleEnemyDestroyed;
    }

    /// <summary>
    /// Устанавливает казарму для этого солдата
    /// </summary>
    public void SetBarracks(BarracksTower barracks)
    {
        _barracks = barracks;
    }
    
    /// <summary>
    /// Инициализирует солдата с плавным перемещением к позиции на пути
    /// </summary>
    /// <param name="data">Данные солдата</param>
    /// <param name="spawnPosition">Позиция спавна (позиция башни)</param>
    /// <param name="targetPathPosition">Целевая позиция на пути</param>
    public void Initialize(SoldierData data, Vector3 spawnPosition, Vector3 targetPathPosition)
    {
        if (data == null)
        {
            Debug.LogError("Soldier: Cannot initialize with null SoldierData!");
            return;
        }
        
        _data = data;
        _pathPosition = targetPathPosition;
        _currentHealth = _data.health;
        _isDead = false;
        _isDying = false;
        _attackTimer = 0f;
        _targetEnemy = null;
        
        // Сохраняем оригинальный scale слайдера здоровья, если еще не сохранен
        if (_healthBar != null && _healthBarOriginalScale == Vector3.zero)
        {
            _healthBarOriginalScale = _healthBar.localScale;
        }
        
        // Убеждаемся, что аниматор инициализирован
        if (_animator == null)
        {
            _animator = GetComponent<Animator>();
        }
        
        // Устанавливаем стартовую позицию (позиция башни)
        transform.position = spawnPosition;
        _targetPosition = targetPathPosition;
        _homePosition = targetPathPosition; // Сохраняем домашнюю позицию
        _isMovingToPosition = true;
        
        // Включаем анимацию движения при первом перемещении
        // Делаем это с небольшой задержкой, чтобы аниматор успел инициализироваться
        StartCoroutine(EnableMoveAnimationDelayed());
        
        // Обновляем слайдер здоровья
        UpdateHealthBar();
        
        // Инициализируем или обновляем радиус коллайдера атаки
        if (_attackRangeCollider == null)
        {
            _attackRangeCollider = gameObject.AddComponent<SphereCollider>();
            _attackRangeCollider.isTrigger = true;
        }
        _attackRangeCollider.radius = _data.attackRange;
        _attackRangeCollider.enabled = false; // Временно отключаем во время движения
        
        // Инициализируем или обновляем радиус коллайдера обнаружения
        if (_detectionCollider == null)
        {
            _detectionCollider = gameObject.AddComponent<SphereCollider>();
            _detectionCollider.isTrigger = true;
        }
        _detectionCollider.radius = _data.detectionRange;
        _detectionCollider.enabled = false; // Временно отключаем во время движения
        
        // Сохраняем домашнюю позицию
        _homePosition = targetPathPosition;
        
        // Смотрим в направлении цели
        Vector3 direction = (_targetPosition - transform.position).normalized;
        direction.y = 0;
        if (direction != Vector3.zero)
        {
            transform.rotation = Quaternion.LookRotation(direction);
        }
    }
    
    /// <summary>
    /// Старый метод Initialize для обратной совместимости
    /// </summary>
    public void Initialize(SoldierData data, Vector3 pathPosition)
    {
        // Для обратной совместимости используем ту же позицию для спавна и цели
        Initialize(data, pathPosition, pathPosition);
    }

    private void Update()
    {
        if (_data == null)
        {
            return;
        }
        
        // Если солдат умирает (2 секунды перед исчезновением), просто ждем
        if (_isDying)
        {
            return;
        }
        
        if (_isDead)
        {
            return;
        }
        
        // Если солдат движется к своей позиции, обрабатываем движение
        if (_isMovingToPosition)
        {
            HandleMovementToPosition();
            return; // Не атакуем во время движения к позиции
        }
        
        // Если солдат движется к врагу, обрабатываем движение
        if (_isMovingToEnemy)
        {
            // Проверяем, не ушли ли мы слишком далеко от казармы
            if (_barracks != null && !IsWithinBarracksRange())
            {
                ReturnHome();
                return;
            }
            HandleMovementToEnemy();
        }
        
        // Периодическая проверка наличия врагов рядом (чаще, каждые 0.2 секунды для более быстрой реакции)
        _enemyCheckTimer -= Time.deltaTime;
        if (_enemyCheckTimer <= 0f)
        {
            CheckForNearbyEnemies();
            _enemyCheckTimer = 0.2f; // Проверяем каждые 0.2 секунды для более быстрой реакции
        }
        
        // Обрабатываем получение урона от заблокированного врага (если солдат блокирует врага)
        // Если враг атакует солдата напрямую, урон наносится в Enemy.Update()
        if (_targetEnemy != null && _targetEnemy.IsBlocked && _targetEnemy.BlockingSoldier == this)
        {
            HandleEnemyDamage();
        }
        
        // Обновляем таймер атаки
        _attackTimer -= Time.deltaTime;
        
        // Если есть цель и можем атаковать
        if (_targetEnemy != null && _targetEnemy.gameObject.activeInHierarchy && !_targetEnemy.IsDead)
        {
            // Проверяем, не ушли ли мы слишком далеко от казармы
            if (_barracks != null && !IsWithinBarracksRange())
            {
                ReturnHome();
                return;
            }
            
            float distanceToEnemy = Vector3.Distance(transform.position, _targetEnemy.transform.position);
            
            // Если враг слишком далеко от радиуса обнаружения, теряем цель
            if (distanceToEnemy > _data.detectionRange)
            {
                // Враг вышел из радиуса обнаружения, возвращаемся домой
                ReturnHome();
                return;
            }
            
            // Если враг в радиусе атаки, атакуем
            if (distanceToEnemy <= _data.attackRange)
            {
                // Останавливаем движение к врагу
                _isMovingToEnemy = false;
                
                // Выключаем анимацию движения
                if (_animator != null)
                {
                    _animator.SetBool("Move", false);
                }
                
                // Убеждаемся, что враг заблокирован (только один солдат блокирует для остановки движения)
                // Но несколько солдат могут атаковать одного врага
                if (!_targetEnemy.IsBlocked)
                {
                    _targetEnemy.Block(this);
                }
                
                // Поворачиваемся к врагу
                Vector3 direction = (_targetEnemy.transform.position - transform.position).normalized;
                direction.y = 0;
                if (direction != Vector3.zero)
                {
                    transform.rotation = Quaternion.LookRotation(direction);
                }
                
                // Атакуем, если таймер готов (несколько солдат могут атаковать одного врага)
                if (_attackTimer <= 0f)
                {
                    Attack();
                    _attackTimer = _data.attackInterval;
                }
            }
            else
            {
                // Враг в радиусе обнаружения, но не в радиусе атаки - подходим к нему
                if (!_isMovingToEnemy)
                {
                    _isMovingToEnemy = true;
                }
            }
        }
        else if (_targetEnemy != null)
        {
            // Цель невалидна, очищаем
            if (_targetEnemy.BlockingSoldier == this)
            {
                _targetEnemy.ReleaseBlock();
            }
            _targetEnemy = null;
            ReturnHome();
        }
    }
    
    /// <summary>
    /// Обрабатывает получение урона от заблокированного врага
    /// </summary>
    private void HandleEnemyDamage()
    {
        if (_targetEnemy == null || !_targetEnemy.gameObject.activeInHierarchy)
        {
            return;
        }
        
        // Обновляем таймер атаки врага
        _enemyAttackTimer -= Time.deltaTime;
        
        if (_enemyAttackTimer <= 0f)
        {
            // Враг наносит урон солдату
            int battleDamage = _targetEnemy.Data.battleDamage;
            if (battleDamage > 0)
            {
                // Враг атакует солдата
                _targetEnemy.AttackSoldier();
                TakeDamage(battleDamage);
            }
            
            // Сбрасываем таймер используя настраиваемый интервал из EnemyData
            float attackInterval = _targetEnemy.Data.attackInterval > 0 ? _targetEnemy.Data.attackInterval : 1f;
            _enemyAttackTimer = attackInterval;
        }
    }
    
    /// <summary>
    /// Изменяет целевую позицию солдата (для перемещения по команде)
    /// </summary>
    public void MoveToPosition(Vector3 newPosition)
    {
        _targetPosition = newPosition;
        _pathPosition = newPosition;
        _homePosition = newPosition; // Обновляем домашнюю позицию
        _isMovingToPosition = true;
        _isMovingToEnemy = false;
        
        // Освобождаем заблокированного врага при перемещении
        if (_targetEnemy != null)
        {
            if (_targetEnemy.BlockingSoldier == this)
            {
                _targetEnemy.ReleaseBlock();
            }
            _targetEnemy = null;
        }
        
        // Отключаем коллайдеры во время движения
        if (_attackRangeCollider != null)
        {
            _attackRangeCollider.enabled = false;
        }
        if (_detectionCollider != null)
        {
            _detectionCollider.enabled = false;
        }
    }
    
    /// <summary>
    /// Обрабатывает плавное перемещение солдата к целевой позиции
    /// </summary>
    private void HandleMovementToPosition()
    {
        if (_targetPosition == Vector3.zero)
        {
            _isMovingToPosition = false;
            // Выключаем анимацию движения
            if (_animator != null)
            {
                _animator.SetBool("Move", false);
            }
            return;
        }
        
        // Вычисляем расстояние до цели
        float distanceToTarget = Vector3.Distance(transform.position, _targetPosition);
        
        // Если достигли цели (с небольшой погрешностью)
        if (distanceToTarget < 0.1f)
        {
            // Устанавливаем точную позицию
            transform.position = _targetPosition;
            _isMovingToPosition = false;
            
            // Выключаем анимацию движения
            if (_animator != null)
            {
                _animator.SetBool("Move", false);
            }
            
            // Включаем коллайдеры
            if (_attackRangeCollider != null)
            {
                _attackRangeCollider.enabled = true;
            }
            if (_detectionCollider != null)
            {
                _detectionCollider.enabled = true;
            }
            
            // Смотрим в направлении пути
            LookAtPathDirection();
        }
        else
        {
            // Включаем анимацию движения (гарантируем, что она включена при движении)
            if (_animator != null)
            {
                _animator.SetBool("Move", true);
            }
            
            // Вычисляем направление движения (от текущей позиции к цели)
            Vector3 currentPos = transform.position;
            Vector3 targetPos = _targetPosition;
            currentPos.y = 0; // Игнорируем Y для вычисления направления
            targetPos.y = 0;
            
            Vector3 direction = (targetPos - currentPos).normalized;
            
            // Плавно поворачиваемся в направлении движения
            if (direction != Vector3.zero)
            {
                // Используем плавный поворот (Slerp) для более естественного движения
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                float rotationSpeed = 10f; // Скорость поворота
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
            }
            
            // Двигаемся к цели (используем скорость из данных, если доступна)
            float speed = _data != null && _data.moveSpeed > 0 ? _data.moveSpeed : 3f;
            Vector3 newPosition = Vector3.MoveTowards(transform.position, _targetPosition, speed * Time.deltaTime);
            
            // Проверяем, что новая позиция не выходит за пределы радиуса казармы
            if (_barracks != null && _barracks.Data != null)
            {
                float distanceToBarracks = Vector3.Distance(newPosition, _barracks.transform.position);
                if (distanceToBarracks > _barracks.Data.range)
                {
                    // Новая позиция вне радиуса, возвращаемся домой
                    _targetPosition = _homePosition;
                    newPosition = Vector3.MoveTowards(transform.position, _homePosition, speed * Time.deltaTime);
                }
            }
            
            transform.position = newPosition;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_isDead || _isDying || _data == null)
        {
            return;
        }
        
        // Не захватываем врагов во время движения к позиции
        if (_isMovingToPosition)
        {
            return;
        }
        
        // Проверяем по тегу "Enemy" или по компоненту Enemy
        Enemy enemy = null;
        if (other.CompareTag("Enemy"))
        {
            enemy = other.GetComponent<Enemy>();
        }
        else
        {
            // Если тег не установлен, проверяем по компоненту
            enemy = other.GetComponent<Enemy>();
        }
        
        if (enemy != null && !enemy.IsDead && enemy.gameObject.activeInHierarchy)
        {
            // Проверяем расстояние до врага (используем любой коллайдер, но проверяем расстояние)
            float distanceToEnemy = Vector3.Distance(transform.position, enemy.transform.position);
            
            // Если враг в радиусе обнаружения и у нас еще нет цели или текущая цель невалидна
            if (distanceToEnemy <= _data.detectionRange)
            {
                if (_targetEnemy == null || !_targetEnemy.gameObject.activeInHierarchy || _targetEnemy.IsDead)
                {
                    // Очищаем старую цель, если она была
                    if (_targetEnemy != null && _targetEnemy.BlockingSoldier == this)
                    {
                        _targetEnemy.ReleaseBlock();
                    }
                    
                    _targetEnemy = enemy;
                    // Сбрасываем таймер атаки, чтобы солдат мог атаковать сразу
                    _attackTimer = 0f;
                    // Сбрасываем таймер атаки врага используя настраиваемый интервал из EnemyData
                    float attackInterval = enemy.Data.attackInterval > 0 ? enemy.Data.attackInterval : 1f;
                    _enemyAttackTimer = attackInterval;
                }
            }
        }
    }

    private void OnTriggerExit(Collider other)
    {
        if (other.CompareTag("Enemy"))
        {
            Enemy enemy = other.GetComponent<Enemy>();
            if (enemy == _targetEnemy)
            {
                // Проверяем расстояние до врага
                float distanceToEnemy = Vector3.Distance(transform.position, enemy.transform.position);
                
                // Если враг вышел из радиуса обнаружения, возвращаемся домой
                if (distanceToEnemy > _data.detectionRange)
                {
                    ReturnHome();
                }
            }
        }
    }
    
    /// <summary>
    /// Обрабатывает движение к врагу
    /// </summary>
    private void HandleMovementToEnemy()
    {
        if (_targetEnemy == null || !_targetEnemy.gameObject.activeInHierarchy)
        {
            ReturnHome();
            return;
        }
        
        // Проверяем, не ушли ли мы слишком далеко от казармы
        if (_barracks != null && !IsWithinBarracksRange())
        {
            ReturnHome();
            return;
        }
        
        float distanceToEnemy = Vector3.Distance(transform.position, _targetEnemy.transform.position);
        
        // Если враг в радиусе атаки, останавливаемся
        if (distanceToEnemy <= _data.attackRange)
        {
            _isMovingToEnemy = false;
            // Выключаем анимацию движения
            if (_animator != null)
            {
                _animator.SetBool("Move", false);
            }
            return;
        }
        
        // Если враг вышел из радиуса обнаружения, возвращаемся домой
        if (distanceToEnemy > _data.detectionRange)
        {
            ReturnHome();
            return;
        }
        
        // Включаем анимацию движения
        if (_animator != null)
        {
            _animator.SetBool("Move", true);
        }
        
        // Двигаемся к врагу
        Vector3 direction = (_targetEnemy.transform.position - transform.position).normalized;
        direction.y = 0;
        
        // Поворачиваемся в направлении движения
        if (direction != Vector3.zero)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            float rotationSpeed = 10f;
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
        }
        
        // Двигаемся к врагу
        float speed = _data != null && _data.moveSpeed > 0 ? _data.moveSpeed : 3f;
        Vector3 newPosition = Vector3.MoveTowards(transform.position, _targetEnemy.transform.position, speed * Time.deltaTime);
        
        // Проверяем, что новая позиция не выходит за пределы радиуса казармы
        if (_barracks != null && _barracks.Data != null)
        {
            float distanceToBarracks = Vector3.Distance(newPosition, _barracks.transform.position);
            if (distanceToBarracks > _barracks.Data.range)
            {
                // Новая позиция вне радиуса, возвращаемся домой
                ReturnHome();
                return;
            }
        }
        
        transform.position = newPosition;
    }
    
    /// <summary>
    /// Возвращает солдата на домашнюю позицию
    /// </summary>
    private void ReturnHome()
    {
        if (_targetEnemy != null)
        {
            // Освобождаем врага только если мы его блокировали
            if (_targetEnemy.BlockingSoldier == this)
            {
                _targetEnemy.ReleaseBlock();
            }
            _targetEnemy = null;
        }
        
        _isMovingToEnemy = false;
        
        // Возвращаемся на домашнюю позицию
        if (Vector3.Distance(transform.position, _homePosition) > 0.1f)
        {
            _targetPosition = _homePosition;
            _isMovingToPosition = true;
            // Включаем анимацию движения при возврате домой
            if (_animator != null)
            {
                _animator.SetBool("Move", true);
            }
            // Отключаем коллайдеры во время движения
            if (_attackRangeCollider != null)
            {
                _attackRangeCollider.enabled = false;
            }
            if (_detectionCollider != null)
            {
                _detectionCollider.enabled = false;
            }
        }
        else
        {
            // Уже дома, выключаем анимацию движения
            if (_animator != null)
            {
                _animator.SetBool("Move", false);
            }
            // Включаем коллайдеры
            if (_attackRangeCollider != null)
            {
                _attackRangeCollider.enabled = true;
            }
            if (_detectionCollider != null)
            {
                _detectionCollider.enabled = true;
            }
        }
    }

    /// <summary>
    /// Атакует текущую цель
    /// </summary>
    private void Attack()
    {
        if (_targetEnemy == null || !_targetEnemy.gameObject.activeInHierarchy)
        {
            return;
        }
        AudioManager.Instance.PlaySwordSlash();
        // Наносим урон
        _targetEnemy.TakeDamage(_data.damage);
        
        // Воспроизводим звук атаки
        if (_data.attackClip != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayShoot(_data.attackClip);
        }
        
        // Запускаем анимацию атаки
        if (_animator != null)
        {
            _animator.SetTrigger("Attack");
        }
    }

    /// <summary>
    /// Получает урон
    /// </summary>
    public void TakeDamage(float damage)
    {
        if (_isDead)
        {
            return;
        }
        
        // Применяем броню, если она есть
        if (_data != null && _data.armor > 0f)
        {
            float armorMultiplier = 1f - (_data.armor / 100f);
            damage = damage * armorMultiplier;
        }
        
        _currentHealth -= damage;
        _currentHealth = Mathf.Max(0, _currentHealth);
        
        // Обновляем слайдер здоровья
        UpdateHealthBar();
        
        if (_currentHealth <= 0)
        {
            Die();
        }
    }
    
    /// <summary>
    /// Обновляет слайдер здоровья
    /// </summary>
    private void UpdateHealthBar()
    {
        if (_healthBar == null)
        {
            return;
        }
        
        // Вычисляем процент здоровья (0 при смерти, 1 при полной жизни)
        float healthPercent = _data != null && _data.health > 0 ? _currentHealth / _data.health : 0f;
        healthPercent = Mathf.Clamp01(healthPercent);
        
        // Обновляем scale по X
        Vector3 scale = _healthBarOriginalScale;
        scale.x = healthPercent * _healthBarOriginalScale.x;
        _healthBar.localScale = scale;
    }

    /// <summary>
    /// Смерть солдата
    /// </summary>
    private void Die()
    {
        if (_isDead || _isDying)
        {
            return;
        }
        
        _isDead = true;
        _isDying = true; // Входим в состояние "умирает"
        
        // Освобождаем заблокированного врага при смерти
        if (_targetEnemy != null)
        {
            _targetEnemy.ReleaseBlock();
            _targetEnemy = null;
        }
        
        // Освобождаем атакующего врага при смерти
        if (_attackingEnemy != null)
        {
            _attackingEnemy = null;
        }
        
        // Отключаем коллайдер атаки, чтобы солдат больше не мог атаковать
        if (_attackRangeCollider != null)
        {
            _attackRangeCollider.enabled = false;
        }
        
        // Воспроизводим звук смерти
        if (_data.deathClip != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayDeath(_data.deathClip);
        }
        
        // Запускаем анимацию смерти (триггер)
        if (_animator != null)
        {
            _animator.SetTrigger("Die");
        }
        
        // Уведомляем о смерти
        OnSoldierDeath?.Invoke(this);
        
        // Деактивируем через 2 секунды (солдат существует, но не наносит урон)
        StartCoroutine(DeactivateAfterDelay(2f));
    }

    private System.Collections.IEnumerator DeactivateAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        // Перед деактивацией убеждаемся, что враг освобожден
        if (_targetEnemy != null)
        {
            _targetEnemy.ReleaseBlock();
            _targetEnemy = null;
        }
        gameObject.SetActive(false);
    }
    
    /// <summary>
    /// Включает анимацию движения с небольшой задержкой (для первого перемещения)
    /// </summary>
    private System.Collections.IEnumerator EnableMoveAnimationDelayed()
    {
        // Ждем один кадр, чтобы аниматор успел инициализироваться
        yield return null;
        
        if (_animator != null && _isMovingToPosition)
        {
            _animator.SetBool("Move", true);
        }
    }

    private void HandleEnemyDestroyed(Enemy enemy)
    {
        if (enemy == _targetEnemy)
        {
            // Враг уже освобожден при смерти, просто очищаем ссылку
            _targetEnemy = null;
        }
        
        if (enemy == _attackingEnemy)
        {
            // Враг, который атаковал этого солдата, уничтожен
            _attackingEnemy = null;
        }
    }
    
    /// <summary>
    /// Устанавливает врага, который атакует этого солдата
    /// </summary>
    public void SetAttackingEnemy(Enemy enemy)
    {
        _attackingEnemy = enemy;
    }
    
    /// <summary>
    /// Освобождает врага, который атаковал этого солдата
    /// </summary>
    public void ReleaseAttackingEnemy()
    {
        _attackingEnemy = null;
    }

    /// <summary>
    /// Поворачивает солдата в направлении пути
    /// </summary>
    private void LookAtPathDirection()
    {
        if (_path == null || _path.wayPoints == null || _path.wayPoints.Length < 2)
        {
            return;
        }
        
        // Находим ближайшую точку пути
        int nearestWaypointIndex = FindNearestWaypoint();
        if (nearestWaypointIndex < 0 || nearestWaypointIndex >= _path.wayPoints.Length - 1)
        {
            return;
        }
        
        // Смотрим в направлении следующей точки пути
        Vector3 currentWaypoint = _path.wayPoints[nearestWaypointIndex].transform.position;
        Vector3 nextWaypoint = _path.wayPoints[nearestWaypointIndex + 1].transform.position;
        Vector3 direction = (nextWaypoint - currentWaypoint).normalized;
        direction.y = 0;
        
        if (direction != Vector3.zero)
        {
            transform.rotation = Quaternion.LookRotation(direction);
        }
    }

    /// <summary>
    /// Находит индекс ближайшей точки пути
    /// </summary>
    private int FindNearestWaypoint()
    {
        if (_path == null || _path.wayPoints == null || _path.wayPoints.Length == 0)
        {
            return -1;
        }
        
        int nearestIndex = 0;
        float nearestDistance = Vector3.Distance(transform.position, _path.wayPoints[0].transform.position);
        
        for (int i = 1; i < _path.wayPoints.Length; i++)
        {
            float distance = Vector3.Distance(transform.position, _path.wayPoints[i].transform.position);
            if (distance < nearestDistance)
            {
                nearestDistance = distance;
                nearestIndex = i;
            }
        }
        
        return nearestIndex;
    }
    
    /// <summary>
    /// Проверяет, находится ли солдат в пределах радиуса казармы
    /// </summary>
    private bool IsWithinBarracksRange()
    {
        if (_barracks == null || _barracks.Data == null)
        {
            return true; // Если нет казармы, разрешаем движение
        }
        
        float distanceToBarracks = Vector3.Distance(transform.position, _barracks.transform.position);
        return distanceToBarracks <= _barracks.Data.range;
    }
    
    /// <summary>
    /// Периодически проверяет наличие врагов рядом и начинает атаку при необходимости
    /// </summary>
    private void CheckForNearbyEnemies()
    {
        if (_isDead || _isDying || _data == null || _isMovingToPosition)
        {
            return; // Мертв, умирает или движется к позиции
        }
        
        // Проверяем текущую цель - если она невалидна, очищаем
        if (_targetEnemy != null)
        {
            if (!_targetEnemy.gameObject.activeInHierarchy || _targetEnemy.IsDead)
            {
                // Текущая цель невалидна, очищаем
                if (_targetEnemy.BlockingSoldier == this)
                {
                    _targetEnemy.ReleaseBlock();
                }
                _targetEnemy = null;
            }
            else
            {
                // Цель валидна, не ищем новую
                return;
            }
        }
        
        // Проверяем, не ушли ли мы слишком далеко от казармы перед поиском врагов
        if (_barracks != null && !IsWithinBarracksRange())
        {
            return; // Не ищем врагов, если мы вне радиуса казармы
        }
        
        // Используем OverlapSphere для поиска всех врагов в радиусе обнаружения
        float detectionRange = _data.detectionRange;
        Collider[] colliders = Physics.OverlapSphere(transform.position, detectionRange);
        
        Enemy closestEnemy = null;
        float closestDistance = float.MaxValue;
        
        foreach (Collider collider in colliders)
        {
            // Проверяем тег "Enemy"
            if (collider.CompareTag("Enemy"))
            {
                Enemy enemy = collider.GetComponent<Enemy>();
                if (enemy != null && !enemy.IsDead && enemy.gameObject.activeInHierarchy)
                {
                    float distance = Vector3.Distance(transform.position, enemy.transform.position);
                    if (distance <= detectionRange && distance < closestDistance)
                    {
                        closestEnemy = enemy;
                        closestDistance = distance;
                    }
                }
            }
            // Также проверяем по компоненту Enemy, если тег не установлен
            else
            {
                Enemy enemy = collider.GetComponent<Enemy>();
                if (enemy != null && !enemy.IsDead && enemy.gameObject.activeInHierarchy)
                {
                    float distance = Vector3.Distance(transform.position, enemy.transform.position);
                    if (distance <= detectionRange && distance < closestDistance)
                    {
                        closestEnemy = enemy;
                        closestDistance = distance;
                    }
                }
            }
        }
        
        // Если нашли врага, начинаем его атаковать
        if (closestEnemy != null)
        {
            // Проверяем, что враг находится в пределах радиуса казармы
            if (_barracks != null)
            {
                float distanceToBarracks = Vector3.Distance(closestEnemy.transform.position, _barracks.transform.position);
                if (distanceToBarracks > _barracks.Data.range)
                {
                    // Враг вне радиуса казармы, не атакуем его
                    return;
                }
            }
            
            _targetEnemy = closestEnemy;
            // Сбрасываем таймер атаки, чтобы солдат мог атаковать сразу
            _attackTimer = 0f;
            // Сбрасываем таймер атаки врага используя настраиваемый интервал из EnemyData
            float attackInterval = closestEnemy.Data.attackInterval > 0 ? closestEnemy.Data.attackInterval : 1f;
            _enemyAttackTimer = attackInterval;
        }
    }
}

