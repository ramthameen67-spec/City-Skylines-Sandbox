Shader "City/Color" {
  Properties { _Color ("Color", Color) = (1,1,1,1) _Glow ("Kind", Float) = 0 _SpecColor ("Specular", Color) = (0.7,0.62,0.5,1) }
  SubShader {
    Tags { "RenderType"="Opaque" }
    CGPROGRAM
    #pragma surface surf BlinnPhong fullforwardshadows addshadow
    #pragma multi_compile_instancing
    #pragma target 3.0
    #include "SkyColor.cginc"
    fixed4 _Color; float _Glow;
    struct Input { float3 worldPos; float3 worldNormal; };
    void surf (Input IN, inout SurfaceOutput o) {
      float3 n = IN.worldNormal, v = normalize(_WorldSpaceCameraPos - IN.worldPos);
      float2 p = IN.worldPos.xz;
      o.Albedo = _Color.rgb * (.85 + .3 * VNoise(p * 9));
      if (_Glow > 1.5) {
        float t = _Time.y * .6;
        float3 w = normalize(float3(VNoise(p * 4 + t) - .5, 5, VNoise(p * 5 - t) - .5));
        float3 r = reflect(-v, w); r.y = abs(r.y);
        o.Albedo = float3(.02, .07, .11);
        o.Emission = SkyColor(r) * lerp(.25, 1, pow(1 - saturate(dot(v, w)), 3));
      } else if (_Glow > .5 && abs(n.y) < .5) {
        float2 uv = float2(p.x + p.y, IN.worldPos.y) * float2(13, 11);
        float win = step(.14, frac(uv.x)) * step(.3, frac(uv.y));
        float h = Hash(floor(uv));
        float3 r = reflect(-v, n); r.y = abs(r.y);
        o.Albedo = lerp(_Color.rgb, float3(.03, .05, .09), win);
        o.Emission = win * (SkyColor(r) * (.3 + .3 * h) + float3(1, .7, .32) * step(.8, h) * (1.2 - _Day));
      }
    }
    ENDCG
  }
}
