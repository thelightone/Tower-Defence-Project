using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Компонент для обработки перетаскивания башен.
/// При удержании и перемещении башня поднимается вверх и следует за курсором.
/// При отпускании возвращается на исходную позицию.
/// При обычном клике показывается радиус поражения (обрабатывается Tower.cs).
/// </summary>
[RequireComponent(typeof(Tower))]
public class TowerDragHandler : MonoBehaviour
{
    [SerializeField] private float _liftHeight = 2f;
    [SerializeField] private float _followSpeed = 15f;
    [SerializeField] private float _dragThreshold = 30f; // Минимальное расстояние в пикселях для начала драга
    
    private Tower _tower;
    private bool _isDragging = false;
    private bool _isPotentialDrag = false; // Состояние ожидания драга
    private bool _wasSimpleClick = false; // Флаг простого клика (без драга)
    private Vector3 _originalPosition;
    private Vector3 _targetPosition;
    private Camera _mainCamera;
    private Vector2 _initialScreenPosition; // Начальная позиция нажатия
    
    private void Awake()
    {
        _tower = GetComponent<Tower>();
        _mainCamera = Camera.main;
    }
    
    private void Update()
    {
        if (_isDragging)
        {
            HandleDrag();
        }
        else if (_isPotentialDrag)
        {
            HandlePotentialDrag();
        }
        else
        {
            HandleInput();
        }
    }
    
    private void HandleInput()
    {
        // Проверяем, не открыта ли панель башен и не на паузе
        if (Platform.towerPanelOpen || Time.timeScale == 0)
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
        
        if (wasPressed)
        {
            // Проверяем, кликнули ли на эту башню (через коллайдер первого дочернего объекта)
            Ray ray = _mainCamera.ScreenPointToRay(screenPos);
            RaycastHit hit;
            
            // Получаем LayerMask, исключая слой EnemyRange
            LayerMask clickableLayers = ~(1 << LayerMask.NameToLayer("EnemyRange"));
            
            if (Physics.Raycast(ray, out hit, Mathf.Infinity, clickableLayers))
            {
                // Получаем башню через коллайдер первого дочернего объекта
                Tower clickedTower = GetTowerFromFirstChildCollider(hit.collider);
                
                if (clickedTower != null && clickedTower == _tower)
                {
                    // Начали потенциальный драг - запоминаем позицию
                    _isPotentialDrag = true;
                    _initialScreenPosition = screenPos;
                    _originalPosition = transform.position;
                }
            }
        }
    }
    
    private void HandlePotentialDrag()
    {
        var touch = Touchscreen.current?.primaryTouch;
        var mouse = Mouse.current;
        
        bool isHeld = false;
        Vector2 currentScreenPos = Vector2.zero;
        bool wasReleased = false;
        
        // Проверяем touch input
        if (touch != null)
        {
            if (touch.press.isPressed)
            {
                isHeld = true;
                currentScreenPos = touch.position.ReadValue();
            }
            else if (touch.press.wasReleasedThisFrame)
            {
                wasReleased = true;
                currentScreenPos = touch.position.ReadValue();
            }
        }
        // Проверяем mouse input
        else if (mouse != null)
        {
            if (mouse.leftButton.isPressed)
            {
                isHeld = true;
                currentScreenPos = mouse.position.ReadValue();
            }
            else if (mouse.leftButton.wasReleasedThisFrame)
            {
                wasReleased = true;
                currentScreenPos = mouse.position.ReadValue();
            }
        }
        
        // Вычисляем расстояние перемещения один раз
        float distanceMoved = Vector2.Distance(_initialScreenPosition, currentScreenPos);
        
        if (wasReleased || !isHeld)
        {
            // Отпустили - проверяем, был ли это простой клик
            if (wasReleased)
            {
                if (distanceMoved < _dragThreshold)
                {
                    // Это был простой клик без драга - показываем радиус
                    _wasSimpleClick = true;
                    // Показываем радиус напрямую, чтобы избежать проблем с порядком выполнения Update()
                    Tower.SelectTowerStatic(_tower);
                }
            }
            
            // Отменяем потенциальный драг
            _isPotentialDrag = false;
            return;
        }
        
        // Проверяем, переместился ли курсор/палец достаточно далеко
        if (distanceMoved >= _dragThreshold)
        {
            // Начинаем драг
            StartDrag();
        }
    }
    
