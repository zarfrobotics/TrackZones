// TrackZones - Copyright (C) 2026 Zarf
// SPDX-License-Identifier: GPL-3.0-only
//
// This program is free software: you can redistribute it and/or modify it under the terms of the
// GNU General Public License, version 3, as published by the Free Software Foundation.
// It is distributed WITHOUT ANY WARRANTY, without even the implied warranty of MERCHANTABILITY or
// FITNESS FOR A PARTICULAR PURPOSE. See the LICENSE file or <https://www.gnu.org/licenses/>.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;

// ===== EDIT THIS LINE ONCE: your GitHub user name and repository name =====
static class Config { public static readonly string Repo = "YOUR-GITHUB-NAME/TrackZones"; }

static class Native {
  public delegate IntPtr Hook(int code, IntPtr w, IntPtr l);
  [StructLayout(LayoutKind.Sequential)] public struct RawDevice { public ushort Page, Usage; public uint Flags; public IntPtr Target; }
  [StructLayout(LayoutKind.Explicit, Size=72)] public struct ValueCaps {
    [FieldOffset(0)] public ushort Page;
    [FieldOffset(6)] public ushort Link;
    [FieldOffset(40)] public int Min;
    [FieldOffset(44)] public int Max;
    [FieldOffset(56)] public ushort Usage;
  }
  [DllImport("user32.dll")] public static extern bool RegisterRawInputDevices(RawDevice[] d, uint n, uint size);
  [DllImport("user32.dll")] public static extern uint GetRawInputData(IntPtr h, uint cmd, IntPtr data, ref uint size, uint header);
  [DllImport("user32.dll")] public static extern uint GetRawInputDeviceInfo(IntPtr dev, uint cmd, IntPtr data, ref uint size);
  [DllImport("hid.dll")] public static extern int HidP_GetCaps(IntPtr pre, [Out] ushort[] caps);
  [DllImport("hid.dll")] public static extern int HidP_GetValueCaps(int type, [Out] ValueCaps[] c, ref ushort n, IntPtr pre);
  [DllImport("hid.dll")] public static extern int HidP_GetUsageValue(int type, ushort page, ushort link, ushort usage, out uint value, IntPtr pre, IntPtr report, uint len);
  [DllImport("hid.dll")] public static extern int HidP_GetUsages(int type, ushort page, ushort link, [Out] ushort[] usages, ref uint n, IntPtr pre, IntPtr report, uint len);
  [DllImport("user32.dll")] public static extern IntPtr SetWindowsHookEx(int id, Hook fn, IntPtr mod, uint thread);
  [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int code, IntPtr w, IntPtr l);
  [DllImport("kernel32.dll")] public static extern IntPtr GetModuleHandle(string name);
  [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, IntPtr extra);
  [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
  [DllImport("user32.dll")] public static extern bool LockWorkStation();
  [DllImport("winmm.dll")] public static extern uint timeBeginPeriod(uint ms);
  [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int value, int size);
}

static class Ui {
  public static float K = 1;
  public static int Pick = 1;   // overlay size: small, medium, large   // grows with Windows scaling and screen height

