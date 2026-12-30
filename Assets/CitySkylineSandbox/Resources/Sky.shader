Shader "City/Sky" {
  SubShader {
    Tags { "Queue"="Background" "RenderType"="Background" }
    Cull Off ZWrite Off
    Pass {
      CGPROGRAM
      #pragma vertex vert
      #pragma fragment frag
      #pragma target 3.0
      #include "UnityCG.cginc"
      #include "SkyColor.cginc"
      struct V { float4 pos : SV_POSITION; float3 dir : TEXCOORD0; };
      V vert (float4 v : POSITION) { V o; o.pos = UnityObjectToClipPos(v); o.dir = v.xyz; return o; }
      float4 frag (V i) : SV_Target { return float4(SkyColor(normalize(i.dir)), 1); }
      ENDCG
    }
  }
}
