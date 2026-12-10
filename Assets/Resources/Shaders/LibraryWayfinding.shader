// Library wayfinding (LibraryWayfinding): one flat colour, blended by the material. Multiply (DstColor, Zero) tints the floor
// under each section without hiding the drawing or the lighting; One/Zero is a self-lit glow (exit signs, lamp shades) that
// takes HDR colours so it still shows through the library's -5 EV darkness. Lives in Resources so player builds include it.
Shader "Confiscated/Library Wayfinding"
{
 Properties
 {
  _Color("Colour",Color)=(1,1,1,1)
  [Enum(UnityEngine.Rendering.BlendMode)]_SrcBlend("Src",Float)=1
  [Enum(UnityEngine.Rendering.BlendMode)]_DstBlend("Dst",Float)=0
  _ZWrite("ZWrite",Float)=1
 }
 SubShader
 {
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" "Queue"="Geometry"}
  Blend [_SrcBlend] [_DstBlend]
  ZWrite [_ZWrite]
  Offset -1,-1
  Pass
  {
   Tags{"LightMode"="SRPDefaultUnlit"}
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   CBUFFER_START(UnityPerMaterial)
   half4 _Color;float _SrcBlend,_DstBlend,_ZWrite;
   CBUFFER_END
   float4 vert(float4 p:POSITION):SV_POSITION{return TransformObjectToHClip(p.xyz);}
   half4 frag():SV_Target{return _Color;}
   ENDHLSL
  }
 }
}