  public static void Measure() {
    float dpi; using (var g = Graphics.FromHwnd(IntPtr.Zero)) dpi = g.DpiX / 96f;
    var a = Screen.PrimaryScreen.WorkingArea;
    float want = Math.Max(dpi, a.Height / 960f);
    K = Math.Max(1, Math.Min(want, Math.Min((a.Width - 40) / 860f, (a.Height - 60) / 660f)));
  }
  public static Color Back, Panel, Card, Raised, Blue;   // "Blue" is the accent colour
  public static readonly Color Text = Color.FromArgb(232, 232, 228), Dim = Color.FromArgb(138, 142, 148);
  public static readonly string[] Themes = { "Gunmetal", "Black", "Steel" };
  public static readonly Color[] Accents = { Color.FromArgb(214, 106, 31), Color.FromArgb(184, 44, 52), Color.FromArgb(212, 160, 23),
    Color.FromArgb(122, 140, 58), Color.FromArgb(62, 122, 178), Color.FromArgb(32, 140, 130), Color.FromArgb(112, 122, 138) };
  public static int Theme, Corners = 1, Solid = 2;
  static Ui() { Blue = Accents[0]; Apply(); }
  public static void Apply() {
    var t = new[] {
      new[] { 17, 18, 20, 11, 12, 13, 29, 31, 34, 52, 55, 61 },
      new[] { 0, 0, 0, 8, 8, 9, 18, 18, 20, 40, 41, 44 },
      new[] { 32, 36, 42, 24, 27, 32, 44, 49, 57, 67, 74, 85 } }[Theme];
    Back = Color.FromArgb(t[0], t[1], t[2]); Panel = Color.FromArgb(t[3], t[4], t[5]);
    Card = Color.FromArgb(t[6], t[7], t[8]); Raised = Color.FromArgb(t[9], t[10], t[11]);
  }
  // Text placed on the accent colour: dark on light accents, light on dark ones.
  public static Color OnAccent { get { return Blue.R * 0.299 + Blue.G * 0.587 + Blue.B * 0.114 > 150 ? Color.FromArgb(17, 18, 20) : Text; } }
  public static readonly string Family = Pick_();
  static string Pick_() {
    using (var f = new Font("Bahnschrift", 10)) return f.Name == "Bahnschrift" ? f.Name : "Segoe UI";
  }
  public static GraphicsPath Round(RectangleF r, float rad) {
    var p = new GraphicsPath(); float d = Math.Max(1, rad * new[] { 0.02f, 0.25f, 0.5f }[Corners]) * 2;
    d = Math.Max(1, Math.Min(d, Math.Min(r.Width, r.Height)));
    p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
    p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
    p.CloseFigure(); return p;
  }
  public static void Fill(Graphics g, RectangleF r, float rad, Color c) {
    using (var p = Round(r, rad)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
  }
  public static Color Mix(Color a, Color b, float t) {
    return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
  }
  public static void Label(Graphics g, string s, float px, Color c, RectangleF r) {
    using (var f = new Font(Ui.Family, px, GraphicsUnit.Pixel)) using (var b = new SolidBrush(c))
      g.DrawString(s, f, b, r, new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
  }
}

static class Acts {
  public static readonly string[] Name = { "Notes", "Screenshot", "Desktop", "Play/Pause", "Mute", "Calculator", "Files", "Task view", "Lock", "Next track", "Browser", "Snip area" };
  static readonly string[] Icon = { "\uE70B", "\uE722", "\uE7F4", "\uE768", "\uE74F", "\uE8EF", "\uE8B7", "\uE7C4", "\uE72E", "\uE893", "\uE774", "\uE8C6" };
  static readonly string[] Kind = { "Tools", "Tools", "System", "System", "System", "Tools", "System", "System", "System", "System", "Apps", "Tools" };
  public static string[] Slot = { "0", "1", "2", "3", "4" };
  static readonly Dictionary<string, Bitmap> cache = new Dictionary<string, Bitmap>();
  static int Built(string key) { int i; return int.TryParse(key, out i) && i >= 0 && i < Name.Length ? i : -1; }
  public static string Title(string key) { int i = Built(key); return i >= 0 ? Name[i] : Path.GetFileNameWithoutExtension(key); }
  public static string Category(string key) {
    int i = Built(key); if (i >= 0) return Kind[i];
    if (key.Contains("Administrative Tools") || key.Contains("System Tools") || key.Contains("Windows System")) return "System";
    return key.Contains("Accessories") || key.Contains("Tools") ? "Tools" : "Apps";
  }
  public static List<string> All() {
    var list = new List<string>();
    for (int i = 0; i < Name.Length; i++) list.Add(i.ToString());
    foreach (var folder in new[] { Environment.SpecialFolder.CommonPrograms, Environment.SpecialFolder.Programs })
      try {
        foreach (var f in Directory.GetFiles(Environment.GetFolderPath(folder), "*.lnk", SearchOption.AllDirectories))
          if (!Title(f).ToLower().Contains("uninstall")) list.Add(f);
      } catch (Exception) { }
    list.Sort((a, b) => string.Compare(Title(a), Title(b), StringComparison.CurrentCultureIgnoreCase));
    return list;
  }
  public static void Draw(Graphics g, string key, float px, float alpha, RectangleF r, Color ink = default(Color)) {
    int i = Built(key);
    if (i >= 0) {
      using (var f = new Font("Segoe MDL2 Assets", px, GraphicsUnit.Pixel)) using (var b = new SolidBrush(Color.FromArgb((int)(255 * Math.Max(0, Math.Min(1, alpha))), ink.IsEmpty ? Ui.Text : ink)))
        g.DrawString(Icon[i], f, b, r, new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
      return;
    }
    if (alpha < 0.5f) return;
    Bitmap img;
    if (!cache.TryGetValue(key, out img)) {
      try { img = System.Drawing.Icon.ExtractAssociatedIcon(key).ToBitmap(); } catch (Exception) { img = null; }
      cache[key] = img;
    }
    if (img != null) g.DrawImage(img, r.X + (r.Width - px) / 2, r.Y + (r.Height - px) / 2, px, px);
  }
}

// A control that redraws itself until its motion has settled.
class Anim : Control {
  readonly System.Windows.Forms.Timer t = new System.Windows.Forms.Timer { Interval = 15 };
  public Anim() {
    DoubleBuffered = true; Cursor = Cursors.Hand;
    t.Tick += (s, e) => { if (!Move()) t.Stop(); Invalidate(); };
  }
  public void Go() { t.Start(); }
  protected new virtual bool Move() { return false; }
  protected static bool Glide(ref float v, float to) {
    v += (to - v) * 0.2f; if (Math.Abs(to - v) < 0.005f) { v = to; return false; } return true;
  }
  protected override void Dispose(bool disposing) { if (disposing) t.Dispose(); base.Dispose(disposing); }
  protected Graphics Smooth(PaintEventArgs e) {
    var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    g.Clear(Parent.BackColor); return g;
  }
}

class Soft : Anim {
  public Color Tint = Ui.Raised; float hover, press; bool over, down;
  protected override bool Move() { bool a = Glide(ref hover, over ? 1 : 0), b = Glide(ref press, down ? 1 : 0); return a || b; }
  protected override void OnMouseEnter(EventArgs e) { over = true; Go(); }
  protected override void OnMouseLeave(EventArgs e) { over = down = false; Go(); }
  protected override void OnMouseDown(MouseEventArgs e) { down = true; Go(); }
  protected override void OnMouseUp(MouseEventArgs e) { down = false; Go(); base.OnMouseUp(e); }
  protected override void OnPaint(PaintEventArgs e) {
    var g = Smooth(e); float s = press * 3 * Ui.K;
    var r = new RectangleF(s, s, Width - 1 - 2 * s, Height - 1 - 2 * s);
    Ui.Fill(g, r, r.Height / 2, Ui.Mix(Tint, Color.White, hover * 0.14f));
    Ui.Label(g, Text, 14 * Ui.K, Tint == Ui.Blue ? Ui.OnAccent : Ui.Text, r);
  }
}

class Toggle : Anim {
  public bool On; public Action<bool> Changed; float at = -1;
  protected override bool Move() { return Glide(ref at, On ? 1 : 0); }
  protected override void OnClick(EventArgs e) { if (at < 0) at = On ? 1 : 0; On = !On; Go(); Changed(On); }
  protected override void OnPaint(PaintEventArgs e) {
    var g = Smooth(e); float v = at < 0 ? (On ? 1 : 0) : at, h = Height - 1;
    Ui.Fill(g, new RectangleF(0, 0, Width - 1, h), h / 2, Ui.Mix(Ui.Raised, Ui.Blue, v));
    g.FillRectangle(Brushes.White, 4 + v * (Width - 1 - h), 4, h - 8, h - 8);
  }
}

class Segment : Anim {
  public string[] Items; public int Index; public Action<int> Changed; float at = -1;
  protected override bool Move() { return Glide(ref at, Index); }
  protected override void OnMouseClick(MouseEventArgs e) {
    if (at < 0) at = Index; Index = Math.Min(Items.Length - 1, e.X * Items.Length / Width); Go(); Changed(Index);
  }
  protected override void OnPaint(PaintEventArgs e) {
    var g = Smooth(e); float w = (Width - 1f) / Items.Length, h = Height - 1, p = at < 0 ? Index : at;
    Ui.Fill(g, new RectangleF(0, 0, Width - 1, h), h / 2, Ui.Back);
    Ui.Fill(g, new RectangleF(p * w + 3, 3, w - 6, h - 6), (h - 6) / 2, Ui.Blue);
    for (int i = 0; i < Items.Length; i++) Ui.Label(g, Items[i], 13 * Ui.K, i == Index ? Ui.OnAccent : Ui.Text, new RectangleF(i * w, 0, w, h));
  }
}

class Side : Anim {
  public string[] Items; public int Index; public Action<int> Changed; float at, glow; int over = -1;
  public Bitmap Logo;
  public void Start(int i) { Index = i; at = i; }
  int Hit(int y) { int i = (int)Math.Floor((y / Ui.K - 84) / 50); return i >= 0 && i < Items.Length ? i : -1; }
  protected override bool Move() { bool a = Glide(ref at, Index), b = Glide(ref glow, over >= 0 ? 1 : 0); return a || b; }
  protected override void OnMouseMove(MouseEventArgs e) { int h = Hit(e.Y); if (h != over) { over = h; glow = 0; Go(); } }
  protected override void OnMouseLeave(EventArgs e) { over = -1; Go(); }
  protected override void OnMouseClick(MouseEventArgs e) { int h = Hit(e.Y); if (h >= 0 && h != Index) { Index = h; Go(); Changed(h); } }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    g.Clear(BackColor); g.ScaleTransform(Ui.K, Ui.K);
    if (Logo != null) g.DrawImage(Logo, 20, 24, 32, 32);
    Ui.Label(g, "TrackZones", 22, Ui.Text, new RectangleF(52, 20, 146, 40));
    if (over >= 0 && over != Index) Ui.Fill(g, new RectangleF(14, 84 + over * 50, 172, 42), 21, Color.FromArgb((int)(150 * glow), Ui.Raised));
    Ui.Fill(g, new RectangleF(14, 84 + at * 50, 172, 42), 21, Ui.Blue);
    for (int i = 0; i < Items.Length; i++) Ui.Label(g, Items[i], 15, i == Index ? Ui.OnAccent : Ui.Text, new RectangleF(14, 84 + i * 50, 172, 42));
    Ui.Label(g, "by Zarf", 12, Ui.Dim, new RectangleF(0, 480, 200, 24));
  }
}

class Card : Panel {
  public Card() { DoubleBuffered = true; BackColor = Ui.Card; }
  protected override void OnPaintBackground(PaintEventArgs e) {
    e.Graphics.Clear(Ui.Back); e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
    Ui.Fill(e.Graphics, new RectangleF(0, 0, Width - 1, Height - 1), 18 * Ui.K, Ui.Card);
  }
}

static class Make {
  public static int P(float v) { return (int)(v * Ui.K); }
  public static Font Font(float px) { return new Font(Ui.Family, px * Ui.K, GraphicsUnit.Pixel); }
  public static T Put<T>(Control parent, T c, float x, float y, float w, float h) where T : Control {
    c.SetBounds(P(x), P(y), P(w), P(h)); parent.Controls.Add(c); return c;
  }
  public static Label Text(Control parent, string s, float px, Color color, float x, float y, float w, float h) {
    return Put(parent, new Label { Text = s, Font = Font(px), ForeColor = color }, x, y, w, h);
  }
  public static Soft Button(Control parent, string s, float x, float y, float w, float h, Action click) {
    var b = Put(parent, new Soft { Text = s }, x, y, w, h); b.Click += (o, e) => click(); return b;
  }
}

class Picker : Form {
  public string Chosen;
  public Picker() {
    Text = "Choose an app or action"; ClientSize = new Size(Make.P(560), Make.P(480)); BackColor = Ui.Back;
    FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; StartPosition = FormStartPosition.CenterParent;
    var all = Acts.All(); var shown = new List<string>(); string category = "All";
    var search = Make.Put(this, new TextBox { Font = Make.Font(16), BackColor = Ui.Card, ForeColor = Ui.Text, BorderStyle = BorderStyle.FixedSingle }, 150, 12, 396, 30);
    var list = Make.Put(this, new ListBox { DrawMode = DrawMode.OwnerDrawFixed, BackColor = Ui.Back, ForeColor = Ui.Text, BorderStyle = BorderStyle.None, IntegralHeight = false }, 150, 52, 396, 414);
    list.ItemHeight = Math.Min(255, Make.P(38));
    Action fill = () => {
      shown = all.FindAll(k => (category == "All" || Acts.Category(k) == category) && Acts.Title(k).ToLower().Contains(search.Text.ToLower()));
      list.BeginUpdate(); list.Items.Clear(); foreach (var k in shown) list.Items.Add(Acts.Title(k)); list.EndUpdate();
    };
    list.DrawItem += (s, e) => {
      if (e.Index < 0 || e.Index >= shown.Count) return;
      bool on = (e.State & DrawItemState.Selected) != 0;
      using (var b = new SolidBrush(on ? Ui.Blue : Ui.Back)) e.Graphics.FillRectangle(b, e.Bounds);
      Acts.Draw(e.Graphics, shown[e.Index], Make.P(22), 1, new RectangleF(e.Bounds.X, e.Bounds.Y, Make.P(44), e.Bounds.Height));
      using (var f = Make.Font(15)) using (var b = new SolidBrush(on ? Ui.OnAccent : Ui.Text)) e.Graphics.DrawString(Acts.Title(shown[e.Index]), f, b, Make.P(48), e.Bounds.Y + Make.P(8));
    };
    Action take = () => { if (list.SelectedIndex >= 0) { Chosen = shown[list.SelectedIndex]; DialogResult = DialogResult.OK; } };
    list.DoubleClick += (s, e) => take();
    search.TextChanged += (s, e) => fill();
    var names = new[] { "All", "Tools", "System", "Apps" };
    for (int i = 0; i < names.Length; i++) { var n = names[i]; Make.Button(this, n, 12, 12 + i * 46, 126, 38, () => { category = n; fill(); }); }
    Make.Button(this, "Select", 12, 428, 126, 38, take).Tint = Ui.Blue;
    fill();
  }
}

[ComImport, Guid("BCDE0395-E52F-467C-8E3D-C4579291692E")] class DeviceEnumerator { }
[Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDeviceEnumerator { void Skip1(); void GetDefault(int flow, int role, out IDevice d); }
[Guid("D666063F-1587-4E43-81F1-B948E807363F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IDevice { void Activate(ref Guid iid, int ctx, IntPtr p, [MarshalAs(UnmanagedType.IUnknown)] out object o); }
[Guid("5CDF2C82-841E-4546-9722-0CF74078229A"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface IVolume { void Skip1(); void Skip2(); void Skip3(); void Skip4(); void Set(float level, ref Guid ctx); void Skip5(); void Get(out float level); }

// Animated map of the trackpad. Click-through and never takes focus.
class Overlay : Form {
  public bool Calibrating; public PointF? Finger; public int Zone, Button = -1; public string Message = "";
  public float Level = -1;   // 0..1 for the slider in use, -1 while unknown
  float S { get { return Math.Min(1.3f * Ui.K, (Screen.PrimaryScreen.WorkingArea.Height - 50) / 520f) * new[] { 0.5f, 0.7f, 1f }[Ui.Pick]; } }
  readonly Stopwatch watch = Stopwatch.StartNew(); float frames = 1;
  static readonly Size Base = new Size(480, 310);
  static readonly Size[] Big = { Base, new Size(208, 520), new Size(208, 520), new Size(920, 210), new Size(920, 210) };
  readonly System.Windows.Forms.Timer clock = new System.Windows.Forms.Timer { Interval = 15 };
  readonly float[] glow = new float[5], zoom = new float[5];
  float shown, pill, pillAlpha, dotAlpha, fill, ink; bool wanted; PointF dot;
  public List<PointF> Trail; public bool Inking;

  public Overlay() {
    FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; TopMost = true;
    DoubleBuffered = true; BackColor = Ui.Back; Opacity = 0; StartPosition = FormStartPosition.Manual;
    Arrange(new Size((int)(Base.Width * S), (int)(Base.Height * S)), 0);
    clock.Tick += (s, e) => Step();
  }
  protected override bool ShowWithoutActivation { get { return true; } }
  protected override CreateParams CreateParams {
    get { var p = base.CreateParams; p.ExStyle |= 0x08000000 | 0x80 | 0x20 | 0x80000; return p; }
  }
  public void Reveal() { Array.Clear(zoom, 0, 5); ink = 0; Inking = false; wanted = true; Show(); clock.Start(); }
  public void Restyle() { BackColor = Ui.Back; var old = Region; Region = null; if (old != null) old.Dispose(); }
  public void Dismiss() { wanted = false; clock.Start(); }

  float Ease(float v, float to, float k) { return v + (to - v) * (1 - (float)Math.Pow(1 - k, frames)); }
  static Color A(Color c, float a) { return Color.FromArgb((int)(c.A * Math.Max(0, Math.Min(1, a))), c); }
  static RectangleF Lerp(RectangleF a, RectangleF b, float t) {
    return new RectangleF(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t, a.Width + (b.Width - a.Width) * t, a.Height + (b.Height - a.Height) * t);
  }
  int Active() { int best = 1; for (int i = 2; i < 5; i++) if (zoom[i] > zoom[best]) best = i; return best; }

  // Keeps the panel centred near the bottom while it changes size.
  void Arrange(Size s, int slide) {
    var a = Screen.PrimaryScreen.WorkingArea;
    var next = new Rectangle(a.Left + (a.Width - s.Width) / 2, Math.Max(a.Top, a.Bottom - s.Height - 30) + slide, s.Width, s.Height);
    if (s != Size || Region == null) {
      var old = Region;
      using (var p = Ui.Round(new RectangleF(0, 0, s.Width, s.Height), 28)) Region = new Region(p);
      if (old != null) old.Dispose();
    }
    Bounds = next;
  }

  void Step() {
    frames = Math.Min(4, (float)watch.Elapsed.TotalMilliseconds / 16f); watch.Restart();
    shown = Ease(shown, wanted ? 1 : 0, wanted ? 0.18f : 0.25f);
    Opacity = new[] { 0.7, 0.85, 0.96 }[Ui.Solid] * shown;
    for (int i = 1; i < 5; i++) {
      glow[i] = Ease(glow[i], Zone == i || Calibrating ? 1 : 0, 0.2f);
      zoom[i] = Ease(zoom[i], Zone == i && !Calibrating ? 1 : 0, 0.16f);
    }
    int k = Active(); float z = zoom[k] < 0.005f ? 0 : zoom[k];
    Arrange(new Size((int)((Base.Width + (Big[k].Width - Base.Width) * z) * S), (int)((Base.Height + (Big[k].Height - Base.Height) * z) * S)), (int)((1 - shown) * 24));
    if (Button >= 0) pill = pillAlpha < 0.05f ? Button : Ease(pill, Button, 0.28f);
    pillAlpha = Ease(pillAlpha, Button >= 0 ? 1 : 0, 0.22f);
    if (Level >= 0) fill = Ease(fill, Level, 0.35f);
    if (Finger.HasValue) {
      var f = Finger.Value;
      dot = dotAlpha < 0.05f ? f : new PointF(Ease(dot.X, f.X, 0.45f), Ease(dot.Y, f.Y, 0.45f));
    }
    dotAlpha = Ease(dotAlpha, Finger.HasValue ? 1 : 0, 0.22f);
    ink = Inking ? 1 : Ease(ink, 0, 0.035f);   // the drawn line lingers, then fades
    Invalidate();
    if (!wanted && shown < 0.02f) { clock.Stop(); Hide(); }
  }

  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
    g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
    int k = Active(); float z = zoom[k], rest = 1 - z;
    g.ScaleTransform(S, S);
    float W = Width / S, H = Height / S, ox = (W - Base.Width) / 2f, oy = H - Base.Height;
    var pad = new RectangleF(ox + 20, oy + 20, 440, 230);
    var small = new[] { pad,
      new RectangleF(pad.X + 6, pad.Y + 52, 52, 128), new RectangleF(pad.Right - 58, pad.Y + 52, 52, 128),
      new RectangleF(pad.X + 3, pad.Y + 4, pad.Width - 6, 40), new RectangleF(pad.X + 6, pad.Bottom - 42, pad.Width - 12, 36) };
    if (rest > 0.02f) {
      Ui.Fill(g, pad, 16, A(Ui.Card, rest));
      for (int i = 1; i < 5; i++) if (i != k || z < 0.01f) Row(g, i, small[i], 0, rest);
    }
    if (z >= 0.01f) Row(g, k, Lerp(small[k], new RectangleF(14, 14, W - 28, H - 28), z), z, 1);
    if (Trail != null && Trail.Count > 1 && ink * rest > 0.02f) {
      var line = Trail.ConvertAll(q => new PointF(pad.X + q.X * pad.Width, pad.Y + q.Y * pad.Height)).ToArray();
      for (int pass = 0; pass < 3; pass++)   // wide faint glow first, bright core last
        using (var pen = new Pen(A(pass == 2 ? Ui.Mix(Ui.Blue, Color.White, 0.6f) : Ui.Blue, ink * rest * new[] { 0.22f, 0.55f, 1f }[pass]), new[] { 18f, 10f, 4f }[pass]) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
          g.DrawLines(pen, line);
    }
    if (dotAlpha * rest > 0.02f) {
      float x = pad.X + dot.X * pad.Width, y = pad.Y + dot.Y * pad.Height, a = dotAlpha * rest;
      using (var halo = new SolidBrush(Color.FromArgb((int)(50 * a), 255, 255, 255))) g.FillEllipse(halo, x - 17, y - 17, 34, 34);
      using (var core = new SolidBrush(Color.FromArgb((int)(230 * a), 255, 255, 255))) g.FillEllipse(core, x - 7, y - 7, 14, 14);
    }
    if (rest > 0.5f) Ui.Label(g, Message, 13, A(Ui.Dim, rest), new RectangleF(ox + 10, oy + 256, Base.Width - 20, 48));
  }

  static void Glyph(Graphics g, string s, float px, Color c, RectangleF r) {
    using (var f = new Font("Segoe MDL2 Assets", px, GraphicsUnit.Pixel)) using (var b = new SolidBrush(c))
      g.DrawString(s, f, b, r, new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center });
  }

  void Row(Graphics g, int i, RectangleF r, float z, float alpha) {
    if (i == 3) {
      float cw = r.Width / 5;
      for (int b = 0; b < 5; b++) Ui.Fill(g, new RectangleF(r.X + b * cw + 3, r.Y, cw - 6, r.Height), 9 + 13 * z, A(Ui.Raised, alpha));
      if (pillAlpha > 0.02f) Ui.Fill(g, new RectangleF(r.X + pill * cw + 3, r.Y, cw - 6, r.Height), 9 + 13 * z, A(Ui.Blue, pillAlpha * alpha));
      for (int b = 0; b < 5; b++)
        {
        string act = Acts.Slot[b]; float x = r.X + b * cw;
        Color on = b == Button && pillAlpha > 0.5f ? Ui.OnAccent : Ui.Text;
        Acts.Draw(g, act, 15 + 25 * z, alpha, new RectangleF(x, r.Y + 2, cw, r.Height * 0.6f), on);
        Ui.Label(g, Acts.Title(act), 10 + 8 * z, A(on, alpha), new RectangleF(x, r.Y + r.Height * 0.6f, cw, r.Height * 0.38f));
      }
      return;
    }
    float rad = 11 + (i < 3 ? 45 : 25) * z;
    Ui.Fill(g, r, rad, A(Ui.Mix(Ui.Card, Ui.Blue, i < 3 ? glow[i] * 0.85f * (1 - z) : glow[i] * 0.85f), alpha));
    if (i == 4) { Ui.Label(g, "‹‹  Back          Forward  ››", 11 + 17 * z, A(Ui.Text, alpha), r); return; }
    string name = i == 1 ? "Brightness" : "Volume";
    if (z > 0.05f && Level >= 0) {
      var state = g.Save();
      using (var p = Ui.Round(r, rad)) g.SetClip(p);
      using (var b = new SolidBrush(A(Ui.Blue, z))) g.FillRectangle(b, r.X, r.Bottom - r.Height * fill, r.Width, r.Height * fill);
      g.Restore(state);
    }
    if (z < 0.5f) { Glyph(g, i == 1 ? "\uE706" : "\uE767", 24, A(Ui.Text, alpha), r); return; }
    Glyph(g, i == 1 ? "\uE706" : "\uE767", 40, A(Ui.Text, z), new RectangleF(r.X, r.Bottom - 108, r.Width, 48));
    Ui.Label(g, Level < 0 ? "…" : (int)Math.Round(Level * 100) + "%", 34, A(Ui.Text, z), new RectangleF(r.X, r.Y + 20, r.Width, 50));
    Ui.Label(g, name, 17, A(Ui.Text, z), new RectangleF(r.X, r.Bottom - 56, r.Width, 36));
  }
}

class Gesture {
  public string Name, Act; public bool On = true;
  public List<PointF[]> Examples = new List<PointF[]>();
}

// One-finger shape matching. Position and size are ignored; direction and which way up are not.
static class Shapes {
  const int N = 48;
  const float Aspect = 1.6f;      // trackpads are wider than tall
  const float Limit = 0.12f;      // largest average error that still counts as a match
  static readonly string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrackZones.gestures");

  static float Dist(PointF a, PointF b) { float x = a.X - b.X, y = a.Y - b.Y; return (float)Math.Sqrt(x * x + y * y); }

  // Evenly spaced points, centred on zero, longest side = 1. Null if the stroke is too small to be a shape.
  public static PointF[] Prepare(List<PointF> raw) {
    if (raw.Count < 5) return null;
    var p = raw.ConvertAll(q => new PointF(q.X * Aspect, q.Y));
    float length = 0; for (int i = 1; i < p.Count; i++) length += Dist(p[i - 1], p[i]);
    float x0 = p[0].X, x1 = x0, y0 = p[0].Y, y1 = y0;
    foreach (var q in p) { x0 = Math.Min(x0, q.X); x1 = Math.Max(x1, q.X); y0 = Math.Min(y0, q.Y); y1 = Math.Max(y1, q.Y); }
    float size = Math.Max(x1 - x0, y1 - y0);
    if (size < 0.18f) return null;
    var o = new PointF[N]; o[0] = p[0];
    float step = length / (N - 1), gone = 0; int n = 1; PointF prev = p[0];
    for (int i = 1; i < p.Count && n < N; i++) {
      float d = Dist(prev, p[i]);
      while (d > 0 && gone + d >= step && n < N) {
        float t = (step - gone) / d;
        prev = new PointF(prev.X + (p[i].X - prev.X) * t, prev.Y + (p[i].Y - prev.Y) * t);
        o[n++] = prev; d = Dist(prev, p[i]); gone = 0;
      }
      gone += d; prev = p[i];
    }
    while (n < N) o[n++] = p[p.Count - 1];
    float cx = 0, cy = 0; foreach (var q in o) { cx += q.X / N; cy += q.Y / N; }
    for (int i = 0; i < N; i++) o[i] = new PointF((o[i].X - cx) / size, (o[i].Y - cy) / size);
    return o;
  }

  // 1 for a straight line, near 0 for a closed loop.
  static float Straight(PointF[] p) {
    float length = 0; for (int i = 1; i < p.Length; i++) length += Dist(p[i - 1], p[i]);
    return Dist(p[0], p[p.Length - 1]) / Math.Max(0.001f, length);
  }

  // Average distance between two shapes, allowing a small tilt. Closed loops may start anywhere.
  public static float Score(PointF[] a, PointF[] b) {
    if ((Straight(a) > 0.92f) != (Straight(b) > 0.92f)) return float.MaxValue;   // stops a plain swipe passing as a tick
    bool loop = Dist(a[0], a[N - 1]) < 0.4f && Dist(b[0], b[N - 1]) < 0.4f;
    float best = float.MaxValue;
    for (int deg = -15; deg <= 15; deg += 5) {
      float c = (float)Math.Cos(deg * Math.PI / 180), s = (float)Math.Sin(deg * Math.PI / 180);
      var turned = new PointF[N];
      for (int i = 0; i < N; i++) turned[i] = new PointF(a[i].X * c - a[i].Y * s, a[i].X * s + a[i].Y * c);
      for (int shift = 0; shift < (loop ? N : 1); shift++) {
        float sum = 0; for (int i = 0; i < N; i++) sum += Dist(turned[(i + shift) % N], b[i]);
        best = Math.Min(best, sum / N);
      }
    }
    return best;
  }

  public static Gesture Match(List<Gesture> list, PointF[] shape, Gesture skip) {
    Gesture found = null; float best = Limit;
    foreach (var g in list) {
      if (g == skip || !g.On) continue;
      foreach (var e in g.Examples) { float s = Score(shape, e); if (s < best) { best = s; found = g; } }
    }
    return found;
  }

  static PointF[] Path_(float wide, float tall, params float[] xy) {
    var p = new List<PointF>();
    for (int i = 0; i + 3 < xy.Length; i += 2)
      for (int j = 0; j < 20; j++)
        p.Add(new PointF((xy[i] + (xy[i + 2] - xy[i]) * j / 20f) * wide / Aspect, (xy[i + 1] + (xy[i + 3] - xy[i + 1]) * j / 20f) * tall));
    p.Add(new PointF(xy[xy.Length - 2] * wide / Aspect, xy[xy.Length - 1] * tall));
    return Prepare(p);
  }

  static List<Gesture> Defaults() {
    var circle = new Gesture { Name = "Circle", Act = "7" };    // clockwise, Task view
    var tick = new Gesture { Name = "Tick", Act = "11" };       // Snip area
    var zed = new Gesture { Name = "Z", Act = "0" };            // Notes
    foreach (float w in new[] { 0.4f, 0.5f, 0.62f }) {
      var xy = new List<float>();
      for (int i = 0; i <= 32; i++) {
        double t = -Math.PI / 2 + i * Math.PI / 16;
        xy.Add((float)(Math.Cos(t) + 1) / 2); xy.Add((float)(Math.Sin(t) + 1) / 2);
      }
      circle.Examples.Add(Path_(w, 0.5f, xy.ToArray()));
      tick.Examples.Add(Path_(w + 0.1f, 0.45f, 0, 0.6f, 0.32f, 1, 1, 0));
      zed.Examples.Add(Path_(w, 0.5f, 0, 0, 1, 0, 0, 1, 1, 1));
    }
    return new List<Gesture> { circle, tick, zed };
  }

  // One gesture per line: name | action | on | x,y x,y ... ; next example
  public static List<Gesture> Load() {
    if (!File.Exists(file)) return Defaults();
    var list = new List<Gesture>();
    var c = System.Globalization.CultureInfo.InvariantCulture;
    try {
      foreach (var line in File.ReadAllLines(file)) {
        var part = line.Split('|');
        if (part.Length != 4) continue;
        var g = new Gesture { Name = part[0], Act = part[1], On = part[2] == "1" };
        foreach (var ex in part[3].Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)) {
          var pts = Array.ConvertAll(ex.Split(' '), s => { var v = s.Split(','); return new PointF(float.Parse(v[0], c), float.Parse(v[1], c)); });
          if (pts.Length == N) g.Examples.Add(pts);
        }
        if (g.Examples.Count > 0) list.Add(g);
      }
    } catch (Exception) { return Defaults(); }
    return list;
  }

  public static void Save(List<Gesture> list) {
    var c = System.Globalization.CultureInfo.InvariantCulture;
    var lines = list.ConvertAll(g => g.Name.Replace('|', ' ') + "|" + g.Act + "|" + (g.On ? "1" : "0") + "|" +
      string.Join(";", g.Examples.ConvertAll(e => string.Join(" ", Array.ConvertAll(e, p => p.X.ToString("0.####", c) + "," + p.Y.ToString("0.####", c)))).ToArray()));
    try { File.WriteAllLines(file, lines.ToArray()); } catch (Exception) { }
  }

  // Draws a stored shape inside a box, with a dot where it starts.
  public static void Draw(Graphics g, PointF[] shape, RectangleF r, float width) {
    float x0 = 9, x1 = -9, y0 = 9, y1 = -9;
    foreach (var q in shape) { x0 = Math.Min(x0, q.X); x1 = Math.Max(x1, q.X); y0 = Math.Min(y0, q.Y); y1 = Math.Max(y1, q.Y); }
    float k = 0.68f * Math.Min(r.Width, r.Height) / Math.Max(x1 - x0, y1 - y0);
    var p = Array.ConvertAll(shape, q => new PointF(r.X + r.Width / 2 + (q.X - (x0 + x1) / 2) * k, r.Y + r.Height / 2 + (q.Y - (y0 + y1) / 2) * k));
    using (var pen = new Pen(Ui.Blue, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawLines(pen, p);
    g.FillEllipse(Brushes.White, p[0].X - width, p[0].Y - width, width * 2, width * 2);
  }
}

class ShapeView : Control {
  public PointF[] Shape;
  public ShapeView() { DoubleBuffered = true; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
    g.Clear(Parent.BackColor);
    Ui.Fill(g, new RectangleF(0, 0, Width - 1, Height - 1), 16 * Ui.K, Ui.Back);
    if (Shape != null) Shapes.Draw(g, Shape, new RectangleF(0, 0, Width, Height), Math.Max(2, Width / 45f));
  }
}

// Records examples of a gesture, or (with no target) lets you try them without running anything.
class GestureDialog : Form {
  readonly Gesture target; readonly List<Gesture> all;
  readonly List<PointF[]> examples = new List<PointF[]>();
  readonly ShapeView view; readonly Label note; readonly TextBox name;
  const int Needed = 3;

  public GestureDialog(Gesture gesture, List<Gesture> gestures, string title) {
    target = gesture; all = gestures;
    Text = title; ClientSize = new Size(Make.P(420), Make.P(430)); BackColor = Ui.Back;
    FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; AutoScaleMode = AutoScaleMode.None;
    StartPosition = FormStartPosition.Manual;
    var a = Screen.PrimaryScreen.WorkingArea;   // near the top, clear of the trackpad overlay
    Location = new Point(a.Left + (a.Width - Width) / 2, a.Top + 20);
    if (target != null) {
      examples.AddRange(target.Examples);
      name = Make.Put(this, new TextBox { Text = target.Name, MaxLength = 16, Font = Make.Font(16), BackColor = Ui.Card, ForeColor = Ui.Text, BorderStyle = BorderStyle.FixedSingle }, 20, 16, 380, 30);
    }
    view = Make.Put(this, new ShapeView(), 70, 60, 280, 230);
    if (examples.Count > 0) view.Shape = examples[examples.Count - 1];
    note = Make.Text(this, "", 14, Ui.Dim, 20, 302, 380, 60);
    note.TextAlign = ContentAlignment.MiddleCenter;
    if (target == null) {
      Make.Button(this, "Done", 140, 376, 140, 40, Close).Tint = Ui.Blue;
      note.Text = "Hold Right Ctrl and draw in the middle of the trackpad.\nNothing will run here.";
    } else {
      Make.Button(this, "Undo", 20, 376, 120, 40, () => {
        if (examples.Count > 0) examples.RemoveAt(examples.Count - 1);
        view.Shape = examples.Count > 0 ? examples[examples.Count - 1] : null; view.Invalidate(); Count("");
      });
      Make.Button(this, "Cancel", 150, 376, 120, 40, Close);
      Make.Button(this, "Save", 280, 376, 120, 40, () => {
        if (examples.Count < Needed) { Count(""); return; }
        var typed = name.Text.Replace('|', ' ').Trim();
        if (typed.Length > 0) target.Name = typed;
        target.Examples = new List<PointF[]>(examples);
        DialogResult = DialogResult.OK;
      }).Tint = Ui.Blue;
      Count("");
    }
  }

  void Count(string warning) {
    note.Text = "Hold Right Ctrl and draw in the middle, the same way each time.\n" +
      (examples.Count < Needed ? examples.Count + " of " + Needed + " examples" : examples.Count + " examples, ready to save") + warning;
  }

  public void Take(PointF[] shape) {
    view.Shape = shape; view.Invalidate();
    if (target == null) {
      var hit = Shapes.Match(all, shape, null);
      note.Text = hit == null ? "No match" : hit.Name + "  →  " + Acts.Title(hit.Act);
      return;
    }
    if (examples.Count >= 8) return;
    examples.Add(shape);
    var like = Shapes.Match(all, shape, target);
    Count(like == null ? "" : "\nThis looks like “" + like.Name + "”. Try a different shape.");
  }
}

class Asset { public string Name, Url, Digest; public long Size; }
class Release {
  public string Tag, Title, Notes, Page; public Version Number;
  public List<Asset> Files = new List<Asset>();
}

// Updates come from the newest GitHub Release. Every file attached to it is delivered.
static class Updater {
  public const string AppVersion = "1.0.0";
  static readonly string Data = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
  static readonly string versionFile = Path.Combine(Data, "TrackZones.version"), oldFile = Path.Combine(Data, "TrackZones.old");
  public static bool Ready { get { return !Config.Repo.StartsWith("YOUR-"); } }

  static Version Parse(string tag) {
    var s = (tag ?? "").Trim().TrimStart('v', 'V');
    if (s.IndexOf('.') < 0) s += ".0";
    Version v;
    if (!Version.TryParse(s, out v)) return null;
    return new Version(v.Major, v.Minor, Math.Max(0, v.Build), Math.Max(0, v.Revision));
  }

  // Remembered separately too, so a release without a new exe is not offered forever.
  public static Version Installed {
    get {
      var v = Parse(AppVersion);
      try { var saved = Parse(File.ReadAllText(versionFile)); if (saved != null && saved > v) v = saved; } catch (Exception) { }
      return v;
    }
  }

  static string Str(Dictionary<string, object> d, string key) { object o; return d.TryGetValue(key, out o) && o != null ? o.ToString() : ""; }

  // Null means the repository has no published release yet.
  public static Release Latest() {
    ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072;   // TLS 1.2
    string json;
    try {
      using (var web = new WebClient { Encoding = System.Text.Encoding.UTF8 }) {
        web.Headers.Add("User-Agent", "TrackZones");
        json = web.DownloadString("https://api.github.com/repos/" + Config.Repo + "/releases/latest");
      }
    } catch (WebException e) {
      var reply = e.Response as HttpWebResponse;
      if (reply != null && reply.StatusCode == HttpStatusCode.NotFound) return null;
      throw;
    }
    var d = (Dictionary<string, object>)new JavaScriptSerializer { MaxJsonLength = int.MaxValue }.DeserializeObject(json);
    var r = new Release { Tag = Str(d, "tag_name"), Title = Str(d, "name"), Notes = Str(d, "body"), Page = Str(d, "html_url") };
    r.Number = Parse(r.Tag);
    if (r.Number == null) throw new Exception("The release tag \"" + r.Tag + "\" is not a version number such as v1.3.0");
    object list;
    if (d.TryGetValue("assets", out list))
      foreach (Dictionary<string, object> a in (System.Collections.IEnumerable)list)
        r.Files.Add(new Asset { Name = Path.GetFileName(Str(a, "name")), Url = Str(a, "browser_download_url"), Digest = Str(a, "digest"), Size = Convert.ToInt64(a["size"]) });
    return r;
  }

  static void Download(Asset a, string to, Action<string> progress) {
    if (!a.Url.StartsWith("https://github.com/")) throw new Exception("Unexpected download address");
    var request = (HttpWebRequest)WebRequest.Create(a.Url);
    request.UserAgent = "TrackZones";
    long done = 0; int shown = -1;
    using (var reply = request.GetResponse()) using (var from = reply.GetResponseStream()) using (var file = File.Create(to)) {
      var buffer = new byte[65536]; int n;
      while ((n = from.Read(buffer, 0, buffer.Length)) > 0) {
        file.Write(buffer, 0, n); done += n;
        int percent = a.Size > 0 ? (int)(done * 100 / a.Size) : 0;
        if (percent != shown) { shown = percent; progress("Downloading " + a.Name + "  " + percent + "%"); }
      }
    }
    if (done != a.Size) throw new Exception("Download of " + a.Name + " was incomplete");
    if (a.Digest.StartsWith("sha256:"))
      using (var sha = System.Security.Cryptography.SHA256.Create()) using (var file = File.OpenRead(to))
        if (BitConverter.ToString(sha.ComputeHash(file)).Replace("-", "").ToLower() != a.Digest.Substring(7).ToLower())
          throw new Exception(a.Name + " is damaged (checksum mismatch)");
  }

  static void Unzip(string zip, string to) {
    string root = Path.GetFullPath(to) + Path.DirectorySeparatorChar;
    Directory.CreateDirectory(root);
    using (var z = ZipFile.OpenRead(zip))
      foreach (var entry in z.Entries) {
        var target = Path.GetFullPath(Path.Combine(root, entry.FullName));
        if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase)) throw new Exception("Unsafe path inside " + Path.GetFileName(zip));
        if (entry.Name == "") { Directory.CreateDirectory(target); continue; }
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        entry.ExtractToFile(target, true);
      }
  }

  static void Merge(string from, string to) {
    Directory.CreateDirectory(to);
    foreach (var f in Directory.GetFiles(from)) File.Copy(f, Path.Combine(to, Path.GetFileName(f)), true);
    foreach (var d in Directory.GetDirectories(from)) Merge(d, Path.Combine(to, Path.GetFileName(d)));
  }

  static bool Installer(string path) {
    var name = Path.GetFileName(path).ToLower();
    return name.EndsWith(".msi") || (name.EndsWith(".exe") && (name.Contains("setup") || name.Contains("install")));
  }

  // Downloads everything first, then swaps the files in. Any failure puts the old files back.
  public static void Install(Release release, Action<string> progress, out bool restart, out List<string> installers) {
    restart = false; installers = new List<string>();
    if (release.Files.Count == 0) throw new Exception("This release has no files attached yet");
    var work = Path.Combine(Path.GetTempPath(), "TrackZones-" + Guid.NewGuid().ToString("N"));
    var stage = Path.Combine(work, "stage") + Path.DirectorySeparatorChar;
    var backups = new List<string[]>(); var added = new List<string>();
    try {
      Directory.CreateDirectory(stage);
      int part = 0;
      foreach (var a in release.Files) {
        var got = Path.Combine(work, a.Name);
        Download(a, got, progress);
        if (a.Name.ToLower().EndsWith(".zip")) {
          var open = Path.Combine(work, "zip" + part++);
          Unzip(got, open);
          // A zip that wraps everything in one folder is unwrapped.
          if (Directory.GetFiles(open).Length == 0 && Directory.GetDirectories(open).Length == 1) open = Directory.GetDirectories(open)[0];
          Merge(open, stage);
        } else File.Copy(got, Path.Combine(stage, a.Name), true);
      }

      string mine = Application.ExecutablePath, folder = Path.GetDirectoryName(mine), main = null;
      foreach (var f in Directory.GetFiles(stage, "*.exe")) {
        if (Installer(f)) continue;
        var name = Path.GetFileName(f);
        if (string.Equals(name, Path.GetFileName(mine), StringComparison.OrdinalIgnoreCase)) { main = f; break; }
        if (main == null && name.StartsWith("TrackZones", StringComparison.OrdinalIgnoreCase)) main = f;
      }

      progress("Installing...");
      foreach (var f in Directory.GetFiles(stage, "*", SearchOption.AllDirectories)) {
        var target = f == main ? mine : Path.Combine(folder, f.Substring(stage.Length));
        if (main != null && f != main && string.Equals(target, mine, StringComparison.OrdinalIgnoreCase)) continue;
        Directory.CreateDirectory(Path.GetDirectoryName(target));
        if (File.Exists(target)) {
          var kept = target + "." + Guid.NewGuid().ToString("N").Substring(0, 6) + ".old";
          File.Move(target, kept);      // Windows allows renaming a running exe
          backups.Add(new[] { kept, target });
        }
        added.Add(target);
        File.Copy(f, target);
        if (Installer(target)) installers.Add(target);
      }
      restart = main != null;
      File.WriteAllText(versionFile, release.Tag);
      try { File.AppendAllLines(oldFile, backups.ConvertAll(b => b[0]).ToArray()); } catch (Exception) { }
    } catch (Exception) {
      foreach (var f in added) try { File.Delete(f); } catch (Exception) { }
      foreach (var b in backups) try { File.Move(b[0], b[1]); } catch (Exception) { }
      throw;
    } finally {
      try { Directory.Delete(work, true); } catch (Exception) { }
    }
  }

  // Removes the files replaced by the last update.
  public static void Clean() {
    try {
      if (!File.Exists(oldFile)) return;
      var left = new List<string>();
      foreach (var f in File.ReadAllLines(oldFile))
        if (f.EndsWith(".old")) try { File.Delete(f); } catch (Exception) { left.Add(f); }
      File.WriteAllLines(oldFile, left.ToArray());
    } catch (Exception) { }
  }

  public static string Plain(string notes) {
    return string.IsNullOrEmpty(notes) ? "No notes for this version."
      : notes.Replace("\r", "").Replace("**", "").Replace("### ", "").Replace("## ", "").Replace("# ", "").Replace("\n", "\r\n");
  }
}

class UpdateDialog : Form {
  public bool Skipped, Restart; public List<string> Installers;
  bool busy;

  public UpdateDialog(Release r) {
    Text = "TrackZones update"; ClientSize = new Size(Make.P(520), Make.P(450)); BackColor = Ui.Back;
    FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; AutoScaleMode = AutoScaleMode.None;
    StartPosition = FormStartPosition.CenterScreen; TopMost = true;
    Make.Text(this, "Update available: " + r.Tag, 22, Ui.Text, 20, 16, 480, 34);
    Make.Text(this, r.Title.Length > 0 ? r.Title : "What’s new", 14, Ui.Dim, 22, 54, 480, 24);
    var notes = Make.Put(this, new TextBox { Multiline = true, ReadOnly = true, TabStop = false, ScrollBars = ScrollBars.Vertical, Text = Updater.Plain(r.Notes),
      Font = Make.Font(14), BackColor = Ui.Card, ForeColor = Ui.Text, BorderStyle = BorderStyle.None }, 20, 84, 480, 230);
    notes.Select(0, 0);
    var names = r.Files.ConvertAll(a => a.Name + " (" + Math.Max(1, a.Size / 1024) + " KB)");
    var status = Make.Text(this, "Files: " + (names.Count == 0 ? "none" : string.Join(", ", names.ToArray())), 12, Ui.Dim, 20, 324, 480, 56);
    Soft now = null, later = null, skip = null;
    skip = Make.Button(this, "Skip this version", 20, 392, 156, 42, () => { Skipped = true; Close(); });
    later = Make.Button(this, "Later", 184, 392, 120, 42, Close);
    now = Make.Button(this, "Update now", 344, 392, 156, 42, () => {
      if (busy) return;
      busy = true; now.Enabled = later.Enabled = skip.Enabled = false;
      var worker = new Thread(() => {
        try {
          bool restart; List<string> installers;
          Updater.Install(r, s => BeginInvoke((Action)(() => status.Text = s)), out restart, out installers);
          BeginInvoke((Action)(() => { busy = false; Restart = restart; Installers = installers; DialogResult = DialogResult.OK; }));
        } catch (Exception e) {
          BeginInvoke((Action)(() => {
            busy = false; now.Enabled = later.Enabled = skip.Enabled = true;
            status.Text = "Update failed, nothing was changed: " + e.Message;
          }));
        }
      }) { IsBackground = true };
      worker.Start();
    });
    now.Tint = Ui.Blue;
  }

  protected override void OnFormClosing(FormClosingEventArgs e) {
    if (busy && e.CloseReason == CloseReason.UserClosing) e.Cancel = true;
    base.OnFormClosing(e);
  }
}

class Swatches : Control {
  public Action<Color> Changed;
  public Swatches() { DoubleBuffered = true; Cursor = Cursors.Hand; }
  protected override void OnPaint(PaintEventArgs e) {
    var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent.BackColor);
    float w = Width / 8f, side = Math.Min(w, Height) - 8 * Ui.K;
    bool custom = Array.FindIndex(Ui.Accents, c => c.ToArgb() == Ui.Blue.ToArgb()) < 0;
    for (int i = 0; i < 8; i++) {
      var r = new RectangleF(i * w + (w - side) / 2, (Height - side) / 2, side, side);
      bool chosen = i < 7 ? Ui.Accents[i].ToArgb() == Ui.Blue.ToArgb() : custom;
      Ui.Fill(g, r, 10 * Ui.K, i < 7 ? Ui.Accents[i] : custom ? Ui.Blue : Ui.Raised);
      if (i == 7) Ui.Label(g, "+", 20 * Ui.K, custom ? Ui.OnAccent : Ui.Text, r);
      if (chosen) using (var pen = new Pen(Ui.Text, 2 * Ui.K)) g.DrawRectangle(pen, r.X - 3 * Ui.K, r.Y - 3 * Ui.K, r.Width + 6 * Ui.K, r.Height + 6 * Ui.K);
    }
  }
  protected override void OnMouseClick(MouseEventArgs e) {
    int i = Math.Max(0, Math.Min(7, e.X * 8 / Width));
    if (i < 7) Changed(Ui.Accents[i]);
    else using (var d = new ColorDialog { Color = Ui.Blue, FullOpen = true }) if (d.ShowDialog() == DialogResult.OK) Changed(d.Color);
  }
}

class App : Form {
  readonly Overlay overlay = new Overlay();
  readonly NotifyIcon tray = new NotifyIcon();
  readonly string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "TrackZones.txt");
  Native.Hook keyHook, mouseHook;
  bool held, calibrating, touching;
  float left, top, right = 1, bottom = 1;   // usable area, as fractions of the sensor
  float minX, minY, maxX, maxY, lastX, lastY;
  int zone, reports, points;
  bool autoUpdate = true, offering, checking; string skipped = "", offered = "", updateNote = "";
  Release latest, pending; Side side; Icon icon; int sinceCheck;
  readonly string[] pages = { "General", "Appearance", "Shortcuts", "Gestures", "Startup", "Updates", "About" };
  Card card; int age;
  Panel page; Label status; bool quiet;
  bool enabled = true; int speed = 1;
  int brightnessBusy;
  readonly List<Gesture> gestures = Shapes.Load();
  readonly List<PointF> stroke = new List<PointF>();
  bool drawing; GestureDialog capture;

  public App() {
    Text = "TrackZones"; ClientSize = new Size(Make.P(820), Make.P(520)); StartPosition = FormStartPosition.CenterScreen;
    FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; AutoScaleMode = AutoScaleMode.None;
    LoadSettings(); Opacity = 0;
    try { icon = System.Drawing.Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch (Exception) { }
    Icon = icon ?? SystemIcons.Application;
    Build(0);
    var checker = new System.Windows.Forms.Timer { Interval = 60000 };
    checker.Tick += (s, e) => { if (++sinceCheck >= 360 && autoUpdate) CheckUpdates(false); };   // every 6 hours
    checker.Start();
    var motion = new System.Windows.Forms.Timer { Interval = 15 };
    motion.Tick += (s, e) => {
      if (Opacity < 1) Opacity = Math.Min(1, Opacity + 0.07);
      age++;
      int i = 0;
      foreach (Control c in page.Controls) {   // cards rise into place one after another
        if (c.Tag == null || age < ++i * 3) continue;
        int to = (int)c.Tag;
        if (c.Top != to) c.Top = Math.Abs(c.Top - to) < 3 ? to : c.Top + (to - c.Top) / 4;
        c.Visible = true;
      }
      if (pending != null && !calibrating && !held && capture == null && !offering && !ModalOpen()) Offer();
      if (IsDisposed) return;
      if (status != null) status.Text = calibrating ? overlay.Message.Replace("\n", " ") + "  Positions: " + points : "Hold Right Ctrl to use your trackpad zones.";
    };
    motion.Start();
  }

  // Creates the window contents again, so a new colour or theme shows at once.
  void Build(int n) {
    while (Controls.Count > 0) Controls[0].Dispose();
    Ui.Apply(); BackColor = Ui.Back; overlay.Restyle();
    side = new Side { Items = pages, BackColor = Ui.Panel, Changed = Page, Logo = icon == null ? null : icon.ToBitmap() };
    side.Start(n);
    Make.Put(this, side, 0, 0, 200, 520);
    page = Make.Put(this, new Panel(), 228, 0, 564, 520);
    Page(n);
  }

  void Restyle() { SaveSettings(); BeginInvoke((Action)(() => Build(1))); }

  static bool ModalOpen() {
    foreach (Form f in Application.OpenForms) if (f.Modal) return true;
    return false;
  }

  void CheckUpdates(bool manual) {
    if (checking) return;
    if (!Updater.Ready) { Note("Updates are not set up in this build."); return; }
    checking = true; sinceCheck = 0; Note("Checking...");
    ThreadPool.QueueUserWorkItem(_ => {
      Release r = null; string error = null;
      try { r = Updater.Latest(); } catch (Exception e) { error = e.Message; }
      try {
        BeginInvoke((Action)(() => {
          checking = false;
          if (error != null) { Note("Could not check: " + error); return; }
          if (r == null) { Note("No release has been published yet."); return; }
          latest = r;
          bool newer = r.Number > Updater.Installed && r.Files.Count > 0;
          if (newer && (manual || (r.Tag != skipped && r.Tag != offered))) pending = r;
          Note(newer ? r.Tag + " is available." : "You have the latest version.");
        }));
      } catch (InvalidOperationException) { }   // window already closed
    });
  }

  void Note(string text) {
    updateNote = text;
    if (side != null && side.Index == 5 && IsHandleCreated) BeginInvoke((Action)(() => { if (side.Index == 5) Page(5); }));
  }

  void Offer() {
    var r = pending; pending = null; offered = r.Tag; offering = true;
    using (var d = new UpdateDialog(r)) {
      var result = d.ShowDialog();
      offering = false;
      if (d.Skipped) { skipped = r.Tag; SaveSettings(); }
      if (result != DialogResult.OK) return;
      try {
        foreach (var f in d.Installers) Process.Start(f);
        if (d.Restart) { Process.Start(Application.ExecutablePath, "/updated"); Close(); return; }
        Note("Updated to " + r.Tag + ".");
        if (d.Installers.Count == 0 && MessageBox.Show("The new files are in the TrackZones folder. Open it?", "TrackZones", MessageBoxButtons.YesNo) == DialogResult.Yes)
          Process.Start(Path.GetDirectoryName(Application.ExecutablePath));
      } catch (Exception e) { MessageBox.Show("The files were installed, but could not be opened: " + e.Message, "TrackZones"); }
    }
  }

  void Rise(Control c) { c.Tag = c.Top; c.Top += Make.P(36); c.Visible = false; }

  void Row(string title, string detail, float y) {
    card = Make.Put(page, new Card(), 0, y, 560, 68);
    Make.Text(card, title, 16, Ui.Text, 20, 10, 290, 24);
    Make.Text(card, detail, 12, Ui.Dim, 20, 37, 295, 24);
    Rise(card);
  }
  void Switch(bool on, Action<bool> changed) {
    Make.Put(card, new Toggle { On = on, Changed = v => { changed(v); SaveSettings(); } }, 480, 19, 58, 30);
  }
  void Choice(string[] items, int now, Action<int> pick) {
    Make.Put(card, new Segment { Items = items, Index = now, Changed = v => { pick(v); SaveSettings(); } }, 320, 16, 224, 36);
  }

  void Page(int n) {
    while (page.Controls.Count > 0) page.Controls[0].Dispose();
    status = null; age = 0;
    Make.Text(page, pages[n], 30, Ui.Text, 0, 20, 560, 44);
        if (n != 5) { Make.Text(page, "TEST UPDATE!!", 40, Ui.Blue, 0, 100, 560, 70); return; }
    if (n == 0) {
      status = Make.Text(page, "", 13, Ui.Dim, 2, 68, 560, 36);
      Row("Trackpad zones", "Turn the Right Ctrl zones on or off", 110); Switch(enabled, v => enabled = v);
      Row("Sensitivity", "Speed of volume, brightness and video", 188); Choice(new[] { "Low", "Medium", "High" }, speed, v => speed = v);
      Rise(Make.Button(page, "Calibrate / Finish", 0, 266, 176, 44, () => { if (calibrating) EndCalibration(true); else StartCalibration(); }));
      Rise(Make.Button(page, "Preview", 192, 266, 176, 44, Preview));
      Rise(Make.Button(page, "Quit", 384, 266, 176, 44, Close));
    } else if (n == 1) {
      card = Make.Put(page, new Card(), 0, 76, 560, 92);
      Make.Text(card, "Accent color", 16, Ui.Text, 20, 10, 200, 24);
      Make.Put(card, new Swatches { Changed = c => { Ui.Blue = c; Restyle(); } }, 14, 38, 420, 48);
      Rise(card);
      Row("Theme", "Background shade", 176); Choice(Ui.Themes, Ui.Theme, v => { Ui.Theme = v; Restyle(); });
      Row("Corners", "Shape of panels and buttons", 248); Choice(new[] { "Square", "Slight", "Medium" }, Ui.Corners, v => { Ui.Corners = v; Restyle(); });
      Row("Overlay size", "Size of the zones panel", 320); Choice(new[] { "Small", "Medium", "Large" }, Ui.Pick, v => { Ui.Pick = v; Preview(); });
      Row("Overlay opacity", "How see-through it is", 392); Choice(new[] { "Low", "Medium", "High" }, Ui.Solid, v => { Ui.Solid = v; Preview(); });
      Rise(Make.Button(page, "Preview overlay", 0, 468, 176, 40, Preview));
    } else if (n == 2) {
      for (int i = 0; i < 5; i++) {
        int slot = i;
        Row("Button " + (slot + 1), Acts.Title(Acts.Slot[slot]), 80 + i * 78);
        Make.Button(card, "Change", 420, 16, 120, 36, () => {
          using (var p = new Picker()) if (p.ShowDialog(this) == DialogResult.OK) { Acts.Slot[slot] = p.Chosen; SaveSettings(); BeginInvoke((Action)(() => Page(2))); }
        }).Tint = Ui.Blue;
      }
    } else if (n == 3) {
      GesturePage();
    } else if (n == 4) {
      Row("Start with Windows", "Open TrackZones when you sign in", 90); Switch(Startup(false), v => Startup(true));
      Row("Start minimized", "Stay out of the way at sign-in", 168); Switch(quiet, v => quiet = v);
    } else if (n == 5) {
      Row("Version " + Updater.Installed.ToString(3), "Installed on this PC", 76);
      Row("Check automatically", "At start and every 6 hours", 148); Switch(autoUpdate, v => autoUpdate = v);
      Rise(Make.Button(page, "Check now", 0, 224, 176, 44, () => { offered = ""; CheckUpdates(true); })); 
      Make.Text(page, updateNote, 13, Ui.Dim, 192, 230, 368, 40);
      if (latest != null) Make.Put(page, new TextBox { Multiline = true, ReadOnly = true, TabStop = false, ScrollBars = ScrollBars.Vertical,
        Text = "What’s new in " + latest.Tag + "\r\n\r\n" + Updater.Plain(latest.Notes), Font = Make.Font(14),
        BackColor = Ui.Card, ForeColor = Ui.Text, BorderStyle = BorderStyle.None }, 0, 282, 560, 222).Select(0, 0);
    } else {
      Row("Made by Zarf", "Designer and creator of TrackZones", 90);
      Row("Version", Updater.Installed.ToString(3), 168);
    }
  }

  void GesturePage() {
    var list = Make.Put(page, new Panel { AutoScroll = true }, 0, 74, 564, 304);
    for (int i = 0; i < gestures.Count; i++) {
      var g = gestures[i];
      var row = Make.Put(list, new Card(), 0, i * 76, 540, 68);
      Make.Put(row, new ShapeView { Shape = g.Examples[0] }, 10, 9, 50, 50);
      Make.Text(row, g.Name, 16, Ui.Text, 72, 10, 140, 24);
      Make.Text(row, g.Examples.Count + " examples", 12, Ui.Dim, 72, 37, 140, 24);
      var title = Acts.Title(g.Act);
      Make.Button(row, title.Length > 18 ? title.Substring(0, 17) + "…" : title, 218, 16, 180, 36, () => {
        using (var p = new Picker()) if (p.ShowDialog(this) == DialogResult.OK) { g.Act = p.Chosen; Changed(); }
      });
      Make.Put(row, new Toggle { On = g.On, Changed = v => { g.On = v; Shapes.Save(gestures); } }, 408, 19, 58, 30);
      Soft more = null;
      more = Make.Button(row, "•••", 476, 16, 52, 36, () => {
        var menu = new ContextMenu();
        menu.MenuItems.Add("Rename or add examples", (s, a) => Edit(g, false));
        menu.MenuItems.Add("Record again", (s, a) => Edit(g, true));
        menu.MenuItems.Add("Delete", (s, a) => {
          if (MessageBox.Show(this, "Delete “" + g.Name + "”?", "TrackZones", MessageBoxButtons.YesNo) == DialogResult.Yes) { gestures.Remove(g); Changed(); }
        });
        menu.Show(more, new Point(0, more.Height));
      });
    }
    Rise(list);
    Rise(Make.Button(page, "+ New gesture", 0, 390, 176, 44, NewGesture)); 
    Rise(Make.Button(page, "Try them", 192, 390, 176, 44, () => Record(null, "Try your gestures")));
    Make.Text(page, "Hold Right Ctrl and draw in the middle of the trackpad with one finger. Direction matters, and a shape that matches nothing does nothing.", 12, Ui.Dim, 2, 446, 540, 44);
  }

  void Changed() { Shapes.Save(gestures); BeginInvoke((Action)(() => Page(3))); }

  bool Record(Gesture g, string title) {
    if (calibrating) return false;
    using (var d = new GestureDialog(g, gestures, title)) {
      capture = d;
      try { return d.ShowDialog(this) == DialogResult.OK; } finally { capture = null; }
    }
  }

  void Edit(Gesture g, bool fresh) {
    var old = g.Examples;
    if (fresh) g.Examples = new List<PointF[]>();
    if (Record(g, fresh ? "Record again" : "Edit gesture")) Changed(); else g.Examples = old;
  }

  void NewGesture() {
    var g = new Gesture { Name = "Gesture " + (gestures.Count + 1), Act = "7" };
    if (!Record(g, "New gesture")) return;
    using (var p = new Picker()) {
      if (p.ShowDialog(this) == DialogResult.OK) g.Act = p.Chosen; else g.On = false;
    }
    gestures.Add(g); Changed();
  }

  void FinishStroke() {
    drawing = false; overlay.Inking = false;
    var shape = Shapes.Prepare(stroke);
    if (shape == null) return;
    if (capture != null) {
      var d = capture;
      overlay.Message = "Got it";
      BeginInvoke((Action)(() => { if (!d.IsDisposed) d.Take(shape); }));
      return;
    }
    var hit = Shapes.Match(gestures, shape, null);
    if (hit == null) { overlay.Message = "No match"; return; }
    BeginInvoke((Action)(() => { if (Run(hit.Act)) overlay.Message = hit.Name + "  →  " + Acts.Title(hit.Act); }));
  }

  void Preview() {
    overlay.Message = "Preview"; overlay.Reveal();
    var wait = new System.Windows.Forms.Timer { Interval = 2500 };
    wait.Tick += (s, a) => { wait.Dispose(); if (!held && !calibrating) overlay.Dismiss(); };
    wait.Start();
  }

  protected override void OnShown(EventArgs e) {
    base.OnShown(e);
    if (quiet && Array.IndexOf(Environment.GetCommandLineArgs(), "/startup") >= 0) WindowState = FormWindowState.Minimized;
  }

  void LoadSettings() {
    try {
      var p = File.ReadAllLines(file + ".v2");
      for (int i = 0; i < 5; i++) Acts.Slot[i] = p[i];
      speed = Math.Abs(int.Parse(p[5])) % 3; Ui.Pick = Math.Abs(int.Parse(p[6])) % 3;
      enabled = bool.Parse(p[7]); quiet = bool.Parse(p[8]);
      Ui.Theme = Math.Abs(int.Parse(p[9])) % 3; Ui.Blue = Color.FromArgb(int.Parse(p[10]));
      Ui.Corners = Math.Abs(int.Parse(p[11])) % 3; Ui.Solid = Math.Abs(int.Parse(p[12])) % 3;
      autoUpdate = bool.Parse(p[13]); skipped = p[14];
    } catch (Exception) { }
  }
  void SaveSettings() {
    try {
      var p = new List<string>(Acts.Slot);
      p.Add(speed.ToString()); p.Add(Ui.Pick.ToString()); p.Add(enabled.ToString()); p.Add(quiet.ToString());
      p.Add(Ui.Theme.ToString()); p.Add(Ui.Blue.ToArgb().ToString()); p.Add(Ui.Corners.ToString()); p.Add(Ui.Solid.ToString());
      p.Add(autoUpdate.ToString()); p.Add(skipped);
      File.WriteAllLines(file + ".v2", p.ToArray());
    } catch (Exception) { }
  }

  static bool Startup(bool change) {
    using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")) {
      bool on = k.GetValue("TrackZones") != null;
      if (change) {
        if (on) k.DeleteValue("TrackZones"); else k.SetValue("TrackZones", "\"" + Application.ExecutablePath + "\" /startup");
        on = !on;
      }
      return on;
    }
  }

  protected override void OnLoad(EventArgs e) {
    base.OnLoad(e);
    try { int dark = 1; Native.DwmSetWindowAttribute(Handle, 20, ref dark, 4); } catch (Exception) { }
    var d = new[] { new Native.RawDevice { Page = 0x0D, Usage = 0x05, Flags = 0x100, Target = Handle } };
    if (!Native.RegisterRawInputDevices(d, 1, (uint)Marshal.SizeOf(typeof(Native.RawDevice))))
      MessageBox.Show("Could not listen to the touchpad.");
    keyHook = OnKey; mouseHook = OnMouse;
    var mod = Native.GetModuleHandle(null);
    Native.SetWindowsHookEx(13, keyHook, mod, 0);
    Native.SetWindowsHookEx(14, mouseHook, mod, 0);
    tray.Icon = icon ?? SystemIcons.Application; tray.Text = "TrackZones (hold Right Ctrl)"; tray.Visible = true;
    tray.ContextMenu = new ContextMenu(new[] {
      new MenuItem("Calibrate trackpad", (s, a) => StartCalibration()),
      new MenuItem("Quit", (s, a) => Close()) });
    if (!Load4()) StartCalibration();
    Updater.Clean();
    if (autoUpdate && Updater.Ready) CheckUpdates(false);
  }

  protected override void OnFormClosed(FormClosedEventArgs e) {
    tray.Visible = false; base.OnFormClosed(e); Application.Exit();
  }

  bool Load4() {
    try {
      var p = File.ReadAllText(file).Split(new[] { ';' });
      var c = System.Globalization.CultureInfo.InvariantCulture;
      left = float.Parse(p[0], c); top = float.Parse(p[1], c); right = float.Parse(p[2], c); bottom = float.Parse(p[3], c);
      return right - left > 0.3f && bottom - top > 0.3f;
    } catch (Exception) { left = top = 0; right = bottom = 1; return false; }
  }

  void StartCalibration() {
    calibrating = true; minX = minY = 1; maxX = maxY = 0;
    overlay.Calibrating = true; overlay.Finger = null;
    overlay.Message = "Slide one finger around all four edges of your trackpad,\nthen click Finish (or press Enter)";
    overlay.Reveal();
  }

  void EndCalibration(bool save) {
    if (save) {
      if (maxX - minX < 0.3f || maxY - minY < 0.3f) {
        overlay.Message = maxX == 0 ? "No touch data. Is it a precision touchpad? (Esc closes)"
                                    : "Too small. Trace all four edges, then click Finish";
        overlay.Invalidate(); return;
      }
      left = minX; top = minY; right = maxX; bottom = maxY;
      File.WriteAllText(file, string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0};{1};{2};{3}", left, top, right, bottom));
    }
    calibrating = false; overlay.Calibrating = false; overlay.Dismiss();
  }

  IntPtr OnKey(int code, IntPtr w, IntPtr l) {
    if (code >= 0) {
      int vk = Marshal.ReadInt32(l);
      bool down = (int)w == 0x100 || (int)w == 0x104;
      if (calibrating && (vk == 0x0D || vk == 0x1B)) {
        if (down) BeginInvoke((Action)(() => EndCalibration(vk == 0x0D)));
        return (IntPtr)1;
      }
      if (vk == 0xA3 && !calibrating && (enabled || held || capture != null)) {   // Right Ctrl
        if (down != held) {
          held = down; touching = false; drawing = false; zone = 0; overlay.Button = -1;
          BeginInvoke((Action)(() => {
            overlay.Zone = 0; overlay.Finger = null; overlay.Inking = false;
            overlay.Message = "Top: buttons   Bottom: video   Left: brightness\nRight: volume   Middle: draw a shape";
            if (held) overlay.Reveal(); else overlay.Dismiss();
          }));
        }
        return (IntPtr)1;
      }
    }
    return Native.CallNextHookEx(IntPtr.Zero, code, w, l);
  }

  // Freeze the pointer and block clicks while Right Ctrl is held.
  IntPtr OnMouse(int code, IntPtr w, IntPtr l) {
    if (code >= 0 && held) return (IntPtr)1;
    return Native.CallNextHookEx(IntPtr.Zero, code, w, l);
  }

  protected override void WndProc(ref Message m) {
    if (m.Msg == 0x00FF && (held || calibrating)) ReadTouch(m.LParam);
    base.WndProc(ref m);
  }

  void ReadTouch(IntPtr handle) {
    uint header = (uint)(8 + 2 * IntPtr.Size), size = 0;
    Native.GetRawInputData(handle, 0x10000003, IntPtr.Zero, ref size, header);
    if (size == 0) return;
    reports++;
    IntPtr buf = Marshal.AllocHGlobal((int)size), pre = IntPtr.Zero;
    try {
      if (Native.GetRawInputData(handle, 0x10000003, buf, ref size, header) != size) return;
      IntPtr device = Marshal.ReadIntPtr(buf, 8);
      uint preSize = 0;
      Native.GetRawInputDeviceInfo(device, 0x20000005, IntPtr.Zero, ref preSize);
      if (preSize == 0) return;
      pre = Marshal.AllocHGlobal((int)preSize);
      Native.GetRawInputDeviceInfo(device, 0x20000005, pre, ref preSize);
      var caps = new ushort[32];
      Native.HidP_GetCaps(pre, caps);
      ushort n = caps[24];               // NumberInputValueCaps
      if (n == 0) return;
      var values = new Native.ValueCaps[n];
      Native.HidP_GetValueCaps(0, values, ref n, pre);
      uint len = (uint)Marshal.ReadInt32(buf, (int)header);
      int count = Marshal.ReadInt32(buf, (int)header + 4);
      for (int r = 0; r < count; r++) {
        var report = IntPtr.Add(buf, (int)header + 8 + r * (int)len);
        foreach (var x in values) {
          if (x.Page != 1 || x.Usage != 0x30) continue;
          var used = new ushort[16]; uint un = 16;
          Native.HidP_GetUsages(0, 0x0D, x.Link, used, ref un, pre, report, len);
          if (Array.IndexOf(used, (ushort)0x42, 0, (int)Math.Min(un, 16)) < 0) continue;  // not touching
          foreach (var y in values) {
            if (y.Page != 1 || y.Usage != 0x31 || y.Link != x.Link) continue;
            uint vx, vy;
            if (Native.HidP_GetUsageValue(0, 1, x.Link, 0x30, out vx, pre, report, len) != 0x110000) continue;
            if (Native.HidP_GetUsageValue(0, 1, y.Link, 0x31, out vy, pre, report, len) != 0x110000) continue;
            Touch((vx - (float)x.Min) / (x.Max - x.Min), (vy - (float)y.Min) / (y.Max - y.Min));
            return;                       // first finger only
          }
        }
        if (held && touching && zone == 3 && overlay.Button >= 0) {
          int chosen = overlay.Button;
          BeginInvoke((Action)(() => Run(Acts.Slot[chosen])));
        }
        if (held && drawing) FinishStroke();
        touching = false; zone = 0; overlay.Zone = 0; overlay.Button = -1; overlay.Finger = null; overlay.Invalidate();
      }
    } finally {
      Marshal.FreeHGlobal(buf);
      if (pre != IntPtr.Zero) Marshal.FreeHGlobal(pre);
    }
  }

  void Touch(float x, float y) {
    points++;
    if (calibrating) {
      minX = Math.Min(minX, x); maxX = Math.Max(maxX, x); minY = Math.Min(minY, y); maxY = Math.Max(maxY, y);
      overlay.Finger = new PointF(x, y); overlay.Invalidate(); return;
    }
    x = Math.Max(0, Math.Min(1, (x - left) / (right - left)));
    y = Math.Max(0, Math.Min(1, (y - top) / (bottom - top)));
    if (!touching) { touching = true; lastX = x; lastY = y; zone = y < 0.2f ? 3 : y > 0.8f ? 4 : x < 0.15f ? 1 : x > 0.85f ? 2 : 0;
      drawing = zone == 0; stroke.Clear(); overlay.Trail = stroke; overlay.Inking = drawing;
      if (capture != null) { if (zone != 0) overlay.Message = "Start in the middle"; zone = 0; }
      LoadLevel();
    }
    if (drawing && (stroke.Count == 0 || Math.Abs(x - stroke[stroke.Count - 1].X) + Math.Abs(y - stroke[stroke.Count - 1].Y) > 0.004f)) stroke.Add(new PointF(x, y));
    // Swiping away from the edge brings the whole menu back.
    if ((zone == 1 && x > 0.4f) || (zone == 2 && x < 0.6f) || (zone == 3 && y > 0.45f) || (zone == 4 && y < 0.55f)) zone = 0;
    overlay.Button = zone == 3 ? Math.Min(4, (int)(x * 5)) : -1;
    if ((zone == 1 || zone == 2) && overlay.Level >= 0 && Math.Abs(lastY - y) > 0.008f) {
      float v = Math.Max(0, Math.Min(1, overlay.Level + (lastY - y) * (0.8f + 0.5f * speed)));
      lastY = y; SetLevel(v);
    }
    float gap = 0.09f - 0.03f * speed;
    int skips = (int)((x - lastX) / gap);   // right is positive
    if (zone == 4 && skips != 0) {
      lastX += skips * gap;
      for (int i = 0; i < Math.Abs(skips); i++) Key(skips > 0 ? (byte)0x27 : (byte)0x25, 1);   // arrow keys
      overlay.Message = skips > 0 ? "Forward" : "Back";
    }
    overlay.Zone = zone; overlay.Finger = new PointF(x, y); overlay.Invalidate();
  }

  static void Key(byte vk, uint flags) {
    Native.keybd_event(vk, 0, flags, IntPtr.Zero); Native.keybd_event(vk, 0, flags | 2, IntPtr.Zero);
  }

  static void WithWin(byte vk) {
    Native.keybd_event(0x5B, 0, 1, IntPtr.Zero); Key(vk, 1); Native.keybd_event(0x5B, 0, 3, IntPtr.Zero);
  }

  bool Run(string key) {
    int i;
    if (!int.TryParse(key, out i)) i = -1;
    try {
      if (i < 0) Process.Start(key);
      else if (i == 0) Process.Start("notepad.exe");
      else if (i == 1 || i == 11) {
        overlay.Hide();
        bool area = i == 11;
        var wait = new System.Windows.Forms.Timer { Interval = 200 };
        wait.Tick += (s, a) => { wait.Dispose();
          if (area) {   // Win+Shift+S
            Native.keybd_event(0x5B, 0, 1, IntPtr.Zero); Native.keybd_event(0x10, 0, 0, IntPtr.Zero); Key(0x53, 0);
            Native.keybd_event(0x10, 0, 2, IntPtr.Zero); Native.keybd_event(0x5B, 0, 3, IntPtr.Zero);
          } else WithWin(0x2C);
          if (held && !area) overlay.Show();
        };
        wait.Start();
      }
      else if (i == 2) WithWin(0x44);
      else if (i == 3) Key(0xB3, 1);
      else if (i == 4) Key(0xAD, 1);
      else if (i == 5) Process.Start("calc.exe");
      else if (i == 6) Process.Start("explorer.exe");
      else if (i == 7) WithWin(0x09);
      else if (i == 8) { held = false; overlay.Dismiss(); Native.LockWorkStation(); }
      else if (i == 9) Key(0xB0, 1);
      else Process.Start("https://www.google.com");
      overlay.Message = Acts.Title(key);
      return true;
    } catch (Exception) { overlay.Message = "Could not open " + Acts.Title(key); return false; }
  }

  static IVolume Speaker() {
    IDevice device; ((IDeviceEnumerator)new DeviceEnumerator()).GetDefault(0, 1, out device);
    var iid = typeof(IVolume).GUID; object o; device.Activate(ref iid, 23, IntPtr.Zero, out o);
    return (IVolume)o;
  }

  // Reads the current level when a slider is first touched.
  void LoadLevel() {
    overlay.Level = -1;
    if (zone == 2) {
      try { float v; Speaker().Get(out v); overlay.Level = v; } catch (Exception) { overlay.Message = "No speaker found"; }
    } else if (zone == 1) {
      ThreadPool.QueueUserWorkItem(_ => {
        try {
          using (var q = new ManagementObjectSearcher("root\\WMI", "SELECT CurrentBrightness FROM WmiMonitorBrightness"))
            foreach (ManagementObject o in q.Get()) {
              float v = Convert.ToInt32(o["CurrentBrightness"]) / 100f;
              BeginInvoke((Action)(() => { if (zone == 1) overlay.Level = v; }));
            }
        } catch (Exception) {
          BeginInvoke((Action)(() => { overlay.Message = "This screen does not allow brightness control"; }));
        }
      });
    }
  }

  void SetLevel(float v) {
    overlay.Level = v;
    if (zone == 2) {
      try { var ctx = Guid.Empty; Speaker().Set(v, ref ctx); } catch (Exception) { }
      return;
    }
    // WMI is slow, so only the newest value is sent, off the input thread.
    Interlocked.Exchange(ref wantedBrightness, (int)Math.Round(v * 100));
    if (Interlocked.Exchange(ref brightnessBusy, 1) == 1) return;
    ThreadPool.QueueUserWorkItem(_ => {
      try {
        int next;
        while ((next = Interlocked.Exchange(ref wantedBrightness, -1)) >= 0)
          using (var q = new ManagementObjectSearcher("root\\WMI", "SELECT * FROM WmiMonitorBrightnessMethods"))
            foreach (ManagementObject o in q.Get()) o.InvokeMethod("WmiSetBrightness", new object[] { 1u, (byte)next });
      } catch (Exception) { }
      finally { Interlocked.Exchange(ref brightnessBusy, 0); }
    });
  }
  int wantedBrightness = -1;

  static void Report(object error) {
    try { File.WriteAllText(Path.Combine(Path.GetTempPath(), "TrackZones-error.txt"), error.ToString()); } catch (Exception) { }
    MessageBox.Show(error.ToString(), "TrackZones error (send a screenshot of this)");
  }

  [STAThread] static void Main() {
    using (var single = new Mutex(false, "TrackZonesSingle")) {
      bool first;
      int wait = Array.IndexOf(Environment.GetCommandLineArgs(), "/updated") >= 0 ? 20000 : 0;   // the old copy is closing
      try { first = single.WaitOne(wait); } catch (AbandonedMutexException) { first = true; }
      if (!first) { MessageBox.Show("TrackZones is already running. End it in Task Manager first.", "TrackZones"); return; }
      Native.SetProcessDPIAware();
      Native.timeBeginPeriod(1);
      Ui.Measure();
      Application.ThreadException += (o, e) => Report(e.Exception);
      AppDomain.CurrentDomain.UnhandledException += (o, e) => Report(e.ExceptionObject);
      try { Application.Run(new App()); } catch (Exception e) { Report(e); }
    }
  }
}
