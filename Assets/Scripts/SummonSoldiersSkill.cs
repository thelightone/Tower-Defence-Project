using UnityEngine;
using System.Collections;
using System.Collections.Generic;

/// <summary>
/// Скилл, который инстанциирует двух солдат на 10 секунд, после чего уничтожает их
/// </summary>
public class SummonSoldiersSkill : Skill
{
    [Header("Summon Soldiers Settings")]
    [SerializeField] private SoldierData soldierData;
    [SerializeField] private float soldierLifetime = 10f;
    [SerializeField] private float soldierSpacing = 1.5f; // Расстояние между солдатами
    [SerializeField] private LayerMask groundLayerMask = 1; // Маска слоя земли для определения высоты
    
    private List<GameObject> spawnedSoldiers = new List<GameObject>();
    private Coroutine destroyCoroutine;
    private bool isExecuting = false; // Флаг для отслеживания выполнения
    
    protected override void OnActivated()
    {
    }
    
    protected override void OnDeactivated()
    {
        // Если OnDeactivated вызывается во время выполнения OnExecute, не уничтожаем солдат
        // Солдаты должны существовать в течение всей длительности скилла
        if (isExecuting)
        {
            Debug.Log("[SummonSoldiersSkill] OnDeactivated вызван во время выполнения - пропускаем уничтожение");
            return;
        }
        
        // Останавливаем корутину уничтожения только если скилл деактивируется вручную
        // (например, при активации другого скилла)
        if (destroyCoroutine != null)
        {
            StopCoroutine(destroyCoroutine);
            destroyCoroutine = null;
        }
        
        // Уничтожаем всех солдат при деактивации скилла
        DestroyAllSoldiers();
    }
    
    protected override void OnExecute(Vector3 position)
    {
        isExecuting = true; // Устанавливаем флаг выполнения
        
        // Нормализуем высоту позиции до 1.0 (как и для других объектов в игре)
        position.y = 1f;
        
        Debug.Log($"[SummonSoldiersSkill] OnExecute вызван с позицией ({position.x:F2}, {position.y:F2}, {position.z:F2})");
        
        if (soldierData == null || soldierData.prefab == null)
        {
            Debug.LogError("[SummonSoldiersSkill] SoldierData или prefab не назначен!");
            isExecuting = false;
            return;
        }
        
        // Уничтожаем предыдущих солдат, если они существуют
        DestroyAllSoldiers();
        
        // Останавливаем предыдущую корутину, если она есть
        if (destroyCoroutine != null)
        {
            StopCoroutine(destroyCoroutine);
            destroyCoroutine = null;
        }
        
        // Проверяем, что префаб содержит компонент Soldier
        if (soldierData.prefab.GetComponent<Soldier>() == null)
        {
            Debug.LogError($"[SummonSoldiersSkill] Prefab {soldierData.prefab.name} не содержит компонент Soldier!");
            isExecuting = false;
            return;
        }
        
        // Вычисляем позиции для двух солдат
        Vector3[] soldierPositions = CalculateSoldierPositions(position);
        
        Debug.Log($"[SummonSoldiersSkill] Вычислены позиции солдат: [0] ({soldierPositions[0].x:F2}, {soldierPositions[0].y:F2}, {soldierPositions[0].z:F2}), [1] ({soldierPositions[1].x:F2}, {soldierPositions[1].y:F2}, {soldierPositions[1].z:F2})");
        
        // Инстанциируем двух солдат
        for (int i = 0; i < 2; i++)
        {
            Vector3 spawnPos = soldierPositions[i];
            
            // Устанавливаем позицию сразу при создании объекта
            GameObject soldierObject = Instantiate(soldierData.prefab, spawnPos, Quaternion.identity);
            if (soldierObject == null)
            {
                Debug.LogError($"[SummonSoldiersSkill] Не удалось инстанциировать солдата {i + 1}!");
                continue;
            }
            
            // Активируем объект
            soldierObject.SetActive(true);
            
            // Получаем компонент Soldier
            Soldier soldier = soldierObject.GetComponent<Soldier>();
            if (soldier == null)
            {
                Debug.LogError($"[SummonSoldiersSkill] Компонент Soldier не найден на объекте {soldierObject.name}!");
                Destroy(soldierObject);
                continue;
            }
            
            // Инициализируем солдата
            // Используем ту же позицию для спавна и цели (солдат появится сразу на месте)
            soldier.Initialize(soldierData, spawnPos, spawnPos);
            
            // Явно устанавливаем позицию после инициализации, чтобы гарантировать правильное размещение
            // Это важно, так как префаб может иметь смещение или после инициализации может произойти изменение позиции
            soldierObject.transform.position = spawnPos;
            
            // Проверяем фактическую позицию после установки
            Vector3 actualPosition = soldierObject.transform.position;
            Debug.Log($"[SummonSoldiersSkill] Солдат {i + 1}: установлена позиция ({spawnPos.x:F2}, {spawnPos.y:F2}, {spawnPos.z:F2}), фактическая позиция ({actualPosition.x:F2}, {actualPosition.y:F2}, {actualPosition.z:F2})");
            
            // Проверяем, что солдат остался активным после инициализации
            if (!soldierObject.activeInHierarchy)
            {
                Debug.LogWarning($"[SummonSoldiersSkill] Солдат {i + 1} был деактивирован после инициализации! Реактивируем...");
                soldierObject.SetActive(true);
            }
            
            // Добавляем в список
            spawnedSoldiers.Add(soldierObject);
            
            Debug.Log($"[SummonSoldiersSkill] Солдат {i + 1} успешно создан в позиции ({spawnPos.x:F2}, {spawnPos.y:F2}, {spawnPos.z:F2})");
        }
        
        // Проигрываем звук призыва солдат
        if (AudioManager.Instance != null)
        {
            AudioManager.Instance.PlaySummonSoldier();
        }
        
        // Запускаем корутину для уничтожения через заданное время
        destroyCoroutine = StartCoroutine(DestroySoldiersAfterDelay(soldierLifetime));
        
        // Сбрасываем флаг выполнения через кадр (после того как OnDeactivated уже вызван)
        StartCoroutine(ResetExecutingFlag());
    }
    
