using NUnit.Framework;
using System;
using System.Collections.Generic;
using TMPro;
using UnityEditor.SearchService;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using Scene = UnityEngine.SceneManagement.Scene;

public class UIController : MonoBehaviour
{
    [SerializeField] private TMP_Text _waveText;
    [SerializeField] private TMP_Text _livesText;
    [SerializeField] private TMP_Text _resourcesText;

    [SerializeField] private GameObject _towerPanel;
    [SerializeField] private GameObject _towerCardPrefab;
    [SerializeField] private Transform _cardsContainer;

    [SerializeField] private TowerData[] _towers;
    private List<GameObject> _activeCards = new List<GameObject>();

    private Platform _currentPlatform;

    [SerializeField] private GameObject _pausePanel;
    private bool _isGamePaused = false;

    [SerializeField] private GameObject _gameOverPanel;
    [SerializeField] private GameObject _winPanel;

    [SerializeField] private GameObject _star1;
    [SerializeField] private GameObject _star2;
    [SerializeField] private GameObject _star3;

    private void Update()
    {
        HandleEnemyInfoPanelClose();
        HandleTowerInfoPanelClose();
        HandleBarracksInfoPanelClose();
    }

    private void OnEnable()
    {
        Spawner.OnWaveChanged += UpdateWaveText;
        GameManager.OnLivesChanged += UpdateLivesText;
        GameManager.OnResourcesChanged += UpdateResourcesText;
        Platform.OnPlatformClicked += HandlePlatformClicked;
        TowerCard.OnTowerSelected += HandleTowerSelected;
        Spawner.OnWin += ShowWin;
    }

    private void OnDisable()
    {
        Spawner.OnWaveChanged -= UpdateWaveText;
        GameManager.OnLivesChanged -= UpdateLivesText;
        GameManager.OnResourcesChanged -= UpdateResourcesText;
        Platform.OnPlatformClicked -= HandlePlatformClicked;
        TowerCard.OnTowerSelected -= HandleTowerSelected;
        Spawner.OnWin -= ShowWin;
    }

    private void UpdateWaveText(int currentWave)
    {
        _waveText.text = $"{currentWave + 1}/{LevelManager.Instance.currentLevel.waveToWin}";
    }

    private void UpdateLivesText(int currentLives)
    {
        _livesText.text = $"{currentLives}/20";

        if (currentLives <= 0)
        {
            ShowGameOver();
        }
    }

    private void UpdateResourcesText(int currentResources)
    {
        _resourcesText.text = $"{currentResources}";
    }

    private void HandlePlatformClicked(Platform platform)
    {
        // Проверяем, есть ли уже башня на платформе
        if (platform.HasTower())
        {
            return; // Не открываем панель, если башня уже построена
        }
        
        _currentPlatform = platform;
        ShowTowerPanel();
    }

    private void HandleTowerSelected(TowerData towerData)
    {
        if (_currentPlatform.transform.childCount > 1)
        {
            HideTowerPanel();
            return;
        }

        if (GameManager.Instance.resources >= towerData.cost)
        {
            GameManager.Instance.SpendResources(towerData.cost);
            _currentPlatform.PlaceTower(towerData);
            HideTowerPanel();
        }
    }

    private void ShowTowerPanel()
    {
        Platform.towerPanelOpen = true;
        _towerPanel.SetActive(true);
        PopulateTowerCards();
    }

    public void HideTowerPanel()
    {
        _towerPanel.SetActive(false);
        Platform.towerPanelOpen = false;
    }

    private void PopulateTowerCards()
    {
        foreach (var card in _activeCards)
        {
            Destroy(card);
        }
        _activeCards.Clear();

        foreach (var data in _towers)
        {
            GameObject cardGameObject = Instantiate(_towerCardPrefab, _cardsContainer);
            TowerCard card = cardGameObject.GetComponent<TowerCard>();
            card.Initialize(data);
            _activeCards.Add(cardGameObject);
        }
    }

    public void TogglePause()
    {
        _pausePanel.SetActive(!_isGamePaused);
        _isGamePaused = !_isGamePaused;
        GameManager.Instance.SetTimeScale(_isGamePaused ? 0 : 1);
    }

    public void RestartLevel()
    {
        AudioManager.Instance.PlayBattleTheme();
        GameManager.Instance.SetTimeScale(1);
        Scene currentScene = SceneManager.GetActiveScene();
        SceneManager.LoadScene(currentScene.buildIndex);
    }

