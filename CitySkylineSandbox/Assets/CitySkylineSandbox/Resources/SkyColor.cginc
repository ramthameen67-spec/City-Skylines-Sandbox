#ifndef CITY_SKY
#define CITY_SKY

float _Day;
float3 _SunDir, _SunColor, _Horizon, _Zenith;

float Hash(float2 p)
{
    p = frac(p * float2(123.34, 456.21));
    p += dot(p, p + 45.32);
    return frac(p.x * p.y);
}

float VNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(Hash(i), Hash(i + float2(1, 0)), f.x),
                lerp(Hash(i + float2(0, 1)), Hash(i + float2(1, 1)), f.x), f.y);
}

float FBM(float2 p)
{
    float value = 0.0;
    float amplitude = 0.5;
    [unroll]
    for (int i = 0; i < 5; i++)
    {
        value += VNoise(p) * amplitude;
        p = p * 2.03 + float2(17.1, 9.2);
        amplitude *= 0.5;
    }
    return value / 0.96875;
}

float3 SkyColor(float3 d)
{
    d = normalize(d);
    float sunDot = saturate(dot(d, normalize(_SunDir)));
    float height = saturate(d.y * 0.5 + 0.5);
    float3 sky = lerp(_Horizon, _Zenith, pow(saturate(d.y), 0.62));

    // Atmospheric haze close to the horizon, with a warmer scattering band near the sun.
    float horizonHaze = pow(1.0 - saturate(d.y), 5.0);
    float sunHaze = pow(sunDot, 5.0) * 0.22;
    sky = lerp(sky, _Horizon * 1.08 + _SunColor * 0.06, horizonHaze * 0.28);
    sky += _SunColor * sunHaze * saturate(d.y + 0.12);

    // Multi-scale cloud fields. The broad shapes keep the sky readable at mobile resolutions.
    if (d.y > -0.04)
    {
        float2 cloudUV = d.xz / max(d.y + 0.13, 0.08);
        cloudUV *= float2(0.72, 1.15);
        float broad = FBM(cloudUV * 0.85 + float2(2.7, 8.1));
        float detail = FBM(cloudUV * 2.25 - float2(5.4, 1.8));
        float wisps = VNoise(cloudUV * 7.0 + detail * 1.7);
        float cloudField = broad * 0.72 + detail * 0.21 + wisps * 0.07;
        float cloudMask = smoothstep(0.53, 0.72, cloudField) * saturate(d.y * 5.0 + 0.35);
        float cloudShadow = smoothstep(0.43, 0.69, cloudField) * (1.0 - smoothstep(0.67, 0.85, cloudField));
        float3 cloudLit = lerp(_Horizon * 1.12, float3(1.0, 0.985, 0.96), saturate(sunDot * 0.8 + 0.22));
        float3 cloudShade = lerp(float3(0.42, 0.49, 0.61), _Horizon * 0.86, saturate(d.y * 2.0));
        float3 clouds = lerp(cloudShade, cloudLit, smoothstep(0.49, 0.78, cloudField));
        sky = lerp(sky, clouds, cloudMask * 0.88);
        sky -= cloudShadow * cloudMask * 0.035;
    }

    // A compact solar disc, soft aureole and subtle night stars.
    float sunDisc = smoothstep(0.99972, 0.99994, sunDot);
    float sunHalo = pow(sunDot, 90.0) * 0.18 + pow(sunDot, 18.0) * 0.055;
    sky = lerp(sky, float3(1.0, 0.91, 0.73), sunDisc * saturate(_Day + 0.15));
    sky += _SunColor * (sunHalo + pow(sunDot, 900.0) * 3.0) * saturate(_Day + 0.1);

    float night = 1.0 - smoothstep(0.08, 0.42, _Day);
    if (night > 0.001 && d.y > 0.02)
    {
        float2 starUV = float2(atan2(d.x, d.z) * 42.0, asin(saturate(d.y)) * 70.0);
        float2 starCell = floor(starUV);
        float starSeed = Hash(starCell);
        float star = step(0.9972, starSeed) * smoothstep(0.0, 0.12, d.y);
        float twinkle = 0.72 + 0.28 * sin(_Time.y * (1.2 + starSeed * 3.0) + starSeed * 90.0);
        sky += star * twinkle * night * float3(0.68, 0.77, 1.0) * 0.65;
    }

    return max(sky, 0.0);
}

#endif
