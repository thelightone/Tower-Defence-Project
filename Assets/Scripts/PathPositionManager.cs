using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Менеджер для управления позициями солдат на пути
/// </summary>
public class PathPositionManager : MonoBehaviour
{
    private static PathPositionManager _instance;
    public static PathPositionManager Instance
    {
        get
        {
            if (_instance == null)
            {
                _instance = FindFirstObjectByType<PathPositionManager>();
                if (_instance == null)
                {
                    GameObject go = new GameObject("PathPositionManager");
                    _instance = go.AddComponent<PathPositionManager>();
                }
            }
            return _instance;
        }
    }

    private Path _path;
    private Dictionary<Vector3, bool> _occupiedPositions;
    private const float POSITION_TOLERANCE = 0.1f;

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
        
        _path = FindFirstObjectByType<Path>();
        _occupiedPositions = new Dictionary<Vector3, bool>();
    }

    /// <summary>
    /// Получает доступные позиции на пути для размещения солдат
    /// </summary>
    /// <param name="count">Количество позиций</param>
    /// <param name="spacing">Расстояние между солдатами</param>
    /// <returns>Массив позиций</returns>
    public Vector3[] GetAvailablePositions(int count, float spacing = 1.5f)
    {
        // Проверяем путь каждый раз (на случай, если он появился позже)
        if (_path == null)
        {
            _path = FindFirstObjectByType<Path>();
        }
        
        if (_path == null || _path.wayPoints == null || _path.wayPoints.Length < 2)
        {
            Debug.LogWarning($"PathPositionManager: Path not found or invalid! Path: {(_path != null ? "found" : "null")}, WayPoints: {(_path?.wayPoints?.Length ?? 0)}");
            return new Vector3[0];
        }
        
        List<Vector3> positions = new List<Vector3>();
        
        // Проходим по всем сегментам пути
        for (int i = 0; i < _path.wayPoints.Length - 1 && positions.Count < count; i++)
        {
            if (_path.wayPoints[i] == null || _path.wayPoints[i + 1] == null)
            {
                continue;
            }
            
            Vector3 start = _path.wayPoints[i].transform.position;
            Vector3 end = _path.wayPoints[i + 1].transform.position;
            Vector3 direction = (end - start).normalized;
            float segmentLength = Vector3.Distance(start, end);
            
            // Размещаем солдат вдоль сегмента
            float currentDistance = spacing;
            while (currentDistance < segmentLength && positions.Count < count)
            {
                Vector3 position = start + direction * currentDistance;
                
                // Проверяем, не занята ли позиция
                if (!IsPositionOccupied(position))
                {
                    positions.Add(position);
                    MarkPositionAsOccupied(position);
                }
                
                currentDistance += spacing;
            }
        }
        
        Debug.Log($"PathPositionManager: Found {positions.Count} available positions out of {count} requested.");
        return positions.ToArray();
    }

    /// <summary>
    /// Освобождает позицию
    /// </summary>
    public void ReleasePosition(Vector3 position)
    {
        Vector3 key = FindNearestOccupiedPosition(position);
        if (key != Vector3.zero)
        {
            _occupiedPositions.Remove(key);
        }
    }

    /// <summary>
    /// Проверяет, занята ли позиция
    /// </summary>
    private bool IsPositionOccupied(Vector3 position)
    {
        foreach (var occupiedPos in _occupiedPositions.Keys)
        {
            if (Vector3.Distance(position, occupiedPos) < POSITION_TOLERANCE)
            {
                return true;
            }
        }
        return false;
    }

    /// <summary>
    /// Помечает позицию как занятую
    /// </summary>
    private void MarkPositionAsOccupied(Vector3 position)
    {
        _occupiedPositions[position] = true;
    }

    /// <summary>
    /// Находит ближайшую занятую позицию
    /// </summary>
    private Vector3 FindNearestOccupiedPosition(Vector3 position)
    {
        Vector3 nearest = Vector3.zero;
        float nearestDistance = float.MaxValue;
        
        foreach (var occupiedPos in _occupiedPositions.Keys)
        {
            float distance = Vector3.Distance(position, occupiedPos);
            if (distance < nearestDistance && distance < POSITION_TOLERANCE)
            {
                nearestDistance = distance;
                nearest = occupiedPos;
            }
        }
        
        return nearest;
    }

    /// <summary>
    /// Очищает все занятые позиции
    /// </summary>
    public void ClearOccupiedPositions()
    {
        _occupiedPositions.Clear();
    }
}

