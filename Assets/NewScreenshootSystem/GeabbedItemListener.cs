using System.Collections.Generic;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class GrabbedItemListener : MonoBehaviour
{
    [Header("Опционально (если вешается на конкретный прибор)")]
    [Tooltip("Название прибора для журнала (если пусто — берётся имя GameObject)")]
    [SerializeField] private string customDisplayName;

    [Tooltip("Опционально: фиксированная точка камеры относительно прибора. Если не задана — камера наведётся автоматически по Bounds.")]
    [SerializeField] private Transform customCameraPoint;
    [Range(1f, 179f)]
    [SerializeField] private float customFieldOfView = 50f;

    [Tooltip("Опционально: показания 3D-дисплеев именно этого прибора")]
    [SerializeField] private List<TMPDataMapping> itemDataMappings = new List<TMPDataMapping>();

    private XRGrabInteractable _grabInteractable;
    private XRBaseInteractor _interactor;

    public string DisplayName => string.IsNullOrWhiteSpace(customDisplayName) ? gameObject.name : customDisplayName;
    public Transform CustomCameraPoint => customCameraPoint;
    public float CustomFieldOfView => customFieldOfView;
    public List<TMPDataMapping> ItemDataMappings => itemDataMappings;

    private void Awake()
    {
        _grabInteractable = GetComponent<XRGrabInteractable>();
        _interactor = GetComponent<XRBaseInteractor>();
    }

    private void OnEnable()
    {
        if (_grabInteractable != null)
        {
            _grabInteractable.selectEntered.AddListener(OnObjectGrabbed);
            _grabInteractable.selectExited.AddListener(OnObjectReleased);
        }

        if (_interactor != null)
        {
            _interactor.selectEntered.AddListener(OnInteractorSelectEntered);
            _interactor.selectExited.AddListener(OnInteractorSelectExited);
        }
    }

    private void OnDisable()
    {
        if (_grabInteractable != null)
        {
            _grabInteractable.selectEntered.RemoveListener(OnObjectGrabbed);
            _grabInteractable.selectExited.RemoveListener(OnObjectReleased);
        }

        if (_interactor != null)
        {
            _interactor.selectEntered.RemoveListener(OnInteractorSelectEntered);
            _interactor.selectExited.RemoveListener(OnInteractorSelectExited);
        }
    }

    // Вариант 1: Скрипт висит на самом приборе
    private void OnObjectGrabbed(SelectEnterEventArgs args)
    {
        if (HeldObjectScreenshotService.Instance != null)
        {
            HeldObjectScreenshotService.Instance.NotifyObjectGrabbed(gameObject, this);
        }
    }

    private void OnObjectReleased(SelectExitEventArgs args)
    {
        if (_grabInteractable != null && _grabInteractable.isSelected)
            return;

        if (HeldObjectScreenshotService.Instance != null)
        {
            HeldObjectScreenshotService.Instance.NotifyObjectReleased(gameObject);
        }
    }

    // Вариант 2: Скрипт висит на контроллере (NearFarInteractor)
    private void OnInteractorSelectEntered(SelectEnterEventArgs args)
    {
        var targetObj = args.interactableObject?.transform.gameObject;
        if (targetObj == null || HeldObjectScreenshotService.Instance == null) return;

        // Игнорируем всё, что не является хватаемым предметом (например, телепорты или ручки)
        if (targetObj.GetComponentInParent<XRGrabInteractable>() == null)
            return;

        var itemConfig = targetObj.GetComponentInParent<GrabbedItemListener>();
        HeldObjectScreenshotService.Instance.NotifyObjectGrabbed(targetObj, itemConfig);
    }

    private void OnInteractorSelectExited(SelectExitEventArgs args)
    {
        var targetObj = args.interactableObject?.transform.gameObject;
        if (targetObj == null || HeldObjectScreenshotService.Instance == null) return;

        HeldObjectScreenshotService.Instance.NotifyObjectReleased(targetObj);
    }
}