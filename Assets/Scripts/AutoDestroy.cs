using UnityEngine;
using System.Collections;

public class AutoDestroy : MonoBehaviour
{
    [SerializeField] private float _destroyDelay = 1f;
    private Coroutine _destroyCoroutine;

    private void Start()
    {
        StartDestroyTimer();
    }

    public void SetDestroyDelay(float delay)
    {
        _destroyDelay = delay;
        
        // Если таймер уже запущен, перезапускаем его
        if (_destroyCoroutine != null)
        {
            StopCoroutine(_destroyCoroutine);
        }
        
        StartDestroyTimer();
    }

    private void StartDestroyTimer()
    {
        _destroyCoroutine = StartCoroutine(DestroyAfterDelay());
    }

    private IEnumerator DestroyAfterDelay()
    {
        yield return new WaitForSeconds(_destroyDelay);
        Destroy(gameObject);
    }
}
