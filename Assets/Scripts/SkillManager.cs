using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Менеджер для управления скиллами и обработки кликов по игровому полю
/// </summary>
public class SkillManager : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private LayerMask groundLayerMask;
    [SerializeField] private Camera mainCamera;
    
    private Skill currentActiveSkill;
    
    private void Awake()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }
    }
    
    private void Update()
    {
        // Если скилл активен, обрабатываем клики по полю
        if (currentActiveSkill != null && currentActiveSkill.IsActive())
        {
            HandleFieldClick();
        }
    }
    
    
    /// <summary>
    /// Устанавливает активный скилл (вызывается при нажатии на кнопку скилла)
    /// </summary>
    public void SetActiveSkill(Skill skill)
    {
        // Если выбран тот же скилл, который уже активен, деактивируем его
        if (currentActiveSkill == skill && skill != null)
        {
            if (skill.IsActive())
            {
                skill.Deactivate();
                currentActiveSkill = null;
                Debug.Log($"[SkillManager] Скилл '{skill.name}' деактивирован при повторном клике");
                return;
            }
        }
        
        // Если выбран другой скилл, деактивируем предыдущий
        if (currentActiveSkill != null && currentActiveSkill.IsActive())
        {
            currentActiveSkill.Deactivate();
        }
        
        currentActiveSkill = skill;
        
        if (skill != null)
        {
            skill.Activate();
        }
    }
    
    /// <summary>
    /// Обрабатывает клики по игровому полю
    /// </summary>
    private void HandleFieldClick()
    {
        // Проверяем, не открыта ли панель башен и не на паузе
        if (Platform.towerPanelOpen)
        {
            return;
        }
        
        if (Time.timeScale == 0)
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
        if (mainCamera == null)
        {
            return;
        }
        
        Ray ray = mainCamera.ScreenPointToRay(screenPos);
        
        Vector3 targetPosition = Vector3.zero;
        bool foundPosition = false;
        
        // Для скиллов всегда используем пересечение луча с плоскостью Y=1
        // Это гарантирует, что скиллы появляются точно в точке клика на правильной высоте,
        // независимо от того, во что попал луч (земля, башня, враг и т.д.)
        Plane skillPlane = new Plane(Vector3.up, new Vector3(0, 1f, 0));
        float distance;
        if (skillPlane.Raycast(ray, out distance))
        {
            targetPosition = ray.GetPoint(distance);
            foundPosition = true;
            Debug.Log($"[SkillManager] Определена позиция для скилла через пересечение с плоскостью Y=1: ({targetPosition.x:F2}, {targetPosition.y:F2}, {targetPosition.z:F2})");
        }
        else
        {
            Debug.LogWarning($"[SkillManager] Не удалось найти пересечение луча с плоскостью Y=1!");
        }
        
        // Применяем скилл в найденной позиции
        if (foundPosition && currentActiveSkill != null)
        {
            Debug.Log($"[SkillManager] Вызов Execute для скилла '{currentActiveSkill.name}' в позиции ({targetPosition.x:F2}, {targetPosition.y:F2}, {targetPosition.z:F2})");
            currentActiveSkill.Execute(targetPosition);
        }
        else if (!foundPosition)
        {
            Debug.LogWarning($"[SkillManager] Не удалось определить позицию для скилла!");
        }
        else if (currentActiveSkill == null)
        {
            Debug.LogWarning("[SkillManager] currentActiveSkill равен null!");
        }
    }
    
    /// <summary>
    /// Отменяет активный скилл
    /// </summary>
    public void CancelActiveSkill()
    {
        if (currentActiveSkill != null && currentActiveSkill.IsActive())
        {
            currentActiveSkill.Deactivate();
        }
        
        currentActiveSkill = null;
    }
}

