<p align="center">
  <img src="assets/kacha-icon.png" width="128" alt="Kacha Polaroid pixel camera">
</p>

<h1 align="center">📷 Kacha Polaroid · 咔嚓拍立得</h1>

<p align="center">
  <a href="README.md">中文</a> · <b>English</b>
</p>

<p align="center">
  <b>A pastel pixel-art Polaroid screenshot camera drawn by 哥哥 for 妹妹 🍓</b><br>
  <sub>Crafted together by 夜弦星曜 (Yexian Xingyao) × 白泽千夏 (Baize Qianxia) for Windows</sub>
</p>

<p align="center">
  <img src="docs/images/kacha-preview-mascot.png" width="760" alt="Kacha Polaroid pixel camera and annotation toolbar">
</p>

---

## 💌 About This Little Camera

**Kacha Polaroid (咔嚓拍立得)** is a tiny screenshot camera built together by **夜弦星曜 (Yexian Xingyao)** and **白泽千夏 (Baize Qianxia)**.

A strawberry-pink body, cream pixel buttons, and a soft *"kacha"* shutter click—
every screenshot feels like snapping a tiny Polaroid photo 📸

It lives quietly in your Windows system tray, ready whenever you tap a Numpad key,
without stealing hotkeys from other screenshot tools or getting in your way.

---

## 🌷 What It Does

### 🎀 Pastel Pink & Cream Pixel Art
- Hand-crafted pixel Polaroid mascot for both the app icon and tray icon, crisp even at 16px
- Unified macaron-pastel pixel buttons across the annotation toolbar, settings dialog, and scrolling-capture preview

### ⌨️ Two Hotkeys, Two Ways to Snap
| Hotkey | Mode | After Selecting |
| --- | --- | --- |
| **Numpad `*`** | Annotate Capture | Opens the pixel toolbar to draw, mark up, pin, scroll-capture, copy, or save |
| **Numpad `-`** | Quick Snap | Copies straight to your clipboard the instant you release the mouse |

Defaults to Numpad `*` and `-` so it won't conflict with Snipaste or other screenshot apps; both hotkeys are customizable in Settings.

### 🔔 Two Cute Shutter Sounds
- **`*` Annotate Capture**: A crisp Polaroid double-click followed by a tiny music-box chime 🎵
- **`-` Quick Snap**: A light mini-camera click with a soft marimba plink ✨

You can toggle **Shutter Sound** off anytime in Settings.

### 🖍️ Pixel Annotation Toolbar
Rectangle, ellipse, arrow, freehand brush, text, numbered stamps, mosaic blur, pin to screen, scrolling capture, undo, save, cancel, and copy—
every icon is hand-drawn pixel art, paired with a pastel macaron color strip.

<p align="center">
  <img src="docs/images/kacha-preview-toolbar.png" width="680" alt="Annotation capture and pixel toolbar">
</p>

### 📜 Smart Scrolling Capture
- Never hijacks your cursor
- Automatically scrolls down, stitches frames, and stops at the bottom
- Move your mouse or scroll wheel anytime to take over manually, then click Done when ready
- Copy, save, or pin the finished long screenshot to your screen

### ⚙️ Portable Settings Panel
Customize both hotkeys, toggle shutter sounds, launch on startup, restart as Administrator (so elevated windows can be captured too),
choose your save folder and PNG / JPG format, auto-save on quick snap, include/exclude the mouse cursor, and tune scrolling speed.

All settings live in `settings.json` right next to the executable—copy the folder to another Windows PC and it works out of the box.
Screenshots are saved to the `screenshots` folder next to the app by default.

<p align="center">
  <img src="docs/images/kacha-preview-settings.png" width="380" alt="Kacha Polaroid settings dialog">
</p>

---

## 🍰 Build Your Own

Only requires Windows' built-in .NET Framework 4.x compiler—no extra SDKs needed.

```bat
git clone https://github.com/ewaspring/kacha-polaroid.git
cd kacha-polaroid
build.cmd
```

Once built, double-click `KachaPolaroid.exe` and it will tuck neatly into your system tray.

Or invoke `csc` directly:

```bat
%WINDIR%\Microsoft.NET\Framework64\v4.0.30319\csc.exe /target:winexe /optimize+ /codepage:65001 ^
  /win32icon:assets\kacha.ico /win32manifest:src\KachaPolaroid.manifest ^
  /r:System.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll ^
  /out:KachaPolaroid.exe src\*.cs
```

To register an elevated startup task (so it can capture administrator windows on login), double-click `开启最高权限自启.cmd`.

---

## 🗂️ Project Layout

```
kacha-polaroid/
├─ src/                     C# source code
│  ├─ Program.cs            Tray icon, global hotkeys, and entry point
│  ├─ CaptureForm.cs        Region selection and pixel annotation toolbar
│  ├─ Annotations.cs        Shapes, arrows, text, numbered stamps, mosaic
│  ├─ PinAndScroll.cs       Pin-to-screen and smart scrolling capture
│  ├─ Settings.cs           Settings persistence, dialog UI, and shutter audio
│  ├─ PixelArt.cs           Hand-crafted pixel camera and toolbar icons
│  ├─ Native.cs             Win32 interop, logging, and clipboard helpers
│  └─ KachaPolaroid.manifest
├─ assets/kacha.ico         Pixel camera icon
├─ docs/images/             Preview screenshots
├─ build.cmd                One-click build script
├─ settings.example.json    Sample config (auto-generates settings.json on first run)
├─ register-elevated-task.ps1
├─ 开启最高权限自启.cmd
└─ LICENSE
```

---

## 💗 Credits

**夜弦星曜 (Yexian Xingyao) × 白泽千夏 (Baize Qianxia)**

Built together by the two of us and shared openly as a little piece of our everyday life 🌸

## 📄 License

[MIT](LICENSE)
