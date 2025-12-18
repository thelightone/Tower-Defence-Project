using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Класс героя - солдата, не привязанного к башне
/// </summary>
public class Hero : MonoBehaviour
{
    [SerializeField] private SoldierData _data;
    private float _currentHealth;
    private float _attackTimer;
    private Enemy _targetEnemy;
    private bool _isDead;
    private bool _isDying = false;
    private Animator _animator;
    private SphereCollider _attackRangeCollider;
    
    [SerializeField] private Transform _healthBar;
    private Vector3 _healthBarOriginalScale;
    
    [SerializeField] private Slider _healthSlider; // UI Slider для отображения здоровья
    
    [SerializeField] private GameObject _selectionIndicator; // Индикатор выделения
    private bool _isSelected = false;
    
    [SerializeField] private Image _respawnIndicator; // Индикатор воскрешения (Filled Image)
    
    private bool _isMovingToPosition = false;
    private bool _isMovingToEnemy = false;
    private Vector3 _targetPosition;
    private Vector3 _homePosition;
    
    private float _enemyAttackTimer = 0f;
    private SphereCollider _detectionCollider;
    private Enemy _attackingEnemy;
    private float _enemyCheckTimer = 0f;
    
    private Path _path;
    private float _formationUpdateTimer = 0f;
    private const float FORMATION_UPDATE_INTERVAL = 0.2f;
    private const float FORMATION_RANGE = 5f; // Радиус поиска других солдат для построения
    private const float FORMATION_SPACING = 1.5f; // Расстояние между солдатами в ряду
    
    public static event Action<Hero> OnHeroDeath;
    
    /// <summary>
    /// Данные героя
    /// </summary>
    public SoldierData Data => _data;
    
    /// <summary>
    /// Текущее здоровье
    /// </summary>
    public float CurrentHealth => _currentHealth;
    
    /// <summary>
    /// Максимальное здоровье
    /// </summary>
    public float MaxHealth => _data != null ? _data.health : 0f;
    
    /// <summary>
    /// Проверяет, мертв ли герой
    /// </summary>
    public bool IsDead => _isDead || _isDying;
    
    /// <summary>
    /// Проверяет, атакует ли этого героя какой-то враг
    /// </summary>
    public bool IsBeingAttacked => _attackingEnemy != null && _attackingEnemy.gameObject.activeInHierarchy && !_attackingEnemy.IsDead;
    
    /// <summary>
    /// Получает врага, который атакует этого героя
    /// </summary>
    public Enemy AttackingEnemy => _attackingEnemy;
    
    /// <summary>
    /// Получает домашнюю позицию героя
    /// </summary>
    public Vector3 HomePosition => _homePosition;
    
    /// <summary>
    /// Проверяет, выделен ли герой
    /// </summary>
    public bool IsSelected => _isSelected;
    
    /// <summary>
    /// Проверяет, двигается ли герой к позиции
    /// </summary>
    public bool IsMovingToPosition => _isMovingToPosition;
    
    /// <summary>
    /// Проверяет, двигается ли герой к врагу
    /// </summary>
    public bool IsMovingToEnemy => _isMovingToEnemy;
    
    /// <summary>
    /// Получает текущего целевого врага
    /// </summary>
    public Enemy TargetEnemy => _targetEnemy;
    
    /// <summary>
    /// Проверяет, атакует ли герой (находится в радиусе атаки врага)
    /// </summary>
    public bool IsAttacking
    {
        get
        {
            if (_targetEnemy == null || !_targetEnemy.gameObject.activeInHierarchy || _targetEnemy.IsDead)
            {
                return false;
            }
            float distanceToEnemy = Vector3.Distance(transform.position, _targetEnemy.transform.position);
            return distanceToEnemy <= _data.attackRange;
        }
    }

