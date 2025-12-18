using UnityEngine;

/// <summary>
/// Базовый класс для всех скиллов
/// </summary>
public abstract class Skill : MonoBehaviour
{
    [Header("Skill Settings")]
    [SerializeField] protected string skillName = "Skill";
    [SerializeField] protected float cooldown = 5f;
    [SerializeField] protected GameObject highlightObject; // Объект подсветки
    
    /// <summary>
    /// Получает время перезарядки скилла
    /// </summary>
    public float Cooldown => cooldown;
    
    protected bool isActive = false;
    protected float lastUsedTime = -999f;
    
    /// <summary>
    /// Активирует скилл (вызывается при нажатии на кнопку)
    /// </summary>
    public virtual void Activate()
    {
        Debug.Log($"[Skill] Попытка активации скилла '{skillName}'");
        
        if (IsOnCooldown())
        {
            Debug.LogWarning($"[Skill] '{skillName}' на перезарядке! Активация прервана.");
            return;
        }
        
        // Если скилл уже активен, не активируем повторно
        // (деактивация при повторном клике обрабатывается в SkillManager)
        if (isActive)
        {
            Debug.Log($"[Skill] '{skillName}' уже активен. Активация пропущена.");
            return;
        }
        
        Debug.Log($"[Skill] Активация скилла '{skillName}'...");
        isActive = true;
        
        // Включаем подсветку
        SetHighlight(true);
        
        OnActivated();
        Debug.Log($"[Skill] Скилл '{skillName}' успешно активирован");
    }
    
    /// <summary>
    /// Деактивирует скилл
    /// </summary>
    public virtual void Deactivate()
    {
        if (!isActive)
        {
            return;
        }
        
        isActive = false;
        
        // Выключаем подсветку
        SetHighlight(false);
        
        OnDeactivated();
    }
    
    /// <summary>
    /// Применяет скилл в указанной точке (вызывается при клике на поле)
    /// </summary>
    /// <param name="position">Позиция на игровом поле</param>
    public virtual void Execute(Vector3 position)
    {
        Debug.Log($"[Skill] Execute вызван для '{skillName}' в позиции ({position.x:F2}, {position.y:F2}, {position.z:F2})");
        
        if (!isActive)
        {
            Debug.LogWarning($"[Skill] '{skillName}' не активен! Execute прерван.");
            return;
        }
        
        if (IsOnCooldown())
        {
            Debug.LogWarning($"[Skill] '{skillName}' на перезарядке! Execute прерван.");
            return;
        }
        
        Debug.Log($"[Skill] Вызов OnExecute для '{skillName}'");
        OnExecute(position);
        lastUsedTime = Time.time;
        
        isActive = false;
        
        // Выключаем подсветку при использовании скилла
        SetHighlight(false);
        
        OnDeactivated();
        Debug.Log($"[Skill] Execute завершен для '{skillName}'");
    }
    
    /// <summary>
    /// Проверяет, находится ли скилл на перезарядке
    /// </summary>
    public bool IsOnCooldown()
    {
        return Time.time - lastUsedTime < cooldown;
    }
    
    /// <summary>
    /// Получает оставшееся время перезарядки
    /// </summary>
    public float GetCooldownRemaining()
    {
        if (!IsOnCooldown())
        {
            return 0f;
        }
        return cooldown - (Time.time - lastUsedTime);
    }
    
    /// <summary>
    /// Проверяет, активен ли скилл
    /// </summary>
    public bool IsActive()
    {
        return isActive;
    }
    
    /// <summary>
    /// Включает или выключает подсветку скилла
    /// </summary>
    protected void SetHighlight(bool enabled)
    {
        if (highlightObject != null)
        {
            highlightObject.SetActive(enabled);
            Debug.Log($"[Skill] Подсветка скилла '{skillName}' {(enabled ? "включена" : "выключена")}");
        }
    }
    
    // Абстрактные методы для переопределения в дочерних классах
    
    /// <summary>
    /// Вызывается при активации скилла
    /// </summary>
    protected abstract void OnActivated();
    
    /// <summary>
    /// Вызывается при деактивации скилла
    /// </summary>
    protected abstract void OnDeactivated();
    
    /// <summary>
    /// Вызывается при применении скилла в точке
    /// </summary>
    /// <param name="position">Позиция применения</param>
    protected abstract void OnExecute(Vector3 position);
}

