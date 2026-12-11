// Varianta A: scena de noapte (piateta cu luna, felinare si lanterna)
using OpenTK.Mathematics;
using OpenTK.Windowing.GraphicsLibraryFramework;

namespace Egc;

/// <summary>
/// Tema, varianta A: o piateta noaptea. Trei feluri de lumina, toate in night.frag (Blinn-Phong pe fragment):
///  - luna: lumina directionala, slaba si albastruie;
///  - 4 felinare: lumini punctiforme cu atenuare; J le aprinde / stinge lin, pe rand (Tween);
///  - lanterna: lumina spot din pozitia camerei spre tinta ei; U o porneste / opreste lin (Tween).
/// Casele, stalpii, bancile si fantana sunt scalate neuniform (se verifica cu V).
/// </summary>
public sealed class NightScene : Scene
{
    private const string ToggleLamps = "felinarele: aprinse / stinse, pe rand";
    private const string ToggleFlashlight = "lanterna: pornita / oprita";

    private const int LampCount = 4;   // la fel ca LAMPS din night.frag
    private static readonly Vector3 LampColor = new(1.0f, 0.72f, 0.38f);
    private static readonly Vector3 MoonPosition = new(-12.0f, 10.0f, -35.0f);   // unde se vede luna pe cer

    private Material _night = null!;
    private readonly Vector3[] _lampPos = new Vector3[LampCount];
    private readonly SceneObject[] _bulbs = new SceneObject[LampCount];
    private readonly Tween[] _lampPower = new Tween[LampCount];
    private readonly float[] _lampDelay = new float[LampCount];   // cat mai asteapta felinarul pana porneste (-1 = nimic)
    private bool _lampsOn = true;

    private Tween _spotPower = null!;
    private bool _spotOn = true;

    private float _time;   // timpul de joc, pentru palpaire

    public override string Name => "tema A: noapte";

    public override IEnumerable<string> ActionNames => new[] { ToggleLamps, ToggleFlashlight };

    public override string Status =>
        $"felinare {(_lampsOn ? "aprinse" : "stinse")} | lanterna {(_spotOn ? "pornita" : "oprita")}";

    protected override void Load(Input input)
    {
        CameraPosition = new Vector3(0.0f, 5.0f, 13.0f);
        CameraTarget = new Vector3(0.0f, 1.0f, -1.0f);

        input.Bind(ToggleLamps, Keys.J);
        input.Bind(ToggleFlashlight, Keys.U);

        // Materialul: un singur program pentru toate obiectele luminate, culoarea vine din Tint.
        _night = AddMaterial("noapte", "phong.vert", "night.frag")
            .Param("uMoonStrength", 0.0f, 1.0f, 0.35f)
            .Param("uSpotAngle", 5.0f, 40.0f, 16.0f)
            .Param("uKs", 0.0f, 1.5f, 0.4f)
            .Param("uShininess", 1.0f, 64.0f, 12.0f);
        _night.Uniforms.Set("uAmbient", new Vector3(0.035f, 0.04f, 0.07f));
        _night.Uniforms.Set("uMoonDir", -MoonPosition.Normalized());   // directia in care merge lumina lunii
        _night.Uniforms.Set("uMoonColor", new Vector3(0.55f, 0.65f, 1.0f));
        _night.Uniforms.Set("uLampColor", LampColor);
        _night.Uniforms.Set("uSpotPos", CameraPosition);
        _night.Uniforms.Set("uSpotDir", CameraTarget - CameraPosition);

        Mesh quad = AddMesh(Shapes.Quad(30.0f, 30.0f));
        Mesh cube = AddMesh(Shapes.Cube());
        Mesh sphere = AddMesh(Shapes.Sphere(0.5f, 32, 16));
        Mesh cylinder = AddMesh(Shapes.Cylinder(0.5f, 1.0f, 32));
        Mesh torus = AddMesh(Shapes.Torus(0.55f, 0.12f, 48, 16));

        SceneObject ground = AddObject("pavaj", quad, _night);
        ground.Transform.Rotation = new Vector3(-90.0f, 0.0f, 0.0f);   // din planul XY in planul XZ
        ground.Tint = new Color4(0.45f, 0.45f, 0.48f, 1.0f);

        // Casele, bancile, soclul: cuburi scalate NEUNIFORM.
        AddBox("casa 1", cube, new Vector3(-6.5f, 0.0f, -5.0f), new Vector3(4.0f, 3.0f, 3.0f), new Color4(0.85f, 0.75f, 0.6f, 1.0f));
        AddBox("casa 2", cube, new Vector3(0.0f, 0.0f, -7.0f), new Vector3(5.0f, 4.0f, 2.5f), new Color4(0.7f, 0.55f, 0.5f, 1.0f));
        AddBox("casa 3", cube, new Vector3(6.5f, 0.0f, -5.0f), new Vector3(3.5f, 2.5f, 3.5f), new Color4(0.75f, 0.8f, 0.85f, 1.0f));
        AddBox("banca 1", cube, new Vector3(-3.0f, 0.0f, 3.0f), new Vector3(1.6f, 0.4f, 0.5f), new Color4(0.5f, 0.35f, 0.2f, 1.0f));
        AddBox("banca 2", cube, new Vector3(3.0f, 0.0f, 3.0f), new Vector3(1.6f, 0.4f, 0.5f), new Color4(0.5f, 0.35f, 0.2f, 1.0f));
        AddBox("soclu", cube, new Vector3(0.0f, 0.6f, 0.0f), new Vector3(0.4f, 0.8f, 0.4f), new Color4(0.6f, 0.6f, 0.62f, 1.0f));

        SceneObject basin = AddObject("fantana", cylinder, _night);
        basin.Transform.Position = new Vector3(0.0f, 0.3f, 0.0f);
        basin.Transform.Scale = new Vector3(3.0f, 0.6f, 3.0f);   // cilindru turtit
        basin.Tint = new Color4(0.55f, 0.57f, 0.6f, 1.0f);

        SceneObject statue = AddObject("statuie", torus, _night);
        statue.Transform.Position = new Vector3(0.0f, 2.1f, 0.0f);
        statue.Transform.Rotation = new Vector3(90.0f, 0.0f, 0.0f);   // torul sta vertical
        statue.Spin = new Vector3(0.0f, 20.0f, 0.0f);
        statue.Tint = new Color4(0.9f, 0.7f, 0.3f, 1.0f);

        // Felinarele: stalp + bec. Pozitiile ajung in shader ca tablou de uniforme.
        Vector3[] lampBases =
        {
            new(-4.5f, 0.0f, -1.5f), new(4.5f, 0.0f, -1.5f), new(-4.5f, 0.0f, 4.0f), new(4.5f, 0.0f, 4.0f),
        };
        for (int i = 0; i < LampCount; i++)
        {
            AddBox($"stalp {i + 1}", cube, lampBases[i], new Vector3(0.12f, 2.8f, 0.12f), new Color4(0.15f, 0.15f, 0.17f, 1.0f));

            _lampPos[i] = lampBases[i] + new Vector3(0.0f, 3.0f, 0.0f);
            _night.Uniforms.Set($"uLampPos[{i}]", _lampPos[i]);

            // Becul: sfera mica desenata FARA lumina (materialul de baza).
            _bulbs[i] = AddObject($"bec {i + 1}", sphere);
            _bulbs[i].Transform.Position = _lampPos[i];
            _bulbs[i].Transform.Scale = new Vector3(0.35f);
            _bulbs[i].ShowNormals = false;

            _lampPower[i] = Tween.Float(1.0f, 1.0f, 0.1f, Easing.EaseInOut);   // la pornire felinarele sunt aprinse
            _lampDelay[i] = -1.0f;
        }

        // Luna se vede ca o sfera mare si departata, tot fara lumina.
        SceneObject moon = AddObject("luna", sphere);
        moon.Transform.Position = MoonPosition;
        moon.Transform.Scale = new Vector3(4.0f);
        moon.Tint = new Color4(0.85f, 0.9f, 1.0f, 1.0f);
        moon.ShowNormals = false;

        _spotPower = Tween.Float(1.0f, 1.0f, 0.1f, Easing.EaseOut);   // lanterna porneste aprinsa
    }

