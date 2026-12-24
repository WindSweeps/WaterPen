using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace WaterPen
{
    [Serializable]
    public struct Typo
    {
        [Min(0)] public int start;
        public string wrong;
        public Typo(int start, string wrong) { this.start=start; this.wrong=wrong; }
    }

    [AddComponentMenu("Water Pen/Pen Text")]
    [RequireComponent(typeof(CanvasRenderer))]
    public sealed class PenText : MaskableGraphic
    {
        public Font font;
        [TextArea] public string text="";
        public Typo[] typos=Array.Empty<Typo>();
        [Min(1)] public int fontSize=72;
        [Range(1.1f,3)] public float lineSpacing=1.5f;
        [Range(0,.5f)] public float tracking=.06f;
        [Min(.01f)] public float fill=.32f, dry=1.1f, stagger=.26f, tape=.52f;
        [Min(0)] public float hold=.55f, rewritePause=.18f;
        [Range(0,1)] public float trace=.68f;
        public Color wetInk=new Color(.025f,.08f,.19f);
        public Color dryInk=new Color(.105f,.225f,.46f);
        public Color tapeColor=new Color(.998f,.996f,.974f);
        public bool playOnEnable=true;
        public float Clock {get; private set;}
        public float Duration {get; private set;}
        public bool Playing {get; private set;}
        public override Texture mainTexture => atlas?.texture ? atlas.texture : Texture2D.whiteTexture;

        PenAtlas atlas;
        Material pen;
        Dictionary<int,char> mistakes;
        string document;
        bool dirty;

        protected override void OnEnable()
        {
            base.OnEnable();
            if (!Application.isPlaying) return;
            SetText(text,typos);
            if (!playOnEnable) Pause(true);
        }

        void EnsureMaterial()
        {
            if (canvas) canvas.additionalShaderChannels |= AdditionalCanvasShaderChannels.TexCoord1 |
                AdditionalCanvasShaderChannels.TexCoord2;
            if (!pen)
            {
                pen=new Material(Resources.Load<Shader>("WaterPen/Absorption")) {
                    hideFlags=HideFlags.HideAndDontSave
                };
                material=pen;
            }
        }

        public void SetText(string value, params Typo[] corrections)
        {
            EnsureMaterial();
            if (value==null || corrections==null) throw new ArgumentNullException();
            if (value.Length+2*corrections.Length>16000)
                throw new ArgumentException("请将文本分页。");
            var map=new Dictionary<int,char>();
            string chars=value;
            foreach (var error in corrections)
            {
                if (error.start<0 || error.start>=value.Length || error.wrong?.Length!=1 ||
                    char.IsWhiteSpace(value[error.start]) || char.IsWhiteSpace(error.wrong[0]) ||
                    value[error.start]==error.wrong[0] || !map.TryAdd(error.start,error.wrong[0]))
                    throw new ArgumentException($"错字位置或内容无效：{error.start}");
                chars+=error.wrong;
            }
            foreach (char c in chars)
                if (char.IsSurrogate(c) || (char.IsControl(c) && c!='\n'))
                    throw new ArgumentException("请使用基本多文种平面的单字符，换行使用 LF。");
            PenAtlas next=chars.Length==0 ? null : new PenAtlas(font,chars);
            Release(atlas?.texture);
            atlas=next;
            mistakes=map;
            document=text=value;
            typos=(Typo[])corrections.Clone();
            dirty=false;
            RefreshStyle();
            Replay();
        }

        public void RefreshStyle()
        {
            fill=Mathf.Max(.01f,fill); dry=Mathf.Max(.01f,dry);
            stagger=Mathf.Max(.01f,stagger); tape=Mathf.Max(.01f,tape);
            hold=Mathf.Max(0,hold); rewritePause=Mathf.Max(0,rewritePause);
            Duration=0;
            if (atlas!=null)
            {
                float t=0;
                for (int i=0;i<document.Length;i++)
                {
                    if (char.IsWhiteSpace(document[i])) continue;
                    if (mistakes.ContainsKey(i)) t+=fill+hold+tape+rewritePause;
                    Duration=t+fill+dry;
                    t+=stagger;
                }
            }
            Clock=Mathf.Min(Clock,Duration);
            if (pen) Apply(pen);
            SetAllDirty();
        }

        void Apply(Material m)
        {
            m.SetColor("_Wet",wetInk);
            m.SetColor("_Dry",dryInk);
            m.SetColor("_Tape",tapeColor);
            m.SetVector("_Params",new Vector4(fill,dry,tape,trace));
        }

        public override Material GetModifiedMaterial(Material original)
        {
            var result=base.GetModifiedMaterial(original);
            if (pen && result) Apply(result);
            return result;
        }

        public void Replay() { Seek(0); Playing=Duration>0; }
        public void Seek(float seconds)
        {
            if (!float.IsFinite(seconds)) throw new ArgumentOutOfRangeException(nameof(seconds));
            Clock=Mathf.Clamp(seconds,0,Duration);
            SetVerticesDirty();
        }
        public void Pause(bool pause) => Playing=!pause && Clock<Duration;
        public void Skip() { Seek(Duration); Playing=false; }

        void Update()
        {
            if (dirty) SetText(text,typos);
            if (!Playing) return;
            Seek(Clock+Time.unscaledDeltaTime);
            if (Clock>=Duration) Playing=false;
        }

#if UNITY_EDITOR
        protected override void OnValidate()
        {
            base.OnValidate();
            dirty=Application.isPlaying;
        }
#endif
        protected override void OnCanvasHierarchyChanged()
        {
            base.OnCanvasHierarchyChanged();
            if (canvas && pen) EnsureMaterial();
        }

        protected override void OnPopulateMesh(VertexHelper vh)
        {
            vh.Clear();
            if (atlas==null) return;
            var box=rectTransform.rect;
            float x=box.xMin, baseline=box.yMax-.88f*fontSize, t=0;
            float scale=(float)fontSize/PenAtlas.Em;
            for(int i=0;i<document.Length && t<=Clock;i++)
            {
                char c=document[i];
                if(c=='\n') { NewLine(); continue; }
                var right=atlas.letters[c];
                bool fix=mistakes.TryGetValue(i,out var error);
                var first=fix ? atlas.letters[error] : right;
                float advance=Mathf.Max(first.advance,right.advance)*fontSize;
                if(x>box.xMin && x+advance>box.xMax+.01f) NewLine();
                float offset=fontSize*.023f*Mathf.Sin(4.12f*i+.87f);
                if(!char.IsWhiteSpace(c))
                {
                    float tilt=.038f*Mathf.Sin(2.71f*i+.45f);
                    Rect a=Bounds(first), b=Bounds(right);
                    if(fix)
                    {
                        float cover=t+fill+hold;
                        if(Clock<cover+tape) Quad(a,first.uv,Clock-t,0,tilt);
                        if(Clock>=cover)
                        {
                            float pad=fontSize*.077f;
                            Rect strip=Rect.MinMaxRect(Mathf.Min(a.xMin,b.xMin)-pad*1.35f,Mathf.Min(a.yMin,b.yMin)-pad,
                                Mathf.Max(a.xMax,b.xMax)+pad*1.35f,Mathf.Max(a.yMax,b.yMax)+pad);
                            Quad(strip,Rect.zero,Clock-cover,1,0);
                        }
                        t=cover+tape+rewritePause;
                    }
                    if(Clock>=t) Quad(b,right.uv,Clock-t,fix?2:0,fix?-.022f:tilt);
                    t+=stagger;
                }
                x+=advance+tracking*fontSize;

                Rect Bounds(PenAtlas.Letter g) => new Rect(
                    x+(advance-g.advance*fontSize)*.5f+g.bounds.x*scale,
                    baseline+offset+g.bounds.y*scale,g.bounds.width*scale,g.bounds.height*scale);
            }
            void NewLine() { x=box.xMin; baseline-=fontSize*lineSpacing; }
            void Quad(Rect r,Rect uv,float age,int role,float angle)
            {
                int n=vh.currentVertCount;
                var v=UIVertex.simpleVert;
                v.color=color;
                void Corner(float u,float y)
                {
                    v.position=new Vector3(r.x+u*r.width-angle*(y-.5f)*r.height,
                        r.y+y*r.height+angle*(u-.5f)*r.width,0);
                    v.uv0=new Vector2(uv.x+u*uv.width,uv.y+y*uv.height);
                    v.uv2=new Vector2(u,y);
                    v.uv1=new Vector4(age,role,r.width/scale,r.height/scale);
                    vh.AddVert(v);
                }
                Corner(0,0); Corner(0,1); Corner(1,1); Corner(1,0);
                vh.AddTriangle(n,n+1,n+2); vh.AddTriangle(n,n+2,n+3);
            }
        }

        protected override void OnDestroy()
        {
            Release(atlas?.texture);
            Release(pen);
            base.OnDestroy();
        }
        internal static void Release(UnityEngine.Object obj)
        {
            if (!obj) return;
            if (Application.isPlaying) Destroy(obj); else DestroyImmediate(obj);
        }
    }
}
