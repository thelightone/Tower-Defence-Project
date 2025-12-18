using TMPro;
using UnityEngine;

public class EnemyInfoPanel : MonoBehaviour
{
    [SerializeField] private GameObject _panel;
    [SerializeField] private TMP_Text _nameText;
    [SerializeField] private TMP_Text _livesText;
    [SerializeField] private TMP_Text _damageText;
    [SerializeField] private TMP_Text _waveDamageText;
    [SerializeField] private GameObject _armorProtectionObject;
    [SerializeField] private GameObject _magicResistanceProtectionObject;
    [SerializeField] private TMP_Text _armorPercentText;

    private static EnemyInfoPanel _instance;
    public static EnemyInfoPanel Instance => _instance;

    private void Awake()
    {
        if (_instance == null)
        {
            _instance = this;
        }
        else if (_instance != this)
        {
            Destroy(gameObject);
            return;
        }

        if (_panel != null)
        {
            _panel.SetActive(false);
        }

        // Скрываем объекты защиты при инициализации
        if (_armorProtectionObject != null)
        {
            _armorProtectionObject.SetActive(false);
        }

        if (_magicResistanceProtectionObject != null)
        {
            _magicResistanceProtectionObject.SetActive(false);
        }
    }

    public void ShowEnemyInfo(Enemy enemy)
    {
        if (enemy == null || enemy.Data == null)
        {
            return;
        }

        if (_nameText != null)
        {
            _nameText.text = enemy.Data.name;
        }

        if (_livesText != null)
        {
            float currentLives = GetCurrentLives(enemy);
            float maxLives = GetMaxLives(enemy);
            _livesText.text = $"{maxLives:F0}";
        }

        if (_damageText != null)
        {
            _damageText.text = $"{enemy.Data.battleDamage}";
        }

        if (_waveDamageText != null)
        {
            _waveDamageText.text = $"{enemy.Data.waveDamage}";
        }

        // Управление отображением защиты
        UpdateProtectionDisplay(enemy);

        if (_panel != null)
        {
            _panel.SetActive(true);
        }
    }

    /// <summary>
    /// Обновляет отображение защиты врага
    /// </summary>
    private void UpdateProtectionDisplay(Enemy enemy)
    {
        bool hasArmor = enemy.Data.armor > 0f;
        bool hasMagicResistance = enemy.Data.magicResistance > 0f;

        // Приоритет: физическая защита > магическая защита > ничего (0% и физическая защита)
        if (hasArmor)
        {
            // Показываем физическую защиту
            if (_armorProtectionObject != null)
            {
                _armorProtectionObject.SetActive(true);
            }

            if (_magicResistanceProtectionObject != null)
            {
                _magicResistanceProtectionObject.SetActive(false);
            }

            if (_armorPercentText != null)
            {
                _armorPercentText.text = $"{enemy.Data.armor:F0}%";
            }
        }
        else if (hasMagicResistance)
        {
            // Показываем магическую защиту
            if (_armorProtectionObject != null)
            {
                _armorProtectionObject.SetActive(false);
            }

            if (_magicResistanceProtectionObject != null)
            {
                _magicResistanceProtectionObject.SetActive(true);
            }

            if (_armorPercentText != null)
            {
                _armorPercentText.text = $"{enemy.Data.magicResistance:F0}%";
            }
        }
        else
        {
            // Нет защиты - показываем 0% и значок физической защиты
            if (_armorProtectionObject != null)
            {
                _armorProtectionObject.SetActive(true);
            }

            if (_magicResistanceProtectionObject != null)
            {
                _magicResistanceProtectionObject.SetActive(false);
            }

            if (_armorPercentText != null)
            {
                _armorPercentText.text = "0%";
            }
        }
    }

    public void HidePanel()
    {
        if (_panel != null)
        {
            _panel.SetActive(false);
        }
    }

    public bool IsPanelActive()
    {
        return _panel != null && _panel.activeSelf;
    }

    private float GetCurrentLives(Enemy enemy)
    {
        return enemy.CurrentLives;
    }

    private float GetMaxLives(Enemy enemy)
    {
        return enemy.MaxLives;
    }
}