    private void Awake()
    {
        _animator = GetComponent<Animator>();
        
        if (_healthBar != null)
        {
            _healthBarOriginalScale = _healthBar.localScale;
        }
        
        // Инициализируем Slider, если он не установлен
        if (_healthSlider == null)
        {
            _healthSlider = GetComponentInChildren<Slider>();
        }
        
        // Настраиваем Slider, если он установлен
        if (_healthSlider != null)
        {
            _healthSlider.minValue = 0f;
            _healthSlider.maxValue = 1f;
            _healthSlider.value = 1f; // Начальное значение - полное здоровье
        }
        
        _attackRangeCollider = gameObject.AddComponent<SphereCollider>();
        _attackRangeCollider.isTrigger = true;
        _attackRangeCollider.enabled = false;
        
        _detectionCollider = gameObject.AddComponent<SphereCollider>();
        _detectionCollider.isTrigger = true;
        _detectionCollider.enabled = false;
        
        _path = FindFirstObjectByType<Path>();
        
        FindSelectionIndicator();
        
        // Инициализируем индикатор воскрешения
        if (_respawnIndicator == null)
        {
            // Пытаемся найти Image в дочерних объектах
            _respawnIndicator = GetComponentInChildren<Image>();
        }
        
        if (_respawnIndicator != null)
        {
            // Устанавливаем тип Filled, если еще не установлен
            if (_respawnIndicator.type != Image.Type.Filled)
            {
                _respawnIndicator.type = Image.Type.Filled;
            }
            
            // Инициализируем fillAmount на 0 (герой жив)
            _respawnIndicator.fillAmount = 0f;
            _respawnIndicator.gameObject.SetActive(false);
        }
    }
    
    /// <summary>
    /// Находит индикатор выделения среди дочерних объектов
    /// </summary>
    private void FindSelectionIndicator()
    {
        // Если индикатор уже установлен в Inspector, используем его
        if (_selectionIndicator != null)
        {
            _selectionIndicator.SetActive(false);
            return;
        }
        
        // Ищем дочерний объект с именем "ChooseIndicator" или "SelectionIndicator"
        Transform indicatorTransform = transform.Find("ChooseIndicator");
        if (indicatorTransform == null)
        {
            indicatorTransform = transform.Find("SelectionIndicator");
        }
        
        if (indicatorTransform != null)
        {
            _selectionIndicator = indicatorTransform.gameObject;
            _selectionIndicator.SetActive(false);
        }
    }
    
    /// <summary>
    /// Показывает индикатор выделения
    /// </summary>
    public void ShowSelectionIndicator()
    {
        if (_selectionIndicator == null)
        {
            FindSelectionIndicator();
        }
        
        if (_selectionIndicator != null)
        {
            _selectionIndicator.SetActive(true);
            _isSelected = true;
        }
    }
    
    /// <summary>
    /// Скрывает индикатор выделения
    /// </summary>
    public void HideSelectionIndicator()
    {
        if (_selectionIndicator != null)
        {
            _selectionIndicator.SetActive(false);
            _isSelected = false;
        }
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
        
        // Инициализируем здоровье, если данные уже установлены
        if (_data != null && _currentHealth <= 0)
        {
            _currentHealth = _data.health;
            UpdateHealthBar();
        }
        
        if (_animator == null)
        {
            _animator = GetComponent<Animator>();
        }
        
        if (_animator != null)
        {
            _animator.SetBool("Move", false);
        }
        
        // Убеждаемся, что индикатор найден и выключен
        if (_selectionIndicator == null)
        {
            FindSelectionIndicator();
        }
        else
        {
            _selectionIndicator.SetActive(false);
        }
        _isSelected = false;
    }

    private void OnDisable()
    {
        Enemy.OnEnemyDestroyed -= HandleEnemyDestroyed;
        // Скрываем индикатор при деактивации
        HideSelectionIndicator();
    }
    
