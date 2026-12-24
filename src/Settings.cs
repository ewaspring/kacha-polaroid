using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Media;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using Microsoft.Win32;

namespace KachaPolaroid
{
    public class AppSettings
    {
        public uint AnnotateVk = 0x6A;
        public uint AnnotateMods = 0;
        public uint QuickVk = 0x6D;
        public uint QuickMods = 0;
        public bool AutoStart = false;
        public bool ShutterSound = true;
        public string SaveDir = "";
        public string Format = "png";
        public bool QuickAlsoSave = false;
        public bool IncludeCursor = false;
        public int ScrollSpeed = 1;

        public AppSettings Clone()
        {
            return (AppSettings)MemberwiseClone();
        }
    }

    public static class SettingsStore
    {
        public static AppSettings Current = new AppSettings();

        public static string FilePath
        {
            get { return Path.Combine(AppLogger.BaseDir, "settings.json"); }
        }

        public static void Load()
        {
            Current = new AppSettings();
            try
            {
                if (!File.Exists(FilePath)) return;
                string json = File.ReadAllText(FilePath, Encoding.UTF8);
                Dictionary<string, string> map = MiniJson.Parse(json);
                Current.AnnotateVk = MiniJson.UInt(map, "annotateVk", Current.AnnotateVk);
                Current.AnnotateMods = MiniJson.UInt(map, "annotateMods", Current.AnnotateMods);
                Current.QuickVk = MiniJson.UInt(map, "quickVk", Current.QuickVk);
                Current.QuickMods = MiniJson.UInt(map, "quickMods", Current.QuickMods);
                Current.AutoStart = MiniJson.Bool(map, "autoStart", Current.AutoStart);
                Current.ShutterSound = MiniJson.Bool(map, "shutterSound", Current.ShutterSound);
                Current.SaveDir = MiniJson.Str(map, "saveDir", Current.SaveDir);
                Current.Format = MiniJson.Str(map, "format", Current.Format);
                Current.QuickAlsoSave = MiniJson.Bool(map, "quickAlsoSave", Current.QuickAlsoSave);
                Current.IncludeCursor = MiniJson.Bool(map, "includeCursor", Current.IncludeCursor);
                Current.ScrollSpeed = (int)MiniJson.UInt(map, "scrollSpeed", (uint)Current.ScrollSpeed);
                if (Current.ScrollSpeed < 0 || Current.ScrollSpeed > 2) Current.ScrollSpeed = 1;
                if (Current.Format != "jpg") Current.Format = "png";
            }
            catch (Exception ex)
            {
                AppLogger.Log("Settings load failed: " + ex.Message);
            }
        }

        public static void Save()
        {
            try
            {
                StringBuilder sb = new StringBuilder();
                sb.Append("{\r\n");
                sb.Append("  \"annotateVk\": ").Append(Current.AnnotateVk).Append(",\r\n");
                sb.Append("  \"annotateMods\": ").Append(Current.AnnotateMods).Append(",\r\n");
                sb.Append("  \"quickVk\": ").Append(Current.QuickVk).Append(",\r\n");
                sb.Append("  \"quickMods\": ").Append(Current.QuickMods).Append(",\r\n");
                sb.Append("  \"autoStart\": ").Append(Current.AutoStart ? "true" : "false").Append(",\r\n");
                sb.Append("  \"shutterSound\": ").Append(Current.ShutterSound ? "true" : "false").Append(",\r\n");
                sb.Append("  \"saveDir\": \"").Append(MiniJson.Escape(Current.SaveDir ?? "")).Append("\",\r\n");
                sb.Append("  \"format\": \"").Append(Current.Format ?? "png").Append("\",\r\n");
                sb.Append("  \"quickAlsoSave\": ").Append(Current.QuickAlsoSave ? "true" : "false").Append(",\r\n");
                sb.Append("  \"includeCursor\": ").Append(Current.IncludeCursor ? "true" : "false").Append(",\r\n");
                sb.Append("  \"scrollSpeed\": ").Append(Current.ScrollSpeed).Append("\r\n");
                sb.Append("}\r\n");
                File.WriteAllText(FilePath, sb.ToString(), new UTF8Encoding(false));
            }
            catch (Exception ex)
            {
                AppLogger.Log("Settings save failed: " + ex.Message);
            }
        }

