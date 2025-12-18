using System.Collections.Generic;
using UnityEngine;

public class Projectile : MonoBehaviour
{
    private TowerData _data;
    private Vector3 _shootDirection;
    private float _projectileDuration;

    // Для aimed типа
    private Enemy _targetEnemy;
    private bool _isAimed;
    private bool _targetLost;
    private Vector3 _startPosition;

    // Для explosive типа (граната)
    private bool _isExplosive;
    private Vector3 _explosiveTargetPosition;
    private float _explosiveFlightTime;
    private float _explosiveElapsedTime;
    private float _explosiveArcHeight;

    // Для regular типа (дуга + lerp к цели)
    private bool _isRegular;
    private Vector3 _regularTargetPosition;
    private Vector3 _regularLastKnownPosition;
    private float _regularArcHeight;
    private float _regularInitialDistance;
    private float _regularElapsedTime;
    private float _regularFlightTime;
    
    // Флаг для предотвращения двойного создания эффекта взрыва
    private bool _explosionEffectSpawned;
    
    // Флаг для предотвращения повторного нанесения урона
    private bool _damageDealt;

    private void OnEnable()
    {
        Enemy.OnEnemyDestroyed += HandleEnemyDestroyed;
    }

    private void OnDisable()
    {
        Enemy.OnEnemyDestroyed -= HandleEnemyDestroyed;
    }

    private void Start()
    {
        if (_data != null)
        {
            transform.localScale = Vector3.one * _data.projectileSize;
        }
    }

    void Update()
    {
        if (_projectileDuration <= 0)
        {
            gameObject.SetActive(false);
            return;
        }

        _projectileDuration -= Time.deltaTime;

        if (_isExplosive)
        {
            // Полет по дуге (граната)
            _explosiveElapsedTime += Time.deltaTime;
            float t = Mathf.Clamp01(_explosiveElapsedTime / _explosiveFlightTime);
            
            // Параболическая траектория
            Vector3 currentPos = Vector3.Lerp(_startPosition, _explosiveTargetPosition, t);
            // Добавляем высоту дуги (парабола)
            float arcHeight = _explosiveArcHeight * (4 * t * (1 - t));
            currentPos.y += arcHeight;
            
            transform.position = currentPos;
            
            // Если достигли цели, взрываемся
            if (t >= 1f)
            {
                Explode();
                gameObject.SetActive(false);
            }
        }
        else if (_isRegular)
        {
            // Regular: полет по дуге + lerp к цели
            Vector3 targetPosition;
            
            // Проверяем, жив ли враг
            if (_targetEnemy != null && _targetEnemy.gameObject.activeInHierarchy)
            {
                // Враг жив, обновляем целевую позицию
                targetPosition = _targetEnemy.transform.position;
                _regularLastKnownPosition = targetPosition;
            }
            else
            {
                // Враг умер, летим в последнюю известную позицию
                targetPosition = _regularLastKnownPosition;
            }
            
            // Обновляем целевую позицию
            _regularTargetPosition = targetPosition;
            
            // Вычисляем progress для дуги на основе времени полета
            _regularElapsedTime += Time.deltaTime;
            
            // Пересчитываем время полета если цель изменилась
            float currentDistance = Vector3.Distance(_startPosition, targetPosition);
            float currentFlightTime = currentDistance / _data.projectileSpeed;
            float progress = Mathf.Clamp01(_regularElapsedTime / Mathf.Max(currentFlightTime, 0.001f));
            
            // Вычисляем позицию на дуге между стартом и целью
            Vector3 basePosition = Vector3.Lerp(_startPosition, targetPosition, progress);
            
            // Вычисляем высоту дуги на основе текущего расстояния
            float currentArcHeight = Mathf.Clamp(currentDistance * 0.3f, 1f, 8f);
            
            // Добавляем высоту дуги (парабола) - максимальная высота в середине пути
            float arcHeight = currentArcHeight * (4 * progress * (1 - progress));
            basePosition.y += arcHeight;
            
            transform.position = basePosition;
        }
        else if (_isAimed && !_targetLost)
        {
            // Проверяем, жив ли враг
            if (_targetEnemy == null || !_targetEnemy.gameObject.activeInHierarchy)
            {
                // Враг умер, переключаемся на полет по прямой
                _targetLost = true;
                // Сохраняем текущее направление движения
                if (_shootDirection == Vector3.zero)
                {
                    _shootDirection = transform.forward;
                }
            }
            else
            {
                // Летим к врагу используя lerp
                Vector3 targetPosition = _targetEnemy.transform.position;
                Vector3 currentPosition = transform.position;
                Vector3 directionToTarget = targetPosition - currentPosition;
                float distanceToTarget = directionToTarget.magnitude;
                
                // Вычисляем t для lerp на основе скорости и расстояния
                float maxDistance = _data.projectileSpeed * Time.deltaTime;
                float t = Mathf.Clamp01(maxDistance / Mathf.Max(distanceToTarget, 0.001f));
                
                transform.position = Vector3.Lerp(currentPosition, targetPosition, t);
                
                // Обновляем направление для случая, если враг умрет
                if (directionToTarget.magnitude > 0.001f)
                {
                    _shootDirection = directionToTarget.normalized;
                }
            }
        }
        else
        {
            // Обычный полет по прямой
            transform.position += _shootDirection * _data.projectileSpeed * Time.deltaTime;
        }
    }

