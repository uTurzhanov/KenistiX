using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

public class TutorialConnectorZone : MonoBehaviour
{
    private VRTutorialController _controller;
    private XRSocketInteractor _socket;
    private bool _isOccupied = false;

    public void Init(VRTutorialController controller)
    {
        _controller = controller;
        _isOccupied = false;

        if (_socket == null)
        {
            // Ищем XRSocketInteractor на текущем объекте или в дочерних
            _socket = GetComponentInChildren<XRSocketInteractor>();
        }

        if (_socket != null)
        {
            // Переподписываемся на случай повторной инициализации
            _socket.selectEntered.RemoveListener(OnSocketSelectEntered);
            _socket.selectExited.RemoveListener(OnSocketSelectExited);

            _socket.selectEntered.AddListener(OnSocketSelectEntered);
            _socket.selectExited.AddListener(OnSocketSelectExited);

            // Если объект уже вставлен в сокет на момент включения
            if (_socket.hasSelection && _socket.firstInteractableSelected != null)
            {
                HandleInteractableAttached(_socket.firstInteractableSelected);
            }
        }
        else
        {
            Debug.LogWarning($"[TutorialConnectorZone] На объекте {gameObject.name} и его дочерних элементах не найден компонент XRSocketInteractor!");
        }
    }

    private void OnDestroy()
    {
        if (_socket != null)
        {
            _socket.selectEntered.RemoveListener(OnSocketSelectEntered);
            _socket.selectExited.RemoveListener(OnSocketSelectExited);
        }
    }

    private void OnSocketSelectEntered(SelectEnterEventArgs args)
    {
        HandleInteractableAttached(args.interactableObject);
    }

    private void OnSocketSelectExited(SelectExitEventArgs args)
    {
        if (!_isOccupied || _controller == null) return;

        if (IsWireEnd(args.interactableObject))
        {
            _isOccupied = false;
            _controller.NotifyWireEndDisconnected();
        }
    }

    private void HandleInteractableAttached(IXRSelectInteractable interactable)
    {
        if (_isOccupied || _controller == null) return;

        if (IsWireEnd(interactable))
        {
            _isOccupied = true;
            _controller.NotifyWireEndConnected();
        }
    }

    private bool IsWireEnd(IXRSelectInteractable interactable)
    {
        if (interactable == null) return false;

        Transform objTransform = interactable.transform;
        string lowerName = objTransform.name.ToLower();

        return objTransform.GetComponentInParent<XRGrabInteractable>() != null
               || lowerName.Contains("wire")
               || lowerName.Contains("plug")
               || lowerName.Contains("end");
    }
}