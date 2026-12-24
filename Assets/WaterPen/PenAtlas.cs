using System;
using System.Collections.Generic;
using UnityEngine;

namespace WaterPen
{
    // 每次换文案时读取一次字形，播放和定位只使用自己的图集。
    internal sealed class PenAtlas
    {
        internal struct Letter
        {
            internal Rect bounds, uv;
            internal float advance;
        }

        internal const int Em = 120;
        internal readonly Dictionary<char, Letter> letters = new Dictionary<char, Letter>();
        internal readonly Texture2D texture;

        internal PenAtlas(Font font, string content)
        {
            if (!font || !font.dynamic) throw new ArgumentException("需要动态字体。");
            var chars = new HashSet<char>(content);
            chars.Remove('\n');
            font.RequestCharactersInTexture(new string(new List<char>(chars).ToArray()), Em);
            var glyphs = new Dictionary<char, CharacterInfo>();
            int w = 1, h = 1;
            foreach (char c in chars)
            {
                if (!font.GetCharacterInfo(c, out var g, Em))
                    throw new ArgumentException($"当前字体缺少 {c} (U+{(int)c:X4})");
                glyphs.Add(c, g);
                w = Math.Max(w, g.glyphWidth + 6);
                h = Math.Max(h, g.glyphHeight + 6);
            }
            int cols = Math.Max(1, Mathf.CeilToInt(Mathf.Sqrt(chars.Count)));
            int width = w * cols, height = h * Math.Max(1, (chars.Count + cols - 1) / cols);
            if (Math.Max(width,height) > SystemInfo.maxTextureSize)
                throw new ArgumentException("字体图集过大，请将文本分页。");
            var pixels = new Color32[width * height];
            var source = font.material.mainTexture;
            var mask = ReadAlpha(source);
            int i = 0;
            foreach (var entry in glyphs)
            {
                var g = entry.Value;
                int x = (i % cols) * w + 3, y = (i / cols) * h + 3;
                i++;
                int gw = g.glyphWidth, gh = g.glyphHeight;
                letters.Add(entry.Key, new Letter {
                    advance = g.advance / (float)Em,
                    bounds = new Rect(g.minX, g.minY, gw, gh),
                    uv = new Rect((float)x/width, (float)y/height, (float)gw/width, (float)gh/height)
                });
                if (gw == 0 || gh == 0) continue;
                var origin = g.uvBottomLeft;
                var dx = (g.uvBottomRight-origin)/gw;
                var dy = (g.uvTopLeft-origin)/gh;
                var field = new float[gw * gh];
                for (int v=0; v<gh; v++)
                for (int u=0; u<gw; u++)
                {
                    Vector2 uv = origin + dx*(u+.5f) + dy*(v+.5f);
                    byte a = mask[(int)(uv.y*source.height)*source.width+(int)(uv.x*source.width)].a;
                    pixels[(v+y)*width+x+u].r = a;
                    field[v*gw+u] = a < 10 ? -1 : 10;
                }
                Flow(field, gw, gh, pixels, width, x, y);
            }
            texture = new Texture2D(width,height,TextureFormat.RGBA32,false,true) {
                name="WaterPen • coverage & arrival", hideFlags=HideFlags.HideAndDontSave,
                wrapMode=TextureWrapMode.Clamp
            };
            texture.SetPixels32(pixels);
            texture.Apply(false,true);
        }

        static Color32[] ReadAlpha(Texture source)
        {
            var last = RenderTexture.active;
            var rt = RenderTexture.GetTemporary(source.width,source.height,0,RenderTextureFormat.ARGB32);
            var copy = new Texture2D(source.width,source.height,TextureFormat.RGBA32,false);
            try
            {
                Graphics.Blit(source,rt);
                RenderTexture.active=rt;
                copy.ReadPixels(new Rect(0,0,rt.width,rt.height),0,0,false);
                return copy.GetPixels32();
            }
            finally
            {
                RenderTexture.active=last;
                RenderTexture.ReleaseTemporary(rt);
                PenText.Release(copy);
            }
        }

        // 每个连通部分从左上方落墨，沿实际笔画传播。独立点画按位置错开。
        static void Flow(float[] time,int w,int h,Color32[] target,int stride,int ox,int oy)
        {
            var queue = new Queue<int>();
            float last = 0;
            for (int y=h-1; y>=0; y--)
            for (int x=0; x<w; x++)
            {
                int start = y*w+x;
                if (time[start] != 10) continue;
                int seed=start;
                time[start]=9;
                queue.Enqueue(start);
                while (queue.Count>0)
                {
                    int p=queue.Dequeue();
                    if (p%w - 1.25f*(p/w) < seed%w - 1.25f*(seed/w)) seed=p;
                    Visit(p,true);
                }
                time[seed]=(.52f*(seed%w)+.68f*(h-1-seed/w))/Em;
                queue.Enqueue(seed);
                while (queue.Count>0) Visit(queue.Dequeue(),false);
            }
            foreach (float t in time) last=Math.Max(t,last);
            for(int p=0;p<time.Length;p++)
            {
                if(time[p]<0) continue;
                int index=(oy+p/w)*stride+ox+p%w;
                target[index].g=(byte)Mathf.RoundToInt(target[index].r*time[p]/Math.Max(.01f,last));
            }
            void Visit(int p,bool discover)
            {
                int x=p%w, y=p/w;
                for(int j=Math.Max(0,y-1);j<=Math.Min(h-1,y+1);j++)
                for(int i=Math.Max(0,x-1);i<=Math.Min(w-1,x+1);i++)
                {
                    int q=j*w+i;
                    if (time[q]<0 || q==p) continue;
                    if (discover)
                    {
                        if(time[q]!=10) continue;
                        time[q]=9;
                    }
                    else
                    {
                        float t=time[p]+(i==x || j==y ? .006f : .008485f);
                        if(t>=time[q]-.00001f) continue;
                        time[q]=t;
                    }
                    queue.Enqueue(q);
                }
            }
        }
    }
}
