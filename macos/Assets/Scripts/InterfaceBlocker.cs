using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Keeps a click in a dialog away from the interface behind it.
///
/// The dialogs are IMGUI, the toolbar and the lists are uGUI, and neither system knows that the
/// other has used a click. A click on a tab of the F1 panel also chose the entry of the window
/// list behind it, so VIP-Sim began to capture a window nobody had asked for. An invisible
/// surface above every canvas takes those clicks while a dialog is open.
///
/// The event system stays on: UniWindowController on macOS uses it every frame without a check.
/// </summary>
public static class InterfaceBlocker
{
    private static GameObject _surface;
    private static GameObject _focused;

    public static bool Active => _surface != null && _surface.activeSelf;

    public static void Set(bool on)
    {
        if (Active == on) return;

        if (_surface == null)
        {
            _surface = new GameObject("Dialog blocker", typeof(Canvas), typeof(GraphicRaycaster), typeof(Image));
            var canvas = _surface.GetComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            canvas.sortingOrder = short.MaxValue;
            _surface.GetComponent<Image>().color = Color.clear;
        }
        _surface.SetActive(on);

        // Enter and Space press the focused control, also when it is behind a dialog. It gets
        // the focus back afterwards, so that keyboard users do not start again at the top.
        var events = EventSystem.current;
        if (events == null) return;
        if (on)
        {
            _focused = events.currentSelectedGameObject;
            events.SetSelectedGameObject(null);
        }
        else if (_focused != null && _focused.activeInHierarchy)
        {
            events.SetSelectedGameObject(_focused);
        }
    }
}