    /// <summary>
    /// Вычисляет позиции для двух солдат вокруг указанной точки
    /// </summary>
    private Vector3[] CalculateSoldierPositions(Vector3 centerPosition)
    {
        Vector3[] positions = new Vector3[2];
        
        // Нормализуем высоту центральной позиции перед вычислением смещений
        // Это гарантирует, что солдаты будут спавниться на правильной высоте
        centerPosition.y = 1f;
        
        // Первый солдат слева от центра
        Vector3 leftPosition = centerPosition + Vector3.left * (soldierSpacing / 2f);
        positions[0] = GetGroundPosition(leftPosition);
        
        // Второй солдат справа от центра
        Vector3 rightPosition = centerPosition + Vector3.right * (soldierSpacing / 2f);
        positions[1] = GetGroundPosition(rightPosition);
        
        return positions;
    }
    
    /// <summary>
    /// Определяет правильную высоту земли в указанной точке с помощью raycast
    /// </summary>
    private Vector3 GetGroundPosition(Vector3 position)
    {
        // Хардкод: всегда используем высоту Y = 1 для спавна солдат
        position.y = 1f;
        
        return position;
    }
    
    /// <summary>
    /// Сбрасывает флаг выполнения после завершения OnExecute
    /// </summary>
    private IEnumerator ResetExecutingFlag()
    {
        yield return null; // Ждем один кадр, чтобы OnDeactivated успел выполниться
        isExecuting = false;
        Debug.Log("[SummonSoldiersSkill] Флаг выполнения сброшен");
    }
    
    /// <summary>
    /// Корутина для уничтожения солдат через заданное время
    /// </summary>
    private IEnumerator DestroySoldiersAfterDelay(float delay)
    {
        yield return new WaitForSeconds(delay);
        
        DestroyAllSoldiers();
        destroyCoroutine = null;
    }
    
    /// <summary>
    /// Уничтожает всех созданных солдат
    /// </summary>
    private void DestroyAllSoldiers()
    {
        foreach (GameObject soldierObject in spawnedSoldiers)
        {
            if (soldierObject != null)
            {
                Destroy(soldierObject);
            }
        }
        
        spawnedSoldiers.Clear();
        Debug.Log("[SummonSoldiersSkill] Все солдаты уничтожены");
    }
    
    private void OnDestroy()
    {
        // При уничтожении компонента очищаем все ссылки
        if (destroyCoroutine != null)
        {
            StopCoroutine(destroyCoroutine);
        }
        
        DestroyAllSoldiers();
    }
}

