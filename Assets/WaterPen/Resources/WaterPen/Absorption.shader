Shader "WaterPen/Absorption"
{
    Properties
    {
        [PerRendererData] _MainTex ("Glyphs", 2D) = "white" {}
        _Wet ("Wet",Color)=(0,0,0,1)
        _Dry ("Dry",Color)=(0,0,0,1)
        _Tape ("Tape",Color)=(1,1,1,1)
        _Params ("Timing",Vector)=(.32,1,.52,.68)
        _StencilComp ("Stencil Comparison", Float) = 8
        _Stencil ("Stencil ID", Float) = 0
        _StencilOp ("Stencil Operation", Float) = 0
        _StencilWriteMask ("Stencil Write Mask", Float) = 255
        _StencilReadMask ("Stencil Read Mask", Float) = 255
        _ColorMask ("Color Mask", Float) = 15
        [Toggle(UNITY_UI_ALPHACLIP)] _UseUIAlphaClip ("Alpha Clip", Float) = 0
    }
    SubShader
    {
        Tags { "Queue"="Transparent" "RenderType"="Transparent" "IgnoreProjector"="True" }
        Stencil
        {
            Ref [_Stencil]
            Comp [_StencilComp]
            Pass [_StencilOp]
            ReadMask [_StencilReadMask]
            WriteMask [_StencilWriteMask]
        }
        Cull Off Lighting Off ZWrite Off ZTest [unity_GUIZTestMode]
        Blend SrcAlpha OneMinusSrcAlpha
        ColorMask [_ColorMask]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert
            #pragma fragment frag
            #pragma target 3.0
            #pragma multi_compile_local _ UNITY_UI_CLIP_RECT
            #pragma multi_compile_local _ UNITY_UI_ALPHACLIP
            #include "UnityCG.cginc"
            #include "UnityUI.cginc"
            sampler2D _MainTex;
            float4 _MainTex_TexelSize, _Params, _ClipRect;
            half4 _Wet, _Dry, _Tape;
            struct Input {
                float4 pos:POSITION;
                float2 uv:TEXCOORD0;
                float4 state:TEXCOORD1;
                float2 local:TEXCOORD2;
                half4 tint:COLOR;
            };
            struct Output {
                float4 pos:SV_POSITION;
                float4 uv:TEXCOORD0;
                float4 state:TEXCOORD1;
                float2 world:TEXCOORD2;
                half4 tint:COLOR;
            };
            Output vert(Input v)
            {
                Output o;
                o.pos=UnityObjectToClipPos(v.pos);
                o.world=v.pos.xy;
                o.uv=float4(v.uv,v.local);
                o.state=v.state;
                o.tint=v.tint;
                return o;
            }
            float grain(float2 p)
            {
                float3 a=frac(float3(floor(p).xyx)*float3(.1031,.1030,.0973));
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }
            half4 strip(float2 q, float2 size, float age)
            {
                float2 p=q*size;
                float progress=smoothstep(0,_Params.z,age);
                float ragged=(grain(float2(1,p.y*1.3))-.5)*2.4+.65*sin(p.y*.52);
                float edge=(grain(float2(p.x,3))-.5)*.42;
                float x=p.x-.018*size.x-ragged;
                float end=progress*(size.x-2.4)+.94*ragged+.026*(p.y-size.y*.5);
                float y=p.y-.032*(p.x-size.x*.5)-edge;
                float d=min(min(x,end-p.x),min(y-1.8,size.y-y-2.3));
                float alpha=smoothstep(-.57,.57,d);
                float shadow=smoothstep(-2.2,.2,min(min(x-.68,end-p.x+.68),min(y-.68,size.y-y-3.42)));
                float fibre=grain(p*float2(.042,1.9))-.5;
                float tooth=grain(p*1.8)-.5;
                float crease=abs(y-size.y*.31-.4*sin(p.x*.12));
                float ridge=exp(-crease*crease*3);
                float lip=(end-p.x-2.1)*.55;
                float glow=exp(-lip*lip)*step(progress,.999);
                float3 paper=_Tape.rgb+fibre*.039+tooth*.033-.055*ridge-.08*glow;
                paper-=.065*(1-smoothstep(0,1.3,d));
                float a=alpha+shadow*.24*(1-alpha);
                return half4(lerp(float3(.32,.27,.21),paper,alpha/max(.001,a)),a*_Tape.a);
            }
            half4 ink(float2 uv,float2 p,float age,float rewrite)
            {
                float mark=rewrite*_Params.w;
                float rough=grain(p*1.8);
                float fibre=grain(p*float2(.085,1.65));
                float2 stepUV=_MainTex_TexelSize.xy;
                uv.y+=stepUV.y*mark*(rough-.5)*1.45;
                float2 field=tex2D(_MainTex,uv).rg;
                float2 dx=float2(stepUV.x,0), dy=float2(0,stepUV.y);
                float2 left=tex2D(_MainTex,uv-dx).rg, right=tex2D(_MainTex,uv+dx).rg;
                float2 below=tex2D(_MainTex,uv-dy).rg, above=tex2D(_MainTex,uv+dy).rg;
                float2 sum=field*3+left+right+below+above;
                float arrival=saturate(sum.g/max(.001,sum.r));
                float t=age/_Params.x;
                float front=smoothstep(0,.057,t-.943*arrival);
                float wet=1-smoothstep(0,_Params.y,age-_Params.x*(.057+.943*arrival));
                float l=left.r, r=right.r, b=below.r, u=above.r;
                float pool=(l+r+b+u)*.25;
                float cover=saturate(field.r+max(0,pool-field.r)*(.26+.42*wet)*(1-.7*mark));
                float sheen=saturate((r-l+b-u)*.62)*(.45+.55*rough);
                half4 c=lerp(_Dry,_Wet,wet);
                c.rgb+=wet*(sheen*.29+.06*front*(1-front)) + (rough-.5)*.025;
                float skip=smoothstep(.77,.96,rough*.36+fibre*.64);
                float dent=saturate((u-b+l-r)*.8);
                c.rgb+=mark*.16*dent;
                c.a*=cover*front*(1-mark*(.028+.79*skip+.095*fibre));
                float groove=max(0,b+r-2*field.r)*mark*front*.26;
                c.rgb=lerp(c.rgb,half3(.35,.31,.26),groove/(.001+c.a+groove));
                c.a=saturate(c.a+groove);
                return c;
            }
            half4 frag(Output i):SV_Target
            {
                half4 c;
                if (i.state.y>.5 && i.state.y<1.5) c=strip(i.uv.zw,i.state.zw,i.state.x);
                else c=ink(i.uv.xy,i.uv.zw*i.state.zw,i.state.x,step(1.5,i.state.y));
                c*=i.tint;
                #ifdef UNITY_UI_CLIP_RECT
                    c.a*=UnityGet2DClipping(i.world,_ClipRect);
                #endif
                #ifdef UNITY_UI_ALPHACLIP
                    clip(c.a-.001);
                #endif
                return c;
            }
            ENDCG
        }
    }
}
