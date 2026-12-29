// MojStart - custom Start meni (Win11 izgled), C# 5 / WPF bez XAML-a
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using System.Web.Script.Serialization;

namespace MojStart
{
    class Stavka
    {
        public string Naziv;
        public string Putanja;
        public bool JeApp;
        public bool JeFolder;
        public bool JeSistem;
        public string Glif;
        public string[] Alias;
    }

    static class N
    {
        public delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", SetLastError = true)] public static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr hMod, uint tid);
        [DllImport("user32.dll")] public static extern bool UnhookWindowsHookEx(IntPtr h);
        [DllImport("user32.dll")] public static extern IntPtr CallNextHookEx(IntPtr h, int n, IntPtr w, IntPtr l);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr GetModuleHandle(string name);
        [DllImport("kernel32.dll")] public static extern uint GetCurrentThreadId();
        [StructLayout(LayoutKind.Sequential)] public struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public int x, y; }
        [DllImport("user32.dll")] public static extern int GetMessage(out MSG m, IntPtr h, uint a, uint b);
        [DllImport("user32.dll")] public static extern bool TranslateMessage(ref MSG m);
        [DllImport("user32.dll")] public static extern IntPtr DispatchMessage(ref MSG m);
        [DllImport("user32.dll")] public static extern bool PostThreadMessage(uint tid, uint msg, IntPtr w, IntPtr l);
        [DllImport("user32.dll")] public static extern void keybd_event(byte vk, byte scan, uint flags, UIntPtr extra);
        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
        [DllImport("user32.dll")] public static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr h, uint f);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindow(string cls, string title);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] public static extern bool BringWindowToTop(IntPtr h);
        [DllImport("user32.dll")] public static extern bool AttachThreadInput(uint a, uint b, bool attach);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr h, int i);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] public static extern IntPtr SetWindowLongPtr(IntPtr h, int i, IntPtr v);
        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
        [StructLayout(LayoutKind.Sequential)] public struct MARGINS { public int l, r, t, b; }
        [DllImport("dwmapi.dll")] public static extern int DwmExtendFrameIntoClientArea(IntPtr h, ref MARGINS m);
        [StructLayout(LayoutKind.Sequential)] public struct ACCENT { public int State, Flags; public uint Gradient; public int Anim; }
        [StructLayout(LayoutKind.Sequential)] public struct WCAD { public int Attr; public IntPtr Data; public int Size; }
        [DllImport("user32.dll")] public static extern int SetWindowCompositionAttribute(IntPtr h, ref WCAD d);
        [DllImport("user32.dll")] public static extern bool LockWorkStation();
        [DllImport("powrprof.dll")] public static extern bool SetSuspendState(bool hib, bool force, bool wake);
        [StructLayout(LayoutKind.Sequential)] public struct SHQUERYRBINFO { public int cbSize; public long i64Size; public long i64NumItems; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHQueryRecycleBin(string root, ref SHQUERYRBINFO info);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHEmptyRecycleBin(IntPtr h, string root, uint flags);

        [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        public interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr phbm); }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; }
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHCreateItemFromParsingName(string path, IntPtr pbc, ref Guid riid, out IShellItemImageFactory ppv);
        [StructLayout(LayoutKind.Sequential)] public struct BITMAP { public int bmType, bmWidth, bmHeight, bmWidthBytes; public ushort bmPlanes, bmBitsPixel; public IntPtr bmBits; }
        [DllImport("gdi32.dll")] public static extern int GetObject(IntPtr h, int size, out BITMAP bm);
        [DllImport("gdi32.dll")] public static extern int GetDIBits(IntPtr hdc, IntPtr hbm, uint start, uint lines, [Out] byte[] bits, IntPtr bi, uint usage);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr h);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr h);

        public static ImageSource Ikona(string parsingName, int size)
        {
            IntPtr hbm = IntPtr.Zero;
            try
            {
                Guid iid = new Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b");
                IShellItemImageFactory f;
                if (SHCreateItemFromParsingName(parsingName, IntPtr.Zero, ref iid, out f) != 0 || f == null) return null;
                SIZE sz; sz.cx = size; sz.cy = size;
                int hr = f.GetImage(sz, 0x4, out hbm);
                if (hr != 0) hr = f.GetImage(sz, 0x0, out hbm);
                Marshal.ReleaseComObject(f);
                if (hr != 0 || hbm == IntPtr.Zero) return null;
                BITMAP bm;
                GetObject(hbm, Marshal.SizeOf(typeof(BITMAP)), out bm);
                int w = bm.bmWidth, h = Math.Abs(bm.bmHeight);
                if (w <= 0 || h <= 0) return null;
                byte[] px = new byte[w * h * 4];
                IntPtr bi = Marshal.AllocHGlobal(1100);
                try
                {
                    for (int i = 0; i < 1100; i += 4) Marshal.WriteInt32(bi, i, 0);
                    Marshal.WriteInt32(bi, 0, 40);
                    Marshal.WriteInt32(bi, 4, w);
                    Marshal.WriteInt32(bi, 8, -h);
                    Marshal.WriteInt16(bi, 12, 1);
                    Marshal.WriteInt16(bi, 14, 32);
                    IntPtr dc = GetDC(IntPtr.Zero);
                    GetDIBits(dc, hbm, 0, (uint)h, px, bi, 0);
                    ReleaseDC(IntPtr.Zero, dc);
                }
                finally { Marshal.FreeHGlobal(bi); }
                bool imaAlfa = false;
                for (int i = 3; i < px.Length; i += 4) if (px[i] != 0) { imaAlfa = true; break; }
                if (!imaAlfa) for (int i = 3; i < px.Length; i += 4) px[i] = 255;
                var bs = BitmapSource.Create(w, h, 96, 96, PixelFormats.Pbgra32, null, px, w * 4);
                bs.Freeze();
                return bs;
            }
            catch { return null; }
            finally { if (hbm != IntPtr.Zero) DeleteObject(hbm); }
        }
    }

    static class Kuke
    {
        public static StartProzor Win;
        public static volatile bool MeniVidljiv;
        static N.HookProc kbP, msP;
        static IntPtr kbH, msH;
        static uint tid;
        static bool winDolje, winKombo, startDolje;
        static volatile int[] startovi = new int[0];
        static volatile bool imaStart;
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr after, string cls, string title);
        static readonly uint mojPid = (uint)Process.GetCurrentProcess().Id;

        public static void Pokreni()
        {
            var t = new Thread(Petlja); t.IsBackground = true; t.Start();
            var r = new Thread(PratiStart); r.IsBackground = true; r.Start();
        }

        public static void Zaustavi()
        {
            if (tid != 0) N.PostThreadMessage(tid, 0x12, IntPtr.Zero, IntPtr.Zero);
        }

        static void Petlja()
        {
            tid = N.GetCurrentThreadId();
            kbP = Kb; msP = Ms;
            IntPtr mod = N.GetModuleHandle(null);
            kbH = N.SetWindowsHookEx(13, kbP, mod, 0);
            msH = N.SetWindowsHookEx(14, msP, mod, 0);
            N.MSG m;
            while (N.GetMessage(out m, IntPtr.Zero, 0, 0) > 0) { N.TranslateMessage(ref m); N.DispatchMessage(ref m); }
            N.UnhookWindowsHookEx(kbH); N.UnhookWindowsHookEx(msH);
        }

        static void Prebaci() { var w = Win; if (w != null) w.Dispatcher.BeginInvoke(new Action(w.Prebaci)); }
        static void Sakrij() { var w = Win; if (w != null) w.Dispatcher.BeginInvoke(new Action(w.Sakrij)); }

        static IntPtr Kb(int n, IntPtr w, IntPtr l)
        {
            if (n >= 0)
            {
                int vk = Marshal.ReadInt32(l, 0);
                int fl = Marshal.ReadInt32(l, 8);
                bool inj = (fl & 0x10) != 0;
                int msg = w.ToInt32();
                bool down = msg == 0x100 || msg == 0x104;
                bool up = msg == 0x101 || msg == 0x105;
                if (vk == 0x5B || vk == 0x5C)
                {
                    if (!inj)
                    {
                        if (down) { if (!winDolje) { winDolje = true; winKombo = false; } }
                        else if (up)
                        {
                            if (winDolje && !winKombo)
                            {
                                // maska: Windows misli da je bila kombinacija pa ne otvara svoj Start
                                N.keybd_event(0xE8, 0, 0, UIntPtr.Zero);
                                N.keybd_event(0xE8, 0, 2, UIntPtr.Zero);
                                Prebaci();
                            }
                            winDolje = false;
                        }
                    }
                }
                else if (winDolje && down && !inj) winKombo = true;
            }
            return N.CallNextHookEx(IntPtr.Zero, n, w, l);
        }

        static IntPtr Ms(int n, IntPtr w, IntPtr l)
        {
            if (n >= 0)
            {
                int msg = w.ToInt32();
                int x = Marshal.ReadInt32(l, 0), y = Marshal.ReadInt32(l, 4);
                if (msg == 0x201)
                {
                    if (winDolje) winKombo = true;
                    if (NaStartu(x, y)) { startDolje = true; return (IntPtr)1; }
                    if (MeniVidljiv && !NasProzor(x, y)) Sakrij();
                }
                else if (msg == 0x202)
                {
                    if (startDolje) { startDolje = false; if (NaStartu(x, y)) Prebaci(); return (IntPtr)1; }
                }
                else if (msg == 0x204 || msg == 0x207)
                {
                    if (winDolje) winKombo = true;
                    if (MeniVidljiv && !NasProzor(x, y)) Sakrij();
                }
            }
            return N.CallNextHookEx(IntPtr.Zero, n, w, l);
        }

        static bool NaStartu(int x, int y)
        {
            if (!imaStart) return false;
            int[] r = startovi;
            bool unutra = false;
            for (int i = 0; i + 3 < r.Length; i += 4)
                if (x >= r[i] && x < r[i + 2] && y >= r[i + 1] && y < r[i + 3]) { unutra = true; break; }
            if (!unutra) return false;
            N.POINT p; p.X = x; p.Y = y;
            IntPtr h = N.GetAncestor(N.WindowFromPoint(p), 2);
            var sb = new StringBuilder(64);
            N.GetClassName(h, sb, 64);
            string c = sb.ToString();
            return c == "Shell_TrayWnd" || c == "Shell_SecondaryTrayWnd";
        }

        static bool NasProzor(int x, int y)
        {
            N.POINT p; p.X = x; p.Y = y;
            IntPtr h = N.WindowFromPoint(p);
            uint pid;
            N.GetWindowThreadProcessId(h, out pid);
            return pid == mojPid;
        }

        static void PratiStart()
        {
            var kes = new Dictionary<IntPtr, AutomationElement>();
            while (true)
            {
                var lista = new List<int>();
                var trayevi = new List<IntPtr>();
                IntPtr t = N.FindWindow("Shell_TrayWnd", null);
                if (t != IntPtr.Zero) trayevi.Add(t);
                IntPtr prev = IntPtr.Zero;
                while (true)
                {
                    prev = FindWindowEx(IntPtr.Zero, prev, "Shell_SecondaryTrayWnd", null);
                    if (prev == IntPtr.Zero) break;
                    trayevi.Add(prev);
                }
                foreach (var h in trayevi)
                {
                    try
                    {
                        AutomationElement el;
                        if (!kes.TryGetValue(h, out el) || el == null)
                        {
                            el = AutomationElement.FromHandle(h).FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, "StartButton"));
                            kes[h] = el;
                        }
                        if (el == null) continue;
                        Rect r = el.Current.BoundingRectangle;
                        if (r.IsEmpty || r.Width <= 0) { kes.Remove(h); continue; }
                        lista.Add((int)r.Left); lista.Add((int)r.Top); lista.Add((int)r.Right); lista.Add((int)r.Bottom);
                    }
                    catch { kes.Remove(h); }
                }
                startovi = lista.ToArray();
                imaStart = lista.Count > 0;
                Thread.Sleep(imaStart ? 3000 : 1500);
            }
        }
    }

    class StartProzor : Window
    {
        const double SIRINA = 640;
        uint TINT = 0xD6202020;
        int accentStanje = 4;
        bool providno;
        string providnost = "auto", tintCfg = "";
        Brush pretragaBg, trakaBg;
        bool bezSkrivanja;
        Action<string> unosAkcija;
        TextBox unosTb;
        TextBlock unosGreska;
        string dir, cfgPath;
        DateTime cfgTime;
        string korisnik = "", avatar = "";
        List<KeyValuePair<string, List<Stavka>>> grupe = new List<KeyValuePair<string, List<Stavka>>>();
        List<Stavka> aplikacije = new List<Stavka>();
        // --- drag-reorder pinova ---
        Canvas dragLayer;
        Stavka dragKand; Point dragStart; bool dragAktivan; Border dragGhost;
        Dictionary<Border, Stavka> plocicaStavka = new Dictionary<Border, Stavka>();
        Dictionary<Border, int> plocicaGrupa = new Dictionary<Border, int>();
        Dictionary<WrapPanel, int> panelGrupa = new Dictionary<WrapPanel, int>();
        readonly object appLock = new object();
        DateTime appTime = DateTime.MinValue;
        volatile bool appUcitava;
        Dictionary<string, ImageSource> kes = new Dictionary<string, ImageSource>();
        IntPtr hwnd;
        bool izlaz, backdropPostavljen;
        DateTime prikazan;

        Grid root, sadrzaj, oblast, overlay;
        TranslateTransform tt, somTt;
        Border somBtn;
        TextBox pretraga;
        TextBlock placeholder, status, imeTb;
        ScrollViewer pinScroll;
        StackPanel pinPanel, rezPanel;
        List<Stavka> rezultati = new List<Stavka>();
        List<Border> rezRedovi = new List<Border>();
        int odabran;
        Border btnKanta, btnIsprazni;
        Image isprazniImg;
        Popup popup;
        long kantaBroj, kantaVel;
        DispatcherTimer statusTimer;

        static SolidColorBrush B(uint argb)
        {
            var b = new SolidColorBrush(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
            b.Freeze();
            return b;
        }
        static readonly FontFamily IKONE = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        static readonly FontFamily TEKST = new FontFamily("Segoe UI Variable Text, Segoe UI");
        static readonly FontFamily NASLOV = new FontFamily("Segoe UI Variable Display, Segoe UI");
        static readonly Brush HOVER = B(0x15FFFFFF), PRESS = B(0x0BFFFFFF), SIVO = B(0xC8FFFFFF), PROZIRNO = Brushes.Transparent;

        static TextBlock G(string glyph, double size)
        {
            return new TextBlock { Text = glyph, FontFamily = IKONE, FontSize = size, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
        }

        static void Hover(Border b, Func<Brush> normal, Action klik)
        {
            b.Background = normal();
            b.MouseEnter += delegate { b.Background = HOVER; };
            b.MouseLeave += delegate { b.Background = normal(); b.Tag = null; };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { b.Background = PRESS; b.Tag = "d"; e.Handled = true; };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e)
            {
                bool d = b.Tag != null; b.Tag = null; b.Background = HOVER; e.Handled = true;
                if (d && klik != null) klik();
            };
        }

        public StartProzor()
        {
            Title = "MojStart";
            Width = SIRINA;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            Topmost = true;
            WindowStyle = WindowStyle.None;
            WindowStartupLocation = WindowStartupLocation.Manual;
            Background = Brushes.Transparent;
            FontFamily = TEKST;
            Foreground = Brushes.White;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            Left = -20000; Top = -20000;

            dir = AppDomain.CurrentDomain.BaseDirectory;
            cfgPath = System.IO.Path.Combine(dir, "config.json");
            UcitajConfig();
            OdrediIzgled();
            Izgradi();
            IzgradiPinove();

            hwnd = new WindowInteropHelper(this).EnsureHandle();
            HwndSource.FromHwnd(hwnd).CompositionTarget.BackgroundColor = Colors.Transparent;
            Backdrop();
            long ex = N.GetWindowLongPtr(hwnd, -20).ToInt64();
            ex = (ex | 0x80) & ~0x40000L;
            N.SetWindowLongPtr(hwnd, -20, new IntPtr(ex));

            Deactivated += delegate { if (!bezSkrivanja && (DateTime.Now - prikazan).TotalMilliseconds > 400) Sakrij(); };
            Closing += delegate(object s, System.ComponentModel.CancelEventArgs e) { if (!izlaz) { e.Cancel = true; Sakrij(); } };
            PreviewKeyDown += NaTipku;
            UcitajAplikacije();
        }

        // ---------------- konfiguracija ----------------
        void UcitajConfig()
        {
            grupe.Clear();
            try
            {
                cfgTime = File.GetLastWriteTime(cfgPath);
                var js = new JavaScriptSerializer();
                var r = js.Deserialize<Dictionary<string, object>>(File.ReadAllText(cfgPath, Encoding.UTF8));
                object o;
                if (r.TryGetValue("korisnik", out o) && o != null) korisnik = o.ToString();
                if (r.TryGetValue("avatar", out o) && o != null) avatar = o.ToString();
                providnost = "auto"; tintCfg = "";
                if (r.TryGetValue("providnost", out o) && o != null) providnost = o.ToString().ToLowerInvariant();
                if (r.TryGetValue("tint", out o) && o != null) tintCfg = o.ToString();
                if (r.TryGetValue("grupe", out o) && o is System.Collections.IEnumerable)
                {
                    foreach (object go in (System.Collections.IEnumerable)o)
                    {
                        var g = go as Dictionary<string, object>;
                        if (g == null) continue;
                        string naziv = g.ContainsKey("naziv") ? Convert.ToString(g["naziv"]) : "";
                        var lista = new List<Stavka>();
                        if (g.ContainsKey("stavke") && g["stavke"] is System.Collections.IEnumerable)
                        {
                            foreach (object so in (System.Collections.IEnumerable)g["stavke"])
                            {
                                var s = so as Dictionary<string, object>;
                                if (s == null) continue;
                                var st = new Stavka();
                                st.Naziv = s.ContainsKey("naziv") ? Convert.ToString(s["naziv"]) : "";
                                if (s.ContainsKey("app")) { st.Putanja = Convert.ToString(s["app"]); st.JeApp = true; }
                                else st.Putanja = s.ContainsKey("putanja") ? Environment.ExpandEnvironmentVariables(Convert.ToString(s["putanja"])) : "";
                                st.JeFolder = !st.JeApp && Directory.Exists(st.Putanja);
                                if (st.Naziv == "") st.Naziv = System.IO.Path.GetFileNameWithoutExtension(st.Putanja);
                                lista.Add(st);
                            }
                        }
                        grupe.Add(new KeyValuePair<string, List<Stavka>>(naziv, lista));
                    }
                }
            }
            catch (Exception e) { Log("config: " + e.Message); }
        }

        static string CitajTranslucentTB()
        {
            try
            {
                string pk = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Packages");
                foreach (var d in Directory.GetDirectories(pk, "*TranslucentTB*"))
                {
                    string f = System.IO.Path.Combine(d, "RoamingState\\settings.json");
                    if (!File.Exists(f)) continue;
                    var linije = File.ReadAllLines(f).Where(l => !l.TrimStart().StartsWith("//"));
                    var js = new JavaScriptSerializer();
                    var r = js.Deserialize<Dictionary<string, object>>(string.Join("\n", linije));
                    var da = r["desktop_appearance"] as Dictionary<string, object>;
                    if (da != null && da.ContainsKey("accent")) return Convert.ToString(da["accent"]).ToLowerInvariant();
                }
            }
            catch { }
            return "normal";
        }

        void OdrediIzgled()
        {
            string stil = providnost;
            if (stil == "auto") stil = CitajTranslucentTB();
            switch (stil)
            {
                case "clear": accentStanje = 4; TINT = 0x5A121212; providno = true; break;
                case "blur": accentStanje = 3; TINT = 0x50101010; providno = true; break;
                case "acrylic": accentStanje = 4; TINT = 0x90181818; providno = true; break;
                case "opaque": accentStanje = 1; TINT = 0xFF202020; providno = false; break;
                default: accentStanje = 4; TINT = 0xD6202020; providno = false; break;
            }
            if (tintCfg.StartsWith("#") && tintCfg.Length == 9)
            {
                uint argb;
                if (uint.TryParse(tintCfg.Substring(1), System.Globalization.NumberStyles.HexNumber, null, out argb))
                    TINT = (argb & 0xFF000000) | ((argb & 0xFF) << 16) | (argb & 0xFF00) | ((argb >> 16) & 0xFF);
            }
            else TINT = (TINT & 0xFF000000) | ((TINT & 0xFF) << 16) | (TINT & 0xFF00) | ((TINT >> 16) & 0xFF);
            pretragaBg = providno ? B(0x40000000) : B(0xFF1E1E1E);
            trakaBg = providno ? B(0x26000000) : B(0x2A000000);
        }

        void ProvjeriConfig()
        {
            try
            {
                if (File.GetLastWriteTime(cfgPath) != cfgTime) { kes.Clear(); UcitajConfig(); OdrediIzgled(); IzgradiPinove(); OsvjeziKorisnika(); PrimijeniBoje(); Backdrop(); }
            }
            catch { }
        }

        public static void Log(string s)
        {
            try { File.AppendAllText(System.IO.Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "dnevnik.log"), DateTime.Now.ToString("s") + " " + s + "\r\n"); } catch { }
        }

        ImageSource IkonaZa(Stavka s, int size)
        {
            string key = size + "|" + s.JeApp + "|" + s.Putanja;
            ImageSource img;
            if (kes.TryGetValue(key, out img)) return img;
            img = N.Ikona(s.JeApp ? "shell:AppsFolder\\" + s.Putanja : s.Putanja, size);
            kes[key] = img;
            return img;
        }

        void UcitajAplikacije()
        {
            if (appUcitava) return;
            appUcitava = true;
            var t = new Thread(delegate()
            {
                var lista = new List<Stavka>();
                try
                {
                    Type tp = Type.GetTypeFromProgID("Shell.Application");
                    dynamic sh = Activator.CreateInstance(tp);
                    dynamic f = sh.NameSpace("shell:AppsFolder");
                    dynamic items = f.Items();
                    int c = items.Count;
                    for (int i = 0; i < c; i++)
                    {
                        dynamic it = items.Item(i);
                        string n = it.Name; string p = it.Path;
                        if (!string.IsNullOrEmpty(n) && !string.IsNullOrEmpty(p)) lista.Add(new Stavka { Naziv = n, Putanja = p, JeApp = true });
                    }
                }
                catch (Exception e) { Log("apps: " + e.Message); }
                lock (appLock) { if (lista.Count > 0) aplikacije = lista; appTime = DateTime.Now; }
                appUcitava = false;
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Start();
        }

        // ---------------- izgradnja UI ----------------
        void Izgradi()
        {
            root = new Grid();
            sadrzaj = new Grid { Background = B(0x01000000) };
            tt = new TranslateTransform();
            sadrzaj.RenderTransform = tt;
            sadrzaj.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            sadrzaj.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            sadrzaj.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.Children.Add(sadrzaj);

            // SOM pokretač — mala ikonica u gornjem desnom ćošku
            string somPutanja = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs\\SOM\\SOM.exe");
            somBtn = new Border
            {
                Width = 28, Height = 28,
                CornerRadius = new CornerRadius(8),
                BorderBrush = B(0x1FFFFFFF),
                BorderThickness = new Thickness(1),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 84, 32, 0),
                Cursor = Cursors.Hand,
                ToolTip = "Slicura Opti-Machine (SOM)"
            };
            somBtn.Child = new TextBlock { Text = "", FontFamily = IKONE, FontSize = 14, Foreground = B(0xFF4CC2FF), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            Hover(somBtn, delegate { return B(0x18FFFFFF); }, delegate
            {
                Sakrij();
                // zadatak „SOM-Pokretac" pokreće SOM s punim pravima bez UAC upita; ako ga nema, pokreni direktno (UAC)
                if (!PokreniZadatak("SOM-Pokretac")) Pokreni(new Stavka { Naziv = "SOM", Putanja = somPutanja }, false);
            });
            somTt = new TranslateTransform();
            somBtn.RenderTransform = somTt;
            Panel.SetZIndex(somBtn, 50);
            root.Children.Add(somBtn);

            // pretraga
            pill = new Border
            {
                Height = 36,
                CornerRadius = new CornerRadius(18),
                Background = pretragaBg,
                BorderBrush = B(0x1FFFFFFF),
                BorderThickness = new Thickness(1),
                Margin = new Thickness(32, 32, 32, 20),
                Cursor = Cursors.IBeam
            };
            var pg = new Grid();
            var lupa = G("", 14); lupa.HorizontalAlignment = HorizontalAlignment.Left; lupa.Margin = new Thickness(16, 0, 0, 0); lupa.Foreground = SIVO;
            pg.Children.Add(lupa);
            placeholder = new TextBlock { Text = "Pretraži aplikacije, igre i foldere", Foreground = B(0x99FFFFFF), FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(44, 0, 16, 1), IsHitTestVisible = false };
            pg.Children.Add(placeholder);
            pretraga = new TextBox
            {
                Background = PROZIRNO,
                BorderThickness = new Thickness(0),
                Foreground = Brushes.White,
                CaretBrush = Brushes.White,
                SelectionBrush = B(0xFF4CC2FF),
                FontSize = 14,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(41, 0, 16, 0),
                FocusVisualStyle = null
            };
            pretraga.TextChanged += delegate { Trazi(); };
            pg.Children.Add(pretraga);
            pill.Child = pg;
            pill.MouseLeftButtonDown += delegate { pretraga.Focus(); };
            Grid.SetRow(pill, 0);
            sadrzaj.Children.Add(pill);

            // oblast (pinovi / rezultati)
            oblast = new Grid();
            pinPanel = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            pinScroll = new ScrollViewer { Background = PROZIRNO, Content = pinPanel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Focusable = false };
            oblast.Children.Add(pinScroll);
            rezPanel = new StackPanel { Visibility = Visibility.Collapsed };
            oblast.Children.Add(rezPanel);
            oblast.Background = PROZIRNO;
            oblast.MouseRightButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; PokaziMeniPozadine(oblast); };
            Grid.SetRow(oblast, 1);
            sadrzaj.Children.Add(oblast);

            // donja traka
            traka = new Border
            {
                Height = 64,
                Background = trakaBg,
                BorderBrush = B(0x14FFFFFF),
                BorderThickness = new Thickness(0, 1, 0, 0)
            };
            var tg = new Grid { Margin = new Thickness(44, 0, 44, 0) };
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var kor = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 6, 12, 6), VerticalAlignment = VerticalAlignment.Center };
            var korSp = new StackPanel { Orientation = Orientation.Horizontal };
            var av = new System.Windows.Shapes.Ellipse { Width = 32, Height = 32, Fill = B(0xFF3A3A3A), Name = "avatar" };
            korSp.Children.Add(av);
            imeTb = new TextBlock { FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
            korSp.Children.Add(imeTb);
            kor.Child = korSp;
            Hover(kor, delegate { return PROZIRNO; }, delegate { Sakrij(); Otvori("ms-settings:accounts"); });
            kor.ToolTip = "Postavke računa";
            Grid.SetColumn(kor, 0);
            tg.Children.Add(kor);
            avatarEl = av;
            OsvjeziKorisnika();

            var desno = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            status = new TextBlock { FontSize = 12, Foreground = SIVO, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 10, 0), Opacity = 0 };
            desno.Children.Add(status);

            var kantaImg = SlikaIzFajla(System.IO.Path.Combine(dir, "kanta.png"), 18);
            btnKanta = IkonaDugme(kantaImg, delegate { Sakrij(); Pokreni(new Stavka { Naziv = "Kanta", Putanja = "shell:RecycleBinFolder" }, false); });
            desno.Children.Add(btnKanta);
            isprazniImg = SlikaIzFajla(System.IO.Path.Combine(dir, "isprazni.png"), 18);
            btnIsprazni = IkonaDugme(isprazniImg, PokaziPotvrdu);
            btnIsprazni.Margin = new Thickness(2, 0, 0, 0);
            desno.Children.Add(btnIsprazni);
            desno.Children.Add(new Border { Width = 1, Height = 20, Background = B(0x26FFFFFF), Margin = new Thickness(8, 0, 8, 0) });
            var pw = G("", 16);
            Border btnPower = null;
            btnPower = IkonaDugme(pw, delegate { PokaziPowerMeni(btnPower); });
            btnPower.ToolTip = "Napajanje";
            desno.Children.Add(btnPower);
            Grid.SetColumn(desno, 2);
            tg.Children.Add(desno);
            traka.Child = tg;
            Grid.SetRow(traka, 2);
            sadrzaj.Children.Add(traka);

            // overlay za potvrdu
            overlay = new Grid { Background = B(0x8C000000), Visibility = Visibility.Collapsed };
            overlay.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { if (e.OriginalSource == overlay) ZatvoriOverlay(); };
            root.Children.Add(overlay);

            // sloj za „duh" ikonice tokom povlačenja (ne hvata miš)
            dragLayer = new Canvas { IsHitTestVisible = false };
            Panel.SetZIndex(dragLayer, 200);
            root.Children.Add(dragLayer);

            // drag-reorder: prati miša na nivou prozora
            PreviewMouseMove += DragMiš;
            PreviewMouseLeftButtonUp += DragKraj;

            Content = root;
        }

        void DragMiš(object o, MouseEventArgs e)
        {
            if (dragKand == null || e.LeftButton != MouseButtonState.Pressed) return;
            var p = e.GetPosition(this);
            if (!dragAktivan)
            {
                var d = p - dragStart;
                if (Math.Abs(d.X) + Math.Abs(d.Y) < 8) return;
                PocniDrag();
            }
            if (dragAktivan && dragGhost != null)
            {
                Canvas.SetLeft(dragGhost, p.X - 48);
                Canvas.SetTop(dragGhost, p.Y - 20);
            }
        }

        void PocniDrag()
        {
            dragAktivan = true;
            dragGhost = new Border { Width = 96, Height = 40, CornerRadius = new CornerRadius(6), Background = B(0xE62B2B2B), BorderBrush = B(0x33FFFFFF), BorderThickness = new Thickness(1), Opacity = 0.9 };
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            var img = new Image { Width = 24, Height = 24, Source = IkonaZa(dragKand, 24), Margin = new Thickness(0, 0, 6, 0) };
            sp.Children.Add(img);
            sp.Children.Add(new TextBlock { Text = dragKand.Naziv, FontSize = 11, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, MaxWidth = 58 });
            dragGhost.Child = sp;
            dragLayer.Children.Add(dragGhost);
            Cursor = Cursors.Hand;
        }

        void DragKraj(object o, MouseButtonEventArgs e)
        {
            if (!dragAktivan) { dragKand = null; return; }
            e.Handled = true;
            var p = e.GetPosition(this);
            dragLayer.Children.Clear(); dragGhost = null; dragAktivan = false;
            Cursor = Cursors.Arrow;
            var premjesti = dragKand; dragKand = null;
            try { PremjestiStavku(premjesti, p); } catch (Exception ex) { Log("drag: " + ex.Message); }
        }

        void PremjestiStavku(Stavka s, Point p)
        {
            int ciljGrupa = -1, ciljIndeks = -1;
            var el = InputHitTest(p) as DependencyObject;
            while (el != null)
            {
                var br = el as Border;
                if (br != null && plocicaGrupa.ContainsKey(br))
                {
                    ciljGrupa = plocicaGrupa[br];
                    var meta = plocicaStavka[br];
                    ciljIndeks = grupe[ciljGrupa].Value.IndexOf(meta);
                    // lijeva/desna polovica pločice → ubaci prije/poslije
                    var pos = Mouse.GetPosition(br);
                    if (pos.X > br.ActualWidth / 2) ciljIndeks++;
                    break;
                }
                var wp = el as WrapPanel;
                if (wp != null && panelGrupa.ContainsKey(wp))
                {
                    ciljGrupa = panelGrupa[wp];
                    ciljIndeks = grupe[ciljGrupa].Value.Count;
                    break;
                }
                el = VisualTreeHelper.GetParent(el);
            }
            if (ciljGrupa < 0) return; // ispušteno van grupa

            int izvorGrupa = -1;
            for (int i = 0; i < grupe.Count; i++) if (grupe[i].Value.Contains(s)) { izvorGrupa = i; break; }
            if (izvorGrupa < 0) return;

            int stari = grupe[izvorGrupa].Value.IndexOf(s);
            grupe[izvorGrupa].Value.RemoveAt(stari);
            // ako brišemo iz iste grupe prije cilja, indeks se pomjeri
            if (izvorGrupa == ciljGrupa && stari < ciljIndeks) ciljIndeks--;
            if (ciljIndeks < 0) ciljIndeks = 0;
            if (ciljIndeks > grupe[ciljGrupa].Value.Count) ciljIndeks = grupe[ciljGrupa].Value.Count;
            grupe[ciljGrupa].Value.Insert(ciljIndeks, s);

            Sacuvaj(); IzgradiPinove(); Rasporedi();
        }

        System.Windows.Shapes.Ellipse avatarEl;
        Border pill, traka;

        void PrimijeniBoje()
        {
            pill.Background = pretragaBg;
            traka.Background = trakaBg;
        }

        void OsvjeziKorisnika()
        {
            imeTb.Text = korisnik;
            try
            {
                if (File.Exists(avatar))
                {
                    var bi = new BitmapImage();
                    bi.BeginInit(); bi.UriSource = new Uri(avatar); bi.CacheOption = BitmapCacheOption.OnLoad; bi.DecodePixelWidth = 64; bi.EndInit(); bi.Freeze();
                    avatarEl.Fill = new ImageBrush(bi) { Stretch = Stretch.UniformToFill };
                }
            }
            catch { }
        }

        static Image SlikaIzFajla(string p, double size)
        {
            var img = new Image { Width = size, Height = size };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            try
            {
                var bi = new BitmapImage();
                bi.BeginInit(); bi.UriSource = new Uri(p); bi.CacheOption = BitmapCacheOption.OnLoad; bi.DecodePixelWidth = (int)(size * 2); bi.EndInit(); bi.Freeze();
                img.Source = bi;
            }
            catch { }
            return img;
        }

        Border IkonaDugme(FrameworkElement sadr, Action klik)
        {
            var b = new Border { Width = 40, Height = 40, CornerRadius = new CornerRadius(4), Child = sadr };
            sadr.HorizontalAlignment = HorizontalAlignment.Center;
            sadr.VerticalAlignment = VerticalAlignment.Center;
            Hover(b, delegate { return PROZIRNO; }, klik);
            return b;
        }

        void IzgradiPinove()
        {
            pinPanel.Children.Clear();
            plocicaStavka.Clear(); plocicaGrupa.Clear(); panelGrupa.Clear();
            bool prvi = true;
            for (int gi = 0; gi < grupe.Count; gi++)
            {
                var g = grupe[gi];
                if (g.Value.Count == 0) continue;
                var hdr = new TextBlock
                {
                    Text = g.Key,
                    FontSize = 14,
                    FontWeight = FontWeights.SemiBold,
                    Margin = new Thickness(52, prvi ? 0 : 14, 0, 6)
                };
                pinPanel.Children.Add(hdr);
                prvi = false;
                var wp = new WrapPanel { Margin = new Thickness(32, 0, 32, 0), Width = 576, HorizontalAlignment = HorizontalAlignment.Left };
                panelGrupa[wp] = gi;
                foreach (var s in g.Value)
                {
                    var pl = Plocica(s);
                    plocicaStavka[pl] = s; plocicaGrupa[pl] = gi;
                    wp.Children.Add(pl);
                }
                pinPanel.Children.Add(wp);
            }
        }

        Border Plocica(Stavka s)
        {
            var b = new Border { Width = 96, Height = 88, CornerRadius = new CornerRadius(4) };
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 12, 0, 0) };
            var img = new Image { Width = 32, Height = 32, Source = IkonaZa(s, 32), Margin = new Thickness(0, 0, 0, 7) };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            sp.Children.Add(img);
            sp.Children.Add(new TextBlock
            {
                Text = s.Naziv,
                FontSize = 12,
                TextAlignment = TextAlignment.Center,
                TextWrapping = TextWrapping.Wrap,
                TextTrimming = TextTrimming.CharacterEllipsis,
                MaxHeight = 32,
                Margin = new Thickness(4, 0, 4, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            b.Child = sp;
            b.ToolTip = s.Naziv;
            Hover(b, delegate { return PROZIRNO; }, delegate { Pokreni(s, false); });
            b.MouseRightButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; PokaziMeniStavke(s, b); };
            // drag-reorder: zapamti kandidata na pritisak (Preview, prije Hover-a)
            b.PreviewMouseLeftButtonDown += delegate(object o, MouseButtonEventArgs e) { dragKand = s; dragStart = e.GetPosition(this); dragAktivan = false; };
            return b;
        }

        // ---------------- prikaz / skrivanje ----------------
        public void Prebaci()
        {
            if (IsVisible) Sakrij(); else Prikazi();
        }

        void Prikazi()
        {
            ProvjeriConfig();
            if ((DateTime.Now - appTime).TotalMinutes > 5) UcitajAplikacije();
            pretraga.Text = "";
            overlay.Visibility = Visibility.Collapsed;
            OsvjeziKantu();

            pinScroll.ScrollToTop();
            var scr = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position);
            monitor = scr.WorkingArea;
            Rasporedi();

            prikazan = DateTime.Now;
            Kuke.MeniVidljiv = true;
            sadrzaj.Opacity = 0;
            Show();
            if (!backdropPostavljen) { Backdrop(); backdropPostavljen = true; }
            Aktiviraj();
            var ease = new QuarticEase { EasingMode = EasingMode.EaseOut };
            tt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(36, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
            sadrzaj.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
            somBtn.Opacity = 0;
            somTt.BeginAnimation(TranslateTransform.YProperty, new DoubleAnimation(36, 0, TimeSpan.FromMilliseconds(260)) { EasingFunction = ease });
            somBtn.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(160)));
            pretraga.Focus();
            Keyboard.Focus(pretraga);
        }

        void Backdrop()
        {
            int v = 1; N.DwmSetWindowAttribute(hwnd, 20, ref v, 4);
            v = 2; N.DwmSetWindowAttribute(hwnd, 33, ref v, 4);
            // acrylic blur iza prozora (boja AABBGGRR)
            var ac = new N.ACCENT { State = accentStanje, Flags = accentStanje == 3 ? 2 : 0, Gradient = TINT, Anim = 0 };
            int sz = Marshal.SizeOf(typeof(N.ACCENT));
            IntPtr pa = Marshal.AllocHGlobal(sz);
            try
            {
                Marshal.StructureToPtr(ac, pa, false);
                var d = new N.WCAD { Attr = 19, Data = pa, Size = sz };
                N.SetWindowCompositionAttribute(hwnd, ref d);
            }
            finally { Marshal.FreeHGlobal(pa); }
        }

        System.Drawing.Rectangle monitor = System.Drawing.Rectangle.Empty;

        void Rasporedi()
        {
            oblast.Height = double.NaN;
            pinPanel.Measure(new Size(SIRINA, double.PositiveInfinity));
            oblast.Height = Math.Max(Math.Min(pinPanel.DesiredSize.Height, 560), 330);
            root.Measure(new Size(SIRINA, double.PositiveInfinity));
            double h = root.DesiredSize.Height;
            if (monitor.IsEmpty) monitor = System.Windows.Forms.Screen.PrimaryScreen.WorkingArea;
            Left = Math.Round(monitor.Left + (monitor.Width - SIRINA) / 2.0);
            Top = Math.Round(monitor.Bottom - h - 12);
        }

        void Aktiviraj()
        {
            IntPtr fg = N.GetForegroundWindow();
            if (fg != hwnd)
            {
                uint pid;
                uint ft = N.GetWindowThreadProcessId(fg, out pid);
                uint me = N.GetCurrentThreadId();
                bool att = ft != 0 && ft != me && N.AttachThreadInput(me, ft, true);
                N.SetForegroundWindow(hwnd);
                N.BringWindowToTop(hwnd);
                if (att) N.AttachThreadInput(me, ft, false);
            }
            Activate();
        }

        public void Sakrij()
        {
            if (popup != null) popup.IsOpen = false;
            Kuke.MeniVidljiv = false;
            if (!IsVisible) return;
            Hide();
            overlay.Visibility = Visibility.Collapsed;
            pretraga.Text = "";
        }

        void NaTipku(object s, KeyEventArgs e)
        {
            if (overlay.Visibility == Visibility.Visible && unosAkcija != null)
            {
                if (e.Key == Key.Enter) { PotvrdiUnos(); e.Handled = true; }
                else if (e.Key == Key.Escape) { ZatvoriOverlay(); e.Handled = true; }
                return;
            }
            if (overlay.Visibility == Visibility.Visible)
            {
                if (e.Key == Key.Escape || e.Key == Key.Enter || e.Key == Key.Space) { ZatvoriOverlay(); e.Handled = true; }
                return;
            }
            bool trazim = pretraga.Text.Trim() != "";
            if (e.Key == Key.Escape) { if (trazim) pretraga.Text = ""; else Sakrij(); e.Handled = true; }
            else if (e.Key == Key.Enter)
            {
                if (trazim && rezultati.Count > 0) Pokreni(rezultati[Math.Min(odabran, rezultati.Count - 1)], false);
                e.Handled = true;
            }
            else if (e.Key == Key.Down && trazim) { if (odabran < rezultati.Count - 1) odabran++; Oznaci(); e.Handled = true; }
            else if (e.Key == Key.Up && trazim) { if (odabran > 0) odabran--; Oznaci(); e.Handled = true; }
        }

        // ---------------- pretraga ----------------
        static Stavka S(string naziv, string putanja, string glif, params string[] alias)
        {
            return new Stavka { Naziv = naziv, Putanja = putanja, Glif = glif, JeSistem = true, Alias = alias };
        }

        static readonly List<Stavka> SISTEM = NapuniSistem();
        static List<Stavka> NapuniSistem()
        {
            var l = new List<Stavka>();
            l.Add(S("Sigurnost u Windowsu", "windowsdefender:", "", "defender", "windows defender", "security", "antivirus", "virus", "zastita", "zaštita", "sigurnost", "firewall"));
            l.Add(S("Windows Update", "ms-settings:windowsupdate", "", "update", "windows update", "updates", "ažuriranje", "azuriranje", "nadogradnja"));
            l.Add(S("Bluetooth i uređaji", "ms-settings:bluetooth", "", "bluetooth", "devices", "uređaji", "uredjaji", "miš", "mis", "tastatura"));
            l.Add(S("Mreža i internet", "ms-settings:network", "", "network", "wifi", "wi-fi", "internet", "mreža", "mreza", "ethernet", "vpn"));
            l.Add(S("Zvuk", "ms-settings:sound", "", "sound", "audio", "zvuk", "zvučnici", "zvucnici", "mikrofon", "volume"));
            l.Add(S("Ekran / Zaslon", "ms-settings:display", "", "display", "screen", "ekran", "zaslon", "rezolucija", "resolution", "monitor", "scale"));
            l.Add(S("Pozadina", "ms-settings:personalization-background", "", "wallpaper", "background", "pozadina", "personalizacija", "personalization"));
            l.Add(S("Teme", "ms-settings:themes", "", "theme", "themes", "tema", "teme", "izgled"));
            l.Add(S("Aplikacije i funkcije", "ms-settings:appsfeatures", "", "apps", "aplikacije", "programs", "programi", "features", "funkcije"));
            l.Add(S("Napajanje i baterija", "ms-settings:powersleep", "", "power", "napajanje", "battery", "baterija", "sleep", "spavanje", "energija"));
            l.Add(S("Datum i vrijeme", "ms-settings:dateandtime", "", "date", "time", "datum", "vrijeme", "sat", "clock", "timezone"));
            l.Add(S("Jezik i region", "ms-settings:regionlanguage", "", "language", "jezik", "keyboard", "tastatura", "region", "locale"));
            l.Add(S("Korisnički računi", "ms-settings:accounts", "", "account", "accounts", "račun", "racun", "nalog", "user", "korisnik"));
            l.Add(S("Pohrana / Storage", "ms-settings:storagesense", "", "storage", "pohrana", "disk", "prostor", "memorija", "space"));
            l.Add(S("Igre / Gaming", "ms-settings:gaming-gamebar", "", "gaming", "game", "igre", "game bar", "game mode", "xbox"));
            l.Add(S("Privatnost", "ms-settings:privacy", "", "privacy", "privatnost", "permissions", "dozvole"));
            l.Add(S("Postavke", "ms-settings:", "", "settings", "postavke", "podešavanja", "podesavanja", "options", "opcije"));
            l.Add(S("Programi i deinstalacija", "appwiz.cpl", "", "uninstall", "deinstaliraj", "programs", "programi", "add remove", "ukloni program"));
            l.Add(S("Opcije napajanja", "powercfg.cpl", "", "power options", "power plan", "plan napajanja", "opcije napajanja", "performanse"));
            l.Add(S("Vatrozid (Firewall)", "firewall.cpl", "", "firewall", "vatrozid", "zaštitni zid", "zastitni zid"));
            l.Add(S("Mrežne veze", "ncpa.cpl", "", "network connections", "adapteri", "mrežne veze", "mrezne veze", "ip", "ipconfig"));
            l.Add(S("Kontrolna ploča", "control", "", "control panel", "kontrolna ploča", "kontrolna ploca", "cpl"));
            l.Add(S("Upravitelj zadataka", "taskmgr", "", "task manager", "upravitelj zadataka", "zadaci", "processes", "procesi", "taskmgr"));
            l.Add(S("Upravitelj uređaja", "devmgmt.msc", "", "device manager", "upravitelj uređaja", "drivers", "drajveri", "hardware", "hardver"));
            l.Add(S("Usluge (Services)", "services.msc", "", "services", "usluge", "servisi", "service"));
            l.Add(S("Upravljanje diskovima", "diskmgmt.msc", "", "disk management", "upravljanje diskovima", "particije", "partitions", "volumes"));
            l.Add(S("Registar (Regedit)", "regedit", "", "registry", "registar", "regedit", "reg"));
            l.Add(S("Čišćenje diska", "cleanmgr", "", "disk cleanup", "čišćenje diska", "ciscenje diska", "cleanup", "temp"));
            l.Add(S("Informacije o sistemu", "msinfo32", "", "system info", "informacije", "msinfo", "specs", "specifikacije"));
            string som = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs\\SOM\\SOM.exe");
            l.Add(S("Slicura Opti-Machine", som, "", "som", "optimizacija", "optimizer", "slicura", "tweak", "ugasi defender", "optimizacija racunara"));
            return l;
        }

        static int Rang(string n, string ql)
        {
            if (string.IsNullOrEmpty(n)) return 99;
            if (n.StartsWith(ql)) return 0;
            if (n.Contains(" " + ql) || n.Contains("-" + ql)) return 1;
            if (n.Contains(ql)) return 2;
            return 99;
        }
        static int Podudar(Stavka s, string ql)
        {
            int best = Rang((s.Naziv ?? "").ToLowerInvariant(), ql);
            if (s.Alias != null) foreach (var a in s.Alias) { int r = Rang(a.ToLowerInvariant(), ql); if (r < best) best = r; }
            return best == 99 ? -1 : best;
        }

        void Trazi()
        {
            string q = pretraga.Text.Trim();
            placeholder.Visibility = pretraga.Text == "" ? Visibility.Visible : Visibility.Collapsed;
            rezultati.Clear(); rezRedovi.Clear(); rezPanel.Children.Clear(); odabran = 0;
            if (q == "") { pinScroll.Visibility = Visibility.Visible; rezPanel.Visibility = Visibility.Collapsed; return; }
            pinScroll.Visibility = Visibility.Collapsed; rezPanel.Visibility = Visibility.Visible;

            var sve = new List<Stavka>();
            var pinovi = new HashSet<Stavka>();
            foreach (var g in grupe) foreach (var s in g.Value) { sve.Add(s); pinovi.Add(s); }
            lock (appLock) sve.AddRange(aplikacije);
            sve.AddRange(SISTEM);
            string ql = q.ToLowerInvariant();
            var vidjeno = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var bod = new List<KeyValuePair<int, Stavka>>();
            int idx = 0;
            foreach (var s in sve)
            {
                idx++;
                int sc = Podudar(s, ql);
                if (sc < 0) continue;
                if (!vidjeno.Add(s.Naziv)) continue;
                int grupa = pinovi.Contains(s) ? 0 : (s.JeSistem ? 45000 : 50000);
                bod.Add(new KeyValuePair<int, Stavka>(sc * 100000 + grupa + idx, s));
            }
            int maks = Math.Max(3, (int)((oblast.Height - 40) / 46));
            var lista = bod.OrderBy(k => k.Key / 50000).ThenBy(k => k.Value.Naziv.Length).Select(k => k.Value).Take(maks).ToList();

            rezPanel.Children.Add(new TextBlock { Text = lista.Count > 0 ? "Najbolja podudaranja" : "", FontSize = 14, FontWeight = FontWeights.SemiBold, Margin = new Thickness(52, 0, 0, 8) });
            if (lista.Count == 0)
            {
                rezPanel.Children.Add(new TextBlock { Text = "Nema rezultata za „" + q + "“", Foreground = SIVO, FontSize = 13, Margin = new Thickness(52, 0, 0, 0) });
                return;
            }
            foreach (var s in lista)
            {
                rezultati.Add(s);
                int moj = rezultati.Count - 1;
                var red = new Border { Height = 44, CornerRadius = new CornerRadius(4), Margin = new Thickness(32, 0, 32, 2) };
                var rg = new Grid();
                if (s.Glif != null)
                    rg.Children.Add(new TextBlock { Text = s.Glif, FontFamily = IKONE, FontSize = 18, Foreground = B(0xFF4CC2FF), Width = 24, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(14, 0, 0, 0), TextAlignment = TextAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
                else
                {
                    var img = new Image { Width = 24, Height = 24, Source = IkonaZa(s, 24), HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(14, 0, 0, 0) };
                    RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                    rg.Children.Add(img);
                }
                rg.Children.Add(new TextBlock { Text = s.Naziv, FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(52, 0, 120, 0), TextTrimming = TextTrimming.CharacterEllipsis });
                string vrsta = s.JeSistem ? "Postavka" : (pinovi.Contains(s) ? (s.JeFolder ? "Folder" : "Prikvačeno") : "Aplikacija");
                rg.Children.Add(new TextBlock { Text = vrsta, FontSize = 12, Foreground = SIVO, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 16, 0) });
                red.Child = rg;
                var st = s;
                Hover(red, delegate { return moj == odabran ? HOVER : PROZIRNO; }, delegate { Pokreni(st, false); });
                red.MouseRightButtonUp += delegate(object o, MouseButtonEventArgs e) { e.Handled = true; PokaziMeniStavke(st, red); };
                rezRedovi.Add(red);
                rezPanel.Children.Add(red);
            }
            Oznaci();
        }

        void Oznaci()
        {
            for (int i = 0; i < rezRedovi.Count; i++) rezRedovi[i].Background = i == odabran ? HOVER : PROZIRNO;
        }

        // ---------------- pokretanje ----------------
        static bool PokreniZadatak(string ime)
        {
            try
            {
                var psi = new ProcessStartInfo("schtasks.exe", "/run /tn \"" + ime + "\"") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                var p = Process.Start(psi);
                p.WaitForExit(5000);
                return p.HasExited && p.ExitCode == 0;
            }
            catch (Exception e) { Log("zadatak " + ime + ": " + e.Message); return false; }
        }

        void Pokreni(Stavka s, bool admin)
        {
            Sakrij();
            try
            {
                if (s.JeApp) Process.Start("explorer.exe", "shell:AppsFolder\\" + s.Putanja);
                else
                {
                    var psi = new ProcessStartInfo(s.Putanja) { UseShellExecute = true };
                    if (admin) psi.Verb = "runas";
                    Process.Start(psi);
                }
            }
            catch (System.ComponentModel.Win32Exception e) { if (e.NativeErrorCode != 1223) Greska(s.Naziv, e.Message); }
            catch (Exception e) { Greska(s.Naziv, e.Message); }
        }

        static void Otvori(string cilj)
        {
            try { Process.Start(new ProcessStartInfo(cilj) { UseShellExecute = true }); } catch (Exception e) { Log("otvori: " + e.Message); }
        }

        static void Pokreni(string exe, string args)
        {
            try { Process.Start(new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true }); } catch (Exception e) { Log(exe + ": " + e.Message); }
        }

        static void Greska(string sta, string poruka)
        {
            MessageBox.Show("Ne mogu pokrenuti „" + sta + "“:\n" + poruka, "MojStart", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        // ---------------- meniji ----------------
        void PokaziMeni(UIElement target, bool kodMisa, List<Tuple<string, string, Action>> st)
        {
            if (popup != null) popup.IsOpen = false;
            var sp = new StackPanel();
            foreach (var t in st)
            {
                if (t == null) { sp.Children.Add(new Border { Height = 1, Background = B(0x1FFFFFFF), Margin = new Thickness(-4, 4, -4, 4) }); continue; }
                var red = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(12, 8, 28, 8), Margin = new Thickness(0, 1, 0, 1) };
                var g = new StackPanel { Orientation = Orientation.Horizontal };
                var ic = G(t.Item1, 15); ic.Margin = new Thickness(0, 0, 14, 0);
                g.Children.Add(ic);
                g.Children.Add(new TextBlock { Text = t.Item2, FontSize = 13, VerticalAlignment = VerticalAlignment.Center });
                red.Child = g;
                var akcija = t.Item3;
                Hover(red, delegate { return PROZIRNO; }, delegate { if (popup != null) popup.IsOpen = false; akcija(); });
                sp.Children.Add(red);
            }
            var kartica = new Border
            {
                Background = B(0xFF2C2C2C),
                BorderBrush = B(0x33FFFFFF),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(4),
                MinWidth = 210,
                Margin = new Thickness(14),
                Effect = new DropShadowEffect { BlurRadius = 20, ShadowDepth = 4, Direction = 270, Opacity = 0.5 },
                Child = sp
            };
            TextElement.SetForeground(kartica, Brushes.White);
            TextElement.SetFontFamily(kartica, TEKST);
            TextOptions.SetTextFormattingMode(kartica, TextFormattingMode.Display);
            popup = new Popup { Child = kartica, AllowsTransparency = true, StaysOpen = false, PlacementTarget = target, PopupAnimation = PopupAnimation.Fade };
            if (kodMisa) { popup.Placement = PlacementMode.MousePoint; popup.HorizontalOffset = -14; popup.VerticalOffset = -14; }
            else
            {
                popup.Placement = PlacementMode.Custom;
                popup.CustomPopupPlacementCallback = delegate(Size ps, Size ts, Point off)
                {
                    return new[] { new CustomPopupPlacement(new Point(ts.Width - ps.Width + 14, -ps.Height + 14 - 6), PopupPrimaryAxis.Horizontal) };
                };
            }
            popup.IsOpen = true;
        }

        void PokaziPowerMeni(UIElement target)
        {
            var l = new List<Tuple<string, string, Action>>();
            l.Add(Tuple.Create("", "Zaključaj", (Action)delegate { Sakrij(); N.LockWorkStation(); }));
            l.Add(Tuple.Create("", "Odjava", (Action)delegate { Sakrij(); Pokreni("shutdown.exe", "/l"); }));
            l.Add(null);
            l.Add(Tuple.Create("", "Spavanje", (Action)delegate { Sakrij(); N.SetSuspendState(false, false, false); }));
            l.Add(Tuple.Create("", "Ponovo pokreni", (Action)delegate { Sakrij(); Pokreni("shutdown.exe", "/r /t 0"); }));
            l.Add(Tuple.Create("", "Isključi", (Action)delegate { Sakrij(); Pokreni("shutdown.exe", "/s /t 0"); }));
            l.Add(null);
            l.Add(Tuple.Create("", "Uredi raspored (config)", (Action)delegate { Sakrij(); Pokreni("notepad.exe", "\"" + cfgPath + "\""); }));
            l.Add(Tuple.Create("", "Zatvori MojStart", (Action)Izlaz));
            PokaziMeni(target, false, l);
        }

        void PokaziMeniStavke(Stavka s, UIElement target)
        {
            var l = new List<Tuple<string, string, Action>>();
            l.Add(Tuple.Create("", "Otvori", (Action)delegate { Pokreni(s, false); }));
            if (!s.JeApp && !s.JeFolder)
                l.Add(Tuple.Create("", "Pokreni kao administrator", (Action)delegate { Pokreni(s, true); }));
            if (!s.JeApp)
                l.Add(Tuple.Create("", "Otvori lokaciju datoteke", (Action)delegate { Sakrij(); Pokreni("explorer.exe", "/select,\"" + s.Putanja + "\""); }));
            l.Add(null);
            l.Add(Tuple.Create("\uE77A", "Ukloni iz start menija", (Action)delegate { UkloniStavku(s); }));
            if (!s.JeApp)
                l.Add(Tuple.Create("\uE74D", "Obri\u0161i", (Action)delegate { ObrisiStavku(s); }));
            PokaziMeni(target, true, l);
        }

        // ---------------- novi folder / dokument / precica ----------------
        static string Desktop { get { return Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory); } }

        void PokaziMeniPozadine(UIElement target)
        {
            var l = new List<Tuple<string, string, Action>>();
            l.Add(Tuple.Create("\uE8F4", "Novi folder", (Action)delegate
            {
                PokaziUnos("Novi folder", "Folder se pravi na Desktopu i dodaje u grupu Folderi.", "Nova mapa", "Napravi", NapraviFolder);
            }));
            l.Add(Tuple.Create("\uE8A5", "Novi tekstualni dokument", (Action)delegate
            {
                PokaziUnos("Novi tekstualni dokument", "Dokument se pravi na Desktopu i dodaje u grupu Dokumenti.", "Novi dokument", "Napravi", NapraviDokument);
            }));
            l.Add(Tuple.Create("\uE71B", "Prikvači datoteku ili program…", (Action)PrikvaciDatoteku));
            l.Add(Tuple.Create("\uE8B7", "Prikvači postojeći folder…", (Action)PrikvaciFolder));
            l.Add(null);
            l.Add(Tuple.Create("\uE8FC", "Otvori Desktop folder", (Action)delegate { Sakrij(); Otvori(Desktop); }));
            l.Add(Tuple.Create("\uE72C", "Osvježi", (Action)delegate { cfgTime = DateTime.MinValue; ProvjeriConfig(); Rasporedi(); }));
            l.Add(Tuple.Create("\uE70F", "Uredi raspored (config)", (Action)delegate { Sakrij(); Pokreni("notepad.exe", "\"" + cfgPath + "\""); }));
            PokaziMeni(target, true, l);
        }

        static string Jedinstveno(string folder, string ime, string ext)
        {
            string p = System.IO.Path.Combine(folder, ime + ext);
            int n = 2;
            while (File.Exists(p) || Directory.Exists(p)) { p = System.IO.Path.Combine(folder, ime + " (" + n + ")" + ext); n++; }
            return p;
        }

        static string ProvjeriIme(string ime)
        {
            ime = (ime ?? "").Trim();
            if (ime == "") return "Unesi naziv.";
            if (ime.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0) return "Naziv ne smije sadržavati znakove \\ / : * ? \" < > |";
            return null;
        }

        void NapraviFolder(string ime)
        {
            string p = Jedinstveno(Desktop, ime.Trim(), "");
            Directory.CreateDirectory(p);
            DodajUGrupu("Folderi", new Stavka { Naziv = System.IO.Path.GetFileName(p), Putanja = p, JeFolder = true });
            PokaziStatus("Folder napravljen na Desktopu");
        }

        void NapraviDokument(string ime)
        {
            ime = ime.Trim();
            if (ime.EndsWith(".txt", StringComparison.OrdinalIgnoreCase)) ime = ime.Substring(0, ime.Length - 4);
            string p = Jedinstveno(Desktop, ime, ".txt");
            File.WriteAllText(p, "");
            DodajUGrupu("Dokumenti", new Stavka { Naziv = System.IO.Path.GetFileNameWithoutExtension(p), Putanja = p });
            PokaziStatus("Dokument napravljen na Desktopu");
        }

        static string GrupaZa(string p)
        {
            if (Directory.Exists(p)) return "Folderi";
            string ext = System.IO.Path.GetExtension(p).ToLowerInvariant();
            if (ext == ".exe" || ext == ".lnk" || ext == ".url" || ext == ".appref-ms" || ext == ".bat" || ext == ".cmd") return "Programi";
            return "Dokumenti";
        }

        void PrikvaciDatoteku()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Prikvači u MojStart", Multiselect = true, InitialDirectory = Desktop, DereferenceLinks = false };
            bool ok;
            bezSkrivanja = true; Kuke.MeniVidljiv = false;
            try { ok = dlg.ShowDialog(this) == true; }
            finally { bezSkrivanja = false; Kuke.MeniVidljiv = IsVisible; }
            if (!ok) return;
            foreach (var f in dlg.FileNames)
                DodajUGrupu(GrupaZa(f), new Stavka { Naziv = System.IO.Path.GetFileNameWithoutExtension(f), Putanja = f });
            Aktiviraj();
        }

        void PrikvaciFolder()
        {
            var dlg = new System.Windows.Forms.FolderBrowserDialog { Description = "Izaberi folder za MojStart", SelectedPath = Desktop, ShowNewFolderButton = true };
            System.Windows.Forms.DialogResult r;
            bezSkrivanja = true; Kuke.MeniVidljiv = false;
            Topmost = false;
            try { r = dlg.ShowDialog(); }
            finally { bezSkrivanja = false; Topmost = true; Kuke.MeniVidljiv = IsVisible; }
            if (r != System.Windows.Forms.DialogResult.OK) return;
            DodajUGrupu("Folderi", new Stavka { Naziv = System.IO.Path.GetFileName(dlg.SelectedPath.TrimEnd('\\')), Putanja = dlg.SelectedPath, JeFolder = true });
            Aktiviraj();
        }

        void DodajUGrupu(string grupa, Stavka st)
        {
            int gi = grupe.FindIndex(g => string.Equals(g.Key, grupa, StringComparison.OrdinalIgnoreCase));
            if (gi < 0) { grupe.Add(new KeyValuePair<string, List<Stavka>>(grupa, new List<Stavka>())); gi = grupe.Count - 1; }
            if (!grupe[gi].Value.Any(x => string.Equals(x.Putanja, st.Putanja, StringComparison.OrdinalIgnoreCase)))
                grupe[gi].Value.Add(st);
            Sacuvaj(); IzgradiPinove(); Rasporedi();
        }

        static bool NaDesktopu(string p)
        {
            if (string.IsNullOrEmpty(p)) return false;
            string d = Desktop.TrimEnd('\\') + "\\";
            try { p = System.IO.Path.GetFullPath(p); } catch { return false; }
            // samo stvari direktno na Desktopu, nikad fajlovi unutar foldera na Desktopu
            string roditelj = System.IO.Path.GetDirectoryName(p.TrimEnd('\\')) ?? "";
            return string.Equals(roditelj.TrimEnd('\\') + "\\", d, StringComparison.OrdinalIgnoreCase);
        }

        static string CiljPrecice(string lnk)
        {
            try
            {
                dynamic sh = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic sc = sh.CreateShortcut(lnk);
                string t = sc.TargetPath;
                return t ?? "";
            }
            catch { return ""; }
        }

        static void UKantu(string p)
        {
            if (Directory.Exists(p))
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(p, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
            else if (File.Exists(p))
                Microsoft.VisualBasic.FileIO.FileSystem.DeleteFile(p, Microsoft.VisualBasic.FileIO.UIOption.OnlyErrorDialogs, Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin);
        }

        // Brise sa Desktopa samo ono sto je na Desktopu (fajl, folder ili precicu istog imena);
        // programe/igre van Desktopa nikad ne dira. Sve ide u kantu za smece.
        void ObrisiStavku(Stavka st)
        {
            var zaBrisanje = new List<string>();
            string p = st.Putanja;
            bool lnk = p.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase);
            if (NaDesktopu(p)) zaBrisanje.Add(p);
            if (lnk)
            {
                string cilj = CiljPrecice(p);
                if (NaDesktopu(cilj)) zaBrisanje.Add(cilj);
                string isto = System.IO.Path.Combine(Desktop, System.IO.Path.GetFileName(p));
                if (File.Exists(isto)) zaBrisanje.Add(isto);
                string mojiPinovi = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Moji pinovi") + "\\";
                if (p.StartsWith(mojiPinovi, StringComparison.OrdinalIgnoreCase)) zaBrisanje.Add(p);
            }
            int ok = 0; string greska = null;
            foreach (var f in zaBrisanje.Distinct(StringComparer.OrdinalIgnoreCase))
            {
                try { if (File.Exists(f) || Directory.Exists(f)) { UKantu(f); ok++; } }
                catch (OperationCanceledException) { }
                catch (Exception e) { greska = e.Message; Log("brisanje " + f + ": " + e.Message); }
            }
            foreach (var g in grupe) g.Value.Remove(st);
            Sacuvaj(); IzgradiPinove(); Rasporedi(); OsvjeziKantu();
            if (greska != null) PokaziStatus("Greška: " + greska);
            else PokaziStatus(ok > 0 ? "„" + st.Naziv + "“ obrisano (u kanti)" : "Uklonjeno iz menija");
        }

        void UkloniStavku(Stavka st)
        {
            foreach (var g in grupe) g.Value.Remove(st);
            Sacuvaj(); IzgradiPinove(); Rasporedi();
        }

        static string J(string s)
        {
            var sb = new StringBuilder("\"");
            foreach (char c in s ?? "")
            {
                if (c == '\\') sb.Append("\\\\");
                else if (c == '"') sb.Append("\\\"");
                else if (c == '\n') sb.Append("\\n");
                else if (c == '\t') sb.Append("\\t");
                else if (c < 0x20) sb.Append("\\u" + ((int)c).ToString("x4"));
                else sb.Append(c);
            }
            return sb.Append('"').ToString();
        }

        void Sacuvaj()
        {
            try
            {
                var sb = new StringBuilder();
                sb.Append("{\n  \"korisnik\": " + J(korisnik) + ",\n  \"avatar\": " + J(avatar) + ",\n");
                sb.Append("  \"providnost\": " + J(providnost) + ",\n");
                if (tintCfg != "") sb.Append("  \"tint\": " + J(tintCfg) + ",\n");
                sb.Append("  \"grupe\": [\n");
                for (int i = 0; i < grupe.Count; i++)
                {
                    sb.Append("    {\n      \"naziv\": " + J(grupe[i].Key) + ",\n      \"stavke\": [\n");
                    var st = grupe[i].Value;
                    for (int k = 0; k < st.Count; k++)
                    {
                        sb.Append("        {\"naziv\": " + J(st[k].Naziv) + ", " + (st[k].JeApp ? "\"app\": " : "\"putanja\": ") + J(st[k].Putanja) + "}");
                        sb.Append(k < st.Count - 1 ? ",\n" : "\n");
                    }
                    sb.Append("      ]\n    }" + (i < grupe.Count - 1 ? ",\n" : "\n"));
                }
                sb.Append("  ]\n}\n");
                File.WriteAllText(cfgPath, sb.ToString(), new UTF8Encoding(false));
                cfgTime = File.GetLastWriteTime(cfgPath);
            }
            catch (Exception e) { Log("sacuvaj: " + e.Message); PokaziStatus("Greška pri spremanju"); }
        }

        void PokaziUnos(string naslov, string opis, string pocetno, string dugme, Action<string> akcija)
        {
            var body = new StackPanel { Margin = new Thickness(24, 22, 24, 20) };
            body.Children.Add(new TextBlock { Text = naslov, FontFamily = NASLOV, FontSize = 20, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 8) });
            body.Children.Add(new TextBlock { Text = opis, FontSize = 13, Foreground = B(0xD0FFFFFF), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 14) });
            unosTb = new TextBox
            {
                Text = pocetno, FontSize = 14, Foreground = Brushes.White, CaretBrush = Brushes.White, SelectionBrush = B(0xFF4CC2FF),
                Background = B(0xFF1E1E1E), BorderBrush = B(0xFF4CC2FF), BorderThickness = new Thickness(0, 0, 0, 2),
                Padding = new Thickness(10, 6, 10, 6), FocusVisualStyle = null
            };
            var tbOkvir = new Border { CornerRadius = new CornerRadius(4), ClipToBounds = true, Child = unosTb, BorderBrush = B(0x1FFFFFFF), BorderThickness = new Thickness(1, 1, 1, 0) };
            body.Children.Add(tbOkvir);
            unosGreska = new TextBlock { FontSize = 12, Foreground = B(0xFFFF99A4), Margin = new Thickness(0, 6, 0, 0), Visibility = Visibility.Collapsed };
            body.Children.Add(unosGreska);
            unosTb.TextChanged += delegate { unosGreska.Visibility = Visibility.Collapsed; };

            var footer = new Border { Background = B(0xFF202020), CornerRadius = new CornerRadius(0, 0, 8, 8), Padding = new Thickness(24, 20, 24, 20), BorderBrush = B(0x14FFFFFF), BorderThickness = new Thickness(0, 1, 0, 0) };
            var fg = new Grid();
            fg.ColumnDefinitions.Add(new ColumnDefinition());
            fg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
            fg.ColumnDefinitions.Add(new ColumnDefinition());
            var da = DialogDugme(dugme, B(0xFF0067C0), B(0xFF1975C5), PotvrdiUnos);
            var ne = DialogDugme("Odustani", B(0xFF373737), B(0xFF3F3F3F), ZatvoriOverlay);
            Grid.SetColumn(da, 0); Grid.SetColumn(ne, 2);
            fg.Children.Add(da); fg.Children.Add(ne);
            footer.Child = fg;
            var sp = new StackPanel();
            sp.Children.Add(body); sp.Children.Add(footer);
            var kartica = new Border
            {
                Width = 380, Background = B(0xFF2B2B2B), BorderBrush = B(0x33FFFFFF), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Direction = 270, Opacity = 0.5 }, Child = sp
            };
            kartica.MouseLeftButtonUp += delegate(object s2, MouseButtonEventArgs e) { e.Handled = true; };
            overlay.Children.Clear();
            overlay.Children.Add(kartica);
            overlay.Visibility = Visibility.Visible;
            unosAkcija = akcija;
            overlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120)));
            Dispatcher.BeginInvoke(new Action(delegate { unosTb.Focus(); Keyboard.Focus(unosTb); unosTb.SelectAll(); }), DispatcherPriority.Input);
        }

        void PotvrdiUnos()
        {
            if (unosAkcija == null) return;
            string g = ProvjeriIme(unosTb.Text);
            if (g != null) { unosGreska.Text = g; unosGreska.Visibility = Visibility.Visible; return; }
            var a = unosAkcija;
            string t = unosTb.Text;
            ZatvoriOverlay();
            try { a(t); }
            catch (Exception e) { Log("unos: " + e.Message); PokaziStatus("Greška: " + e.Message); }
        }

        void Izlaz()
        {
            izlaz = true;
            Kuke.Zaustavi();
            Application.Current.Shutdown();
        }

        // ---------------- kanta ----------------
        void OsvjeziKantu()
        {
            try
            {
                var i = new N.SHQUERYRBINFO();
                i.cbSize = Marshal.SizeOf(typeof(N.SHQUERYRBINFO));
                if (N.SHQueryRecycleBin(null, ref i) == 0) { kantaBroj = i.i64NumItems; kantaVel = i.i64Size; }
            }
            catch { }
            btnKanta.ToolTip = "Kanta za smeće — " + (kantaBroj == 0 ? "prazna" : Stavke(kantaBroj) + ", " + Velicina(kantaVel));
            btnIsprazni.ToolTip = kantaBroj == 0 ? "Kanta je već prazna" : "Isprazni kantu";
            isprazniImg.Opacity = kantaBroj == 0 ? 0.4 : 1.0;
        }

        static string Stavke(long n)
        {
            long m10 = n % 10, m100 = n % 100;
            string r = (m10 == 1 && m100 != 11) ? "stavka" : (m10 >= 2 && m10 <= 4 && (m100 < 12 || m100 > 14)) ? "stavke" : "stavki";
            return n + " " + r;
        }

        static string Velicina(long b)
        {
            double v = b; string[] u = { "B", "KB", "MB", "GB", "TB" }; int i = 0;
            while (v >= 1024 && i < 4) { v /= 1024; i++; }
            return v.ToString(i == 0 ? "0" : "0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',') + " " + u[i];
        }

        Border DialogDugme(string tekst, Brush bg, Brush bgHover, Action klik)
        {
            var b = new Border
            {
                Height = 32,
                CornerRadius = new CornerRadius(4),
                Background = bg,
                BorderBrush = B(0x17FFFFFF),
                BorderThickness = new Thickness(1),
                Child = new TextBlock { Text = tekst, FontSize = 13, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }
            };
            b.MouseEnter += delegate { b.Background = bgHover; };
            b.MouseLeave += delegate { b.Background = bg; };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; klik(); };
            return b;
        }

        void PokaziPotvrdu()
        {
            OsvjeziKantu();
            bool prazna = kantaBroj == 0;
            var body = new StackPanel { Margin = new Thickness(24, 22, 24, 24) };
            body.Children.Add(new TextBlock
            {
                Text = prazna ? "Kanta je prazna" : "Isprazniti kantu za smeće?",
                FontFamily = NASLOV,
                FontSize = 20,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 10)
            });
            string jeSu = (kantaBroj % 10 >= 2 && kantaBroj % 10 <= 4 && (kantaBroj % 100 < 12 || kantaBroj % 100 > 14)) ? "su" : "je";
            body.Children.Add(new TextBlock
            {
                Text = prazna ? "Nema ničega za brisanje." : "U kanti " + jeSu + " " + Stavke(kantaBroj) + " (" + Velicina(kantaVel) + "). Sve će biti trajno obrisano i to se ne može poništiti.",
                FontSize = 13,
                Foreground = B(0xD0FFFFFF),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 19
            });
            var footer = new Border { Background = B(0xFF202020), CornerRadius = new CornerRadius(0, 0, 8, 8), Padding = new Thickness(24, 20, 24, 20), BorderBrush = B(0x14FFFFFF), BorderThickness = new Thickness(0, 1, 0, 0) };
            var fg = new Grid();
            if (prazna)
            {
                fg.Children.Add(DialogDugme("U redu", B(0xFF373737), B(0xFF3F3F3F), ZatvoriOverlay));
            }
            else
            {
                fg.ColumnDefinitions.Add(new ColumnDefinition());
                fg.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(8) });
                fg.ColumnDefinitions.Add(new ColumnDefinition());
                var da = DialogDugme("Isprazni", B(0xFFC42B1C), B(0xFFD13A2B), Isprazni);
                var ne = DialogDugme("Odustani", B(0xFF373737), B(0xFF3F3F3F), ZatvoriOverlay);
                ne.BorderBrush = B(0x66FFFFFF);
                Grid.SetColumn(da, 0); Grid.SetColumn(ne, 2);
                fg.Children.Add(da); fg.Children.Add(ne);
            }
            footer.Child = fg;
            var sp = new StackPanel();
            sp.Children.Add(body);
            sp.Children.Add(footer);
            var kartica = new Border
            {
                Width = 380,
                Background = B(0xFF2B2B2B),
                BorderBrush = B(0x33FFFFFF),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                Effect = new DropShadowEffect { BlurRadius = 28, ShadowDepth = 6, Direction = 270, Opacity = 0.5 },
                Child = sp
            };
            kartica.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            overlay.Children.Clear();
            overlay.Children.Add(kartica);
            overlay.Visibility = Visibility.Visible;
            overlay.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(120)));
            var skala = new ScaleTransform(1, 1);
            kartica.RenderTransformOrigin = new Point(0.5, 0.5);
            kartica.RenderTransform = skala;
            var ease = new QuarticEase { EasingMode = EasingMode.EaseOut };
            skala.BeginAnimation(ScaleTransform.ScaleXProperty, new DoubleAnimation(1.06, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
            skala.BeginAnimation(ScaleTransform.ScaleYProperty, new DoubleAnimation(1.06, 1, TimeSpan.FromMilliseconds(200)) { EasingFunction = ease });
        }

        void ZatvoriOverlay()
        {
            unosAkcija = null;
            overlay.Visibility = Visibility.Collapsed;
            pretraga.Focus();
        }

        void Isprazni()
        {
            ZatvoriOverlay();
            IntPtr h = hwnd;
            var t = new Thread(delegate()
            {
                int hr = N.SHEmptyRecycleBin(h, null, 7);
                Dispatcher.BeginInvoke(new Action(delegate
                {
                    OsvjeziKantu();
                    PokaziStatus(hr == 0 || kantaBroj == 0 ? "Kanta je ispražnjena" : "Greška pri pražnjenju");
                }));
            });
            t.SetApartmentState(ApartmentState.STA);
            t.IsBackground = true;
            t.Start();
        }

        void PokaziStatus(string tekst)
        {
            status.Text = tekst;
            status.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(150)));
            if (statusTimer != null) statusTimer.Stop();
            statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            statusTimer.Tick += delegate
            {
                statusTimer.Stop();
                status.BeginAnimation(OpacityProperty, new DoubleAnimation(1, 0, TimeSpan.FromMilliseconds(300)));
            };
            statusTimer.Start();
        }
    }

    static class Program
    {
        [STAThread]
        static void Main(string[] args)
        {
            bool nov;
            var m = new Mutex(true, "Local\\MojStart_JednaInstanca", out nov);
            if (!nov) return;
            var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
            app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { StartProzor.Log("greska: " + e.Exception); e.Handled = true; };
            var w = new StartProzor();
            Kuke.Win = w;
            Kuke.Pokreni();
            if (args.Length > 0 && args[0] == "--prikazi") w.Dispatcher.BeginInvoke(new Action(w.Prebaci), DispatcherPriority.ApplicationIdle);
            app.Run();
            GC.KeepAlive(m);
        }
    }
}
