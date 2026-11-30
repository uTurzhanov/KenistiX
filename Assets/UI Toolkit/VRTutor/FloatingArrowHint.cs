using UnityEngine;

public class FloatingArrowHint : MonoBehaviour
{
    [Header("Настройки движения вверх-вниз")]
    [Tooltip("Амплитуда движения вверх-вниз (в метрах)")]
    [SerializeField] private float amplitude = 0.08f;

    [Tooltip("Скорость покачивания")]
    [SerializeField] private float frequency = 3.0f;

    private Vector3 _startLocalPos;

    private void OnEnable()
    {
        _startLocalPos = transform.localPosition;
    }

    private void Update()
    {
        float offsetY = Mathf.Sin(Time.time * frequency) * amplitude;
        transform.localPosition = _startLocalPos + Vector3.up * offsetY;
    }
}