    public void QuitGame()
    {
        AudioManager.Instance.PlayBattleTheme();
        GameManager.Instance.SetTimeScale(1);
        SceneManager.LoadScene(1);
    }

    private void ShowGameOver()
    {
        AudioManager.Instance.PlayLoseTheme();
        GameManager.Instance.SetTimeScale(0);
        _gameOverPanel.SetActive(true);
    }

    private void ShowWin()
    {
        _star2.SetActive(false);
        _star3.SetActive(false);

        var starsToAdd = 1;

        if(GameManager.Instance.lives>=19)
        {
            _star2.SetActive(true);
            starsToAdd = 2;
        }
        if (GameManager.Instance.lives ==20)
        {
            _star3.SetActive(true);
            starsToAdd= 3;
        }

        if (PlayerPrefs.GetInt("Level" + GameManager.Instance.curLevel, 0) == 0)
        {
            PlayerPrefs.SetInt("Level" + GameManager.Instance.curLevel, 1);
            PlayerPrefs.SetInt("Stars", PlayerPrefs.GetInt("Stars", 0) + starsToAdd);
        }

        AudioManager.Instance.PlayWinTheme();
        _winPanel.SetActive(true);
        if (PlayerPrefs.GetInt("MaxLevel") <= PlayerPrefs.GetInt("CurLevel"))
        {
            PlayerPrefs.SetInt("MaxLevel", PlayerPrefs.GetInt("MaxLevel", 0) + 1);
        }
        GameManager.Instance.SetTimeScale(0);
    }

    public void NextLevel()
    {
        AudioManager.Instance.PlayBattleTheme();
        GameManager.Instance.SetTimeScale(1);
        PlayerPrefs.SetInt("CurLevel", PlayerPrefs.GetInt("CurLevel", 0) + 1);
        SceneManager.LoadScene(2);
    }

