using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace Egc;

/// <summary>
/// Tema - Varianta A: Ceas analogic procedural desenat în întregime în fragment shader (clock.frag).
///  - Space : tranziție lină (Tween) între tema de zi și tema de noapte;
///  - T     : avansează ceasul cu +1 oră;
///  - P / [ / ] : pauză și viteza timpului funcționează nativ prin dt.
/// </summary>
public sealed class ClockScene : Scene
{
    private const string ToggleThemeAction = "ceas: temă zi / noapte";
    private const string AddHourAction = "ceas: +1 oră";

    private Material _clockMat = null!;

    // Timpul afișat de ceas (în secunde de la miezul nopții), sincronizat la pornire cu ora sistemului.
    private double _clockSeconds;
    private int _lastWholeSecond = -1;

    // Secundarul "sare" o dată pe secundă cu o mișcare scurtă EaseOut.
    private Tween _secondTween = null!;

    // Tranziția lină între tema de zi și cea de noapte.
    private bool _isNight;
    private Tween _dialTween = null!;
    private Tween _markTween = null!;
    private Tween _rimTween = null!;
    private Tween _secHandTween = null!;

    // Culorile temei de zi (cadran crem, gradații antracit, ramă aurie, secundar roșu)
    private static readonly Vector3 DayDial = new(0.96f, 0.94f, 0.89f);
    private static readonly Vector3 DayMark = new(0.14f, 0.16f, 0.20f);
    private static readonly Vector3 DayRim = new(0.76f, 0.62f, 0.34f);
    private static readonly Vector3 DaySec = new(0.85f, 0.20f, 0.18f);

    // Culorile temei de noapte (cadran bleumarin închis, gradații luminescente, ramă oțel, secundar cyan)
    private static readonly Vector3 NightDial = new(0.08f, 0.10f, 0.16f);
    private static readonly Vector3 NightMark = new(0.82f, 0.92f, 0.98f);
    private static readonly Vector3 NightRim = new(0.32f, 0.38f, 0.48f);
    private static readonly Vector3 NightSec = new(0.25f, 0.85f, 0.95f);

    public override string Name => "tema: ceas";

    public override IEnumerable<string> ActionNames => new[] { ToggleThemeAction, AddHourAction };

    public override string Status => $"{FormatClockTime()} | {(_isNight ? "noapte" : "zi")}";

    protected override void Load(Input input)
    {
        CameraPosition = new Vector3(0.0f, 0.0f, 4.2f);
        CameraTarget = Vector3.Zero;

        input.Bind(ToggleThemeAction, Keys.Space);
        input.Bind(AddHourAction, Keys.T);

        // Pornim de la ora locală curentă
        DateTime now = DateTime.Now;
        _clockSeconds = now.Hour * 3600.0 + now.Minute * 60.0 + now.Second + now.Millisecond / 1000.0;
        _lastWholeSecond = (int)Math.Floor(_clockSeconds);

        float initialSecAngle = (_lastWholeSecond % 60) * 6.0f;
        _secondTween = Tween.Float(initialSecAngle, initialSecAngle, 0.18f, Easing.EaseOut);

        // Tween-uri pentru culorile temei zi/noapte
        _dialTween = new Tween(DayDial, DayDial, 0.8f, Easing.EaseInOut);
        _markTween = new Tween(DayMark, DayMark, 0.8f, Easing.EaseInOut);
        _rimTween = new Tween(DayRim, DayRim, 0.8f, Easing.EaseInOut);
        _secHandTween = new Tween(DaySec, DaySec, 0.8f, Easing.EaseInOut);

        // Un singur dreptunghi (Quad) transparent în afara cadranului rotund
        Mesh quad = AddMesh(Shapes.Quad(2.8f, 2.8f));

        _clockMat = AddMaterial("ceas", "procedural.vert", "clock.frag")
            .Param("uRimWidth", 0.015f, 0.08f, 0.038f)
            .Param("uMoonPhase", 0.0f, 1.0f, 0.35f)
            .Param("uShowMoon", 0, 1, 1);

        _clockMat.Transparent = true;

        _clockMat.Uniforms.Set("uDialColor", DayDial);
        _clockMat.Uniforms.Set("uMarkColor", DayMark);
        _clockMat.Uniforms.Set("uRimColor", DayRim);
        _clockMat.Uniforms.Set("uSecondHandColor", DaySec);

        UpdateHandUniforms();

        AddObject("ceas", quad, _clockMat);
    }

