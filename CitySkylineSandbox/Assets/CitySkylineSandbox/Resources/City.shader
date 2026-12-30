Shader "City/Color" {
  Properties {
    _Color ("Color", Color) = (1,1,1,1)
    _Glow ("Kind", Float) = 0
  }
  SubShader {
    Tags { "RenderType"="Opaque" }
    CGPROGRAM
    #pragma surface surf Standard fullforwardshadows addshadow nofog finalcolor:haze
    #pragma multi_compile_instancing
    #pragma target 3.0
    #include "SkyColor.cginc"

    fixed4 _Color;
    float _Glow;
    struct Input { float3 worldPos; float3 worldNormal; };

    float2 SurfaceUV(float3 p, float3 n)
    {
      if (abs(n.y) > 0.55) return p.xz;
      if (abs(n.x) > abs(n.z)) return p.zy;
      return p.xy;
    }

    void surf (Input IN, inout SurfaceOutputStandard o)
    {
      float3 n = normalize(IN.worldNormal);
      float3 viewDir = normalize(_WorldSpaceCameraPos - IN.worldPos);
      float2 p = IN.worldPos.xz;
      float2 uv = SurfaceUV(IN.worldPos, n);
      float fine = FBM(uv * 13.0);
      float medium = FBM(uv * 3.7);
      float broad = FBM(uv * 0.7);
      float day = saturate(_Day);
      float night = 1.0 - smoothstep(0.16, 0.72, day);

      o.Albedo = _Color.rgb;
      o.Metallic = 0.0;
      o.Smoothness = 0.28;
      o.Occlusion = 1.0;
      o.Emission = 0;

      // Terrain beyond the buildable grid: layered grass, soil, rocky slopes and distant snow.
      if (_Glow > 2.5)
      {
        float elevation = IN.worldPos.y + VNoise(p * 0.12) * 2.4;
        float moisture = FBM(p * 0.085 + 31.0);
        float grassDetail = FBM(p * 2.8) * 0.62 + FBM(p * 8.4) * 0.38;
        float rock = smoothstep(0.57, 0.78, FBM(p * 0.19 + 6.0) + elevation * 0.012);
        float dry = smoothstep(0.49, 0.71, moisture + elevation * 0.008);
        float3 grassA = float3(0.105, 0.205, 0.105);
        float3 grassB = float3(0.235, 0.315, 0.155);
        float3 soil = float3(0.25, 0.20, 0.15);
        float3 stone = float3(0.31, 0.32, 0.31);
        float3 terrain = lerp(grassA, grassB, saturate(grassDetail * 1.35));
        terrain = lerp(terrain, soil, dry * 0.32);
        terrain = lerp(terrain, stone, rock * smoothstep(3.0, 12.0, elevation));
        terrain = lerp(terrain, float3(0.82, 0.86, 0.89), smoothstep(17.0, 22.0, elevation));
        o.Albedo = terrain * (0.91 + grassDetail * 0.18);
        o.Smoothness = 0.07;
        o.Metallic = 0.0;
        o.Occlusion = 0.86 + medium * 0.14;
      }
      // Water: dark blue-green body, sky reflections, ripples and a soft fresnel edge.
      else if (_Glow > 1.5)
      {
        float t = _Time.y;
        float2 wave = float2(
          sin(p.x * 1.25 + p.y * 0.72 + t * 0.72) + 0.48 * sin(p.x * 2.7 - p.y * 1.65 - t * 0.48),
          sin(p.y * 1.34 - p.x * 0.61 + t * 0.61) + 0.42 * sin(p.y * 2.8 + p.x * 1.4 + t * 0.42));
        wave *= 0.055;
        float3 normalWS = normalize(float3(wave.x, 1.0, wave.y));
        float3 reflected = reflect(-viewDir, normalWS);
        reflected.y = abs(reflected.y);
        float3 reflection = SkyColor(normalize(reflected));
        float fresnel = pow(1.0 - saturate(dot(viewDir, normalWS)), 4.0);
        float ripple = FBM((p + t * float2(0.018, -0.014)) * 5.0);
        float3 deepWater = float3(0.012, 0.075, 0.095);
        float3 shallowWater = float3(0.025, 0.19, 0.22);
        o.Albedo = lerp(deepWater, shallowWater, saturate(ripple * 1.6));
        o.Albedo = lerp(o.Albedo, reflection, 0.26 + fresnel * 0.62);
        o.Metallic = 0.78;
        o.Smoothness = 0.94;
        o.Occlusion = 0.97;
        o.Emission = reflection * (0.04 + fresnel * 0.10);
      }
      // Building facades: inset glass, varied occupancy, metal mullions and subtle floor bands.
      else if (_Glow > 0.5 && abs(n.y) < 0.55)
      {
        float horizontal = abs(n.x) > abs(n.z) ? IN.worldPos.z : IN.worldPos.x;
        float2 cell = floor(float2(horizontal * 4.1, IN.worldPos.y * 3.2));
        float2 local = frac(float2(horizontal * 4.1, IN.worldPos.y * 3.2));
        float seed = Hash(cell + floor(_Color.rgb * 97.0));
        float insetX = step(0.105, local.x) * step(local.x, 0.88);
        float insetY = step(0.13, local.y) * step(local.y, 0.84);
        float occupied = step(0.19, seed);
        float windowMask = insetX * insetY * occupied;
        float sill = 1.0 - smoothstep(0.012, 0.055, abs(local.y - 0.11));
        float floorBand = 1.0 - smoothstep(0.018, 0.05, abs(frac(IN.worldPos.y * 3.2) - 0.98));
        float facadeWear = FBM(float2(horizontal * 8.0, IN.worldPos.y * 5.0));
        float3 wall = _Color.rgb * (0.88 + facadeWear * 0.20);
        float3 glass = lerp(float3(0.018, 0.038, 0.062), float3(0.085, 0.15, 0.19), saturate(seed * 1.45));
        float3 windowTint = lerp(glass, float3(0.42, 0.30, 0.19), step(0.82, seed) * night * 0.48);
        o.Albedo = lerp(wall, windowTint, windowMask * 0.96);
        o.Albedo *= 1.0 - floorBand * 0.06;
        o.Albedo = lerp(o.Albedo, _Color.rgb * 0.66, sill * 0.13);
        o.Metallic = lerp(0.08, 0.42, windowMask);
        o.Smoothness = lerp(0.22, 0.83, windowMask);
        o.Occlusion = lerp(0.88 + facadeWear * 0.1, 1.0, windowMask);
        float warmLight = step(0.64, Hash(cell + 13.7));
        float3 litWindow = lerp(float3(0.95, 0.66, 0.36), float3(0.57, 0.72, 0.91), step(0.72, seed));
        o.Emission = windowMask * warmLight * litWindow * (0.025 + night * 0.72);
      }
      else
      {
        float luminance = dot(_Color.rgb, float3(0.299, 0.587, 0.114));
        float isGrass = step(_Color.r * 1.12, _Color.g) * step(_Color.b * 1.08, _Color.g);
        float isAsphalt = (1.0 - isGrass) * step(0.13, luminance) * (1.0 - step(0.34, luminance)) * step(0.65, n.y);
        float isConcrete = (1.0 - isGrass) * (1.0 - isAsphalt) * step(0.32, luminance) * step(luminance, 0.72);

        // Grass and foliage have fine variation instead of a single flat green tint.
        float grassPatch = FBM(uv * 4.2) * 0.58 + FBM(uv * 17.0) * 0.42;
        float3 grassColor = _Color.rgb * lerp(0.64, 1.22, grassPatch);
        grassColor += float3(0.018, 0.035, 0.009) * smoothstep(0.52, 0.8, grassPatch);

        // Road asphalt has fine aggregate, worn patches and darker seams.
        float aggregate = FBM(uv * 38.0) * 0.55 + VNoise(uv * 105.0) * 0.45;
        float patch = FBM(uv * 2.1 + 4.0);
        float3 asphalt = _Color.rgb * (0.76 + patch * 0.28 + aggregate * 0.13);
        float seam = smoothstep(0.965, 0.995, frac(uv.x * 1.03)) * 0.10 + smoothstep(0.965, 0.995, frac(uv.y * 1.03)) * 0.10;
        asphalt *= 1.0 - seam;

        // Concrete and roof surfaces receive restrained grain and sun-faded variation.
        float concreteGrain = FBM(uv * 24.0) * 0.72 + VNoise(uv * 73.0) * 0.28;
        float3 concrete = _Color.rgb * (0.84 + concreteGrain * 0.23);
        float roofTile = 1.0 - smoothstep(0.92, 0.99, frac(uv.y * 5.2 + floor(uv.x * 3.0) * 0.5));
        concrete *= lerp(1.0, 0.90, roofTile * step(0.38, _Color.r) * (1.0 - step(0.4, _Color.g)));

        o.Albedo = lerp(_Color.rgb * (0.91 + fine * 0.16), grassColor, isGrass * saturate(n.y * 1.3));
        o.Albedo = lerp(o.Albedo, asphalt, isAsphalt);
        o.Albedo = lerp(o.Albedo, concrete, isConcrete);
        o.Metallic = 0.015 + isAsphalt * 0.015;
        o.Smoothness = lerp(0.23, 0.075, isGrass);
        o.Smoothness = lerp(o.Smoothness, 0.18, isAsphalt);
        o.Smoothness = lerp(o.Smoothness, 0.24, isConcrete);
        o.Occlusion = 0.84 + medium * 0.16;

        // Soft leaf back-lighting gives the existing low-poly trees a less plastic look.
        float leafColor = step(_Color.r * 1.14, _Color.g) * step(_Color.b * 1.12, _Color.g);
        float backLight = pow(saturate(dot(-viewDir, normalize(_SunDir))), 2.0) * saturate(1.0 - abs(n.y));
        o.Emission += _Color.rgb * leafColor * backLight * 0.035;
      }
    }

    void haze (Input IN, SurfaceOutputStandard o, inout fixed4 color)
    {
      float3 delta = IN.worldPos - _WorldSpaceCameraPos;
      float distanceToCamera = length(delta);
      float3 direction = delta / max(distanceToCamera, 0.001);
      float horizonBlend = 1.0 - exp(-max(distanceToCamera - 24.0, 0.0) * 0.0085);
      float3 hazeColor = SkyColor(normalize(float3(direction.x, 0.015, direction.z)));
      color.rgb = lerp(color.rgb, hazeColor, saturate(horizonBlend));
    }
    ENDCG
  }
  FallBack "Standard"
}