    private void OnTriggerEnter(Collider other)
    {
        // Explosive снаряды не наносят урон при столкновении
        if (_isExplosive)
        {
            return;
        }
        
        // Предотвращаем повторное нанесение урона
        if (_damageDealt)
        {
            return;
        }
        
        if (other.CompareTag("Enemy"))
        {
            Enemy enemy = other.GetComponent<Enemy>();
            
            // Для regular и aimed типов наносим урон только целевому врагу
            if (_isRegular || _isAimed)
            {
                if (enemy != _targetEnemy)
                {
                    return;
                }
            }
            
            bool isFromAimedTower = _data.projectileType == TowerData.ProjectileType.Aimed;
            enemy.TakeDamage(_data.damage, isFromAimedTower);
            _damageDealt = true;
            
            if (!_explosionEffectSpawned)
            {
                SpawnExplosionEffect();
                _explosionEffectSpawned = true;
            }
            
            gameObject.SetActive(false);
        }
    }

    private void HandleEnemyDestroyed(Enemy enemy)
    {
        if (_isAimed && _targetEnemy == enemy)
        {
            _targetLost = true;
        }
        // Для regular типа сохраняем последнюю позицию врага
        if (_isRegular && _targetEnemy == enemy)
        {
            _regularLastKnownPosition = enemy.transform.position;
        }
    }

    private void Explode()
    {
        // Используем OverlapSphere для поиска всех врагов в радиусе взрыва
        Collider[] colliders = Physics.OverlapSphere(transform.position, _data.explosionRadius);
        
        // Урон константный на всей площади урона и равен damage (без модификаций по расстоянию)
        bool isFromAimedTower = _data.projectileType == TowerData.ProjectileType.Aimed;
        
        // Используем HashSet для предотвращения двойного урона одному врагу
        HashSet<Enemy> damagedEnemies = new HashSet<Enemy>();
        
        foreach (Collider collider in colliders)
        {
            if (collider.CompareTag("Enemy"))
            {
                Enemy enemy = collider.GetComponent<Enemy>();
                if (enemy != null && !damagedEnemies.Contains(enemy))
                {
                    // Урон константный и равен damage, без зависимости от расстояния до центра взрыва
                    enemy.TakeDamage(_data.damage, isFromAimedTower);
                    damagedEnemies.Add(enemy);
                }
            }
        }
        
        if (!_explosionEffectSpawned)
        {
            SpawnExplosionEffect();
            _explosionEffectSpawned = true;
        }
    }
    
