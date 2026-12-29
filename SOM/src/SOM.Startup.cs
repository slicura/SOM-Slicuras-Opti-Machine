// Polazni programi (startup) - pregled i uključi/isključi
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;
using System.Windows.Interop;
using System.Windows.Shell;
using System.Windows.Threading;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace SOM
{
    class StartupStavka
    {
        public string Naziv, Komanda, Izvor;
        public RegistryKey Hive;
        public string ApprovedSub;
        public bool Omoguceno;
    }

    static class StartupScan
    {
        const string RUN = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string RUN_WOW = @"Software\Wow6432Node\Microsoft\Windows\CurrentVersion\Run";
        const string APP_RUN = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";
        const string APP_RUN32 = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run32";
        const string APP_FOLDER = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\StartupFolder";

        public static List<StartupStavka> Skeniraj()
        {
            var l = new List<StartupStavka>();
            Run(l, Registry.CurrentUser, RUN, APP_RUN, "HKCU");
            Run(l, Registry.LocalMachine, RUN, APP_RUN, "HKLM");
            Run(l, Registry.LocalMachine, RUN_WOW, APP_RUN32, "HKLM (32-bit)");
            Folder(l, Environment.GetFolderPath(Environment.SpecialFolder.Startup), Registry.CurrentUser, "Startup folder (ja)");
            Folder(l, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), Registry.LocalMachine, "Startup folder (svi)");
            return l;
        }

        static void Run(List<StartupStavka> l, RegistryKey hive, string sub, string approved, string izvor)
        {
            try
            {
                using (var k = hive.OpenSubKey(sub))
                {
                    if (k == null) return;
                    foreach (var ime in k.GetValueNames())
                    {
                        if (string.IsNullOrEmpty(ime)) continue;
                        var st = new StartupStavka { Naziv = ime, Komanda = Convert.ToString(k.GetValue(ime)), Izvor = izvor, Hive = hive, ApprovedSub = approved };
                        st.Omoguceno = Omoguceno(hive, approved, ime);
                        l.Add(st);
                    }
                }
            }
            catch (Exception e) { Sys.Log("startup run " + izvor + ": " + e.Message); }
        }

        static void Folder(List<StartupStavka> l, string folder, RegistryKey hive, string izvor)
        {
            try
            {
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
                foreach (var f in Directory.GetFiles(folder))
                {
                    string ime = Path.GetFileName(f);
                    if (ime.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                    var st = new StartupStavka { Naziv = ime, Komanda = f, Izvor = izvor, Hive = hive, ApprovedSub = APP_FOLDER };
                    st.Omoguceno = Omoguceno(hive, APP_FOLDER, ime);
                    l.Add(st);
                }
            }
            catch (Exception e) { Sys.Log("startup folder: " + e.Message); }
        }

        static bool Omoguceno(RegistryKey hive, string approved, string ime)
        {
            try
            {
                using (var k = hive.OpenSubKey(approved))
                {
                    if (k == null) return true;
                    var v = k.GetValue(ime) as byte[];
                    if (v == null || v.Length == 0) return true;
                    return (v[0] & 1) == 0; // paran prvi bajt = omogućeno, neparan = onemogućeno (isto kao Task Manager)
                }
            }
            catch { return true; }
        }

        public static void Postavi(StartupStavka st, bool omoguci)
        {
            var v = new byte[12];
            v[0] = (byte)(omoguci ? 0x02 : 0x03);
            if (!omoguci)
            {
                long ft = DateTime.Now.ToFileTime();
                var b = BitConverter.GetBytes(ft);
                Array.Copy(b, 0, v, 4, 8);
            }
            using (var k = st.Hive.CreateSubKey(st.ApprovedSub)) k.SetValue(st.Naziv, v, RegistryValueKind.Binary);
            st.Omoguceno = omoguci;
        }
    }

    class StartupProzor : Window
    {
        StackPanel lista;
        TextBlock statusTb;
        DispatcherTimer statusTimer;

        public StartupProzor()
        {
            Title = "Polazni programi";
            Width = 680; Height = 640; MinWidth = 540; MinHeight = 440;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            WindowStyle = WindowStyle.None; Background = Disk.BG; Foreground = Disk.B(0xFFF0F0F0);
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(6), CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0) });
            Loaded += delegate { Disk.Tamno(this); Ucitaj(); };
            Izgradi();
        }

        void Izgradi()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var tb = new Grid(); Disk.TitleBar(tb, this); Grid.SetRow(tb, 0); root.Children.Add(tb);

            var zagl = new StackPanel { Margin = new Thickness(26, 2, 26, 12) };
            zagl.Children.Add(new TextBlock { Text = "Polazni programi", FontFamily = Disk.NASLOV, FontSize = 24, FontWeight = FontWeights.SemiBold });
            zagl.Children.Add(new TextBlock { Text = "Šta se pokreće s Windowsom. Isključeno ostaje u sistemu, samo se ne pokreće.", FontSize = 13, Foreground = Disk.SIVO, Margin = new Thickness(0, 4, 0, 0) });
            Grid.SetRow(zagl, 1); root.Children.Add(zagl);

            lista = new StackPanel { Margin = new Thickness(26, 0, 26, 12) };
            var skrol = new ScrollViewer { Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0) };
            Grid.SetRow(skrol, 2); root.Children.Add(skrol);

            var traka = new Border { Background = Disk.B(0xFF171717), BorderBrush = Disk.B(0x14FFFFFF), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(26, 10, 26, 10) };
            var tg = new Grid();
            tg.ColumnDefinitions.Add(new ColumnDefinition());
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            statusTb = new TextBlock { FontSize = 12.5, Foreground = Disk.SIVO, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(statusTb, 0); tg.Children.Add(statusTb);
            var dodaj = NapraviDugme("+  Dodaj aplikaciju");
            dodaj.MouseLeftButtonUp += delegate { Dodaj(); };
            Grid.SetColumn(dodaj, 1); tg.Children.Add(dodaj);
            traka.Child = tg; Grid.SetRow(traka, 3); root.Children.Add(traka);
            Content = root;
        }

        Border NapraviDugme(string tekst)
        {
            var b = new Border { Background = Disk.AKCENT, CornerRadius = new CornerRadius(6), Padding = new Thickness(14, 7, 14, 7), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
            b.Child = new TextBlock { Text = tekst, FontSize = 13, Foreground = Disk.B(0xFF07141C), FontWeight = FontWeights.SemiBold };
            b.MouseEnter += delegate { b.Opacity = 0.85; };
            b.MouseLeave += delegate { b.Opacity = 1; };
            return b;
        }

        void Dodaj()
        {
            var dlg = new OpenFileDialog { Title = "Odaberi aplikaciju za pokretanje s Windowsom", Filter = "Programi (*.exe;*.bat;*.cmd;*.lnk)|*.exe;*.bat;*.cmd;*.lnk|Svi fajlovi (*.*)|*.*" };
            if (dlg.ShowDialog(this) != true) return;
            string put = dlg.FileName;
            string ime = Path.GetFileNameWithoutExtension(put);
            if (string.IsNullOrEmpty(ime)) ime = Path.GetFileName(put);
            try
            {
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                    k.SetValue(ime, "\"" + put + "\"", RegistryValueKind.String);
                // ukloni eventualni stari "onemogućeno" zapis da bude sigurno uključeno
                try { using (var a = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run", true)) { if (a != null && a.GetValue(ime) != null) a.DeleteValue(ime, false); } }
                catch { }
                Toast("Dodano u startup: " + ime);
                Ucitaj();
            }
            catch (Exception e) { Toast("Greška: " + e.Message); Sys.Log("startup dodaj: " + e.Message); }
        }

        void Ucitaj()
        {
            statusTb.Text = "Učitavam...";
            var t = new System.Threading.Thread(delegate()
            {
                var sve = StartupScan.Skeniraj();
                Dispatcher.Invoke(new Action(delegate()
                {
                    lista.Children.Clear();
                    if (sve.Count == 0) { lista.Children.Add(new TextBlock { Text = "Nema polaznih programa.", FontSize = 13, Foreground = Disk.SIVO, Margin = new Thickness(2, 4, 0, 0) }); statusTb.Text = ""; return; }
                    int ukljucenih = sve.Count(x => x.Omoguceno);
                    statusTb.Text = sve.Count + " stavki · " + ukljucenih + " uključeno";
                    foreach (var st in sve.OrderByDescending(x => x.Omoguceno).ThenBy(x => x.Naziv)) lista.Children.Add(Red(st));
                }));
            });
            t.IsBackground = true; t.Start();
        }

        Border Red(StartupStavka st)
        {
            var red = new Border { Background = Disk.KARTICA, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(14, 10, 14, 10) };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(IkonaElement(st));
            var sp = new StackPanel { Margin = new Thickness(14, 0, 12, 0), VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = CistoIme(st.Naziv), FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis });
            sp.Children.Add(new TextBlock { Text = st.Izvor, FontSize = 11.5, Foreground = Disk.SIVO, Margin = new Thickness(0, 1, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
            Grid.SetColumn(sp, 1); g.Children.Add(sp);
            var pre = Prekidac(st); Grid.SetColumn(pre, 2); g.Children.Add(pre);
            red.Child = g;
            return red;
        }

        static string CistoIme(string ime)
        {
            if (ime.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase)) return ime.Substring(0, ime.Length - 4);
            return ime;
        }
        static string Skrati(string s)
        {
            if (string.IsNullOrEmpty(s)) return "";
            s = s.Trim();
            if (s.Length > 70) s = s.Substring(0, 70) + "…";
            return s;
        }

        FrameworkElement IkonaElement(StartupStavka st)
        {
            var img = Ikona(st);
            if (img != null)
                return new Image { Source = img, Width = 24, Height = 24, VerticalAlignment = VerticalAlignment.Center, Stretch = Stretch.Uniform };
            return new TextBlock { Text = "", FontFamily = Disk.IKONE, FontSize = 18, Foreground = Disk.AKCENT, VerticalAlignment = VerticalAlignment.Center, Width = 26, TextAlignment = TextAlignment.Center };
        }

        static ImageSource Ikona(StartupStavka st)
        {
            try
            {
                string put = IzvuciPutanju(st.Komanda);
                if (string.IsNullOrEmpty(put) || !File.Exists(put)) return null;
                var fi = new SHFILEINFO();
                IntPtr r = SHGetFileInfo(put, 0, ref fi, (uint)Marshal.SizeOf(fi), SHGFI_ICON | SHGFI_LARGEICON);
                if (r == IntPtr.Zero || fi.hIcon == IntPtr.Zero) return null;
                try
                {
                    var src = Imaging.CreateBitmapSourceFromHIcon(fi.hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    return src;
                }
                finally { DestroyIcon(fi.hIcon); }
            }
            catch { return null; }
        }

        static string IzvuciPutanju(string cmd)
        {
            if (string.IsNullOrEmpty(cmd)) return null;
            cmd = Environment.ExpandEnvironmentVariables(cmd.Trim());
            if (cmd.StartsWith("\""))
            {
                int e = cmd.IndexOf('"', 1);
                if (e > 0) return cmd.Substring(1, e - 1);
                return cmd.Trim('"');
            }
            string[] ext = { ".exe", ".lnk", ".bat", ".cmd", ".com", ".scr" };
            foreach (var x in ext)
            {
                int idx = cmd.IndexOf(x, StringComparison.OrdinalIgnoreCase);
                if (idx >= 0) return cmd.Substring(0, idx + x.Length);
            }
            int sp = cmd.IndexOf(' ');
            return sp > 0 ? cmd.Substring(0, sp) : cmd;
        }

        const uint SHGFI_ICON = 0x100, SHGFI_LARGEICON = 0x0, SHGFI_SMALLICON = 0x1;
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Auto)]
        struct SHFILEINFO
        {
            public IntPtr hIcon;
            public int iIcon;
            public uint dwAttributes;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szDisplayName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 80)] public string szTypeName;
        }
        [DllImport("shell32.dll", CharSet = CharSet.Auto)]
        static extern IntPtr SHGetFileInfo(string pszPath, uint dwFileAttributes, ref SHFILEINFO psfi, uint cbSizeFileInfo, uint uFlags);
        [DllImport("user32.dll", SetLastError = true)]
        static extern bool DestroyIcon(IntPtr hIcon);

        Border Prekidac(StartupStavka st)
        {
            var track = new Border { Width = 42, Height = 22, CornerRadius = new CornerRadius(11), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
            var thumb = new System.Windows.Shapes.Ellipse { Width = 15, Height = 15, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) };
            var tt = new TranslateTransform(); thumb.RenderTransform = tt;
            var grid = new Grid(); grid.Children.Add(thumb); track.Child = grid;
            Action<bool, bool> oslikaj = delegate(bool on, bool anim)
            {
                track.Background = on ? Disk.AKCENT : Disk.B(0xFF4A4A4A);
                double cilj = on ? 19 : 0;
                if (anim) tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(cilj, TimeSpan.FromMilliseconds(120)));
                else tt.X = cilj;
            };
            oslikaj(st.Omoguceno, false);
            track.MouseLeftButtonUp += delegate
            {
                bool cilj = !st.Omoguceno;
                try { StartupScan.Postavi(st, cilj); oslikaj(cilj, true); Toast((cilj ? "Uključeno: " : "Isključeno: ") + CistoIme(st.Naziv)); }
                catch (Exception e) { Toast("Greška: " + e.Message); Sys.Log("startup toggle: " + e.Message); oslikaj(st.Omoguceno, true); }
            };
            return track;
        }

        void Toast(string t)
        {
            statusTb.Text = t;
            if (statusTimer != null) statusTimer.Stop();
            statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            statusTimer.Tick += delegate { statusTimer.Stop(); };
            statusTimer.Start();
        }
    }
}