    /// <summary>
    /// Инициализирует героя
    /// </summary>
    public void Initialize(SoldierData data, Vector3 spawnPosition)
    {
        if (data == null)
        {
            Debug.LogError("Hero: Cannot initialize with null SoldierData!");
            return;
        }
        
        _data = data;
        _currentHealth = _data.health;
        _isDead = false;
        _isDying = false;
        _attackTimer = 0f;
        _targetEnemy = null;
        
        if (_healthBar != null && _healthBarOriginalScale == Vector3.zero)
        {
            _healthBarOriginalScale = _healthBar.localScale;
        }
        
        if (_animator == null)
        {
            _animator = GetComponent<Animator>();
        }
        
        transform.position = spawnPosition;
        _targetPosition = spawnPosition;
        _homePosition = spawnPosition;
        _isMovingToPosition = false;
        
        UpdateHealthBar();
        
        if (_attackRangeCollider == null)
        {
            _attackRangeCollider = gameObject.AddComponent<SphereCollider>();
            _attackRangeCollider.isTrigger = true;
        }
        _attackRangeCollider.radius = _data.attackRange;
        _attackRangeCollider.enabled = true;
        
        if (_detectionCollider == null)
        {
            _detectionCollider = gameObject.AddComponent<SphereCollider>();
            _detectionCollider.isTrigger = true;
        }
        _detectionCollider.radius = _data.detectionRange;
        _detectionCollider.enabled = true;
        
        // Убеждаемся, что существующий CapsuleCollider не является триггером (для кликов)
        CapsuleCollider existingCollider = GetComponent<CapsuleCollider>();
        if (existingCollider != null)
        {
            existingCollider.isTrigger = false;
            existingCollider.enabled = true;
        }
    }

    private void Update()
    {
        if (_data == null)
        {
            return;
        }
        
        if (_isDying)
        {
            return;
        }
        
        if (_isDead)
        {
            return;
        }
        
        if (_isMovingToPosition)
        {
            HandleMovementToPosition();
            return;
        }
        
        if (_isMovingToEnemy)
        {
            HandleMovementToEnemy();
        }
        
        _enemyCheckTimer -= Time.deltaTime;
        if (_enemyCheckTimer <= 0f)
        {
            CheckForNearbyEnemies();
            _enemyCheckTimer = 0.2f;
        }
        
        if (_targetEnemy != null && _targetEnemy.IsBlocked && _targetEnemy.BlockingHero == this)
        {
            HandleEnemyDamage();
        }
        
        _attackTimer -= Time.deltaTime;
        
        bool isAttacking = false;
        
        if (_targetEnemy != null && _targetEnemy.gameObject.activeInHierarchy && !_targetEnemy.IsDead)
        {
            float distanceToEnemy = Vector3.Distance(transform.position, _targetEnemy.transform.position);
            
            if (distanceToEnemy > _data.detectionRange)
            {
                ReturnHome();
            }
            else if (distanceToEnemy <= _data.attackRange)
            {
                isAttacking = true;
                _isMovingToEnemy = false;
                
                if (_animator != null)
                {
                    _animator.SetBool("Move", false);
                }
                
                if (!_targetEnemy.IsBlocked)
                {
                    _targetEnemy.Block(this);
                }
                
                Vector3 direction = (_targetEnemy.transform.position - transform.position).normalized;
                direction.y = 0;
                if (direction != Vector3.zero)
                {
                    transform.rotation = Quaternion.LookRotation(direction);
                }
                
                if (_attackTimer <= 0f)
                {
                    Attack();
                    _attackTimer = _data.attackInterval;
                }
            }
            else
            {
                if (!_isMovingToEnemy)
                {
                    _isMovingToEnemy = true;
                }
            }
        }
        else if (_targetEnemy != null)
        {
            if (_targetEnemy.BlockingHero == this)
            {
                _targetEnemy.ReleaseBlock();
            }
            _targetEnemy = null;
            ReturnHome();
        }
        
        // Выстраивание в ряд перпендикулярно path, когда не атакуем
        if (!isAttacking && !_isMovingToPosition && !_isMovingToEnemy)
        {
            _formationUpdateTimer -= Time.deltaTime;
            if (_formationUpdateTimer <= 0f)
            {
                UpdateFormation();
                _formationUpdateTimer = FORMATION_UPDATE_INTERVAL;
            }
        }
    }
    
