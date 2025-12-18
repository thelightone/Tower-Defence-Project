using NUnit.Framework;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class AudioHelper : MonoBehaviour
{
    [SerializeField] private List<Button> _buttons = new List<Button>();

    private void Start()
    {
        foreach (var button in _buttons)
        {
            button.onClick.AddListener(() => AudioManager.Instance.PlayButtonClick());
        }
    }
}
