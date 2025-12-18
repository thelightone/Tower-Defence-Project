using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Скилл метеоритного дождя - наносит урон врагам в области каждую секунду
/// </summary>
public class MeteorRainSkill : Skill
{
    [Header("Meteor Rain Settings")]
    [SerializeField] private GameObject meteorRainPrefab;
    [SerializeField] private float duration = 5f; // Длительность скилла в секундах
    [SerializeField] private float damagePerSecond = 50f; // Урон в секунду
    [SerializeField] private float damageRadius = 5f; // Радиус области урона (используется если на префабе нет коллайдера)
    
    private GameObject currentMeteorRain;
    private Coroutine damageCoroutine;
    private SphereCollider damageCollider;
    private float actualDamageRadius;
    private bool isExecuting = false; // Флаг для отслеживания выполнения
    private HashSet<Enemy> enemiesInCollider = new HashSet<Enemy>(); // Список врагов в коллайдере
    private Vector3 effectPosition; // Позиция эффекта для немедленного нанесения урона
    
    protected override void OnActivated()
    {
    }
    
    protected override void OnDeactivated()
    {
        // Если OnDeactivated вызывается во время выполнения OnExecute, не уничтожаем объект
        // Объект должен существовать в течение всей длительности скилла
        if (isExecuting)
        {
            Debug.Log("[MeteorRainSkill] OnDeactivated вызван во время выполнения - пропускаем уничтожение");
            return;
        }
        
        // Останавливаем корутину нанесения урона только если скилл деактивируется вручную
        // (например, при активации другого скилла)
        if (damageCoroutine != null)
        {
            StopCoroutine(damageCoroutine);
            damageCoroutine = null;
            
            // Если корутина остановлена вручную, уничтожаем объект
            if (currentMeteorRain != null)
            {
                Destroy(currentMeteorRain);
                currentMeteorRain = null;
            }
        }
    }
    
    protected override void OnExecute(Vector3 position)
    {
        isExecuting = true; // Устанавливаем флаг выполнения
        
        Debug.Log($"[MeteorRainSkill] OnExecute вызван в позиции ({position.x:F2}, {position.y:F2}, {position.z:F2})");
        
        if (meteorRainPrefab == null)
        {
            Debug.LogError("[MeteorRainSkill] Префаб метеоритного дождя не назначен!");
            isExecuting = false;
            return;
        }
        
        Debug.Log($"[MeteorRainSkill] Префаб назначен: '{meteorRainPrefab.name}'");
        
        // Уничтожаем предыдущий экземпляр, если он существует
        if (currentMeteorRain != null)
        {
            Destroy(currentMeteorRain);
            currentMeteorRain = null;
        }
        
        // Останавливаем предыдущую корутину, если она есть
        if (damageCoroutine != null)
        {
            StopCoroutine(damageCoroutine);
            damageCoroutine = null;
        }
        
        // Смещаем позицию на 0.1 единицы выше по оси Y
        Vector3 spawnPosition = new Vector3(position.x, position.y + 0.1f, position.z);
        
        Debug.Log($"[MeteorRainSkill] Инстанциирование префаба '{meteorRainPrefab.name}' в позиции ({spawnPosition.x:F2}, {spawnPosition.y:F2}, {spawnPosition.z:F2})");
        
        // Инстанциируем эффект метеоритного дождя
        currentMeteorRain = Instantiate(meteorRainPrefab, spawnPosition, Quaternion.identity);
        
        if (currentMeteorRain == null)
        {
            Debug.LogError("[MeteorRainSkill] Не удалось инстанциировать префаб!");
            return;
        }
        
        // Убеждаемся, что объект активен
        currentMeteorRain.SetActive(true);
        
        // Проверяем визуальные компоненты
        bool hasRenderer = currentMeteorRain.GetComponent<Renderer>() != null;
        bool hasParticleSystem = currentMeteorRain.GetComponent<ParticleSystem>() != null;
        bool isActiveInHierarchy = currentMeteorRain.activeInHierarchy;
        
        Debug.Log($"[MeteorRainSkill] Префаб успешно инстанциирован: '{currentMeteorRain.name}'");
        Debug.Log($"[MeteorRainSkill] Позиция объекта: {currentMeteorRain.transform.position}");
        Debug.Log($"[MeteorRainSkill] Активен в иерархии: {isActiveInHierarchy}");
        Debug.Log($"[MeteorRainSkill] Имеет Renderer: {hasRenderer}");
        Debug.Log($"[MeteorRainSkill] Имеет ParticleSystem: {hasParticleSystem}");
        
        // Проверяем дочерние объекты на наличие визуальных компонентов
        Renderer[] renderers = currentMeteorRain.GetComponentsInChildren<Renderer>();
        ParticleSystem[] particles = currentMeteorRain.GetComponentsInChildren<ParticleSystem>();
        Debug.Log($"[MeteorRainSkill] Renderers в дочерних объектах: {renderers.Length}");
        Debug.Log($"[MeteorRainSkill] ParticleSystems в дочерних объектах: {particles.Length}");
        
        // Если нет визуальных компонентов, создаем простой индикатор
        if (renderers.Length == 0 && particles.Length == 0)
        {
            Debug.LogWarning("[MeteorRainSkill] Префаб не имеет визуальных компонентов! Создаю простой индикатор.");
            CreateVisualIndicator(currentMeteorRain, spawnPosition);
        }
        
        // Создаем или получаем коллайдер для определения области урона
        SetupDamageCollider(currentMeteorRain, spawnPosition);
        
        // Добавляем компонент для отслеживания врагов в коллайдере
        MeteorRainTrigger triggerComponent = currentMeteorRain.GetComponent<MeteorRainTrigger>();
        if (triggerComponent == null)
        {
            triggerComponent = currentMeteorRain.AddComponent<MeteorRainTrigger>();
        }
        triggerComponent.Initialize(this);
        
        // Очищаем список врагов
        enemiesInCollider.Clear();
        
        // Сохраняем позицию эффекта
        effectPosition = spawnPosition;
        
        // Наносим урон и проигрываем звук сразу при активации
        DealImmediateDamage();
        
        // Запускаем корутину нанесения урона
        damageCoroutine = StartCoroutine(DealDamageOverTime(duration));
        
        Debug.Log($"[MeteorRainSkill] Корутина нанесения урона запущена. Длительность: {duration} сек, Урон: {damagePerSecond} в секунду");
        
        // Сбрасываем флаг выполнения через кадр (после того как OnDeactivated уже вызван)
        StartCoroutine(ResetExecutingFlag());
        
        // Проверяем через кадр, что объект все еще существует
        StartCoroutine(CheckObjectAfterFrame());
    }
    