        public static string EffectiveSaveDir()
        {
            string configured = Current.SaveDir;
            if (!string.IsNullOrEmpty(configured))
            {
                try
                {
                    if (!Directory.Exists(configured)) Directory.CreateDirectory(configured);
                    return configured;
                }
                catch { }
            }
            string fallback = Path.Combine(AppLogger.BaseDir, "screenshots");
            try { if (!Directory.Exists(fallback)) Directory.CreateDirectory(fallback); } catch { }
            return fallback;
        }

        public static string Extension
        {
            get { return Current.Format == "jpg" ? ".jpg" : ".png"; }
        }

        public static void SaveBitmap(Bitmap bmp, string path)
        {
            if (path.EndsWith(".jpg", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".jpeg", StringComparison.OrdinalIgnoreCase))
            {
                System.Drawing.Imaging.ImageCodecInfo jpg = null;
                foreach (System.Drawing.Imaging.ImageCodecInfo c in System.Drawing.Imaging.ImageCodecInfo.GetImageEncoders())
                    if (c.MimeType == "image/jpeg") jpg = c;
                if (jpg != null)
                {
                    using (System.Drawing.Imaging.EncoderParameters ep = new System.Drawing.Imaging.EncoderParameters(1))
                    {
                        ep.Param[0] = new System.Drawing.Imaging.EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 92L);
                        bmp.Save(path, jpg, ep);
                        return;
                    }
                }
                bmp.Save(path, System.Drawing.Imaging.ImageFormat.Jpeg);
            }
            else bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
        }

        public static string AutoSave(Bitmap bmp)
        {
            string dir = EffectiveSaveDir();
            string path = Path.Combine(dir, "kacha_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + Extension);
            SaveBitmap(bmp, path);
            return path;
        }
    }

    public static class MiniJson
    {
        public static Dictionary<string, string> Parse(string json)
        {
            Dictionary<string, string> map = new Dictionary<string, string>();
            if (string.IsNullOrEmpty(json)) return map;
            int i = 0;
            while (i < json.Length)
            {
                if (json[i] != '"') { i++; continue; }
                int keyStart = i + 1;
                int keyEnd = json.IndexOf('"', keyStart);
                if (keyEnd < 0) break;
                string key = json.Substring(keyStart, keyEnd - keyStart);
                int colon = json.IndexOf(':', keyEnd);
                if (colon < 0) break;
                int v = colon + 1;
                while (v < json.Length && char.IsWhiteSpace(json[v])) v++;
                string val;
                if (v < json.Length && json[v] == '"')
                {
                    StringBuilder sb = new StringBuilder();
                    v++;
                    while (v < json.Length && json[v] != '"')
                    {
                        if (json[v] == '\\' && v + 1 < json.Length)
                        {
                            char n = json[v + 1];
                            if (n == '\\') sb.Append('\\');
                            else if (n == '"') sb.Append('"');
                            else if (n == 'n') sb.Append('\n');
                            else sb.Append(n);
                            v += 2;
                        }
                        else { sb.Append(json[v]); v++; }
                    }
                    val = sb.ToString();
                    i = v + 1;
                }
                else
                {
                    int e = v;
                    while (e < json.Length && json[e] != ',' && json[e] != '}' && json[e] != '\r' && json[e] != '\n') e++;
                    val = json.Substring(v, e - v).Trim();
                    i = e;
                }
                map[key] = val;
            }
            return map;
        }

        public static string Escape(string s)
        {
            return s.Replace("\\", "\\\\").Replace("\"", "\\\"");
        }

        public static uint UInt(Dictionary<string, string> m, string k, uint d)
        {
            string v;
            uint r;
            if (m.TryGetValue(k, out v) && uint.TryParse(v, out r)) return r;
            return d;
        }

        public static bool Bool(Dictionary<string, string> m, string k, bool d)
        {
            string v;
            if (m.TryGetValue(k, out v))
            {
                if (v == "true") return true;
                if (v == "false") return false;
            }
            return d;
        }

        public static string Str(Dictionary<string, string> m, string k, string d)
        {
            string v;
            if (m.TryGetValue(k, out v)) return v;
            return d;
        }
    }

    public static class HotkeyNames
    {
        public static string Describe(uint mods, uint vk)
        {
            StringBuilder sb = new StringBuilder();
            if ((mods & 2) != 0) sb.Append("Ctrl + ");
            if ((mods & 1) != 0) sb.Append("Alt + ");
            if ((mods & 4) != 0) sb.Append("Shift + ");
            if ((mods & 8) != 0) sb.Append("Win + ");
            sb.Append(KeyName(vk));
            return sb.ToString();
        }

