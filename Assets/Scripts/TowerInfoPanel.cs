using TMPro;
using UnityEngine;

public class TowerInfoPanel : MonoBehaviour
{
    [SerializeField] private GameObject _panel;
    [SerializeField] private TMP_Text _nameText;
    [SerializeField] private TMP_Text _damageText;
    [SerializeField] private TMP_Text _speedText;
    [SerializeField] private TMP_Text _rangeText;

    private static TowerInfoPanel _instance;
    public static TowerInfoPanel Instance => _instance;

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

    public void ShowTowerInfo(Tower tower)
    {
        if (tower == null || tower.Data == null)
        {
            return;
        }

        if (_nameText != null)
        {
            _nameText.text = tower.Data.name;
        }

        if (_damageText != null)
        {
            _damageText.text = $"{tower.Data.damage:F0}";
        }

        if (_speedText != null)
        {
            // Скорость стрельбы: чем меньше shootInterval, тем быстрее стреляет
            // Показываем как "1 / shootInterval" для понятности или просто shootInterval
            _speedText.text = $"{tower.Data.shootInterval:F1}";
        }

        if (_rangeText != null)
        {
            _rangeText.text = $"{tower.Data.range:F1}";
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
}