    public override void Update(float dt, Input input)
    {
        base.Update(dt, input);

        // Avansare cu +1 oră la apăsarea tastei T
        if (input.WasPressed(AddHourAction))
        {
            _clockSeconds = (_clockSeconds + 3600.0) % 86400.0;
            ConsolePanel.PrintMessage($"ceas: ora setată la {FormatClockTime()}");
        }

        // Comutare lină zi / noapte cu Space
        if (input.WasPressed(ToggleThemeAction))
        {
            _isNight = !_isNight;
            _dialTween.GoTo(_isNight ? NightDial : DayDial, 0.8f);
            _markTween.GoTo(_isNight ? NightMark : DayMark, 0.8f);
            _rimTween.GoTo(_isNight ? NightRim : DayRim, 0.8f);
            _secHandTween.GoTo(_isNight ? NightSec : DaySec, 0.8f);
            ConsolePanel.PrintMessage($"ceas: temă {(_isNight ? "de noapte" : "de zi")}");
        }

        // Timpul de joc (respectă pauza P și scara timpului [ ])
        _clockSeconds += dt;
        int wholeSecond = (int)Math.Floor(_clockSeconds);
        if (wholeSecond != _lastWholeSecond)
        {
            int steps = wholeSecond - _lastWholeSecond;
            _lastWholeSecond = wholeSecond;

            float current = _secondTween.Scalar % 360.0f;
            if (current < 0.0f) current += 360.0f;
            float target = current + steps * 6.0f;

            _secondTween.From = new Vector3(current, 0.0f, 0.0f);
            _secondTween.To = new Vector3(target, 0.0f, 0.0f);
            _secondTween.Duration = 0.18f;
            _secondTween.Restart();
        }

        _secondTween.Update(dt);
        _dialTween.Update(dt);
        _markTween.Update(dt);
        _rimTween.Update(dt);
        _secHandTween.Update(dt);

        // Actualizăm uniformele în material
        _clockMat.Uniforms.Set("uDialColor", _dialTween.Value);
        _clockMat.Uniforms.Set("uMarkColor", _markTween.Value);
        _clockMat.Uniforms.Set("uRimColor", _rimTween.Value);
        _clockMat.Uniforms.Set("uSecondHandColor", _secHandTween.Value);

        UpdateHandUniforms();
    }

    private void UpdateHandUniforms()
    {
        double daySec = _clockSeconds % 86400.0;
        if (daySec < 0.0) daySec += 86400.0;

        float hours = (float)(daySec / 3600.0) % 12.0f;
        float minutes = (float)((daySec % 3600.0) / 60.0);

        float hourAngle = hours * 30.0f;       // 360° / 12 ore = 30° / oră
        float minuteAngle = minutes * 6.0f;    // 360° / 60 min = 6° / minut
        float secondAngle = _secondTween.Scalar % 360.0f;

        _clockMat.Uniforms.Set("uHourAngle", hourAngle);
        _clockMat.Uniforms.Set("uMinuteAngle", minuteAngle);
        _clockMat.Uniforms.Set("uSecondAngle", secondAngle);
    }

    private string FormatClockTime()
    {
        int total = (int)Math.Floor(_clockSeconds) % 86400;
        if (total < 0) total += 86400;
        int h = total / 3600;
        int m = (total % 3600) / 60;
        int s = total % 60;
        return $"{h:00}:{m:00}:{s:00}";
    }

    public override IEnumerable<string> Describe()
    {
        foreach (string line in base.Describe()) yield return line;
        yield return $"Ora ceasului   : {FormatClockTime()}";
        yield return $"Temă vizuală   : {(_isNight ? "noapte" : "zi")} (Space = comutare)";
    }
}