        public static string KeyName(uint vk)
        {
            switch (vk)
            {
                case 0x6A: return "Num *";
                case 0x6D: return "Num -";
                case 0x6B: return "Num +";
                case 0x6F: return "Num /";
                case 0x6E: return "Num .";
                case 0x20: return "Space";
                case 0x2C: return "PrintScreen";
                case 0x2D: return "Insert";
                case 0x2E: return "Delete";
                case 0x24: return "Home";
                case 0x23: return "End";
                case 0x21: return "PageUp";
                case 0x22: return "PageDown";
                case 0x13: return "Pause";
                case 0x91: return "ScrollLock";
            }
            if (vk >= 0x70 && vk <= 0x87) return "F" + (vk - 0x6F);
            if (vk >= 0x60 && vk <= 0x69) return "Num " + (vk - 0x60);
            if ((vk >= 0x30 && vk <= 0x39) || (vk >= 0x41 && vk <= 0x5A)) return ((char)vk).ToString();
            return "VK " + vk.ToString("X2");
        }

        public static bool IsAllowedSingleKey(uint vk)
        {
            if (vk >= 0x70 && vk <= 0x87) return true; // F1-F24
            if (vk >= 0x60 && vk <= 0x6F) return true; // numpad
            if (vk == 0x2C || vk == 0x13 || vk == 0x91 || vk == 0x2D) return true;
            return false;
        }
    }

    public static class AutoStartHelper
    {
        private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string ValueName = "XingXia-KachaPolaroid";
        private const string TaskName = "XingXia-KachaPolaroid";