    private void HandleEnemyDamage()
    {
        if (_targetEnemy == null || !_targetEnemy.gameObject.activeInHierarchy)
        {
            return;
        }
        
        _enemyAttackTimer -= Time.deltaTime;
        
        if (_enemyAttackTimer <= 0f)
        {
            int battleDamage = _targetEnemy.Data.battleDamage;
            if (battleDamage > 0)
            {
                _targetEnemy.AttackSoldier();
                TakeDamage(battleDamage);
            }
            
            float attackInterval = _targetEnemy.Data.attackInterval > 0 ? _targetEnemy.Data.attackInterval : 1f;
            _enemyAttackTimer = attackInterval;
        }
    }
    
    /// <summary>
    /// Перемещает героя в указанную позицию
    /// </summary>
    public void MoveToPosition(Vector3 newPosition)
    {
        // Устанавливаем высоту точки пути всегда равной 1
        newPosition.y = 1f;
        _targetPosition = newPosition;
        _homePosition = newPosition;
        _isMovingToPosition = true;
        _isMovingToEnemy = false;
        
        if (_targetEnemy != null)
        {
            if (_targetEnemy.BlockingHero == this)
            {
                _targetEnemy.ReleaseBlock();
            }
            _targetEnemy = null;
        }
        
        if (_attackRangeCollider != null)
        {
            _attackRangeCollider.enabled = false;
        }
        if (_detectionCollider != null)
        {
            _detectionCollider.enabled = false;
        }
    }
    
