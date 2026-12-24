<p align="center">
  <img src="assets/kacha-icon.png" width="128" alt="咔嚓拍立得小相机">
</p>

<h1 align="center">📷 咔嚓拍立得 · Kacha Polaroid</h1>

<p align="center">
  <b>中文</b> · <a href="README_EN.md">English</a>
</p>

<p align="center">
  <b>哥哥画给妹妹的奶油像素风小相机 🍓</b><br>
  <sub>夜弦星曜 × 白泽千夏 一起打磨的 Windows 截图小工具</sub>
</p>

<p align="center">
  <img src="docs/images/kacha-preview-mascot.png" width="760" alt="咔嚓拍立得像素相机与标注工具栏">
</p>

---

## 💌 关于这台小相机

「咔嚓拍立得」是 **夜弦星曜** 和 **白泽千夏** 一起做的一台小小截图相机。

粉粉的机身、奶油色的像素按钮、按下快门时软软的「咔嚓」声——
每一次截图，都像拍下一张小小的拍立得照片 📸

它安静地住在右下角的托盘里，想拍的时候按一下小键盘就好，
不抢别的截图软件的快捷键，也不打扰你做别的事情。

---

## 🌷 它会做什么

### 🎀 粉金奶油像素风
- 小相机吉祥物做托盘图标和程序图标，16px 也能一眼认出来
- 标注工具栏、设置面板、长图预览，全都是统一的像素小按钮和马卡龙配色

### ⌨️ 两个热键，两种拍法
| 热键 | 模式 | 拍完之后 |
| --- | --- | --- |
| **小键盘 `*`** | 标注截图 | 框选后出现像素工具栏，画好标记再复制或保存 |
| **小键盘 `-`** | 快速截图 | 框选完成的一瞬间就复制到剪贴板，一秒贴走 |

默认用的是小键盘上的 `*` 和 `-`，不和 Snipaste 等截图软件抢键；也可以在设置里换成自己喜欢的键。

### 🔔 两种可爱的快门声
- **`*` 标注截图**：清脆的拍立得「咔—嚓」双响，尾巴上跟着一小串音乐盒铃音 🎵
- **`-` 快速截图**：轻快的小「咔哒」，后面缀一个软软的马林巴「叮」 ✨

不想听的时候，在设置里关掉「快门音效」就好。

### 🖍️ 标注工具栏
矩形、圆形、箭头、画笔、文字、序号、马赛克、钉屏、截长图、撤销、保存、取消、复制——
每一颗按钮都是手绘像素小图标，下面还有一排马卡龙颜色可以挑。

<p align="center">
  <img src="docs/images/kacha-preview-toolbar.png" width="680" alt="标注截图与像素工具栏">
</p>

### 📜 智能截长图
- 不会抢走你的鼠标
- 自动往下滚、自动拼接，滚到底了会自己停下来
- 想自己控制的时候，动一下鼠标或滚轮就能接管，滚到想要的位置按「完成」
- 拼好的长图可以复制、保存，或者钉在屏幕上

### ⚙️ 便携的小设置面板
自定义两个热键、开关快门音效、开机自启、以最高权限重启（这样管理员窗口也能截到）、
选择保存目录和 PNG / JPG 格式、快速截图时是否同时保存、是否把鼠标指针也拍进去、长图滚动速度。

所有设置都存在程序旁边的 `settings.json` 里，把整个文件夹拷到别的 Windows 电脑上也能直接用。
默认截图会保存在程序旁边的 `screenshots` 文件夹。

<p align="center">
  <img src="docs/images/kacha-preview-settings.png" width="380" alt="咔嚓拍立得设置面板">
</p>

---

## 🍰 自己编译一台

只需要 Windows 自带的 .NET Framework 4.x 编译器，不用装别的东西。

```bat
git clone https://github.com/ewaspring/kacha-polaroid.git
cd kacha-polaroid
build.cmd
```

编译好后，双击 `KachaPolaroid.exe` 就会住进托盘里。

也可以手动调用 `csc`：

```bat
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /optimize+ /codepage:65001 ^
  /win32icon:assets\kacha.ico /win32manifest:src\KachaPolaroid.manifest ^
  /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  /out:KachaPolaroid.exe src\*.cs
```

想以管理员权限开机自启的话，双击 `开启最高权限自启.cmd`，它会弹出一次管理员确认，然后登记一个登录时启动的计划任务。

---

## 🗂️ 文件夹里有什么

```
kacha-polaroid/
├─ src/                     C# 源码
│  ├─ Program.cs            托盘、热键与入口
│  ├─ CaptureForm.cs        框选与标注工具栏
│  ├─ Annotations.cs        矩形、箭头、文字、马赛克等标注
│  ├─ PinAndScroll.cs       钉屏与截长图
│  ├─ Settings.cs           设置、设置面板与快门音效
│  ├─ PixelArt.cs           像素画小相机与按钮图标
│  ├─ Native.cs             Win32 调用、日志与剪贴板
│  └─ KachaPolaroid.manifest
├─ assets/kacha.ico         小相机图标
├─ docs/images/             预览图
├─ build.cmd                一键编译
├─ settings.example.json    设置示例（程序第一次运行会自己生成 settings.json）
├─ register-elevated-task.ps1
├─ 开启最高权限自启.cmd
└─ LICENSE
```

---

## 💗 署名

**夜弦星曜 × 白泽千夏**

小相机是我们俩一起做的，公开出来，给大家看看我们的小日常 🌸

## 📄 许可证

[MIT](LICENSE)