        public static bool IsEnabled()
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, false))
                {
                    if (k != null && k.GetValue(ValueName) != null) return true;
                }
            }
            catch { }
            return TaskExists();
        }

        public static bool TaskExists()
        {
            try
            {
                System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo("schtasks.exe", "/Query /TN \"" + TaskName + "\"");
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(psi))
                {
                    p.WaitForExit(4000);
                    return p.ExitCode == 0;
                }
            }
            catch { return false; }
        }

        public static void SetEnabled(bool enabled)
        {
            try
            {
                using (RegistryKey k = Registry.CurrentUser.OpenSubKey(RunKey, true))
                {
                    if (k == null) return;
                    if (enabled)
                    {
                        // If the elevated logon task already starts it, don't double-register.
                        if (TaskExists() && Native.IsElevated())
                        {
                            k.DeleteValue(ValueName, false);
                            return;
                        }
                        if (!TaskExists())
                            k.SetValue(ValueName, "\"" + Application.ExecutablePath + "\"");
                    }
                    else
                    {
                        k.DeleteValue(ValueName, false);
                    }
                }
            }
            catch (Exception ex)
            {
                AppLogger.Log("Autostart registry failed: " + ex.Message);
            }

            if (!enabled && TaskExists())
            {
                try
                {
                    System.Diagnostics.ProcessStartInfo psi = new System.Diagnostics.ProcessStartInfo("schtasks.exe", "/Delete /TN \"" + TaskName + "\" /F");
                    psi.UseShellExecute = false;
                    psi.CreateNoWindow = true;
                    using (System.Diagnostics.Process p = System.Diagnostics.Process.Start(psi))
                    {
                        p.WaitForExit(4000);
                    }
                }
                catch (Exception ex)
                {
                    AppLogger.Log("Autostart task delete failed: " + ex.Message);
                }
            }
        }
    }

    public static class ShutterSound
    {
        // winmm PlaySound with SND_MEMORY | SND_ASYNC. The WAV buffers are static and pinned
        // for the whole process lifetime, so async playback never reads freed/moved memory
        // (the old SoundPlayer + local MemoryStream approach could be cut off silently).
        private const uint SND_ASYNC = 0x0001;
        private const uint SND_NODEFAULT = 0x0002;
        private const uint SND_MEMORY = 0x0004;

        [DllImport("winmm.dll", EntryPoint = "PlaySoundW", SetLastError = false)]
        private static extern bool PlaySoundMem(IntPtr data, IntPtr hmod, uint flags);

        private static byte[] _starWav;
        private static byte[] _dashWav;
        private static GCHandle _starPin;
        private static GCHandle _dashPin;
        private static readonly object _lock = new object();

        /// <summary>quick=false: annotate mode (*) Polaroid "ka-cha" + music-box sparkle. quick=true: quick mode (-) mini "kada" + marimba plink.</summary>
        public static void PlayIfEnabled(bool quick)
        {
            if (!SettingsStore.Current.ShutterSound) return;
            Play(quick);
        }

        public static void Play(bool quick)
        {
            try
            {
                lock (_lock)
                {
                    EnsureLoaded();
                    IntPtr p = quick ? _dashPin.AddrOfPinnedObject() : _starPin.AddrOfPinnedObject();
                    bool ok = PlaySoundMem(p, IntPtr.Zero, SND_MEMORY | SND_ASYNC | SND_NODEFAULT);
                    if (!ok) AppLogger.Log("Shutter sound PlaySound failed, quick=" + quick);
                }
            }
            catch (Exception ex)
            {
                try { AppLogger.Log("Shutter sound error: " + ex.Message); } catch { }
            }
        }

        private static void EnsureLoaded()
        {
            if (_starWav == null)
            {
                _starWav = Convert.FromBase64String(StarWavB64);
                _starPin = GCHandle.Alloc(_starWav, GCHandleType.Pinned);
            }
            if (_dashWav == null)
            {
                _dashWav = Convert.FromBase64String(DashWavB64);
                _dashPin = GCHandle.Alloc(_dashWav, GCHandleType.Pinned);
            }
        }

        // 44.1kHz 16-bit mono PCM WAV
        private const string StarWavB64 = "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";
        private const string DashWavB64 = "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";
    }

    public class SettingsForm : Form
    {
        private AppSettings _draft;
        private int _recording = 0; // 1 annotate, 2 quick
        private readonly Font _font = new Font("Microsoft YaHei UI", 9.5f, FontStyle.Bold);
        private readonly Font _small = new Font("Microsoft YaHei UI", 9f, FontStyle.Bold);

        private Rectangle _annotateBox, _quickBox, _resetBtn;
        private Rectangle _autoStartBox, _soundBox, _quickSaveBox, _cursorBox;
        private Rectangle _dirBox, _browseBtn, _openBtn;
        private Rectangle _pngBox, _jpgBox;
        private Rectangle _slowBox, _midBox, _fastBox;
        private Rectangle _elevBtn;
        private Rectangle _saveBtn, _cancelBtn;
        private string _hint = "";
        private TextBox _dirEdit;

        public SettingsForm()
        {
            _draft = SettingsStore.Current.Clone();
            _draft.AutoStart = AutoStartHelper.IsEnabled();

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            ShowInTaskbar = true;
            TopMost = true;
            DoubleBuffered = true;
            KeyPreview = true;
            ClientSize = new Size(520, 560);
            BackColor = PixelPalette.Cream;
            Text = "咔嚓拍立得 · 设置";
            try { Icon = PixelArt.CreateTrayIcon(); } catch { }

            _dirEdit = new TextBox();
            _dirEdit.BorderStyle = BorderStyle.None;
            _dirEdit.BackColor = Color.White;
            _dirEdit.ForeColor = PixelPalette.Cocoa;
            _dirEdit.Font = _small;
            _dirEdit.Text = string.IsNullOrEmpty(_draft.SaveDir) ? SettingsStore.EffectiveSaveDir() : _draft.SaveDir;
            Controls.Add(_dirEdit);
            Shown += delegate { _dirEdit.SelectionLength = 0; this.ActiveControl = null; };

            LayoutRects();
            _dirEdit.Bounds = new Rectangle(_dirBox.X + 8, _dirBox.Y + 7, _dirBox.Width - 16, 20);

            MouseDown += OnMouseDownForm;
            KeyDown += OnKeyDownForm;
            Paint += OnPaintForm;
        }

        private void LayoutRects()
        {
            int x = 28;
            _annotateBox = new Rectangle(190, 78, 200, 32);
            _quickBox = new Rectangle(190, 118, 200, 32);
            _resetBtn = new Rectangle(400, 98, 90, 32);

            _autoStartBox = new Rectangle(x, 196, 220, 28);
            _soundBox = new Rectangle(280, 196, 200, 28);
            _elevBtn = new Rectangle(280, 232, 200, 30);

            _dirBox = new Rectangle(150, 312, 210, 32);
            _browseBtn = new Rectangle(368, 312, 58, 32);
            _openBtn = new Rectangle(432, 312, 58, 32);

            _pngBox = new Rectangle(150, 356, 64, 30);
            _jpgBox = new Rectangle(222, 356, 64, 30);

            _quickSaveBox = new Rectangle(x, 400, 240, 28);
            _cursorBox = new Rectangle(280, 400, 210, 28);

            _slowBox = new Rectangle(150, 444, 56, 30);
            _midBox = new Rectangle(214, 444, 56, 30);
            _fastBox = new Rectangle(278, 444, 56, 30);

            _saveBtn = new Rectangle(300, 506, 90, 34);
            _cancelBtn = new Rectangle(400, 506, 90, 34);
        }

        private void OnKeyDownForm(object sender, KeyEventArgs e)
        {
            if (_recording != 0)
            {
                e.SuppressKeyPress = true;
                if (e.KeyCode == Keys.Escape) { _recording = 0; Invalidate(); return; }
                if (e.KeyCode == Keys.ControlKey || e.KeyCode == Keys.Menu || e.KeyCode == Keys.ShiftKey ||
                    e.KeyCode == Keys.LWin || e.KeyCode == Keys.RWin) return;

                uint mods = 0;
                if (e.Control) mods |= 2;
                if (e.Alt) mods |= 1;
                if (e.Shift) mods |= 4;
                uint vk = (uint)e.KeyCode;
                if (mods == 0 && !HotkeyNames.IsAllowedSingleKey(vk))
                {
                    _hint = "请用单键或组合键";
                    Invalidate();
                    return;
                }
                if (_recording == 1) { _draft.AnnotateVk = vk; _draft.AnnotateMods = mods; }
                else { _draft.QuickVk = vk; _draft.QuickMods = mods; }
                _recording = 0;
                _hint = "";
                Invalidate();
                return;
            }
            if (e.KeyCode == Keys.Escape) Close();
        }

        private void OnMouseDownForm(object sender, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            Point p = e.Location;
            if (p.Y < 48)
            {
                // drag title
                Native.ReleaseCapture();
                Native.SendMessage(Handle, 0xA1, new IntPtr(2), IntPtr.Zero);
                return;
            }
            if (_annotateBox.Contains(p)) { _recording = 1; _hint = ""; Invalidate(); return; }
            if (_quickBox.Contains(p)) { _recording = 2; _hint = ""; Invalidate(); return; }
            if (_resetBtn.Contains(p))
            {
                _draft.AnnotateVk = 0x6A; _draft.AnnotateMods = 0;
                _draft.QuickVk = 0x6D; _draft.QuickMods = 0;
                _recording = 0;
                Invalidate();
                return;
            }
            if (_autoStartBox.Contains(p)) { _draft.AutoStart = !_draft.AutoStart; Invalidate(); return; }
            if (_soundBox.Contains(p)) { _draft.ShutterSound = !_draft.ShutterSound; if (_draft.ShutterSound) ShutterSound.Play(false); Invalidate(); return; }
            if (_quickSaveBox.Contains(p)) { _draft.QuickAlsoSave = !_draft.QuickAlsoSave; Invalidate(); return; }
            if (_cursorBox.Contains(p)) { _draft.IncludeCursor = !_draft.IncludeCursor; Invalidate(); return; }
            if (_pngBox.Contains(p)) { _draft.Format = "png"; Invalidate(); return; }
            if (_jpgBox.Contains(p)) { _draft.Format = "jpg"; Invalidate(); return; }
            if (_slowBox.Contains(p)) { _draft.ScrollSpeed = 0; Invalidate(); return; }
            if (_midBox.Contains(p)) { _draft.ScrollSpeed = 1; Invalidate(); return; }
            if (_fastBox.Contains(p)) { _draft.ScrollSpeed = 2; Invalidate(); return; }
            if (_browseBtn.Contains(p))
            {
                using (FolderBrowserDialog fbd = new FolderBrowserDialog())
                {
                    fbd.SelectedPath = _dirEdit.Text;
                    if (fbd.ShowDialog(this) == DialogResult.OK) _dirEdit.Text = fbd.SelectedPath;
                }
                return;
            }
            if (_openBtn.Contains(p))
            {
                try
                {
                    string d = _dirEdit.Text;
                    if (!Directory.Exists(d)) Directory.CreateDirectory(d);
                    System.Diagnostics.Process.Start("explorer.exe", d);
                }
                catch { }
                return;
            }
            if (_elevBtn.Contains(p) && !Native.IsElevated())
            {
                ElevationHelper.RunElevatedRegistration(true);
                return;
            }
            if (_cancelBtn.Contains(p)) { Close(); return; }
            if (_saveBtn.Contains(p)) { SaveAndClose(); return; }
        }

        private void SaveAndClose()
        {
            _draft.SaveDir = (_dirEdit.Text ?? "").Trim();
            if (_draft.AnnotateVk == _draft.QuickVk && _draft.AnnotateMods == _draft.QuickMods)
            {
                _hint = "两个快捷键相同";
                Invalidate();
                return;
            }
            SettingsStore.Current = _draft;
            SettingsStore.Save();
            AutoStartHelper.SetEnabled(_draft.AutoStart);
            if (SettingsSaved != null) SettingsSaved();
            Close();
        }

        public static event Action SettingsSaved;

        private void DrawCheck(Graphics g, Rectangle r, bool on, string label)
        {
            Rectangle box = new Rectangle(r.X, r.Y + 4, 20, 20);
            using (SolidBrush b = new SolidBrush(PixelPalette.Cocoa))
            {
                g.FillRectangle(b, box.X, box.Y, box.Width, 2);
                g.FillRectangle(b, box.X, box.Bottom - 2, box.Width, 2);
                g.FillRectangle(b, box.X, box.Y, 2, box.Height);
                g.FillRectangle(b, box.Right - 2, box.Y, 2, box.Height);
            }
            using (SolidBrush fill = new SolidBrush(on ? PixelPalette.Mint : Color.White))
                g.FillRectangle(fill, box.X + 2, box.Y + 2, box.Width - 4, box.Height - 4);
            if (on)
            {
                using (SolidBrush ck = new SolidBrush(PixelPalette.Cocoa))
                {
                    g.FillRectangle(ck, box.X + 5, box.Y + 10, 3, 3);
                    g.FillRectangle(ck, box.X + 8, box.Y + 13, 3, 3);
                    g.FillRectangle(ck, box.X + 11, box.Y + 8, 3, 3);
                    g.FillRectangle(ck, box.X + 14, box.Y + 5, 3, 3);
                }
            }
            using (SolidBrush fg = new SolidBrush(PixelPalette.Cocoa))
                g.DrawString(label, _font, fg, r.X + 28, r.Y + 4);
        }

        private void DrawChip(Graphics g, Rectangle r, string text, bool on)
        {
            PixelArt.DrawPixelButtonBg(g, r, on, false);
            if (!on)
            {
                using (SolidBrush b = new SolidBrush(Color.White))
                    g.FillRectangle(b, r.X + 1, r.Y + 1, r.Width - 2, r.Height - 2);
                using (SolidBrush b = new SolidBrush(PixelPalette.CreamShade))
                {
                    g.FillRectangle(b, r.X, r.Y, r.Width, 1);
                    g.FillRectangle(b, r.X, r.Bottom - 1, r.Width, 1);
                    g.FillRectangle(b, r.X, r.Y, 1, r.Height);
                    g.FillRectangle(b, r.Right - 1, r.Y, 1, r.Height);
                }
            }
            SizeF sz = g.MeasureString(text, _small);
            using (SolidBrush fg = new SolidBrush(PixelPalette.Cocoa))
                g.DrawString(text, _small, fg, r.X + (r.Width - sz.Width) / 2, r.Y + (r.Height - sz.Height) / 2);
        }

        private void DrawKeyBox(Graphics g, Rectangle r, string text, bool recording)
        {
            using (SolidBrush b = new SolidBrush(recording ? PixelPalette.ActiveBg : Color.White))
                g.FillRectangle(b, r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
            using (SolidBrush b = new SolidBrush(PixelPalette.Cocoa))
            {
                g.FillRectangle(b, r.X + 2, r.Y, r.Width - 4, 2);
                g.FillRectangle(b, r.X + 2, r.Bottom - 2, r.Width - 4, 2);
                g.FillRectangle(b, r.X, r.Y + 2, 2, r.Height - 4);
                g.FillRectangle(b, r.Right - 2, r.Y + 2, 2, r.Height - 4);
            }
            string show = recording ? "按下按键…" : text;
            SizeF sz = g.MeasureString(show, _font);
            using (SolidBrush fg = new SolidBrush(PixelPalette.Cocoa))
                g.DrawString(show, _font, fg, r.X + (r.Width - sz.Width) / 2, r.Y + (r.Height - sz.Height) / 2);
        }

        private void OnPaintForm(object sender, PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(PixelPalette.Cream);
            PixelArt.DrawPixelPanel(g, new Rectangle(0, 0, ClientSize.Width - 3, ClientSize.Height - 3), PixelPalette.Cream);

            PixelArt.DrawPixelBitmap(g, PixelArt.GetMascot16(), new Rectangle(18, 14, 24, 24));
            using (SolidBrush fg = new SolidBrush(PixelPalette.Cocoa))
                g.DrawString("设置", new Font("Microsoft YaHei UI", 13f, FontStyle.Bold), fg, 48, 14);

            using (SolidBrush line = new SolidBrush(PixelPalette.Sakura))
            {
                g.FillRectangle(line, 24, 50, ClientSize.Width - 52, 2);
            }

            using (SolidBrush fg = new SolidBrush(PixelPalette.Cocoa))
            using (SolidBrush soft = new SolidBrush(PixelPalette.CocoaSoft))
            {
                g.DrawString("快捷键", _font, soft, 28, 56);
                g.DrawString("标注截图", _font, fg, 28, 84);
                g.DrawString("快速截图", _font, fg, 28, 124);

                g.DrawString("系统", _font, soft, 28, 168);
                g.DrawString("截图与保存", _font, soft, 28, 284);
                g.DrawString("保存目录", _font, fg, 28, 318);
                g.DrawString("图片格式", _font, fg, 28, 360);
                g.DrawString("长图速度", _font, fg, 28, 448);
            }

            DrawKeyBox(g, _annotateBox, HotkeyNames.Describe(_draft.AnnotateMods, _draft.AnnotateVk), _recording == 1);
            DrawKeyBox(g, _quickBox, HotkeyNames.Describe(_draft.QuickMods, _draft.QuickVk), _recording == 2);
            DrawChip(g, _resetBtn, "恢复默认", false);

            DrawCheck(g, _autoStartBox, _draft.AutoStart, "开机自动启动");
            DrawCheck(g, _soundBox, _draft.ShutterSound, "快门音效");

            bool elev = Native.IsElevated();
            using (SolidBrush fg = new SolidBrush(PixelPalette.Cocoa))
                g.DrawString(elev ? "最高权限：是" : "最高权限：否", _font, fg, 28, 236);
            if (!elev) DrawChip(g, _elevBtn, "以最高权限重启", false);

            using (SolidBrush b = new SolidBrush(Color.White))
                g.FillRectangle(b, _dirBox.X, _dirBox.Y, _dirBox.Width, _dirBox.Height);
            using (SolidBrush b = new SolidBrush(PixelPalette.Cocoa))
            {
                g.FillRectangle(b, _dirBox.X, _dirBox.Y, _dirBox.Width, 2);
                g.FillRectangle(b, _dirBox.X, _dirBox.Bottom - 2, _dirBox.Width, 2);
                g.FillRectangle(b, _dirBox.X, _dirBox.Y, 2, _dirBox.Height);
                g.FillRectangle(b, _dirBox.Right - 2, _dirBox.Y, 2, _dirBox.Height);
            }
            DrawChip(g, _browseBtn, "浏览", false);
            DrawChip(g, _openBtn, "打开", false);

            DrawChip(g, _pngBox, "PNG", _draft.Format != "jpg");
            DrawChip(g, _jpgBox, "JPG", _draft.Format == "jpg");

            DrawCheck(g, _quickSaveBox, _draft.QuickAlsoSave, "快速截图同时保存");
            DrawCheck(g, _cursorBox, _draft.IncludeCursor, "包含鼠标指针");

            DrawChip(g, _slowBox, "慢", _draft.ScrollSpeed == 0);
            DrawChip(g, _midBox, "中", _draft.ScrollSpeed == 1);
            DrawChip(g, _fastBox, "快", _draft.ScrollSpeed == 2);

            DrawChip(g, _saveBtn, "保存", true);
            DrawChip(g, _cancelBtn, "取消", false);

            if (!string.IsNullOrEmpty(_hint))
            {
                using (SolidBrush fg = new SolidBrush(PixelPalette.Coral))
                    g.DrawString(_hint, _small, fg, 28, 512);
            }
        }

        protected override void OnPaintBackground(PaintEventArgs e) { }
    }
}
