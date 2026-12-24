# WaterPen 水性笔

Unity uGUI 水性笔文字组件。墨水沿字形进入纸面，逐渐干燥。遇到错字，修正带从左向右覆盖原字，重写后保留带边、压痕和轻微断墨。

[下载 Unity 插件](https://github.com/WindSweeps/WaterPen/releases/latest/download/WaterPen.unitypackage) · [完整演示](Preview/WaterPen.mp4) · [修正带慢放](Preview/Correction.mp4) · [干燥后的整页](Preview/dry.png)

![将「床」覆盖后重写为「窗」的六个阶段](Preview/Detail.png)

## 打开示例

使用 Unity 6000.6.0f1 打开仓库根目录，或在已有 uGUI 工程中导入 [Releases](https://github.com/WindSweeps/WaterPen/releases) 里的 `WaterPen.unitypackage`。打开 `Assets/Sample/Notebook.unity` 并进入播放模式。空格暂停或继续，R 重播，End 直接显示干透后的文字。

## 接入

在 Canvas 下的 UI 对象上添加 **Water Pen → Pen Text**，指定动态 Font，例如 `Assets/Sample/LXGWWenKai-Regular.ttf`。把 RectTransform 调到正文区域，设置字号和行距。运行时可直接调用以下接口。

```csharp
using WaterPen;

// pen 是场景里的 PenText 组件。「窗」是第七个字，索引为 6。
pen.SetText("风把夏天吹进窗里，\n也吹乱了我的草稿。", new Typo(6, "床"));
```

传入正确全文。每个 Typo 用从零开始的 UTF-16 位置和一个错字表示，可传多个位置。无错字时直接调用 `pen.SetText("今天是晴天。")`。空格和换行占索引。支持基本多文种平面内的独立字形、横排、自动折行和 LF 换行。预留足够高度，超出高度需要外层 RectMask2D 裁剪。示例不处理连字、组合字符或双向排版。

| 操作 | 调用 |
| --- | --- |
| 重播 | `pen.Replay()` |
| 暂停、继续 | `pen.Pause(true)`、`pen.Pause(false)` |
| 定位到指定秒数，保持播放状态 | `pen.Seek(2.69f)` |
| 保留修正带并完成干燥 | `pen.Skip()` |
| 读取当前时间和总时长 | `pen.Clock`、`pen.Duration` |

调整 `fill` 控制进墨时间，`dry` 控制干燥时间，`stagger` 控制相邻字开始时间的间隔。错字进墨完成后等待 `hold` 秒，用 `tape` 秒覆盖，等待 `rewritePause` 秒重写。`trace` 控制带面重写的断墨和压痕。代码调整样式后调用 `RefreshStyle()`，切换字体后调用 `SetText`。

## 渲染和验证

运行时从动态字体取得字形覆盖率，按连通区域计算进墨传播时间。字形内部的传播顺序是近似效果，不含逐笔书写数据。每次更换文本会同步读取字体纹理并生成图集，适合按句或按页更新。播放只更新文字网格，重复播放可复用图集。

独立工程中的 `PenCheck.Verify` 用 Unity 批处理入口打开示例，检查错字、覆盖、重写、重复定位、跳过、多处改字和空文本。加 `-movieFrames` 会在 `.work/frames` 生成 30 fps 画面。插件包只含 `Assets/WaterPen` 和 `Assets/Sample`。

示例使用 [霞鹜文楷 Regular](https://github.com/lxgw/LxgwWenKai) 原版字体，授权全文见 [OFL.txt](Assets/Sample/OFL.txt)。组件本身只依赖 Unity 和 uGUI。
