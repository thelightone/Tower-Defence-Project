using UnityEngine;
using System.Collections;

/// <summary>
/// Скилл, который инстанциирует GameObject на сцене и уничтожает его через заданное время
/// </summary>
public class InstantiateSkill : Skill
{
    [Header("Instantiate Settings")]
    [SerializeField] private GameObject prefabToInstantiate;
    [SerializeField] private float lifetime = 5f;
    [SerializeField] private bool useRotation = false;
    [SerializeField] private Vector3 rotationOffset = Vector3.zero;
    
    private GameObject currentInstance;
    private Coroutine destroyCoroutine;
    
    protected override void OnActivated()
    {
    }
    
    protected override void OnDeactivated()
    {
        // Если есть активная корутина уничтожения, останавливаем её
        if (destroyCoroutine != null)
        {
            StopCoroutine(destroyCoroutine);
            destroyCoroutine = null;
        }
    }
    
    protected override void OnExecute(Vector3 position)
    {
        if (prefabToInstantiate == null)
        {
            return;
        }
        
        // Уничтожаем предыдущий экземпляр, если он существует
        if (currentInstance != null)
        {
            Destroy(currentInstance);
            currentInstance = null;
        }
        
        // Останавливаем предыдущую корутину, если она есть
        if (destroyCoroutine != null)
        {
            StopCoroutine(destroyCoroutine);
            destroyCoroutine = null;
        }
        
        // Определяем ротацию
        Quaternion rotation = useRotation ? Quaternion.Euler(rotationOffset) : prefabToInstantiate.transform.rotation;
        
        // Нормализуем высоту до 1.0 (как и для других объектов в игре)
        Vector3 spawnPosition = new Vector3(position.x, 1f, position.z);
        
        // Инстанциируем объект
        currentInstance = Instantiate(prefabToInstantiate, spawnPosition, rotation);
        
        // Запускаем корутину для уничтожения через заданное время
        destroyCoroutine = StartCoroutine(DestroyAfterDelay(currentInstance, lifetime));
    }
    
    /// <summary>
    /// Корутина для уничтожения объекта через заданное время
    /// </summary>
    private IEnumerator DestroyAfterDelay(GameObject instance, float delay)
    {
        yield return new WaitForSeconds(delay);
        
        if (instance != null)
        {
            Destroy(instance);
            
            // Очищаем ссылку, если это текущий экземпляр
            if (currentInstance == instance)
            {
                currentInstance = null;
            }
        }
        
        destroyCoroutine = null;
    }
    
    /// <summary>
    /// Принудительно уничтожает текущий экземпляр (если нужно)
    /// </summary>
    public void DestroyCurrentInstance()
    {
        if (currentInstance != null)
        {
            Destroy(currentInstance);
            currentInstance = null;
        }
        
        if (destroyCoroutine != null)
        {
            StopCoroutine(destroyCoroutine);
            destroyCoroutine = null;
        }
    }
    
    private void OnDestroy()
    {
        // При уничтожении компонента очищаем все ссылки
        if (destroyCoroutine != null)
        {
            StopCoroutine(destroyCoroutine);
        }
        
        if (currentInstance != null)
        {
            Destroy(currentInstance);
        }
    }
}