    /// <summary>
    /// Настраивает коллайдер для определения области урона
    /// </summary>
    private void SetupDamageCollider(GameObject meteorRainObject, Vector3 position)
    {
        if (meteorRainObject == null)
        {
            Debug.LogError("[MeteorRainSkill] Объект метеоритного дождя равен null при настройке коллайдера!");
            return;
        }
        
        // Ищем существующий коллайдер на префабе
        damageCollider = meteorRainObject.GetComponent<SphereCollider>();
        
        if (damageCollider == null)
        {
            // Если коллайдера нет, создаем новый
            damageCollider = meteorRainObject.AddComponent<SphereCollider>();
            damageCollider.radius = damageRadius;
            actualDamageRadius = damageRadius;
            Debug.Log($"[MeteorRainSkill] Создан новый коллайдер с радиусом {damageRadius}");
        }
        else
        {
            // Используем радиус существующего коллайдера
            actualDamageRadius = damageCollider.radius;
            Debug.Log($"[MeteorRainSkill] Используется существующий коллайдер с радиусом {actualDamageRadius}");
        }
        
        // Настраиваем коллайдер как триггер
        damageCollider.isTrigger = true;
        damageCollider.center = Vector3.zero;
    }
    
    /// <summary>
    /// Корутина для нанесения урона каждую секунду
    /// </summary>
    private IEnumerator DealDamageOverTime(float totalDuration)
    {
        float elapsedTime = 0f;
        float tickInterval = 1f; // Наносим урон каждую секунду
        
        // Урон уже нанесен сразу при активации, начинаем отсчет с первой секунды
        yield return new WaitForSeconds(tickInterval);
        elapsedTime += tickInterval;
        
        // Продолжаем наносить урон каждую секунду
        while (elapsedTime < totalDuration)
        {
            // Наносим урон только врагам, которые находятся в коллайдере
            DealDamageToEnemiesInCollider();
            
            yield return new WaitForSeconds(tickInterval);
            
            elapsedTime += tickInterval;
        }
        
        // После завершения уничтожаем эффект
        if (currentMeteorRain != null)
        {
            Destroy(currentMeteorRain);
            currentMeteorRain = null;
        }
        
        // Очищаем список врагов
        enemiesInCollider.Clear();
        damageCoroutine = null;
    }
    
    /// <summary>
    /// Наносит урон всем врагам в радиусе сразу при активации эффекта
    /// </summary>
    private void DealImmediateDamage()
    {
        // Проигрываем звук взрыва три раза при активации
        if (AudioManager.Instance != null)
        {
            for (int i = 0; i < 3; i++)
            {
                AudioManager.Instance.PlayExplosion();
            }
        }
        
        // Используем OverlapSphere для поиска всех врагов в радиусе
        // Используем actualDamageRadius, если он установлен, иначе damageRadius
        float radiusToUse = actualDamageRadius > 0 ? actualDamageRadius : damageRadius;
        Collider[] colliders = Physics.OverlapSphere(effectPosition, radiusToUse);
        HashSet<Enemy> damagedEnemies = new HashSet<Enemy>();
        
        foreach (Collider collider in colliders)
        {
            if (collider.CompareTag("Enemy"))
            {
                Enemy enemy = collider.GetComponent<Enemy>();
                if (enemy != null && !damagedEnemies.Contains(enemy))
                {
                    enemy.TakeDamage(damagePerSecond, false);
                    damagedEnemies.Add(enemy);
                }
            }
        }
    }
    
