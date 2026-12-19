// Wall corner shading (WallCorners): multiplies what is behind it by the vertex colour, so an inside corner darkens softly
// whatever the lighting is doing (lights on, Dark Mode, torch). Drawn after the opaque walls. Lives in Resources so player
// builds include it.
Shader "Confiscated/Wall Corner Shade"
{
 SubShader
 {
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent-10" "IgnoreProjector"="True"}
  Blend DstColor Zero
  ZWrite Off
  Cull Back
  Offset -1,-1
  Pass
  {
   Tags{"LightMode"="SRPDefaultUnlit"}
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   struct Attributes{float4 positionOS:POSITION;half4 color:COLOR;};
   struct Varyings{float4 positionCS:SV_POSITION;half4 color:COLOR;};
   Varyings vert(Attributes i){Varyings o;o.positionCS=TransformObjectToHClip(i.positionOS.xyz);o.color=i.color;return o;}
   half4 frag(Varyings i):SV_Target{return half4(i.color.rgb,1);}
   ENDHLSL
  }
 }
}