    private void SpawnExplosionEffect()
    {
        if (_data == null || _data.explosionEffectPrefab == null)
        {
            return;
        }
        
        GameObject explosionEffect = Instantiate(_data.explosionEffectPrefab, transform.position, Quaternion.identity);
        
        // Добавляем или получаем компонент для автоматического уничтожения через секунду
        AutoDestroy autoDestroy = explosionEffect.GetComponent<AutoDestroy>();
        if (autoDestroy == null)
        {
            autoDestroy = explosionEffect.AddComponent<AutoDestroy>();
        }
        
        // Устанавливаем задержку уничтожения в 1 секунду
        autoDestroy.SetDestroyDelay(1f);
    }

    public void Shoot(TowerData data, Enemy targetEnemy)
    {
        _data = data;
        _projectileDuration = data.projectileDuration;
        _targetEnemy = targetEnemy;
        _isAimed = false;
        _isExplosive = false;
        _isRegular = true;
        _targetLost = false;
        _startPosition = transform.position;
        _explosionEffectSpawned = false;
        _damageDealt = false;
        
        // Инициализация для regular типа
        if (targetEnemy != null && targetEnemy.gameObject.activeInHierarchy)
        {
            _regularTargetPosition = targetEnemy.transform.position;
            _regularLastKnownPosition = targetEnemy.transform.position;
            
            // Вычисляем начальное расстояние для расчета дуги
            _regularInitialDistance = Vector3.Distance(_startPosition, _regularTargetPosition);
            
            // Вычисляем время полета на основе расстояния и скорости
            _regularFlightTime = _regularInitialDistance / _data.projectileSpeed;
            
            // Вычисляем высоту дуги (примерно 30% от расстояния, но не меньше 1 и не больше 8)
            _regularArcHeight = Mathf.Clamp(_regularInitialDistance * 0.3f, 1f, 8f);
            
            _regularElapsedTime = 0f;
            _shootDirection = (_regularTargetPosition - _startPosition).normalized;
        }
        else
        {
            _shootDirection = Vector3.forward;
            _regularTargetPosition = _startPosition + Vector3.forward * 10f;
            _regularLastKnownPosition = _regularTargetPosition;
            _regularInitialDistance = 10f;
            _regularFlightTime = 10f / _data.projectileSpeed;
            _regularArcHeight = 2f;
            _regularElapsedTime = 0f;
        }
    }

    public void ShootAimed(TowerData data, Enemy targetEnemy)
    {
        _data = data;
        _projectileDuration = data.projectileDuration;
        _targetEnemy = targetEnemy;
        _isAimed = true;
        _isExplosive = false;
        _isRegular = false;
        _targetLost = false;
        _startPosition = transform.position;
        _explosionEffectSpawned = false;
        _damageDealt = false;
        
        // Начальное направление на случай, если враг умрет сразу
        if (targetEnemy != null && targetEnemy.gameObject.activeInHierarchy)
        {
            _shootDirection = (targetEnemy.transform.position - transform.position).normalized;
        }
        else
        {
            _shootDirection = Vector3.forward;
        }
    }

    public void ShootExplosive(TowerData data, Vector3 targetPosition)
    {
        _data = data;
        _projectileDuration = data.projectileDuration;
        _isAimed = false;
        _isExplosive = true;
        _isRegular = false;
        _targetLost = false;
        _targetEnemy = null;
        _startPosition = transform.position;
        _explosiveTargetPosition = targetPosition;
        _explosiveElapsedTime = 0f;
        _explosionEffectSpawned = false;
        _damageDealt = false;
        
        // Вычисляем время полета на основе расстояния и скорости
        float distance = Vector3.Distance(_startPosition, _explosiveTargetPosition);
        _explosiveFlightTime = distance / _data.projectileSpeed;
        
        // Вычисляем высоту дуги (примерно 30% от расстояния, но не меньше 2 и не больше 10)
        _explosiveArcHeight = Mathf.Clamp(distance * 0.3f, 2f, 10f);
        
        // Начальное направление (не используется для explosive, но на всякий случай)
        _shootDirection = (targetPosition - _startPosition).normalized;
    }
}