    /// <summary>
    /// Обрабатывает клик для закрытия панели информации о враге
    /// </summary>
    private void HandleEnemyInfoPanelClose()
    {
        if (EnemyInfoPanel.Instance == null || !EnemyInfoPanel.Instance.IsPanelActive())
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

        // Проверяем, не кликнули ли на UI элемент (включая саму панель информации о враге)
        if (UnityEngine.EventSystems.EventSystem.current != null &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
        {
            // Если кликнули на UI элемент, не закрываем панель
            return;
        }

        // Создаем луч от камеры
        Camera mainCamera = Camera.main;
        if (mainCamera == null)
        {
            return;
        }

        Ray ray = mainCamera.ScreenPointToRay(screenPos);
        RaycastHit hit;

        // Проверяем, кликнули ли на врага
        if (Physics.Raycast(ray, out hit, Mathf.Infinity))
        {
            Enemy clickedEnemy = hit.collider.GetComponent<Enemy>();
            if (clickedEnemy != null && !clickedEnemy.IsDead)
            {
                // Если кликнули на врага, панель обновится в Enemy.HandleEnemyClick()
                // Не закрываем панель, она обновится с новыми данными
                return;
            }
        }

        // Если кликнули не на врага и не на UI, закрываем панель
        EnemyInfoPanel.Instance.HidePanel();
    }

    /// <summary>
    /// Обрабатывает клик для закрытия панели информации о башне
    /// </summary>
    private void HandleTowerInfoPanelClose()
    {
        if (TowerInfoPanel.Instance == null || !TowerInfoPanel.Instance.IsPanelActive())
        {
            return;
        }

        if (Time.timeScale == 0)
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

        // Проверяем, не кликнули ли на UI элемент (включая саму панель информации о башне)
        if (UnityEngine.EventSystems.EventSystem.current != null &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
        {
            // Если кликнули на UI элемент, не закрываем панель
            return;
        }

        // Создаем луч от камеры
        Camera mainCamera = Camera.main;
        if (mainCamera == null)
        {
            return;
        }

        Ray ray = mainCamera.ScreenPointToRay(screenPos);
        RaycastHit hit;

        // Проверяем, кликнули ли на башню
        LayerMask clickableLayers = ~(1 << LayerMask.NameToLayer("EnemyRange"));
        if (Physics.Raycast(ray, out hit, Mathf.Infinity, clickableLayers))
        {
            // Проверяем оба способа определения башни для надежности
            Tower clickedTower = GetTowerFromFirstChildCollider(hit.collider);
            if (clickedTower == null)
            {
                clickedTower = GetTowerFromHit(hit.collider);
            }
            
            if (clickedTower != null)
            {
                // Если кликнули на башню, панель обновится в Tower.HandleTowerSelection()
                // Не закрываем панель, она обновится с новыми данными
                return;
            }
        }

        // Если кликнули не на башню и не на UI, закрываем панель
        TowerInfoPanel.Instance.HidePanel();
    }

    /// <summary>
    /// Получает башню из коллайдера (аналогично методу в Tower.cs)
    /// </summary>
    private Tower GetTowerFromHit(Collider collider)
    {
        if (collider == null)
        {
            return null;
        }

        // Проверяем, является ли коллайдер частью башни
        Transform colliderTransform = collider.transform;
        Transform parent = colliderTransform.parent;

        if (parent == null)
        {
            return null;
        }

        // Проверяем, есть ли компонент Tower у родителя
        Tower tower = parent.GetComponent<Tower>();
        if (tower != null)
        {
            return tower;
        }

        // Проверяем, есть ли компонент Tower у самого коллайдера
        tower = collider.GetComponent<Tower>();
        if (tower != null)
        {
            return tower;
        }

        return null;
    }

    /// <summary>
    /// Получает башню из коллайдера первого дочернего объекта (аналогично методу в Tower.cs)
    /// </summary>
    private Tower GetTowerFromFirstChildCollider(Collider collider)
    {
        if (collider == null)
        {
            return null;
        }

        // Проверяем, является ли коллайдер частью первого дочернего объекта башни
        Transform colliderTransform = collider.transform;
        Transform parent = colliderTransform.parent;

        if (parent == null)
        {
            return null;
        }

        // Проверяем, есть ли компонент Tower у родителя
        Tower tower = parent.GetComponent<Tower>();
        if (tower == null)
        {
            return null;
        }

        // Находим первый дочерний объект башни (исключая служебные объекты)
        Transform firstChild = GetFirstChildTowerModel(parent);
        if (firstChild == null)
        {
            return null;
        }

        // Проверяем, является ли коллайдер частью первого дочернего объекта или его дочерних объектов
        if (colliderTransform == firstChild || colliderTransform.IsChildOf(firstChild))
        {
            return tower;
        }

        return null;
    }

    /// <summary>
    /// Получает первый дочерний объект башни (исключая служебные объекты)
    /// </summary>
    private Transform GetFirstChildTowerModel(Transform towerTransform)
    {
        if (towerTransform == null || towerTransform.childCount == 0)
        {
            return null;
        }

        // Ищем первый дочерний объект, который не является служебным
        foreach (Transform child in towerTransform)
        {
            // Пропускаем служебные объекты
            if (child.name == "RangeIndicator" || child.GetComponent<Tower>() != null)
            {
                continue;
            }

            return child;
        }

        return null;
    }

    /// <summary>
    /// Обрабатывает клик для закрытия панели информации о бараках
    /// </summary>
    private void HandleBarracksInfoPanelClose()
    {
        if (BarracksInfoPanel.Instance == null || !BarracksInfoPanel.Instance.IsPanelActive())
        {
            return;
        }

        if (Time.timeScale == 0)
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

        // Проверяем, не кликнули ли на UI элемент (включая саму панель информации о бараках)
        if (UnityEngine.EventSystems.EventSystem.current != null &&
            UnityEngine.EventSystems.EventSystem.current.IsPointerOverGameObject())
        {
            // Если кликнули на UI элемент, не закрываем панель
            return;
        }

        // Создаем луч от камеры
        Camera mainCamera = Camera.main;
        if (mainCamera == null)
        {
            return;
        }

        Ray ray = mainCamera.ScreenPointToRay(screenPos);
        RaycastHit hit;

        // Проверяем, кликнули ли на башню-казарму
        LayerMask clickableLayers = ~(1 << LayerMask.NameToLayer("EnemyRange"));
        if (Physics.Raycast(ray, out hit, Mathf.Infinity, clickableLayers))
        {
            // Проверяем оба способа определения башни для надежности
            Tower clickedTower = GetTowerFromFirstChildCollider(hit.collider);
            if (clickedTower == null)
            {
                clickedTower = GetTowerFromHit(hit.collider);
            }

            if (clickedTower != null && clickedTower is BarracksTower)
            {
                // Если кликнули на башню-казарму, панель обновится в BarracksTower.ShowRangeIndicator()
                // Не закрываем панель, она обновится с новыми данными
                return;
            }
        }

        // Если кликнули не на башню-казарму и не на UI, закрываем панель
        BarracksInfoPanel.Instance.HidePanel();
    }
}

