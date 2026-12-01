#version 330 core

// Tema - Varianta A: Ceas analogic procedural complet.
// Coordonatele UV sunt centrate in [-1, 1] unde (0, 0) este centrul cadranului.

in vec3 vColor;
in vec2 vUV;

uniform bool uShowUV;
uniform float uTime;

// Unghiurile acelor in grade (0 = ora 12, cresc in sensul acelor de ceasornic)
uniform float uHourAngle;
uniform float uMinuteAngle;
uniform float uSecondAngle;

// Culori animate (zi / noapte)
uniform vec3 uDialColor;
uniform vec3 uMarkColor;
uniform vec3 uRimColor;
uniform vec3 uSecondHandColor;

// Parametri reglabili cu sagetile
uniform float uRimWidth;    // grosimea ramei exterioare
uniform float uMoonPhase;   // faza lunii: 0.0 = luna noua, 0.5 = luna plina, 1.0 = luna noua
uniform int uShowMoon;      // 1 = afiseaza fereastra cu faza lunii, 0 = ascunde

out vec4 FragColor;

const float PI = 3.14159265359;
const float TWO_PI = 6.28318530718;

// Distanta 2D exacta de la punctul p la segmentul [a, b]
float sdSegment(vec2 p, vec2 a, vec2 b)
{
    vec2 pa = p - a;
    vec2 ba = b - a;
    float h = clamp(dot(pa, ba) / dot(ba, ba), 0.0, 1.0);
    return length(pa - ba * h);
}

// Masca anti-aliased (1 in interior unde d <= 0, 0 in exterior) folosind fwidth
float fillMask(float d)
{
    float aa = max(fwidth(d), 0.0015);
    return 1.0 - smoothstep(-aa, aa, d);
}

// Directia unitara pentru un unghi in grade masurat de la ora 12, in sens orar
vec2 clockDir(float angleDeg)
{
    float rad = radians(angleDeg);
    return vec2(sin(rad), cos(rad));
}

void main()
{
    if (uShowUV)
    {
        FragColor = vec4(vUV, 0.0, 1.0);
        return;
    }

    // Coordonate centrate in [-1, 1]
    vec2 p = vUV * 2.0 - 1.0;
    float r = length(p);

    // 1. Cadranul rotund: in afara razei outerR, dreptunghiul este complet transparent (alfa = 0)
    float outerR = 0.96;
    float innerR = outerR - uRimWidth;
    float alpha = fillMask(r - outerR);
    if (alpha <= 0.001)
    {
        discard;
    }

    // Culoarea de baza a cadranului (cu o usoara umbrire spre margine)
    vec3 color = uDialColor * (1.0 - 0.06 * smoothstep(0.3, innerR, r));

    // 2. Bonus: fereastra cu faza lunii in partea de jos a cadranului (ora 6)
    if (uShowMoon != 0)
    {
        vec2 moonCenter = vec2(0.0, -0.34);
        float moonWindowR = 0.145;
        float dWin = length(p - moonCenter) - moonWindowR;
        float winMask = fillMask(dWin);

        if (winMask > 0.0)
        {
            // Cerul noptii din interiorul ferestrei + cateva stele fine
            vec3 sky = vec3(0.05, 0.08, 0.16);
            float star1 = fillMask(length(p - (moonCenter + vec2(-0.07, 0.05))) - 0.006);
            float star2 = fillMask(length(p - (moonCenter + vec2(0.08, 0.03))) - 0.005);
            sky += vec3(0.85, 0.90, 1.0) * (star1 + star2);

            // Discul lunii si umbra pamantului deplasata dupa uMoonPhase
            float moonR = 0.095;
            float dMoon = length(p - moonCenter) - moonR;
            float moonDisc = fillMask(dMoon);

            float phaseOffset = (uMoonPhase - 0.5) * 2.0 * (moonR * 1.95);
            float dShadow = length(p - (moonCenter + vec2(phaseOffset, 0.0))) - moonR * 1.02;
            float shadowMask = fillMask(dShadow);

            vec3 moonCol = vec3(0.98, 0.93, 0.72);
            vec3 winColor = mix(sky, moonCol, moonDisc * (1.0 - shadowMask));

            // Rama subtire a ferestrei
            float winBorder = fillMask(abs(dWin) - 0.006);
            winColor = mix(winColor, uRimColor, winBorder);

            color = mix(color, winColor, winMask);
        }
    }

    // 3. Cele 60 de gradatii (atan(p.x, p.y) = unghi de la ora 12, in sens orar)
    float angle = atan(p.x, p.y); // in [-PI, PI]
    if (angle < 0.0) angle += TWO_PI;

    float tickStep = TWO_PI / 60.0;
    float tickIndex = floor(angle / tickStep + 0.5);
    float tickAngle = tickIndex * tickStep;
    bool isHourTick = mod(tickIndex, 5.0) < 0.5;

    vec2 tickDir = vec2(sin(tickAngle), cos(tickAngle));
    float tickOuter = innerR - 0.025;
    float tickInner = tickOuter - (isHourTick ? 0.115 : 0.055);
    float tickHalfWidth = isHourTick ? 0.013 : 0.0055;

    float dTick = sdSegment(p, tickDir * tickInner, tickDir * tickOuter) - tickHalfWidth;
    color = mix(color, uMarkColor, fillMask(dTick));

    // Inel interior decorativ fin
    float dInnerRing = abs(r - (innerR - 0.165)) - 0.003;
    color = mix(color, uMarkColor * 0.7 + uDialColor * 0.3, fillMask(dInnerRing) * 0.45);

    // 4. Rama exterioara (cu reflexie metalica subtila)
    float rimMask = fillMask(innerR - r);
    float rimHighlight = 0.85 + 0.25 * cos(angle - 0.7);
    color = mix(color, uRimColor * rimHighlight, 1.0 - rimMask);

    // 5. Acele ceasului (desenate in ordine: orar, minutar, secundar)
    // Orarul
    vec2 hDir = clockDir(uHourAngle);
    float dHour = sdSegment(p, -hDir * 0.06, hDir * 0.48) - 0.022;
    color = mix(color, uMarkColor, fillMask(dHour));

    // Minutarul
    vec2 mDir = clockDir(uMinuteAngle);
    float dMin = sdSegment(p, -mDir * 0.08, mDir * 0.72) - 0.014;
    color = mix(color, uMarkColor, fillMask(dMin));

    // Secundarul (cu contragreutate in spate)
    vec2 sDir = clockDir(uSecondAngle);
    float dSec = sdSegment(p, -sDir * 0.18, sDir * 0.78) - 0.0065;
    float dCounterWeight = length(p + sDir * 0.14) - 0.020;
    float secMask = max(fillMask(dSec), fillMask(dCounterWeight));
    color = mix(color, uSecondHandColor, secMask);

    // Capacul central
    float capOuter = fillMask(r - 0.042);
    float capInner = fillMask(r - 0.018);
    color = mix(color, uSecondHandColor, capOuter);
    color = mix(color, uRimColor, capInner);

    FragColor = vec4(color, alpha);
}