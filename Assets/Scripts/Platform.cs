using System;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.EventSystems;

public class Platform : MonoBehaviour
{
    public static event Action<Platform> OnPlatformClicked;
    [SerializeField] private LayerMask _platformLayerMask;
    public static bool towerPanelOpen { get; set; } = false;

    private void Update()
    {
        if (towerPanelOpen || Time.timeScale ==0)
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
        if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }

        Ray ray = Camera.main.ScreenPointToRay(screenPos);
        // Исключаем слой EnemyRange из маски
        LayerMask clickableLayers = _platformLayerMask & ~(1 << LayerMask.NameToLayer("EnemyRange"));
        if (Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, clickableLayers))
        {
            if (hit.collider != null)
            {
                Platform platform = hit.collider.GetComponent<Platform>();
                if (platform != null)
                {
                   OnPlatformClicked?.Invoke(platform);
                   AudioManager.Instance.PlayButtonClick();
                }
            }
        }
    }

    public Tower PlaceTower(TowerData data)
    {
        GameObject towerObject = Instantiate(data.prefab, transform.position, Quaternion.identity, transform);
        Tower tower = towerObject.GetComponent<Tower>();
        
        if (tower != null)
        {
            tower.Platform = this;
        }
        
        return tower;
    }
    
    public bool HasTower()
    {
        // Проверяем, есть ли среди дочерних объектов башня
        // childCount > 1, потому что один дочерний объект может быть сам индикатор или другой элемент
        // Более надежно проверить наличие компонента Tower
        foreach (Transform child in transform)
        {
            if (child.GetComponent<Tower>() != null)
            {
                return true;
            }
        }
        return false;
    }
    
    /// <summary>
    /// Получает башню, установленную на этой платформе
    /// </summary>
    public Tower GetTower()
    {
        return GetComponentInChildren<Tower>();
    }
}
