using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;
using WaterPen;
using WaterPen.Sample;
using Object=UnityEngine.Object;

public static class PenCheck
{
    const string Scene="Assets/Sample/Notebook.unity";
    const int W=1440,H=810;

    public static void Create()
    {
        var scene=EditorSceneManager.NewScene(NewSceneSetup.EmptyScene,NewSceneMode.Single);
        var camera=new GameObject("Camera",typeof(Camera)).GetComponent<Camera>();
        camera.orthographic=true;
        camera.transform.position=Vector3.back*10;
        camera.clearFlags=CameraClearFlags.SolidColor;
        camera.backgroundColor=new Color(.96f,.95f,.89f);
        var canvas=new GameObject("Notebook",typeof(Canvas),typeof(CanvasScaler)).GetComponent<Canvas>();
        canvas.renderMode=RenderMode.ScreenSpaceCamera;
        canvas.worldCamera=camera;
        canvas.planeDistance=1;
        var scaler=canvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode=CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution=new Vector2(W,H);
        scaler.screenMatchMode=CanvasScaler.ScreenMatchMode.Expand;
        var sheet=new GameObject("Paper",typeof(RectTransform),typeof(RawImage)).GetComponent<RawImage>();
        sheet.transform.SetParent(canvas.transform,false);
        sheet.rectTransform.anchorMin=Vector2.zero;
        sheet.rectTransform.anchorMax=Vector2.one;
        sheet.rectTransform.sizeDelta=Vector2.zero;
        var paper=new Material(Shader.Find("WaterPenSample/Notebook"));
        AssetDatabase.CreateAsset(paper,"Assets/Sample/Paper.mat");
        sheet.material=paper;
        var pen=new GameObject("Letter",typeof(RectTransform),typeof(PenText)).GetComponent<PenText>();
        pen.transform.SetParent(canvas.transform,false);
        pen.rectTransform.sizeDelta=new Vector2(1170,370);
        pen.rectTransform.anchoredPosition=new Vector2(66,0);
        pen.fontSize=120;
        pen.font=AssetDatabase.LoadAssetAtPath<Font>("Assets/Sample/LXGWWenKai-Regular.ttf");
        Require(pen.font,"缺少霞鹜文楷");
        pen.text="风把夏天吹进窗里，\n也吹乱了我的草稿。";
        pen.typos=new[]{new Typo(6,"床")};
        pen.raycastTarget=false;
        canvas.gameObject.AddComponent<Notebook>().pen=pen;
        EditorSceneManager.SaveScene(scene,Scene);
        EditorBuildSettings.scenes=new[]{new EditorBuildSettingsScene(Scene,true)};
        Verify();
    }

    public static void Verify()
    {
        EditorSceneManager.OpenScene(Scene);
        var pen=Object.FindAnyObjectByType<PenText>();
        var cam=Object.FindAnyObjectByType<Camera>();
        var rt=new RenderTexture(W,H,24);
        var image=new Texture2D(W,H,TextureFormat.RGB24,false);
        var previous=RenderTexture.active;
        cam.targetTexture=rt;
        Directory.CreateDirectory("Preview");
        Directory.CreateDirectory(".work/frames");
        try
        {
            pen.SetText(pen.text,pen.typos);
            pen.Pause(true);
            Debug.Log($"PEN duration {pen.Duration}, atlas {pen.mainTexture.width}x{pen.mainTexture.height}");
            float cover=6*pen.stagger+pen.fill+pen.hold;
            float rewrite=cover+pen.tape+pen.rewritePause;
            Capture(0,"blank");
            Require(!image.GetPixels32().Any(c=>c.r<130),"提前出现墨水");
            Capture(cover-.08f,"wrong");
            int wrong=CountInk();
            Capture(cover+pen.tape*.5f,"half");
            int partial=CountInk();
            Capture(rewrite-.04f,"covered");
            Require(wrong>partial && partial>200 && CountInk()==0,"修正带覆盖异常");
            Capture(rewrite+pen.fill*.52f,"flow");
            var flow=image.GetPixels32();
            int entering=CountInk();
            Capture(rewrite+pen.fill,"wet");
            int wet=CountInk();
            Require(entering>100 && wet>entering,"重写进墨异常");
            Capture(pen.Duration,"dry");
            var final=image.GetPixels32();
            Require(final.Count(c=>c.r<130)>10000,"缺少笔迹");
            pen.Replay();
            pen.Skip();
            Render();
            Require(!pen.Playing && final.SequenceEqual(image.GetPixels32()),"Skip 与最终画面不同");
            pen.Seek(rewrite+pen.fill*.52f);
            Render();
            Require(!pen.Playing && flow.SequenceEqual(image.GetPixels32()),"回看时的进墨画面不同");
            Debug.Log($"PEN pixels {wrong} / {partial} / 0 / {entering} / {wet}");
            foreach(var shader in new[]{pen.material.shader, Shader.Find("WaterPenSample/Notebook")})
                foreach(var msg in ShaderUtil.GetShaderMessages(shader))
                    Require(msg.severity!=UnityEditor.Rendering.ShaderCompilerMessageSeverity.Error,msg.message);
            if(Environment.GetCommandLineArgs().Contains("-movieFrames"))
            {
                for(int i=0;i<Mathf.CeilToInt((pen.Duration+1)*30);i++)
                {
                    pen.Seek(i/30f);
                    Render();
                    File.WriteAllBytes($".work/frames/{i:D4}.png",image.EncodeToPNG());
                }
            }
            pen.SetText("写错了，重新写。",new Typo(1,"措"),new Typo(6,"字"));
            pen.Skip();
            Render();
            Require(pen.canvasRenderer.GetMesh().vertexCount==40,"两次改字未保留两段修正带");
            pen.SetText("");
            Render();
            Require(pen.Duration==0 && !pen.Playing && !image.GetPixels32().Any(c=>c.r<130),"清空文字异常");
            Debug.Log("WATER_PEN_OK");
        }
        finally
        {
            RenderTexture.active=previous;
            cam.targetTexture=null;
            rt.Release();
            Object.DestroyImmediate(rt);
            Object.DestroyImmediate(image);
        }
        int CountInk()
        {
            var pixels=image.GetPixels32();
            int total=0;
            for(int y=200;y<360;y++)
            for(int x=958;x<1093;x++)
                if(pixels[(H-y-1)*W+x].r<130) total++;
            return total;
        }
        void Render()
        {
            pen.Rebuild(CanvasUpdate.PreRender);
            Canvas.ForceUpdateCanvases();
            cam.Render();
            RenderTexture.active=rt;
            image.ReadPixels(new Rect(0,0,W,H),0,0,false);
        }
        void Capture(float seconds,string name)
        {
            pen.Seek(seconds);
            Render();
            File.WriteAllBytes($"Preview/{name}.png",image.EncodeToPNG());
        }
    }
    static void Require(bool condition,string reason)
    {
        if(!condition) throw new InvalidOperationException(reason);
    }
}
