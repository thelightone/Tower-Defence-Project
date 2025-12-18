using UnityEngine;

/// <summary>
/// ScriptableObject с данными солдата
/// </summary>
[CreateAssetMenu(fileName = "SoldierData", menuName = "Scriptable Objects/SoldierData")]
public class SoldierData : ScriptableObject
{
    [Header("Combat Settings")]
    [Tooltip("Урон, наносимый солдатом")]
    public float damage = 10f;
    
    [Tooltip("Интервал атаки в секундах")]
    public float attackInterval = 1f;
    
    [Tooltip("Радиус атаки")]
    public float attackRange = 2f;
    
    [Tooltip("Радиус обнаружения врагов")]
    public float detectionRange = 5f;
    
    [Header("Movement Settings")]
    [Tooltip("Скорость движения к позиции на пути")]
    public float moveSpeed = 3f;
    
    [Header("Health Settings")]
    [Tooltip("Здоровье солдата")]
    public float health = 50f;
    
    [Tooltip("Броня солдата (в процентах, уменьшает получаемый урон)")]
    public float armor = 0f;
    
    [Header("Visual Settings")]
    [Tooltip("Префаб солдата")]
    public GameObject prefab;
    
    [Header("Audio Settings")]
    [Tooltip("Звук атаки")]
    public AudioClip attackClip;
    
    [Tooltip("Звук смерти")]
    public AudioClip deathClip;
}