    /// <summary>Un cub scalat (NEUNIFORM), cu baza la inaltimea position.Y.</summary>
    private SceneObject AddBox(string name, Mesh cube, Vector3 position, Vector3 size, Color4 color)
    {
        SceneObject box = AddObject(name, cube, _night);
        box.Transform.Position = position + new Vector3(0.0f, size.Y / 2.0f, 0.0f);
        box.Transform.Scale = size;
        box.Tint = color;
        return box;
    }

    public override void Update(float dt, Input input)
    {
        base.Update(dt, input);   // Spin (statuia)
        _time += dt;

        if (input.WasPressed(ToggleLamps))
        {
            _lampsOn = !_lampsOn;
            for (int i = 0; i < LampCount; i++) _lampDelay[i] = 0.4f * i;   // pe rand, la 0.4 s unul dupa altul
            ConsolePanel.PrintMessage($"felinarele se {(_lampsOn ? "aprind" : "sting")}");
        }
        if (input.WasPressed(ToggleFlashlight))
        {
            _spotOn = !_spotOn;
            _spotPower.GoTo(_spotOn ? 1.0f : 0.0f, 0.4f);
            ConsolePanel.PrintMessage($"lanterna {(_spotOn ? "pornita" : "oprita")}");
        }

        for (int i = 0; i < LampCount; i++)
        {
            // Felinarul isi asteapta randul, apoi isi schimba intensitatea lin (Tween).
            if (_lampDelay[i] >= 0.0f)
            {
                _lampDelay[i] -= dt;
                if (_lampDelay[i] < 0.0f) _lampPower[i].GoTo(_lampsOn ? 1.0f : 0.0f, 0.6f);
            }
            _lampPower[i].Update(dt);

            // Bonus: palpaire usoara, fiecare felinar in alt ritm.
            float flicker = 1.0f - 0.08f * (0.5f + 0.5f * MathF.Sin(_time * (6.0f + 2.3f * i) + 1.7f * i));
            float power = _lampPower[i].Scalar * flicker;
            _night.Uniforms.Set($"uLampPower[{i}]", power);

            // Becul e cu atat mai luminos cu cat felinarul e mai aprins.
            float k = 0.12f + 0.88f * power;
            _bulbs[i].Tint = new Color4(1.0f * k, 0.85f * k, 0.6f * k, 1.0f);
        }

        // Lanterna: pleaca din camera, spre punctul la care se uita camera.
        _spotPower.Update(dt);
        _night.Uniforms.Set("uSpotPos", Camera.Position);
        _night.Uniforms.Set("uSpotDir", Camera.Target - Camera.Position);
        _night.Uniforms.Set("uSpotPower", _spotPower.Scalar);
    }

    public override IEnumerable<string> Describe()
    {
        foreach (string line in base.Describe()) yield return line;
        yield return $"Felinare       : {(_lampsOn ? "aprinse" : "stinse")}, intensitati: " +
                     string.Join(", ", _lampPower.Select(t => t.Scalar.ToString("0.00")));
        yield return $"Lanterna       : {(_spotOn ? "pornita" : "oprita")}, intensitate {_spotPower.Scalar:0.00}";
    }
}