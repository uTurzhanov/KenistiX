using System.Collections.Generic;
using UnityEngine;

public class HeldObjectScreenshotService : MonoBehaviour
{
    public static HeldObjectScreenshotService Instance { get; private set; }

    [Header("Режим работы")]
    [Tooltip("Если включено и в руках есть предмет — снимает его. Если руки пусты — срабатывает обычный Dropdown.")]
    [SerializeField] private bool preferHeldObjectMode = true;

    [Header("Авто-наведение на предмет в руках")]
    [SerializeField] private float defaultHeldObjectFov = 50f;
    [SerializeField] private float framingPadding = 1.45f;

    [Header("Опционально: запасной сервис (если вызывают без аргумента)")]
    [SerializeField] private ScreenshotCaptureService fallbackScreenshotService;

    private GameObject _currentHeldObject;
    private GrabbedItemListener _currentHeldItemConfig;
    private Transform _dynamicCameraAnchor;

    public GameObject CurrentHeldObject => _currentHeldObject;

    private void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;

        var anchorGo = new GameObject("HeldObjectCameraAnchor");
        anchorGo.transform.SetParent(transform);
        _dynamicCameraAnchor = anchorGo.transform;
    }

    public void NotifyObjectGrabbed(GameObject grabbedObj, GrabbedItemListener itemConfig = null)
    {
        _currentHeldObject = grabbedObj;
        _currentHeldItemConfig = itemConfig;
    }

    public void NotifyObjectReleased(GameObject releasedObj)
    {
        if (_currentHeldObject == releasedObj)
        {
            _currentHeldObject = null;
            _currentHeldItemConfig = null;
        }
    }

    public void TriggerSmartScreenshot(ScreenshotCaptureService targetService = null)
    {
        var activeService = targetService != null ? targetService : fallbackScreenshotService;
        if (activeService == null)
        {
            Debug.LogWarning("[HeldObjectScreenshotService] Не передан активный ScreenshotCaptureService!");
            return;
        }

        if (preferHeldObjectMode && _currentHeldObject != null)
        {
            CapturePointConfig dynamicConfig = BuildConfigForHeldObject(_currentHeldObject, _currentHeldItemConfig);
            activeService.TakeScreenshot(dynamicConfig, $"HELD_{_currentHeldObject.name}");
        }
        else
        {
            activeService.TakeScreenshot();
        }
    }

    private CapturePointConfig BuildConfigForHeldObject(GameObject targetObj, GrabbedItemListener itemConfig)
    {
        string title = itemConfig != null ? itemConfig.DisplayName : targetObj.name;
        float fov = defaultHeldObjectFov;
        List<TMPDataMapping> mappings = itemConfig != null ? itemConfig.ItemDataMappings : new List<TMPDataMapping>();

        if (itemConfig != null && itemConfig.CustomCameraPoint != null)
        {
            _dynamicCameraAnchor.SetPositionAndRotation(
                itemConfig.CustomCameraPoint.position,
                itemConfig.CustomCameraPoint.rotation
            );
            fov = itemConfig.CustomFieldOfView;
        }
        else
        {
            Bounds bounds = CalculateObjectBounds(targetObj);
            float maxExtent = Mathf.Max(bounds.extents.x, bounds.extents.y, bounds.extents.z);
            if (maxExtent < 0.02f) maxExtent = 0.1f;

            float fovRad = fov * Mathf.Deg2Rad;
            float distance = (maxExtent * framingPadding) / Mathf.Sin(fovRad * 0.5f);

            Vector3 viewDir = (targetObj.transform.forward + Vector3.up * 0.3f + targetObj.transform.right * 0.25f).normalized;
            _dynamicCameraAnchor.position = bounds.center + viewDir * distance;
            _dynamicCameraAnchor.LookAt(bounds.center);
        }

        return new CapturePointConfig
        {
            pointName = title,
            point = _dynamicCameraAnchor,
            fieldOfView = fov,
            dataMappings = mappings
        };
    }

    private Bounds CalculateObjectBounds(GameObject target)
    {
        var renderers = target.GetComponentsInChildren<Renderer>();
        if (renderers.Length == 0)
            return new Bounds(target.transform.position, Vector3.one * 0.15f);

        Bounds combined = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
        {
            combined.Encapsulate(renderers[i].bounds);
        }
        return combined;
    }
}