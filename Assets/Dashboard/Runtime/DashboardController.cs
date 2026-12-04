using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Sturm.Dashboard {

public sealed class DashboardController : MonitorController
{
    static readonly string[] LayoutNames = { "Signal", "Performer" };

    DashboardView _view;
    int _layout;
    bool _paper;

    protected override void OnEnable()
    {
        base.OnEnable();
        Controls.SetEffects(LayoutNames);
        Controls.EffectSelected += SelectLayout;
        SelectLayout(_layout);
    }

    protected override void BindView(VisualElement stage)
    {
        _view = new DashboardView(stage, this);
        _view.SetLook(_layout, _paper);
    }

    void SelectLayout(int index)
    {
        _layout = (index + LayoutNames.Length) % LayoutNames.Length;
        _view?.SetLook(_layout, _paper);
        Controls.SetSelectedEffect(_layout);
    }

    protected override void RefreshView(Keyboard kb)
    {
        if (kb != null)
        {
            if (kb.leftArrowKey.wasPressedThisFrame) SelectLayout(_layout - 1);
            if (kb.rightArrowKey.wasPressedThisFrame) SelectLayout(_layout + 1);
            if (kb.digit1Key.wasPressedThisFrame) SelectLayout(0);
            if (kb.digit2Key.wasPressedThisFrame) SelectLayout(1);
            if (kb.pKey.wasPressedThisFrame)
            {
                _paper = !_paper;
                _view?.SetLook(_layout, _paper);
            }
        }
        _view?.Refresh();
    }

    protected override void ReleaseView()
    {
        _view?.Release();
        _view = null;
    }

    protected override void OnDisable()
    {
        Controls.EffectSelected -= SelectLayout;
        base.OnDisable();
    }
}

} // namespace Sturm.Dashboard