    private void HandleMovementToPosition()
    {
        if (_targetPosition == Vector3.zero)
        {
            _isMovingToPosition = false;
            if (_animator != null)
            {
                _animator.SetBool("Move", false);
            }
            return;
        }
        
        float distanceToTarget = Vector3.Distance(transform.position, _targetPosition);
        
        if (distanceToTarget < 0.1f)
        {
            transform.position = _targetPosition;
            _isMovingToPosition = false;
            
            if (_animator != null)
            {
                _animator.SetBool("Move", false);
            }
            
            if (_attackRangeCollider != null)
            {
                _attackRangeCollider.enabled = true;
            }
            if (_detectionCollider != null)
            {
                _detectionCollider.enabled = true;
            }
            
            // Выключаем индикатор выделения при достижении цели
            HideSelectionIndicator();
        }
        else
        {
            if (_animator != null)
            {
                _animator.SetBool("Move", true);
            }
            
            Vector3 currentPos = transform.position;
            Vector3 targetPos = _targetPosition;
            currentPos.y = 0;
            targetPos.y = 0;
            
            Vector3 direction = (targetPos - currentPos).normalized;
            
            if (direction != Vector3.zero)
            {
                Quaternion targetRotation = Quaternion.LookRotation(direction);
                float rotationSpeed = 10f;
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
            }
            
            float speed = _data != null && _data.moveSpeed > 0 ? _data.moveSpeed : 3f;
            transform.position = Vector3.MoveTowards(transform.position, _targetPosition, speed * Time.deltaTime);
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        if (_isDead || _isDying || _data == null)
        {
            return;
        }
        
        if (_isMovingToPosition)
        {
            return;
        }
        
        Enemy enemy = null;
        if (other.CompareTag("Enemy"))
        {
            enemy = other.GetComponent<Enemy>();
        }
        else
        {
            enemy = other.GetComponent<Enemy>();
        }
        
        if (enemy != null && !enemy.IsDead && enemy.gameObject.activeInHierarchy)
        {
            float distanceToEnemy = Vector3.Distance(transform.position, enemy.transform.position);
            
            if (distanceToEnemy <= _data.detectionRange)
            {
                if (_targetEnemy == null || !_targetEnemy.gameObject.activeInHierarchy || _targetEnemy.IsDead)
                {
                    if (_targetEnemy != null && _targetEnemy.BlockingHero == this)
                    {
                        _targetEnemy.ReleaseBlock();
                    }
                    
                    _targetEnemy = enemy;
                    _attackTimer = 0f;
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
                float distanceToEnemy = Vector3.Distance(transform.position, enemy.transform.position);
                
                if (distanceToEnemy > _data.detectionRange)
                {
                    ReturnHome();
                }
            }
        }
    }
    
    private void HandleMovementToEnemy()
    {
        if (_targetEnemy == null || !_targetEnemy.gameObject.activeInHierarchy)
        {
            ReturnHome();
            return;
        }
        
        float distanceToEnemy = Vector3.Distance(transform.position, _targetEnemy.transform.position);
        
        if (distanceToEnemy <= _data.attackRange)
        {
            _isMovingToEnemy = false;
            if (_animator != null)
            {
                _animator.SetBool("Move", false);
            }
            return;
        }
        
        if (distanceToEnemy > _data.detectionRange)
        {
            ReturnHome();
            return;
        }
        
        if (_animator != null)
        {
            _animator.SetBool("Move", true);
        }
        
        Vector3 direction = (_targetEnemy.transform.position - transform.position).normalized;
        direction.y = 0;
        
        if (direction != Vector3.zero)
        {
            Quaternion targetRotation = Quaternion.LookRotation(direction);
            float rotationSpeed = 10f;
            transform.rotation = Quaternion.Slerp(transform.rotation, targetRotation, rotationSpeed * Time.deltaTime);
        }
        
        float speed = _data != null && _data.moveSpeed > 0 ? _data.moveSpeed : 3f;
        transform.position = Vector3.MoveTowards(transform.position, _targetEnemy.transform.position, speed * Time.deltaTime);
    }
    
    private void ReturnHome()
    {
        if (_targetEnemy != null)
        {
            if (_targetEnemy.BlockingHero == this)
            {
                _targetEnemy.ReleaseBlock();
            }
            _targetEnemy = null;
        }
        
        _isMovingToEnemy = false;
        
        if (Vector3.Distance(transform.position, _homePosition) > 0.1f)
        {
            _targetPosition = _homePosition;
            _isMovingToPosition = true;
            if (_animator != null)
            {
                _animator.SetBool("Move", true);
            }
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
            if (_animator != null)
            {
                _animator.SetBool("Move", false);
            }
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

    private void Attack()
    {
        if (_targetEnemy == null || !_targetEnemy.gameObject.activeInHierarchy)
        {
            return;
        }
        AudioManager.Instance.PlaySwordSlash();
        _targetEnemy.TakeDamage(_data.damage);
        
        if (_data.attackClip != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayShoot(_data.attackClip);
        }
        
        if (_animator != null)
        {
            _animator.SetTrigger("Attack");
        }
    }
    
    public void TakeDamage(float damage)
    {
        if (_isDead)
        {
            return;
        }
        
        if (_data != null && _data.armor > 0f)
        {
            float armorMultiplier = 1f - (_data.armor / 100f);
            damage = damage * armorMultiplier;
        }
        
        _currentHealth -= damage;
        _currentHealth = Mathf.Max(0, _currentHealth);
        
        UpdateHealthBar();
        
        if (_currentHealth <= 0)
        {
            Die();
        }
    }
    
    private void UpdateHealthBar()
    {
        float healthPercent = _data != null && _data.health > 0 ? _currentHealth / _data.health : 0f;
        healthPercent = Mathf.Clamp01(healthPercent);
        
        // Обновляем Slider, если он установлен
        if (_healthSlider != null)
        {
            _healthSlider.value = healthPercent;
        }
        
        // Обновляем старый способ через Transform scale (для обратной совместимости)
        if (_healthBar != null)
        {
            Vector3 scale = _healthBarOriginalScale;
            scale.x = healthPercent * _healthBarOriginalScale.x;
            _healthBar.localScale = scale;
        }
    }

    private void Die()
    {
        if (_isDead || _isDying)
        {
            return;
        }
        
        _isDead = true;
        _isDying = true;
        
        // Скрываем индикатор выделения при смерти
        HideSelectionIndicator();
        
        if (_targetEnemy != null)
        {
            _targetEnemy.ReleaseBlock();
            _targetEnemy = null;
        }
        
        if (_attackingEnemy != null)
        {
            _attackingEnemy = null;
        }
        
        if (_attackRangeCollider != null)
        {
            _attackRangeCollider.enabled = false;
        }
        
        if (_data.deathClip != null && AudioManager.Instance != null)
        {
            AudioManager.Instance.PlayDeath(_data.deathClip);
        }
        
        if (_animator != null)
        {
            _animator.SetBool("Die", true);
        }
        
        OnHeroDeath?.Invoke(this);
        
        // Устанавливаем индикатор воскрешения на 1 (полностью заполнен)
        if (_respawnIndicator != null)
        {
            _respawnIndicator.fillAmount = 1f;
            _respawnIndicator.gameObject.SetActive(true);
        }
        
        // Запускаем корутину для возрождения через 30 секунд
        StartCoroutine(RespawnAfterDelay(30f));
    }

    /// <summary>
    /// Возрождает героя после задержки
    /// </summary>
    private System.Collections.IEnumerator RespawnAfterDelay(float delay)
    {
        // Ждем 2 секунды перед деактивацией (для анимации смерти)
        yield return new WaitForSeconds(2f);
        
        // Деактивируем героя на время возрождения
        if (_targetEnemy != null)
        {
            _targetEnemy.ReleaseBlock();
            _targetEnemy = null;
        }
        
        // Постепенно уменьшаем индикатор воскрешения от 1 до 0 за оставшееся время
        float remainingTime = delay - 2f;
        float elapsedTime = 0f;
        
        while (elapsedTime < remainingTime)
        {
            elapsedTime += Time.deltaTime;
            float progress = elapsedTime / remainingTime;
            float fillAmount = 1f - progress; // От 1 до 0
            
            if (_respawnIndicator != null)
            {
                _respawnIndicator.fillAmount = Mathf.Clamp01(fillAmount);
            }
            
            yield return null;
        }
        
        // Убеждаемся, что индикатор на 0
        if (_respawnIndicator != null)
        {
            _respawnIndicator.fillAmount = 0f;
            _respawnIndicator.gameObject.SetActive(false);
        }
        
        // Возрождаем героя
        Respawn();
    }
    
    /// <summary>
    /// Возрождает героя
    /// </summary>
    private void Respawn()
    {
        if (_data == null)
        {
            return;
        }

        AudioManager.Instance.PlayRevive();

        // Восстанавливаем здоровье
        _currentHealth = _data.health;
        _isDead = false;
        _isDying = false;
        
        // Сбрасываем таймеры
        _attackTimer = 0f;
        _enemyAttackTimer = 0f;
        _enemyCheckTimer = 0f;
        
        // Очищаем цели
        _targetEnemy = null;
        _attackingEnemy = null;
        
        // Сбрасываем флаги движения
        _isMovingToPosition = false;
        _isMovingToEnemy = false;
        
        // Обновляем здоровье
        UpdateHealthBar();
        
        // Включаем коллайдеры
        if (_attackRangeCollider != null)
        {
            _attackRangeCollider.enabled = true;
        }
        if (_detectionCollider != null)
        {
            _detectionCollider.enabled = true;
        }
        
        // Убеждаемся, что CapsuleCollider включен
        CapsuleCollider existingCollider = GetComponent<CapsuleCollider>();
        if (existingCollider != null)
        {
            existingCollider.enabled = true;
        }
        
        // Сбрасываем анимации
        if (_animator != null)
        {
            _animator.SetBool("Move", false);
            _animator.SetBool("Die", false);
        }
        
        // Скрываем индикатор выделения
        HideSelectionIndicator();
        
        // Скрываем индикатор воскрешения
        if (_respawnIndicator != null)
        {
            _respawnIndicator.fillAmount = 0f;
            _respawnIndicator.gameObject.SetActive(false);
        }
    }

    private void HandleEnemyDestroyed(Enemy enemy)
    {
        if (enemy == _targetEnemy)
        {
            _targetEnemy = null;
        }
        
        if (enemy == _attackingEnemy)
        {
            _attackingEnemy = null;
        }
    }
    
    public void SetAttackingEnemy(Enemy enemy)
    {
        _attackingEnemy = enemy;
    }
    
    public void ReleaseAttackingEnemy()
    {
        _attackingEnemy = null;
    }
    
    private void CheckForNearbyEnemies()
    {
        if (_isDead || _isDying || _data == null || _isMovingToPosition)
        {
            return;
        }
        
        if (_targetEnemy != null)
        {
            if (!_targetEnemy.gameObject.activeInHierarchy || _targetEnemy.IsDead)
            {
                if (_targetEnemy.BlockingHero == this)
                {
                    _targetEnemy.ReleaseBlock();
                }
                _targetEnemy = null;
            }
            else
            {
                return;
            }
        }
        
        float detectionRange = _data.detectionRange;
        Collider[] colliders = Physics.OverlapSphere(transform.position, detectionRange);
        
        Enemy closestEnemy = null;
        float closestDistance = float.MaxValue;
        
        foreach (Collider collider in colliders)
        {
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
        
        if (closestEnemy != null)
        {
            _targetEnemy = closestEnemy;
            _attackTimer = 0f;
            float attackInterval = closestEnemy.Data.attackInterval > 0 ? closestEnemy.Data.attackInterval : 1f;
            _enemyAttackTimer = attackInterval;
        }
    }
    
    /// <summary>
    /// Обновляет построение солдат в ряд перпендикулярно path
    /// </summary>
    private void UpdateFormation()
    {
        if (_path == null)
        {
            _path = FindFirstObjectByType<Path>();
        }
        
        if (_path == null || _path.wayPoints == null || _path.wayPoints.Length < 2)
        {
            return;
        }
        
        // Находим всех активных героев рядом
        Hero[] allHeroes = FindObjectsByType<Hero>(FindObjectsSortMode.None);
        List<Hero> nearbyHeroes = new List<Hero>();
        
        foreach (Hero hero in allHeroes)
        {
            if (hero == this || hero.IsDead || hero.gameObject == null || !hero.gameObject.activeInHierarchy)
            {
                continue;
            }
            
            // Пропускаем атакующих героев
            if (hero.IsAttacking)
            {
                continue;
            }
            
            float distance = Vector3.Distance(transform.position, hero.transform.position);
            if (distance <= FORMATION_RANGE)
            {
                nearbyHeroes.Add(hero);
            }
        }
        
        if (nearbyHeroes.Count == 0)
        {
            return;
        }
        
        // Добавляем себя в список для построения
        nearbyHeroes.Add(this);
        
        // Находим центр группы
        Vector3 centerPosition = Vector3.zero;
        foreach (Hero hero in nearbyHeroes)
        {
            centerPosition += hero.transform.position;
        }
        centerPosition /= nearbyHeroes.Count;
        
        // Получаем направление path в центре группы
        Vector3 pathDirection = GetPathDirectionAtPoint(centerPosition);
        if (pathDirection == Vector3.zero)
        {
            return;
        }
        
        // Вычисляем перпендикулярное направление
        Vector3 perpendicular = Vector3.Cross(pathDirection, Vector3.up).normalized;
        
        // Сортируем героев по расстоянию от центра вдоль перпендикуляра
        nearbyHeroes.Sort((a, b) =>
        {
            Vector3 aOffset = a.transform.position - centerPosition;
            Vector3 bOffset = b.transform.position - centerPosition;
            float aProjection = Vector3.Dot(aOffset, perpendicular);
            float bProjection = Vector3.Dot(bOffset, perpendicular);
            return aProjection.CompareTo(bProjection);
        });
        
        // Выстраиваем героев в ряд
        int count = nearbyHeroes.Count;
        for (int i = 0; i < count; i++)
        {
            Hero hero = nearbyHeroes[i];
            if (hero == null || hero.IsDead || hero.gameObject == null || !hero.gameObject.activeInHierarchy)
            {
                continue;
            }
            
            // Пропускаем героев, которые атакуют
            if (hero.IsAttacking)
            {
                continue;
            }
            
            // Вычисляем позицию в ряду
            float offset = (i - (count - 1) / 2f) * FORMATION_SPACING;
            Vector3 targetPosition = centerPosition + perpendicular * offset;
            
            // Проецируем позицию на path для сохранения правильной высоты
            Vector3 projectedPosition = GetNearestPointOnPath(targetPosition);
            
            // Плавно перемещаем героя к позиции в ряду (только если он не двигается к врагу или к позиции)
            if (!hero.IsMovingToEnemy && !hero.IsMovingToPosition)
            {
                float distanceToTarget = Vector3.Distance(hero.transform.position, projectedPosition);
                if (distanceToTarget > 0.1f)
                {
                    float speed = hero.Data != null && hero.Data.moveSpeed > 0 ? hero.Data.moveSpeed * 0.5f : 1.5f;
                    float moveDistance = speed * FORMATION_UPDATE_INTERVAL;
                    hero.transform.position = Vector3.MoveTowards(hero.transform.position, projectedPosition, moveDistance);
                    
                    // Поворачиваем героя перпендикулярно path
                    if (perpendicular != Vector3.zero)
                    {
                        Quaternion targetRotation = Quaternion.LookRotation(perpendicular);
                        float rotationSpeed = 10f;
                        hero.transform.rotation = Quaternion.Slerp(hero.transform.rotation, targetRotation, rotationSpeed * FORMATION_UPDATE_INTERVAL);
                    }
                }
            }
        }
    }
    
    /// <summary>
    /// Получает направление path в указанной точке
    /// </summary>
    private Vector3 GetPathDirectionAtPoint(Vector3 point)
    {
        if (_path == null || _path.wayPoints == null || _path.wayPoints.Length < 2)
        {
            return Vector3.forward;
        }
        
        // Находим ближайший сегмент
        float minDistance = float.MaxValue;
        int nearestSegmentIndex = 0;
        
        for (int i = 0; i < _path.wayPoints.Length - 1; i++)
        {
            if (_path.wayPoints[i] == null || _path.wayPoints[i + 1] == null)
            {
                continue;
            }
            
            Vector3 start = _path.wayPoints[i].transform.position;
            Vector3 end = _path.wayPoints[i + 1].transform.position;
            Vector3 segmentDirection = (end - start).normalized;
            Vector3 toPoint = point - start;
            float projection = Vector3.Dot(toPoint, segmentDirection);
            projection = Mathf.Clamp(projection, 0f, Vector3.Distance(start, end));
            
            Vector3 pointOnSegment = start + segmentDirection * projection;
            float distance = Vector3.Distance(point, pointOnSegment);
            
            if (distance < minDistance)
            {
                minDistance = distance;
                nearestSegmentIndex = i;
            }
        }
        
        // Возвращаем направление найденного сегмента
        if (nearestSegmentIndex < _path.wayPoints.Length - 1)
        {
            Vector3 start = _path.wayPoints[nearestSegmentIndex].transform.position;
            Vector3 end = _path.wayPoints[nearestSegmentIndex + 1].transform.position;
            Vector3 direction = (end - start).normalized;
            direction.y = 0;
            return direction.normalized;
        }
        
        return Vector3.forward;
    }
    
    /// <summary>
    /// Находит ближайшую точку на path
    /// </summary>
    private Vector3 GetNearestPointOnPath(Vector3 point)
    {
        if (_path == null || _path.wayPoints == null || _path.wayPoints.Length < 2)
        {
            return point;
        }
        
        float minDistance = float.MaxValue;
        Vector3 nearestPoint = point;
        
        for (int i = 0; i < _path.wayPoints.Length - 1; i++)
        {
            if (_path.wayPoints[i] == null || _path.wayPoints[i + 1] == null)
            {
                continue;
            }
            
            Vector3 start = _path.wayPoints[i].transform.position;
            Vector3 end = _path.wayPoints[i + 1].transform.position;
            Vector3 segmentDirection = (end - start).normalized;
            Vector3 toPoint = point - start;
            float projection = Vector3.Dot(toPoint, segmentDirection);
            projection = Mathf.Clamp(projection, 0f, Vector3.Distance(start, end));
            
            Vector3 pointOnSegment = start + segmentDirection * projection;
            float distance = Vector3.Distance(point, pointOnSegment);
            
            if (distance < minDistance)
            {
                minDistance = distance;
                nearestPoint = pointOnSegment;
            }
        }
        
        return nearestPoint;
    }
}