    /// <summary>
    /// Наносит урон всем врагам, которые находятся в коллайдере
    /// </summary>
    private void DealDamageToEnemiesInCollider()
    {
        // Проигрываем звук взрыва три раза при каждом тике
        if (AudioManager.Instance != null)
        {
            for (int i = 0; i < 3; i++)
            {
                AudioManager.Instance.PlayExplosion();
            }
        }
        
        // Создаем копию списка, чтобы избежать изменений во время итерации
        List<Enemy> enemiesToDamage = new List<Enemy>(enemiesInCollider);
        
        foreach (Enemy enemy in enemiesToDamage)
        {
            // Проверяем, что враг все еще существует и активен
            if (enemy != null && enemy.gameObject.activeInHierarchy)
            {
                // Наносим урон врагу
                enemy.TakeDamage(damagePerSecond, false);
            }
            else
            {
                // Удаляем неактивных врагов из списка
                enemiesInCollider.Remove(enemy);
            }
        }
    }
    
    /// <summary>
    /// Добавляет врага в список (вызывается из MeteorRainTrigger)
    /// </summary>
    public void AddEnemy(Enemy enemy)
    {
        if (enemy != null && !enemiesInCollider.Contains(enemy))
        {
            enemiesInCollider.Add(enemy);
        }
    }
    
    /// <summary>
    /// Удаляет врага из списка (вызывается из MeteorRainTrigger)
    /// </summary>
    public void RemoveEnemy(Enemy enemy)
    {
        if (enemy != null)
        {
            enemiesInCollider.Remove(enemy);
        }
    }
    
    /// <summary>
    /// Сбрасывает флаг выполнения после завершения OnExecute
    /// </summary>
    private IEnumerator ResetExecutingFlag()
    {
        yield return null; // Ждем один кадр, чтобы OnDeactivated успел выполниться
        isExecuting = false;
        Debug.Log("[MeteorRainSkill] Флаг выполнения сброшен");
    }
    
    /// <summary>
    /// Проверяет, что объект существует после создания
    /// </summary>
    private IEnumerator CheckObjectAfterFrame()
    {
        yield return null; // Ждем один кадр
        
        if (currentMeteorRain == null)
        {
            Debug.LogError("[MeteorRainSkill] Объект был уничтожен сразу после создания!");
        }
        else if (!currentMeteorRain.activeInHierarchy)
        {
            Debug.LogWarning("[MeteorRainSkill] Объект неактивен в иерархии!");
        }
        else
        {
            Debug.Log($"[MeteorRainSkill] Объект существует и активен. Позиция: {currentMeteorRain.transform.position}");
        }
    }
    
    /// <summary>
    /// Создает простой визуальный индикатор, если префаб не имеет визуальных компонентов
    /// </summary>
    private void CreateVisualIndicator(GameObject parent, Vector3 position)
    {
        // Создаем простую сферу для визуализации
        GameObject indicator = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        indicator.name = "MeteorRainIndicator";
        indicator.transform.SetParent(parent.transform);
        indicator.transform.localPosition = Vector3.zero;
        indicator.transform.localScale = Vector3.one * (actualDamageRadius * 2f);
        
        // Делаем полупрозрачным
        Material mat = indicator.GetComponent<Renderer>().material;
        mat.color = new Color(1f, 0.3f, 0.1f, 0.5f);
        mat.SetFloat("_Mode", 3); // Transparent mode
        mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
        mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
        mat.SetInt("_ZWrite", 0);
        mat.DisableKeyword("_ALPHATEST_ON");
        mat.EnableKeyword("_ALPHABLEND_ON");
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.renderQueue = 3000;
        
        // Удаляем коллайдер с индикатора (он не нужен, коллайдер уже есть на родителе)
        Collider indicatorCollider = indicator.GetComponent<Collider>();
        if (indicatorCollider != null)
        {
            Destroy(indicatorCollider);
        }
        
        Debug.Log("[MeteorRainSkill] Создан визуальный индикатор области урона");
    }
    
    private void OnDestroy()
    {
        // При уничтожении компонента очищаем все ссылки
        if (damageCoroutine != null)
        {
            StopCoroutine(damageCoroutine);
        }
        
        if (currentMeteorRain != null)
        {
            Destroy(currentMeteorRain);
        }
    }
}

