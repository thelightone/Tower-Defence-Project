using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Компонент для кнопки скилла, который связывает кнопку со скиллом
/// </summary>
public class SkillButton : MonoBehaviour
{
    [Header("References")]
    [SerializeField] private Skill skill;
    [SerializeField] private SkillManager skillManager;
    [SerializeField] private Button button;
    [SerializeField] private Image cooldownImage;
    
    private void Awake()
    {
        if (button == null)
        {
            button = GetComponent<Button>();
        }
        
        if (skillManager == null)
        {
            skillManager = FindObjectOfType<SkillManager>();
        }
        
        if (button != null)
        {
            button.onClick.AddListener(OnButtonClicked);
        }
        
        // Инициализация Image для перезарядки
        if (cooldownImage == null)
        {
            // Пытаемся найти Image в дочерних объектах или на этом же объекте
            cooldownImage = GetComponentInChildren<Image>();
        }
        
        if (cooldownImage != null)
        {
            // Устанавливаем тип Filled, если еще не установлен
            if (cooldownImage.type != Image.Type.Filled)
            {
                cooldownImage.type = Image.Type.Filled;
            }
            
            // Инициализируем fillAmount на 0 (готов к использованию)
            cooldownImage.fillAmount = 0f;
        }
    }
    
    private void Update()
    {
        UpdateCooldownVisualization();
    }
    
    /// <summary>
    /// Обновляет визуализацию перезарядки
    /// </summary>
    private void UpdateCooldownVisualization()
    {
        if (cooldownImage == null || skill == null)
        {
            return;
        }
        
        if (skill.IsOnCooldown())
        {
            float remaining = skill.GetCooldownRemaining();
            float cooldown = skill.Cooldown;
            
            // fillAmount от 1 (не перезаряжено) до 0 (полностью перезаряжено)
            // remaining уменьшается от cooldown до 0
            // fillAmount = remaining / cooldown даст нам от 1 до 0
            float fillAmount = remaining / cooldown;
            cooldownImage.fillAmount = Mathf.Clamp01(fillAmount);
        }
        else
        {
            // Скилл готов к использованию
            cooldownImage.fillAmount = 0f;
        }
    }
    
    private void OnButtonClicked()
    {
        if (skill == null || skillManager == null)
        {
            return;
        }
        
        skillManager.SetActiveSkill(skill);
    }
    
    private void OnDestroy()
    {
        if (button != null)
        {
            button.onClick.RemoveListener(OnButtonClicked);
        }
    }
}

