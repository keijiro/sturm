using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace Sturm.Dashboard {

public sealed class DashboardController : MonitorController
{
    static readonly string[] LayoutNames = { "Signal", "Performer", "Random" };

    [SerializeField, HideInInspector] Shader _audioPlotShader = null;

    internal AudioHistoryPlots AudioPlots { get; private set; }

    DashboardView _view;
    const int RandomLayout = 2;
    readonly System.Random _random = new();
    RectInt[] _randomCells;
    int _layout;
    bool _paper;

    protected override void OnEnable()
    {
        AudioPlots = new AudioHistoryPlots(_audioPlotShader, Audio);
        Audio.WaveReceived += AudioPlots.AppendWave;
        base.OnEnable();
        Controls.SetEffects(LayoutNames);
        Controls.EffectSelected += SelectLayout;
        Controls.SetSelectedEffect(_layout);
    }

    protected override void BindView(VisualElement stage)
    {
        _view = new DashboardView(stage, this);
        ApplyLook();
    }

    void ApplyLook()
    {
        AudioPlots.SetPaper(_paper);
        _view?.SetLook(_layout, _layout == RandomLayout ? _randomCells : null, _paper);
    }

    void SelectLayout(int index)
    {
        _layout = (index + LayoutNames.Length) % LayoutNames.Length;
        if (_layout == RandomLayout)
            _randomCells = DashboardView.GenerateLayout(_random);
        ApplyLook();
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
            if (kb.rKey.wasPressedThisFrame) SelectLayout(RandomLayout);
            if (kb.pKey.wasPressedThisFrame)
            {
                _paper = !_paper;
                ApplyLook();
            }
        }
    }

    void LateUpdate()
    {
        _view?.Refresh();
        AudioPlots.Render(Audio, Time.unscaledTimeAsDouble);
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
        Audio.WaveReceived -= AudioPlots.AppendWave;
        AudioPlots.Release();
    }
}

} // namespace Sturm.Dashboard
