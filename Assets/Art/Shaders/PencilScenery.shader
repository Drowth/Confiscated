Shader "Confiscated/Pencil Scenery"
{
 Properties{[MainTexture]_BaseMap("Drawn scenery",2D)="white"{} [MainColor]_BaseColor("Paper tint",Color)=(1,1,1,1)}
 SubShader
 {
  Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="TransparentCutout" "Queue"="AlphaTest"}
  Cull Off ZWrite On
  Pass
  {
   Tags{"LightMode"="SRPDefaultUnlit"}
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma multi_compile _ _ADDITIONAL_LIGHTS
   #pragma multi_compile _ _CLUSTER_LIGHT_LOOP
   #pragma multi_compile_fragment _ _ADDITIONAL_LIGHT_SHADOWS
   #pragma multi_compile_fragment _ _SHADOWS_SOFT
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "DarkModeLighting.hlsl"
   TEXTURE2D(_BaseMap);SAMPLER(sampler_BaseMap);
   // Global, 0..1: the final escape turns the outdoors to night (WindowWatchers).
   float _OutdoorNight;
   // Global, 0..1: the power is off, so the garden is seen by moonlight and by the torch (NightOutside).
   float _OutdoorMoonlit;
   CBUFFER_START(UnityPerMaterial)
   float4 _BaseMap_ST;half4 _BaseColor;
   CBUFFER_END
   struct A{float4 p:POSITION;float2 uv:TEXCOORD0;};
   struct V{float4 p:SV_POSITION;float2 uv:TEXCOORD0;float3 w:TEXCOORD1;};
   V vert(A a){V o;o.w=TransformObjectToWorld(a.p.xyz);o.p=TransformWorldToHClip(o.w);o.uv=TRANSFORM_TEX(a.uv,_BaseMap);return o;}
   half4 frag(V i):SV_Target
   {
    half4 c=SAMPLE_TEXTURE2D(_BaseMap,sampler_BaseMap,i.uv)*_BaseColor;clip(c.a-.35);
    half3 night=half3(.022,.033,.073);
    if(_OutdoorMoonlit>0)night=lerp(night,min(half3(.05,.075,.15)+SchoolLampLight(i.w,i.p),half3(1.2,1.2,1.2)),_OutdoorMoonlit);
    return half4(lerp(c.rgb,c.rgb*night,max(_OutdoorNight,_OutdoorMoonlit)),1);
   }
   ENDHLSL
  }
 }
}
