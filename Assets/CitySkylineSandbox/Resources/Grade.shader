Shader "City/Grade" {
  Properties { _MainTex ("Screen", 2D) = "black" {} }
  SubShader {
    Cull Off ZWrite Off ZTest Always
    Pass {
      CGPROGRAM
      #pragma vertex vert_img
      #pragma fragment frag
      #pragma target 3.0
      #include "UnityCG.cginc"
      sampler2D _MainTex;
      float4 _MainTex_TexelSize;

      float3 Filmic(float3 x)
      {
        // Compact ACES-style shoulder for bright windows, sunlit roofs and reflections.
        x = max(x, 0.0);
        return saturate((x * (2.51 * x + 0.03)) / (x * (2.43 * x + 0.59) + 0.14));
      }

      float4 frag (v2f_img i) : SV_Target
      {
        float3 c = tex2D(_MainTex, i.uv).rgb;
        float3 bloom = 0.0;
        // Small, low-cost glow around bright emissive windows and highlights.
        [unroll]
        for (int k = 1; k <= 12; k++)
        {
          float angle = k * 2.39996;
          float radius = (0.8 + k * 0.17);
          float2 offset = float2(cos(angle), sin(angle)) * radius * 2.0 * _MainTex_TexelSize.xy;
          float3 sampleColor = tex2D(_MainTex, i.uv + offset).rgb;
          bloom += max(sampleColor - 0.84, 0.0);
        }
        c += bloom * 0.012;

        // Slightly richer mids, controlled saturation and cinematic highlight roll-off.
        float luminance = dot(c, float3(0.2126, 0.7152, 0.0722));
        c = lerp(luminance.xxx, c, 1.08);
        c *= lerp(float3(0.965, 0.985, 1.035), float3(1.045, 1.005, 0.955), saturate(luminance));
        c = Filmic(c * 1.06);

        float2 q = i.uv - 0.5;
        float vignette = 1.0 - 0.22 * dot(q, q);
        return float4(c * vignette, 1.0);
      }
      ENDCG
    }
  }
}
