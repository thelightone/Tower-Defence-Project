using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Централизованный менеджер для объединения башен.
/// Управляет логикой перетаскивания и объединения башен одного типа.
/// </summary>
public class TowerMergeManager : MonoBehaviour
{
    public static TowerMergeManager Instance { get; private set; }
    
    [SerializeField] private LayerMask _platformLayerMask = -1;
    
    private Tower _draggedTower;
    private Vector3 _originalTowerPosition;
    private Vector2 _lastScreenPosition;
    private Camera _mainCamera;
    
    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        
        Instance = this;
        _mainCamera = Camera.main;
    }
    
    /// <summary>
    /// Начинает перетаскивание башни
    /// </summary>
    public void StartDrag(Tower tower)
    {
        if (tower == null)
        {
            return;
        }
        
        _draggedTower = tower;
        _originalTowerPosition = tower.transform.position;
        _lastScreenPosition = Vector2.zero;
        
        // Скрываем индикатор радиуса при перетаскивании
        tower.HideRangeIndicator();
        
        // Уведомляем башню о начале перетаскивания
        tower.OnDragStart();
    }
    
    /// <summary>
    /// Обновляет позицию башни во время перетаскивания
    /// </summary>
    public void Drag(Tower tower, Vector2 screenPos)
    {
        if (tower == null || _mainCamera == null)
        {
            return;
        }
        
        // Сохраняем последнюю позицию для использования в EndDrag
        _lastScreenPosition = screenPos;
        
        // Проецируем позицию курсора на плоскость на высоте башни
        Ray ray = _mainCamera.ScreenPointToRay(screenPos);
        Plane plane = new Plane(Vector3.up, _originalTowerPosition + Vector3.up * 2f);
        
        if (plane.Raycast(ray, out float distance))
        {
            Vector3 worldPoint = ray.GetPoint(distance);
            tower.transform.position = worldPoint;
        }
    }
    
    /// <summary>
    /// Завершает перетаскивание и пытается объединить или переместить башню
    /// </summary>
    public void EndDrag(Tower draggedTower)
    {
        if (draggedTower == null)
        {
            return;
        }
        
        Platform targetPlatform = GetPlatformUnderCursor();
        
        if (targetPlatform == null)
        {
            // Вернуть на место
            ReturnTower(draggedTower);
            _draggedTower = null;
            _lastScreenPosition = Vector2.zero;
            return;
        }
        
        TryMergeOrMove(draggedTower, targetPlatform);
        _draggedTower = null;
        _lastScreenPosition = Vector2.zero;
    }
    
    /// <summary>
    /// Получает платформу под курсором
    /// </summary>
    private Platform GetPlatformUnderCursor()
    {
        if (_mainCamera == null)
        {
            return null;
        }
        
        Vector2 screenPos = GetCurrentScreenPosition();
        if (screenPos == Vector2.zero)
        {
            return null;
        }
        
        Ray ray = _mainCamera.ScreenPointToRay(screenPos);
        // Исключаем слой EnemyRange из маски
        LayerMask clickableLayers = _platformLayerMask & ~(1 << LayerMask.NameToLayer("EnemyRange"));
        if (Physics.Raycast(ray, out RaycastHit hit, Mathf.Infinity, clickableLayers))
        {
            return hit.collider.GetComponent<Platform>();
        }
        
        return null;
    }
    
    /// <summary>
    /// Получает текущую позицию курсора/касания
    /// </summary>
    private Vector2 GetCurrentScreenPosition()
    {
        // Используем сохраненную позицию, если она есть
        if (_lastScreenPosition != Vector2.zero)
        {
            return _lastScreenPosition;
        }
        
        var touch = Touchscreen.current?.primaryTouch;
        var mouse = Mouse.current;
        
        if (touch != null)
        {
            return touch.position.ReadValue();
        }
        
        if (mouse != null)
        {
            return mouse.position.ReadValue();
        }
        
        return Vector2.zero;
    }
    
    /// <summary>
    /// Пытается объединить или переместить башню
    /// </summary>
    private void TryMergeOrMove(Tower draggedTower, Platform targetPlatform)
    {
        Tower targetTower = targetPlatform.GetTower();
        
        if (targetTower == null)
        {
            // Перемещаем на пустую платформу
            MoveTower(draggedTower, targetPlatform);
            return;
        }
        
        if (targetTower == draggedTower)
        {
            // Бросил на то же место
            ReturnTower(draggedTower);
            return;
        }
        
        // Проверяем возможность merge
        if (CanMerge(draggedTower, targetTower))
        {
            Merge(draggedTower, targetTower, targetPlatform);
        }
        else
        {
            ReturnTower(draggedTower);
        }
    }
    
    /// <summary>
    /// Проверяет, можно ли объединить две башни
    /// </summary>
    private bool CanMerge(Tower tower1, Tower tower2)
    {
        if (tower1 == null || tower2 == null)
        {
            return false;
        }
        
        TowerData data1 = tower1.Data;
        TowerData data2 = tower2.Data;
        
        if (data1 == null || data2 == null)
        {
            return false;
        }
        
        // Проверяем, что башни одного типа и уровня
        if (data1.level == data2.level && data1.nextLevelData != null)
        {
            return true;
        }
        
        return false;
    }
    
    /// <summary>
    /// Объединяет две башни в одну более сильную
    /// </summary>
    private void Merge(Tower tower1, Tower tower2, Platform targetPlatform)
    {
        TowerData nextLevelData = tower1.Data.nextLevelData;
        
        if (nextLevelData == null)
        {
            Debug.LogWarning("Cannot merge: nextLevelData is null");
            ReturnTower(tower1);
            return;
        }
        
        // Удаляем обе башни
        Platform originalPlatform1 = tower1.Platform;
        Platform originalPlatform2 = tower2.Platform;
        
        // Уничтожаем солдат перед уничтожением башен (если это казармы)
        if (tower1 is BarracksTower barracks1)
        {
            barracks1.DestroyAllSoldiers();
        }
        if (tower2 is BarracksTower barracks2)
        {
            barracks2.DestroyAllSoldiers();
        }
        
        Destroy(tower1.gameObject);
        Destroy(tower2.gameObject);
        
        // Создаём новую башню на целевой платформе
        Tower newTower = targetPlatform.PlaceTower(nextLevelData);
        
        // Убеждаемся, что новая башня правильно связана с платформой
        if (newTower != null && newTower.Platform != targetPlatform)
        {
            newTower.Platform = targetPlatform;
        }
        
        // Если новая башня - казарма, инициализируем её солдат
        if (newTower is BarracksTower newBarracksTower)
        {
            // Уничтожаем всех солдат (если есть) и респавним
            newBarracksTower.DestroyAllSoldiers();
            // Используем корутину для задержки, чтобы башня успела инициализироваться
            StartCoroutine(InitializeBarracksAfterMerge(newBarracksTower));
        }
        
        // Здесь можно добавить эффект, звук, анимацию объединения
        OnTowerMerged?.Invoke(targetPlatform);
    }
    
    /// <summary>
    /// Перемещает башню на новую платформу
    /// </summary>
    private void MoveTower(Tower tower, Platform newPlatform)
    {
        if (tower == null || newPlatform == null)
        {
            return;
        }
        
        Platform oldPlatform = tower.Platform;
        
        // Обновляем родителя и позицию
        tower.transform.SetParent(newPlatform.transform);
        tower.transform.position = newPlatform.transform.position;
        tower.Platform = newPlatform;
        
        OnTowerMoved?.Invoke(tower, oldPlatform, newPlatform);
    }
    
    /// <summary>
    /// Возвращает башню на исходную позицию
    /// </summary>
    private void ReturnTower(Tower tower)
    {
        if (tower == null || tower.Platform == null)
        {
            return;
        }
        
        StartCoroutine(ReturnTowerCoroutine(tower));
    }
    
    /// <summary>
    /// Корутина для плавного возврата башни на место
    /// </summary>
    private System.Collections.IEnumerator ReturnTowerCoroutine(Tower tower)
    {
        Vector3 startPosition = tower.transform.position;
        Vector3 targetPosition = tower.Platform.transform.position;
        float elapsedTime = 0f;
        float returnDuration = 0.3f;
        
        while (elapsedTime < returnDuration && tower != null)
        {
            elapsedTime += Time.deltaTime;
            float t = elapsedTime / returnDuration;
            t = Mathf.SmoothStep(0f, 1f, t);
            
            tower.transform.position = Vector3.Lerp(startPosition, targetPosition, t);
            yield return null;
        }
        
        if (tower != null)
        {
            tower.transform.position = targetPosition;
        }
    }
    
    // События для уведомления других систем
    public delegate void TowerMergedHandler(Platform platform);
    public static event TowerMergedHandler OnTowerMerged;
    
    public delegate void TowerMovedHandler(Tower tower, Platform oldPlatform, Platform newPlatform);
    public static event TowerMovedHandler OnTowerMoved;
    
    /// <summary>
    /// Корутина для инициализации казармы после объединения
    /// </summary>
    private System.Collections.IEnumerator InitializeBarracksAfterMerge(BarracksTower barracksTower)
    {
        // Ждем один кадр, чтобы башня успела полностью инициализироваться
        yield return null;
        
        if (barracksTower != null)
        {
            barracksTower.ResetSpawnState();
            barracksTower.InitializeSoldierPositions();
        }
    }
}

