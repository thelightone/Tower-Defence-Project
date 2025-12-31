using NUnit.Framework;
using System.Collections.Generic;
using TMPro;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class LevelsMenuManager : MonoBehaviour
{
    [SerializeField] private List<Transform> levels = new List<Transform> ();
    [SerializeField] private GameObject _startPanel;
    [SerializeField] private TMP_Text _levelText;
    [SerializeField] private TMP_Text _nameText;
    [SerializeField] private TMP_Text _descrText;
    [SerializeField] private Image _image;

    [SerializeField] private string[] _names;
    [SerializeField] private string[] _descrs;
    [SerializeField] private Sprite[] _images;

    [SerializeField] private TMP_Text _starsText;

    public void SetLevel(int id)
    {
        PlayerPrefs.SetInt("CurLevel", id);
        _startPanel.SetActive(true);
        _levelText.text = "LEVEL " + (id+1);

        _nameText.text = _names[id];
        _descrText.text = _descrs[id];
        _image.sprite = _images[id];

    }

    public void StartGame()
    {
        SceneManager.LoadScene(2);
    }

    private void Start()
    {
        var unlockedId = PlayerPrefs.GetInt("MaxLevel", 0);

        for (int i = 0; i <= unlockedId; i++)
        {
            levels[i].GetChild(2).gameObject.SetActive(false);
            levels[i].GetChild(1).gameObject.SetActive(false);
        }
        levels[unlockedId].GetChild(1).gameObject.SetActive(true);

        _starsText.text = PlayerPrefs.GetInt("Stars", 0).ToString();
    }
}
