using Christina.UI;
using UnityEngine;
using uWindowCapture;

public class HideMenu : MonoBehaviour
{

    // Serielles Field für das GameObject, das gesetzt werden soll
    [SerializeField] private GameObject targetGameObject;
    [SerializeField] private ToggleSwitch toggle;

    // uWindowCapture is a Win32 native plugin, and merely READING UwcWindowList brings
    // the capture manager into existence: its static accessors go through
    // UwcManager.instance, which AddComponents one on demand, and that component's Awake
    // immediately P/Invokes. On Linux the call cannot resolve, so the touch itself is what
    // produced the DllNotFoundException spam -- disabling the manager afterwards does not
    // help, because the next read just creates another one. The only fix is not to ask.
    // On Linux the portal's stream takes the place of the selected window. It is polled,
    // because it starts and ends outside Unity.
#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
    private bool _streaming;

    void Update()
    {
        bool streaming = LinuxCapture.Status == LinuxCapture.State.Streaming;
        if (streaming == _streaming) return;
        _streaming = streaming;
        HandleActiveWindowChanged(streaming);
    }
#endif

    void OnEnable()
    {
#if UNITY_STANDALONE_LINUX && !UNITY_EDITOR
        _streaming = LinuxCapture.Status == LinuxCapture.State.Streaming;
        HandleActiveWindowChanged(_streaming);
#else
        UwcWindowList.OnActiveWindowChanged += HandleActiveWindowChanged;
        HandleActiveWindowChanged(UwcWindowList.thereIsActiveWindow);
#endif
    }

    void OnDisable()
    {
#if !UNITY_STANDALONE_LINUX || UNITY_EDITOR
        UwcWindowList.OnActiveWindowChanged -= HandleActiveWindowChanged;
#endif
    }

    void HandleActiveWindowChanged(bool hasActiveWindow)
    {
        targetGameObject.SetActive(hasActiveWindow);
        if (!hasActiveWindow && toggle.CurrentValue)
        {
            toggle.Toggle();
        }
    }
}
