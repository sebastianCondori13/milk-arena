#ifndef MILK_COMMON_INCLUDED
#define MILK_COMMON_INCLUDED

// Globales que escribe MilkEnvironment. Se comparten entre cielo, niebla, agua y bloques
// para que los objetos lejanos se fundan exactamente con el horizonte, como en el juego móvil.
float3 _MilkSkyZenith;
float3 _MilkSkyHorizon;
float3 _MilkSkyBelow;
float3 _MilkHazeColor;
float3 _MilkAmbientTop;
float3 _MilkAmbientBottom;
float3 _MilkSunColor;
float3 _MilkSunDir;
float _MilkFogDensity;
float _MilkFogStart;
float _MilkHazeTop;
float _MilkHazeBottom;
float _MilkLightmapGain;

float3 MilkSky(float3 dir)
{
    float up = saturate(dir.y);
    float3 c = lerp(_MilkSkyHorizon, _MilkSkyZenith, pow(up, 0.55));
    return lerp(c, _MilkSkyBelow, saturate(-dir.y * 7.0));
}

float3 MilkApplyFog(float3 color, float3 positionWS)
{
    float3 v = positionWS - _WorldSpaceCameraPos;
    float d = length(v);
    float k = max(0.0, d - _MilkFogStart) * _MilkFogDensity;
    float f = 1.0 - exp(-k * k);
    return lerp(color, MilkSky(v / max(d, 0.001)), f);
}

// Neblina baja: en el video las paredes se aclaran hacia abajo, antes de tocar el lago.
float3 MilkApplyHaze(float3 color, float y)
{
    float h = saturate((_MilkHazeTop - y) / max(_MilkHazeTop - _MilkHazeBottom, 0.001));
    return lerp(color, _MilkHazeColor, h * h * (3.0 - 2.0 * h) * 0.88);
}

// Luz de lo que no está horneado (personajes, efectos): casi plana, sin brillos, como el original.
float3 MilkLighting(float3 normalWS, float wrap)
{
    float ndl = dot(normalWS, _MilkSunDir);
    float wrapped = saturate((ndl + wrap) / (1.0 + wrap));
    float3 hemi = lerp(_MilkAmbientBottom, _MilkAmbientTop, normalWS.y * 0.5 + 0.5);
    return hemi + _MilkSunColor * wrapped;
}

// Tono propio de cada cara vertical de lo que está horneado: un poco más clara la que mira al sol,
// más oscura la de la sombra. Los pisos y techos (cara de arriba) quedan igual que la luz horneada.
float MilkForm(float3 normalWS, float strength)
{
    float side = 1.0 - abs(normalWS.y);
    float2 flatN = normalWS.xz / max(length(normalWS.xz), 1e-4);
    float2 flatSun = _MilkSunDir.xz / max(length(_MilkSunDir.xz), 1e-4);
    float facing = dot(flatN, flatSun);
    return 1.0 + strength * side * (0.10 * facing - 0.05);
}

float MilkHash3(float3 p)
{
    p = frac(p * 0.3183099 + 0.1);
    p *= 17.0;
    return frac(p.x * p.y * p.z * (p.x + p.y + p.z));
}

float MilkNoise3(float3 x)
{
    float3 i = floor(x);
    float3 f = frac(x);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(
        lerp(lerp(MilkHash3(i), MilkHash3(i + float3(1, 0, 0)), f.x),
             lerp(MilkHash3(i + float3(0, 1, 0)), MilkHash3(i + float3(1, 1, 0)), f.x), f.y),
        lerp(lerp(MilkHash3(i + float3(0, 0, 1)), MilkHash3(i + float3(1, 0, 1)), f.x),
             lerp(MilkHash3(i + float3(0, 1, 1)), MilkHash3(i + float3(1, 1, 1)), f.x), f.y), f.z);
}

// Manchas suaves en el mundo (hojas en los setos, vetas en la tierra), sin imágenes.
// Se apagan con la distancia para que no parpadeen a lo lejos.
float MilkPattern(float3 positionWS, float scale, float strength)
{
    float3 p = positionWS * scale;
    float n = MilkNoise3(p) * 0.62 + MilkNoise3(p * 2.7 + 13.1) * 0.38;
    float blot = smoothstep(0.40, 0.64, n);
    float fade = saturate(1.0 - distance(positionWS, _WorldSpaceCameraPos) / 70.0);
    return lerp(1.0, lerp(1.0 - strength, 1.0 + strength * 0.45, blot), fade);
}

// Un poquito de ruido evita las bandas en los degradados largos de piso y cielo.
float MilkDither(float2 pixel)
{
    float n = frac(52.9829189 * frac(dot(pixel, float2(0.06711056, 0.00583715))));
    return (n - 0.5) / 255.0;
}

#endif
