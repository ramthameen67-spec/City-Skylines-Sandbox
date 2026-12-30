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
      sampler2D _MainTex; float4 _MainTex_TexelSize;
      float4 frag (v2f_img i) : SV_Target {
        float3 c = tex2D(_MainTex, i.uv).rgb, glow = 0;
        for (int k = 1; k <= 16; k++) {
          float2 o = float2(cos(k * 2.4), sin(k * 2.4)) * k * 1.6 * _MainTex_TexelSize.xy;
          glow += max(tex2D(_MainTex, i.uv + o).rgb - .78, 0);
        }
        c = saturate(c + glow * .14);
        c = lerp(c, c * c * (3 - 2 * c), .35);
        c *= lerp(float3(.93, .96, 1.07), float3(1.07, 1, .91), dot(c, float3(.33, .33, .33)));
        float2 q = i.uv - .5;
        return float4(c * (1 - .45 * dot(q, q)), 1);
      }
      ENDCG
    }
  }
}
