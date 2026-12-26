using static Scopie.LibQhy;

namespace Scopie;

internal readonly struct CameraControl
{
    private const double ExposureFactor = 1_000_000.0;
    private readonly IntPtr _qhyHandle;
    private readonly ControlId _controlId;
    private readonly bool _hasMinMaxStep;
    private readonly double _min;
    private readonly double _max;
    private readonly double _step;

    // these take thousands of times slower than other controls to fetch. also i don't care about them. ignore them.
    private static readonly ControlId[] SlowControls = [
        ControlId.CONTROL_CFWPORT,
        ControlId.CONTROL_CFWSLOTSNUM,
    ];

    public static bool TryGet(IntPtr qhyHandle, ControlId controlId, out CameraControl cameraControl)
    {
        if (Array.IndexOf(SlowControls, controlId) != -1 || IsQHYCCDControlAvailable(qhyHandle, controlId) != 0)
        {
            cameraControl = default;
            return false;
        }

        cameraControl = new CameraControl(qhyHandle, controlId);
        return true;
    }

    private CameraControl(IntPtr qhyHandle, ControlId controlId)
    {
        _qhyHandle = qhyHandle;
        _controlId = controlId;
        _hasMinMaxStep = GetQHYCCDParamMinMaxStep(qhyHandle, controlId, out _min, out _max, out _step) == 0;
        if (_controlId == ControlId.CONTROL_EXPOSURE)
        {
            _min /= ExposureFactor;
            _max /= ExposureFactor;
            _step /= ExposureFactor;
        }
    }

    public double Value
    {
        get
        {
            var v = GetQHYCCDParam(_qhyHandle, _controlId);
            if (_controlId == ControlId.CONTROL_EXPOSURE)
                v /= ExposureFactor;
            return v;
        }
        set
        {
            if (_controlId == ControlId.CONTROL_EXPOSURE)
                value *= ExposureFactor;
            Check(SetQHYCCDParam(_qhyHandle, _controlId, value));
        }
    }

    public string Description => _hasMinMaxStep ? $"{_controlId} ({_min}-{_max} by {_step})" : $"{_controlId} (readonly)";
}

internal readonly struct CameraControlValue(CameraControl cameraControl)
{
    public CameraControl CameraControl => cameraControl;
    private readonly double _value = cameraControl.Value;
    public string Value => _value == uint.MaxValue ? "-1" : _value.ToString();
}
