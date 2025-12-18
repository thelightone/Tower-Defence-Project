using TMPro;
using UnityEngine;

public class BarracksInfoPanel : MonoBehaviour
{
    [SerializeField] private GameObject _panel;
    [SerializeField] private TMP_Text _nameText;
    [SerializeField] private TMP_Text _maxHealthText;
    [SerializeField] private TMP_Text _damageText;
    [SerializeField] private TMP_Text _armorText;

    private static BarracksInfoPanel _instance;
    public static BarracksInfoPanel Instance => _instance;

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
    }

    public void ShowBarracksInfo(BarracksTower barracks)
    {
        if (barracks == null)
        {
            return;
        }

        // Получаем данные солдата из бараков
        SoldierData soldierData = GetSoldierData(barracks);
        if (soldierData == null)
        {
            return;
        }

        // Получаем имя башни
        string towerName = barracks.Data != null ? barracks.Data.name : "";

        // Получаем параметры солдата
        float maxHealth = soldierData.health;
        float damage = soldierData.damage;
        float armor = soldierData.armor;

        if (_nameText != null)
        {
            _nameText.text = towerName;
        }

        if (_maxHealthText != null)
        {
            _maxHealthText.text = $"{maxHealth:F0}";
        }

        if (_damageText != null)
        {
            _damageText.text = $"{damage:F0}";
        }

        if (_armorText != null)
        {
            _armorText.text = $"{armor:F0}%";
        }

        if (_panel != null)
        {
            _panel.SetActive(true);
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

    /// <summary>
    /// Получает данные солдата из бараков
    /// </summary>
    private SoldierData GetSoldierData(BarracksTower barracks)
    {
        return barracks.SoldierData;
    }
}