    private void HandleDrag()
    {
        var touch = Touchscreen.current?.primaryTouch;
        var mouse = Mouse.current;
        
        bool isHeld = false;
        Vector2 screenPos = Vector2.zero;
        
        // Проверяем touch input
        if (touch != null && touch.press.isPressed)
        {
            isHeld = true;
            screenPos = touch.position.ReadValue();
        }
        // Проверяем mouse input
        else if (mouse != null && mouse.leftButton.isPressed)
        {
            isHeld = true;
            screenPos = mouse.position.ReadValue();
        }
        
        if (!isHeld)
        {
            EndDrag();
            return;
        }
        
        // Уведомляем TowerMergeManager о перемещении
        if (TowerMergeManager.Instance != null)
        {
            TowerMergeManager.Instance.Drag(_tower, screenPos);
        }
        else
        {
            // Fallback: если менеджер не найден, используем старую логику
            UpdateDragPosition(screenPos);
        }
    }
    
    /// <summary>
    /// Проверяет, находится ли башня в состоянии потенциального драга
    /// </summary>
    public bool IsPotentialDrag => _isPotentialDrag;
    
    /// <summary>
    /// Проверяет, был ли это простой клик (без драга)
    /// </summary>
    public bool WasSimpleClick
    {
        get
        {
            if (_wasSimpleClick)
            {
                _wasSimpleClick = false; // Сбрасываем флаг после чтения
                return true;
            }
            return false;
        }
    }
    
    private void StartDrag()
    {
        _isDragging = true;
        _isPotentialDrag = false; // Сбрасываем состояние потенциального драга
        _originalPosition = transform.position;
        
        // Уведомляем TowerMergeManager о начале драга
        if (TowerMergeManager.Instance != null)
        {
            TowerMergeManager.Instance.StartDrag(_tower);
        }
        
        // Скрываем индикатор радиуса при перетаскивании
        _tower.HideRangeIndicator();
        
        // Поднимаем башню вверх
        Vector3 liftedPosition = _originalPosition + Vector3.up * _liftHeight;
        transform.position = liftedPosition;
        _targetPosition = liftedPosition;
    }
    
    private void UpdateDragPosition(Vector2 screenPosition)
    {
        // Проецируем позицию курсора на плоскость на высоте башни
        Ray ray = _mainCamera.ScreenPointToRay(screenPosition);
        Plane plane = new Plane(Vector3.up, _originalPosition + Vector3.up * _liftHeight);
        
        if (plane.Raycast(ray, out float distance))
        {
            Vector3 worldPoint = ray.GetPoint(distance);
            _targetPosition = worldPoint;
        }
        
        // Плавно перемещаем башню к целевой позиции
        transform.position = Vector3.Lerp(transform.position, _targetPosition, Time.deltaTime * _followSpeed);
    }
    
    private void EndDrag()
    {
        _isDragging = false;
        
        // Уведомляем TowerMergeManager о завершении драга
        if (TowerMergeManager.Instance != null)
        {
            TowerMergeManager.Instance.EndDrag(_tower);
        }
        else
        {
            // Если менеджер не найден, возвращаем башню на место
            ReturnToOriginalPosition();
        }
    }
    
    private void ReturnToOriginalPosition()
    {
        // Плавно возвращаем башню на место
        StartCoroutine(ReturnCoroutine());
    }
    
    private System.Collections.IEnumerator ReturnCoroutine()
    {
        Vector3 startPosition = transform.position;
        float elapsedTime = 0f;
        float returnDuration = 0.3f;
        
        while (elapsedTime < returnDuration)
        {
            elapsedTime += Time.deltaTime;
            float t = elapsedTime / returnDuration;
            
            // Используем плавную кривую для возврата
            t = Mathf.SmoothStep(0f, 1f, t);
            
            transform.position = Vector3.Lerp(startPosition, _originalPosition, t);
            yield return null;
        }
        
        transform.position = _originalPosition;
    }
    
    /// <summary>
    /// Проверяет, перетаскивается ли башня в данный момент
    /// </summary>
    public bool IsDragging => _isDragging;
    
    /// <summary>
    /// Получает башню из коллайдера, если коллайдер принадлежит первому дочернему объекту башни
    /// </summary>
    private static Tower GetTowerFromFirstChildCollider(Collider collider)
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
    private static Transform GetFirstChildTowerModel(Transform towerTransform)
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
}

