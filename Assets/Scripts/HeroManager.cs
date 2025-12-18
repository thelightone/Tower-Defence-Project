using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Менеджер для управления героем и режимом выбора места
/// </summary>
public class HeroManager : MonoBehaviour
{
    [Header("Settings")]
    [SerializeField] private LayerMask groundLayerMask;
    [SerializeField] private Camera mainCamera;
    [SerializeField] private Hero hero;
    [SerializeField] private LayerMask heroLayerMask; // Маска слоя для героя
    
    private bool _isPlacementModeActive = false;
    private static Hero _selectedHero;
    
    private void Awake()
    {
        if (mainCamera == null)
        {
            mainCamera = Camera.main;
        }
    }
    
    private void Update()
    {
        // Обрабатываем клики для выделения героя
        HandleHeroSelection();
        
        // Если режим выбора места активен, обрабатываем клики по полю
        if (_isPlacementModeActive)
        {
            HandleFieldClick();
        }
    }
    
    /// <summary>
    /// Устанавливает героя для управления
    /// </summary>
    public void SetHero(Hero heroInstance)
    {
        hero = heroInstance;
    }
    
    /// <summary>
    /// Получает текущего героя
    /// </summary>
    public Hero GetHero()
    {
        return hero;
    }
    
    /// <summary>
    /// Активирует режим выбора места
    /// </summary>
    public void ActivatePlacementMode()
    {
        _isPlacementModeActive = true;
    }
    
    /// <summary>
    /// Деактивирует режим выбора места
    /// </summary>
    public void DeactivatePlacementMode()
    {
        _isPlacementModeActive = false;
    }
    
    /// <summary>
    /// Проверяет, активен ли режим выбора места
    /// </summary>
    public bool IsPlacementModeActive => _isPlacementModeActive;
    
    /// <summary>
    /// Обрабатывает клики для выделения героя
    /// </summary>
    private void HandleHeroSelection()
    {
        // Проверяем условия для обработки клика
        if (Platform.towerPanelOpen || Time.timeScale == 0)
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
        RaycastHit hit;
        
        // Проверяем клик на героя - используем все слои, исключая EnemyRange
        LayerMask clickableLayers = ~(1 << LayerMask.NameToLayer("EnemyRange"));
        if (Physics.Raycast(ray, out hit, Mathf.Infinity, clickableLayers))
        {
            Hero clickedHero = hit.collider.GetComponent<Hero>();
            if (clickedHero != null && !clickedHero.IsDead)
            {
                // Кликнули на героя - выделяем его и активируем режим выбора места
                SelectHero(clickedHero);
                return;
            }
        }
        
        // Если кликнули не на героя, проверяем клик на землю (если герой уже выделен)
        if (_selectedHero != null && _isPlacementModeActive)
        {
            // Обработка клика на землю будет в HandleFieldClick
            return;
        }
        
        // Кликнули не на героя и не в режиме выбора места - снимаем выделение
        DeselectHero();
    }
    
    /// <summary>
    /// Выделяет героя
    /// </summary>
    private void SelectHero(Hero heroToSelect)
    {
        // Скрываем предыдущего выбранного героя
        if (_selectedHero != null && _selectedHero != heroToSelect)
        {
            _selectedHero.HideSelectionIndicator();
        }
        
        // Показываем индикатор нового героя
        _selectedHero = heroToSelect;
        heroToSelect.ShowSelectionIndicator();
        
        // Активируем режим выбора места
        if (heroToSelect == hero)
        {
            ActivatePlacementMode();
        }
        else
        {
            // Если кликнули на другого героя, обновляем ссылку
            hero = heroToSelect;
            ActivatePlacementMode();
        }
    }
    
    /// <summary>
    /// Снимает выделение с героя
    /// </summary>
    private void DeselectHero()
    {
        if (_selectedHero != null)
        {
            _selectedHero.HideSelectionIndicator();
            _selectedHero = null;
        }
        
        DeactivatePlacementMode();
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
        
        if (hero == null || hero.IsDead)
        {
            DeactivatePlacementMode();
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
        RaycastHit hit;
        
        // Проверяем, не кликнули ли на героя (игнорируем клик на героя в режиме выбора места)
        bool clickedOnHero = false;
        LayerMask clickableLayers = ~(1 << LayerMask.NameToLayer("EnemyRange"));
        if (Physics.Raycast(ray, out hit, Mathf.Infinity, clickableLayers))
        {
            Hero clickedHero = hit.collider.GetComponent<Hero>();
            if (clickedHero != null)
            {
                clickedOnHero = true;
                // Если кликнули на другого героя, переключаем выделение
                if (clickedHero != _selectedHero)
                {
                    SelectHero(clickedHero);
                }
                return;
            }
        }
        
        // Проверяем клик на игровое поле (только если не кликнули на героя)
        if (!clickedOnHero && Physics.Raycast(ray, out hit, Mathf.Infinity, groundLayerMask))
        {
            // Перемещаем героя в точку клика
            if (hero != null && !hero.IsDead)
            {
                hero.MoveToPosition(hit.point);
            }
            
            // Снимаем выделение и деактивируем режим выбора места после клика
            DeselectHero();
        }
    }
}

