Shader "WaterPenSample/Notebook"
{
    Properties { [PerRendererData] _MainTex ("Paper", 2D) = "white" {} }
    SubShader
    {
        Tags { "Queue"="Transparent" }
        Cull Off ZWrite Off ZTest [unity_GUIZTestMode]
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            float hash(float2 p)
            {
                float3 a=frac(float3(p.xyx)*.1031);
                a+=dot(a,a.yzx+33.33);
                return frac((a.x+a.y)*a.z);
            }
            float noise(float2 p)
            {
                float2 q=floor(p), f=frac(p);
                f=f*f*(3-2*f);
                return lerp(lerp(hash(q),hash(q+float2(1,0)),f.x),
                    lerp(hash(q+float2(0,1)),hash(q+1),f.x),f.y)-.5;
            }
            half4 frag(v2f_img i):SV_Target
            {
                float scale=min(_ScreenParams.x/1440,_ScreenParams.y/810);
                float2 extent=_ScreenParams.xy/scale;
                float2 p=float2(i.uv.x,1-i.uv.y)*extent-(extent-float2(1440,810))*.5;
                float grain=noise(p*.95)*.05+noise(p*.21)*.022+noise(p*.035)*.016;
                grain+=noise(float2(p.x*.14+p.y*.33,p.y*.85))*.026;
                float3 col=float3(.962,.946,.89)+grain+.028*(.6-i.uv.x);
                float ruled=abs(frac((p.y-362)/180+.5)-.5)*180;
                float aa=max(1,1/scale);
                col=lerp(col,float3(.45,.62,.73),.51*(1-smoothstep(.35,1.48*aa,ruled))/sqrt(aa));
                col=lerp(col,float3(.83,.42,.38),.54*(1-smoothstep(.38,1.42*aa,abs(p.x-130)))/sqrt(aa));
                col-=.08*exp(-i.uv.x*extent.x*.033);
                #ifndef UNITY_COLORSPACE_GAMMA
                    col=GammaToLinearSpace(col);
                #endif
                return half4(col,1);
            }
            ENDCG
        }
    }
}
