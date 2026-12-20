Shader "Confiscated/Pencil Sky"
{
 Properties { _MainTex("Sketched sky",2D)="white"{} _Exposure("Paper brightness",Range(.1,2))=1 }
 SubShader
 {
  Tags{"Queue"="Background" "RenderType"="Background" "PreviewType"="Skybox"}
  Cull Off ZWrite Off
  Pass
  {
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #include "UnityCG.cginc"
   sampler2D _MainTex;float _Exposure;
   // Global, 0..1: the final escape turns the outdoors to night (WindowWatchers).
   float _OutdoorNight;
   // Global, 0..1: the power is off, and the windows look out on a moonlit night with stars (NightOutside).
   float _OutdoorMoonlit;
   static const float3 MoonDirection=float3(-.543,.375,.751);
   float StarHash(float3 p){return frac(sin(dot(p,float3(12.9898,78.233,37.719)))*43758.5453);}
   // Pencil dots: one star in about every sixtieth cell of a grid wrapped round the sky, each with its own size and slow twinkle.
   float stars(float3 d)
   {
    float3 p=d*70;float3 cell=floor(p);float h=StarHash(cell);
    float dot_=1-smoothstep(.10,.30+.25*frac(h*91.7),length(p-cell-.5));
    float twinkle=.75+.25*sin(_Time.y*(1+3*frac(h*37.3))+h*40);
    return step(.983,h)*dot_*twinkle*smoothstep(.03,.25,d.y);
   }
   struct v2f {float4 pos:SV_POSITION;float3 direction:TEXCOORD0;};
   v2f vert(float4 vertex:POSITION){v2f o;o.pos=UnityObjectToClipPos(vertex);o.direction=vertex.xyz;return o;}
   half4 frag(v2f i):SV_Target
   {
    float3 d=normalize(i.direction);
    float2 uv=float2(atan2(d.x,d.z)/6.2831853+.5,asin(clamp(d.y,-1,1))/3.14159265+.5);
    half3 day=tex2D(_MainTex,uv).rgb*_Exposure;
    half3 night=day*half3(.006,.009,.018)+half3(.001,.0015,.003);
    if(_OutdoorMoonlit>0)
    {
     // Deep blue with the pencil strokes still showing, paler towards the horizon, then the moon, its halo and the stars.
     half3 moonlit=day*half3(.014,.022,.052)+half3(.002,.004,.010)+half3(.006,.010,.022)*(1-smoothstep(0,.45,abs(d.y)));
     float away=acos(clamp(dot(d,MoonDirection),-1,1));
     float disc=1-smoothstep(.040,.044,away);
     moonlit+=half3(.10,.13,.20)*exp(-away*7)+half3(.55,.60,.68)*stars(d)*(1-disc);
     moonlit=lerp(moonlit,half3(.80,.82,.74)*(.82+.18*dot(day,half3(.33,.33,.33))),disc);
     night=lerp(night,moonlit,_OutdoorMoonlit);
    }
    return half4(lerp(day,night,max(_OutdoorNight,_OutdoorMoonlit)),1);
   }
   ENDHLSL
  }
 }
}
