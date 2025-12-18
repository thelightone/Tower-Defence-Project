using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Компонент для кнопки героя, который активирует режим выбора места
/// </summary>
public class HeroButton : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private HeroManager heroManager;
    [SerializeField] private Button button;
    [SerializeField] private Image highlightImage;
    
    private bool _isActive = false;
    
    private void Awake()
    {
        if (button == null)
        {
            button = GetComponent<Button>();
        }
        
        if (heroManager == null)
        {
            heroManager = FindFirstObjectByType<HeroManager>();
        }
        
        if (button != null)
        {
            button.onClick.AddListener(OnButtonClicked);
        }

        // Инициализируем highlightImage, если не установлен
        if (highlightImage == null)
        {
            // Пытаемся найти Image в дочерних объектах
            highlightImage = GetComponentInChildren<Image>();
        }
        
        if (highlightImage != null)
        {
            highlightImage.gameObject.SetActive(false);
        }
    }
    
    private void Update()
    {
        // Обновляем визуальное состояние кнопки
        UpdateButtonVisualState();
    }
    
    /// <summary>
    /// Обновляет визуальное состояние кнопки
    /// </summary>
    private void UpdateButtonVisualState()
    {
        if (heroManager == null)
        {
            return;
        }
        
        bool isPlacementModeActive = heroManager.IsPlacementModeActive;
        
        if (_isActive != isPlacementModeActive)
        {
            _isActive = isPlacementModeActive;
            
            // Обновляем визуальное выделение кнопки
            if (highlightImage != null)
            {
                highlightImage.gameObject.SetActive(_isActive);
            }
        }
    }
    
    private void OnButtonClicked()
    {
        if (heroManager == null)
        {
            return;
        }
        
        // Получаем героя из HeroManager
        Hero hero = heroManager.GetHero();
        if (hero == null)
        {
            // Пытаемся найти героя в сцене
            hero = FindFirstObjectByType<Hero>();
        }
        
        if (hero == null || hero.IsDead)
        {
            return;
        }
        
        // Если режим уже активен, деактивируем его
        if (heroManager.IsPlacementModeActive)
        {
            heroManager.DeactivatePlacementMode();
            hero.HideSelectionIndicator();
        }
        else
        {
            // Выделяем героя и активируем режим выбора места
            hero.ShowSelectionIndicator();
            heroManager.ActivatePlacementMode();
        }
    }
    
    private void OnDestroy()
    {
        if (button != null)
        {
            button.onClick.RemoveListener(OnButtonClicked);
        }
    }
}

