// Analiza diskova i SMART zdravlje
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shell;

namespace SOM
{
    static class Disk
    {
        public static SolidColorBrush B(uint argb) { var b = new SolidColorBrush(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb)); b.Freeze(); return b; }
        public static readonly FontFamily IKONE = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        public static readonly FontFamily NASLOV = new FontFamily("Segoe UI Variable Display, Segoe UI");
        public static readonly Brush BG = B(0xFF1F1F1F), KARTICA = B(0xFF2B2B2B), KARTICA2 = B(0xFF323232);
        public static readonly Brush SIVO = B(0xFFB0B0B0), AKCENT = B(0xFF4CC2FF), ZELENA = B(0xFF3FB950), ZUTA = B(0xFFD29922), CRVENA = B(0xFFF85149);

        public static string Vel(long b)
        {
            double v = b; string[] u = { "B", "KB", "MB", "GB", "TB" }; int i = 0;
            while (v >= 1024 && i < 4) { v /= 1024; i++; }
            return v.ToString(i <= 1 ? "0" : "0.#", CultureInfo.InvariantCulture).Replace('.', ',') + " " + u[i];
        }

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHQueryRecycleBin(string root, ref RB info);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] public static extern int SHEmptyRecycleBin(IntPtr h, string root, uint flags);
        [StructLayout(LayoutKind.Sequential)] public struct RB { public int cb; public long size; public long items; }

        public static void TitleBar(Grid tb, Window w)
        {
            tb.Height = 40; tb.Background = Brushes.Transparent;
            tb.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (e.OriginalSource == tb && e.ButtonState == MouseButtonState.Pressed) w.DragMove(); };
            var x = new Border { Width = 46, Height = 40, HorizontalAlignment = HorizontalAlignment.Right, Background = Brushes.Transparent };
            WindowChrome.SetIsHitTestVisibleInChrome(x, true);
            x.Child = new TextBlock { Text = "\uE8BB", FontFamily = IKONE, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = SIVO };
            x.MouseEnter += delegate { x.Background = B(0xFFC42B1C); };
            x.MouseLeave += delegate { x.Background = Brushes.Transparent; };
            x.MouseLeftButtonUp += delegate { w.Close(); };
            tb.Children.Add(x);
        }

        [DllImport("dwmapi.dll")] public static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
        public static void Tamno(Window w) { try { int v = 1; DwmSetWindowAttribute(new WindowInteropHelper(w).Handle, 20, ref v, 4); } catch { } }
    }

    // ================= ANALIZA DISKOVA =================
    class StavkaCiscenja
    {
        public string Naziv, Opis;
        public List<string> Putanje;
        public bool Kanta;        // Recycle Bin
        public long Velicina;
        public bool Odabran;
        public Border Red; public TextBlock VelTb; public Border Kvadrat;
    }

    class AnalizaProzor : Window
    {
        volatile bool prekid;
        string disk = "C:";
        StackPanel diskRed, ciscenjePanel, folderiPanel;
        TextBlock statusTb, ciscenjeZbir;
        Border ocistiDugme;
        List<StavkaCiscenja> stavke = new List<StavkaCiscenja>();
        string[] diskovi;

        public AnalizaProzor()
        {
            Title = "Analiza diskova";
            Width = 760; Height = 720; MinWidth = 640; MinHeight = 520;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            WindowStyle = WindowStyle.None; Background = Disk.BG; Foreground = Disk.B(0xFFF0F0F0);
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(6), CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0) });
            Loaded += delegate { Disk.Tamno(this); Odaberi(disk); };
            Closing += delegate { prekid = true; };
            try { diskovi = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady).Select(d => d.Name.Substring(0, 2)).ToArray(); }
            catch { diskovi = new[] { "C:" }; }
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

            var zagl = new StackPanel { Margin = new Thickness(26, 2, 26, 14) };
            zagl.Children.Add(new TextBlock { Text = "Analiza diskova", FontFamily = Disk.NASLOV, FontSize = 24, FontWeight = FontWeights.SemiBold });
            diskRed = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
            foreach (var d in diskovi) diskRed.Children.Add(DiskDugme(d));
            zagl.Children.Add(diskRed);
            Grid.SetRow(zagl, 1); root.Children.Add(zagl);

            var skrolSp = new StackPanel { Margin = new Thickness(26, 0, 26, 10) };
            skrolSp.Children.Add(new TextBlock { Text = "Brzo čišćenje", FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 0, 0, 8) });
            ciscenjePanel = new StackPanel(); skrolSp.Children.Add(ciscenjePanel);
            skrolSp.Children.Add(new TextBlock { Text = "Najveći folderi", FontSize = 15, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 16, 0, 8) });
            folderiPanel = new StackPanel(); skrolSp.Children.Add(folderiPanel);
            var skrol = new ScrollViewer { Content = skrolSp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0) };
            Grid.SetRow(skrol, 2); root.Children.Add(skrol);

            var traka = new Border { Background = Disk.B(0xFF171717), BorderBrush = Disk.B(0x14FFFFFF), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(26, 14, 26, 14) };
            var tg = new Grid();
            tg.ColumnDefinitions.Add(new ColumnDefinition()); tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var lijevo = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            ciscenjeZbir = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold };
            statusTb = new TextBlock { FontSize = 12, Foreground = Disk.SIVO, Margin = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            lijevo.Children.Add(ciscenjeZbir); lijevo.Children.Add(statusTb);
            tg.Children.Add(lijevo);
            ocistiDugme = new Border { Background = Disk.AKCENT, CornerRadius = new CornerRadius(6), Padding = new Thickness(22, 9, 22, 9), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
            ocistiDugme.Child = new TextBlock { Text = "Očisti označeno", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Brushes.Black };
            ocistiDugme.MouseLeftButtonUp += delegate { Ocisti(); };
            Grid.SetColumn(ocistiDugme, 1); tg.Children.Add(ocistiDugme);
            traka.Child = tg; Grid.SetRow(traka, 3); root.Children.Add(traka);

            Content = root;
        }

        Border DiskDugme(string d)
        {
            var b = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(16, 7, 16, 7), Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand, BorderThickness = new Thickness(1) };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = "\uEDA2", FontFamily = Disk.IKONE, FontSize = 14, VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = " " + d, FontSize = 13, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });
            b.Child = sp; b.Tag = d;
            b.MouseLeftButtonUp += delegate { Odaberi(d); };
            return b;
        }

        void OznaciDisk()
        {
            foreach (Border b in diskRed.Children)
            {
                bool akt = (string)b.Tag == disk;
                b.Background = akt ? Disk.B(0x224CC2FF) : Disk.KARTICA;
                b.BorderBrush = akt ? Disk.AKCENT : Disk.B(0x1FFFFFFF);
            }
        }

        void Odaberi(string d)
        {
            prekid = true; Thread.Sleep(60); prekid = false;
            disk = d; OznaciDisk();
            PripremiStavke();
            folderiPanel.Children.Clear();
            folderiPanel.Children.Add(new TextBlock { Text = "Skeniram...", FontSize = 12, Foreground = Disk.SIVO, Margin = new Thickness(2, 0, 0, 0) });
            statusTb.Text = "Skeniram " + d + " ...";
            Skeniraj();
        }

        void PripremiStavke()
        {
            stavke.Clear(); ciscenjePanel.Children.Clear();
            string la = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            bool sistem = disk.Equals("C:", StringComparison.OrdinalIgnoreCase);
            if (sistem)
            {
                stavke.Add(new StavkaCiscenja { Naziv = "Privremeni fajlovi", Opis = "Windows i korisnički Temp", Putanje = new List<string> { Path.GetTempPath(), @"C:\Windows\Temp" } });
                stavke.Add(new StavkaCiscenja { Naziv = "Windows Update keš", Opis = "SoftwareDistribution\\Download", Putanje = new List<string> { @"C:\Windows\SoftwareDistribution\Download" } });
                stavke.Add(new StavkaCiscenja { Naziv = "Keš shadera (igre/GPU)", Opis = "D3DSCache, NVIDIA DXCache/GLCache", Putanje = new List<string> { Path.Combine(la, "D3DSCache"), Path.Combine(la, @"NVIDIA\DXCache"), Path.Combine(la, @"NVIDIA\GLCache"), Path.Combine(la, @"NVIDIA Corporation\NV_Cache") } });
                stavke.Add(new StavkaCiscenja { Naziv = "Keš sličica", Opis = "Explorer thumbnail keš", Putanje = new List<string> { Path.Combine(la, @"Microsoft\Windows\Explorer") } });
                stavke.Add(new StavkaCiscenja { Naziv = "Keš web preglednika", Opis = "Chrome, Edge i Firefox keš", Putanje = PreglednikKes(la) });
                stavke.Add(new StavkaCiscenja { Naziv = "Kanta za smeće", Opis = "Trajno prazni kantu", Kanta = true, Putanje = new List<string>() });
            }
            else
            {
                stavke.Add(new StavkaCiscenja { Naziv = "Zaostali Windows instal fajlovi", Opis = disk + "\\$WINDOWS.~TMP i ~BT", Putanje = new List<string> { disk + @"\$WINDOWS.~TMP", disk + @"\$WINDOWS.~BT" } });
                stavke.Add(new StavkaCiscenja { Naziv = "Kanta za smeće (" + disk + ")", Opis = "Trajno prazni kantu na disku", Kanta = true, Putanje = new List<string> { disk + "\\" } });
            }
            foreach (var st in stavke) ciscenjePanel.Children.Add(CiscenjeRed(st));
            OsvjeziZbir();
            RacunajCiscenje();
        }

        // Keš direktoriji Chrome / Edge / Firefox (svi profili).
        static List<string> PreglednikKes(string la)
        {
            var p = new List<string>();
            var baze = new[]
            {
                Path.Combine(la, @"Google\Chrome\User Data"),
                Path.Combine(la, @"Microsoft\Edge\User Data"),
                Path.Combine(la, @"BraveSoftware\Brave-Browser\User Data")
            };
            foreach (var baza in baze)
            {
                try
                {
                    if (!Directory.Exists(baza)) continue;
                    foreach (var prof in Directory.GetDirectories(baza))
                    {
                        string n = Path.GetFileName(prof);
                        if (n == "Default" || n.StartsWith("Profile", StringComparison.OrdinalIgnoreCase))
                        {
                            p.Add(Path.Combine(prof, "Cache"));
                            p.Add(Path.Combine(prof, "Code Cache"));
                            p.Add(Path.Combine(prof, "GPUCache"));
                        }
                    }
                }
                catch { }
            }
            try
            {
                string ff = Path.Combine(la, @"Mozilla\Firefox\Profiles");
                if (Directory.Exists(ff)) foreach (var prof in Directory.GetDirectories(ff)) p.Add(Path.Combine(prof, "cache2"));
            }
            catch { }
            return p;
        }

        Border CiscenjeRed(StavkaCiscenja st)
        {
            var red = new Border { Background = Disk.KARTICA, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(12, 9, 14, 9), Cursor = Cursors.Hand };
            red.Margin = new Thickness(0, 0, 0, 6);
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var kv = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(4), BorderBrush = Disk.B(0x55FFFFFF), BorderThickness = new Thickness(1.5), VerticalAlignment = VerticalAlignment.Center };
            var kvIk = new TextBlock { Text = "\uE73E", FontFamily = Disk.IKONE, FontSize = 12, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
            kv.Child = kvIk; st.Kvadrat = kv; g.Children.Add(kv);
            var sp = new StackPanel { Margin = new Thickness(14, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = st.Naziv, FontSize = 14 });
            sp.Children.Add(new TextBlock { Text = st.Opis, FontSize = 11.5, Foreground = Disk.SIVO, Margin = new Thickness(0, 1, 0, 0) });
            Grid.SetColumn(sp, 1); g.Children.Add(sp);
            st.VelTb = new TextBlock { Text = "...", FontSize = 13, Foreground = Disk.SIVO, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(st.VelTb, 2); g.Children.Add(st.VelTb);
            red.Child = g; st.Red = red;
            red.MouseLeftButtonUp += delegate { st.Odabran = !st.Odabran; OslikajC(st); OsvjeziZbir(); };
            OslikajC(st);
            return red;
        }

        void OslikajC(StavkaCiscenja st)
        {
            var kvIk = (TextBlock)st.Kvadrat.Child;
            if (st.Odabran) { st.Kvadrat.Background = Disk.AKCENT; st.Kvadrat.BorderBrush = Disk.AKCENT; kvIk.Visibility = Visibility.Visible; }
            else { st.Kvadrat.Background = Brushes.Transparent; st.Kvadrat.BorderBrush = Disk.B(0x55FFFFFF); kvIk.Visibility = Visibility.Collapsed; }
        }

        void OsvjeziZbir()
        {
            long z = stavke.Where(x => x.Odabran).Sum(x => x.Velicina);
            ciscenjeZbir.Text = z == 0 ? "Ništa označeno" : "Označeno: " + Disk.Vel(z);
            ocistiDugme.Opacity = z == 0 ? 0.5 : 1.0;
        }

        void RacunajCiscenje()
        {
            var t = new Thread(delegate()
            {
                foreach (var st in stavke)
                {
                    if (prekid) return;
                    long uk = 0;
                    if (st.Kanta)
                    {
                        try { var rb = new Disk.RB(); rb.cb = Marshal.SizeOf(typeof(Disk.RB)); string root = st.Putanje.Count > 0 ? st.Putanje[0] : null; if (Disk.SHQueryRecycleBin(root, ref rb) == 0) uk = rb.size; }
                        catch { }
                    }
                    else foreach (var put in st.Putanje) { if (prekid) return; uk += Velicina(put); }
                    long fuk = uk; var fst = st;
                    Dispatcher.Invoke(new Action(delegate { fst.Velicina = fuk; fst.VelTb.Text = Disk.Vel(fuk); OsvjeziZbir(); }));
                }
            });
            t.IsBackground = true; t.Start();
        }

        void Skeniraj()
        {
            string d = disk;
            var t = new Thread(delegate()
            {
                var rez = new List<KeyValuePair<string, long>>();
                try
                {
                    foreach (var dir in Directory.GetDirectories(d + "\\"))
                    {
                        if (prekid) return;
                        string ime = Path.GetFileName(dir);
                        if (ime.StartsWith("$")) continue;
                        long v = Velicina(dir);
                        if (v > 0) rez.Add(new KeyValuePair<string, long>(dir, v));
                    }
                }
                catch (Exception e) { Sys.Log("sken " + d + ": " + e.Message); }
                if (prekid) return;
                var top = rez.OrderByDescending(k => k.Value).Take(14).ToList();
                long max = top.Count > 0 ? top[0].Value : 1;
                Dispatcher.Invoke(new Action(delegate
                {
                    if (disk != d) return;
                    folderiPanel.Children.Clear();
                    if (top.Count == 0) folderiPanel.Children.Add(new TextBlock { Text = "Nema podataka ili nema pristupa.", FontSize = 12, Foreground = Disk.SIVO, Margin = new Thickness(2, 0, 0, 0) });
                    foreach (var kv in top) folderiPanel.Children.Add(FolderRed(kv.Key, kv.Value, max));
                    statusTb.Text = "Gotovo. Najveći folderi na " + d;
                }));
            });
            t.IsBackground = true; t.Start();
        }

        Border FolderRed(string put, long vel, long max)
        {
            var red = new Border { Background = Disk.KARTICA, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(12, 9, 14, 9), Cursor = Cursors.Hand };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = Path.GetFileName(put), FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis });
            var traka = new Border { Height = 5, CornerRadius = new CornerRadius(3), Background = Disk.B(0x22FFFFFF), Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left, Width = Math.Max(14, 420.0 * vel / max) };
            traka.Background = Disk.AKCENT;
            sp.Children.Add(traka);
            Grid.SetColumn(sp, 0); g.Children.Add(sp);
            g.Children.Add(new TextBlock { Text = Disk.Vel(vel), FontSize = 13, Foreground = Disk.SIVO, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0) });
            var vt = (TextBlock)g.Children[g.Children.Count - 1]; Grid.SetColumn(vt, 1);
            red.Child = g;
            red.MouseLeftButtonUp += delegate { try { Process.Start("explorer.exe", "\"" + put + "\""); } catch { } };
            return red;
        }

        long Velicina(string put)
        {
            long uk = 0;
            try
            {
                if (!Directory.Exists(put)) { try { var fi = new FileInfo(put); return fi.Exists ? fi.Length : 0; } catch { return 0; } }
                var di = new DirectoryInfo(put);
                FileInfo[] fajlovi = null;
                try { fajlovi = di.GetFiles(); } catch { }
                if (fajlovi != null) foreach (var f in fajlovi) { if (prekid) return uk; try { uk += f.Length; } catch { } }
                DirectoryInfo[] poddir = null;
                try { poddir = di.GetDirectories(); } catch { }
                if (poddir != null) foreach (var d in poddir)
                    {
                        if (prekid) return uk;
                        try { if ((d.Attributes & FileAttributes.ReparsePoint) != 0) continue; } catch { continue; }
                        uk += Velicina(d.FullName);
                    }
            }
            catch { }
            return uk;
        }

        void Ocisti()
        {
            var oda = stavke.Where(x => x.Odabran).ToList();
            if (oda.Count == 0) { statusTb.Text = "Prvo označi šta očistiti."; return; }
            long procijenjeno = oda.Sum(x => x.Velicina);
            var r = MessageBox.Show(this, "Obrisati označeno (" + Disk.Vel(procijenjeno) + ")?\nKeševi i Temp se brišu trajno, kanta se prazni.", "Slicura Opti-Machine", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (r != MessageBoxResult.Yes) return;
            ocistiDugme.Opacity = 0.5;
            statusTb.Text = "Čistim...";
            var t = new Thread(delegate()
            {
                long osl = 0;
                foreach (var st in oda)
                {
                    Dispatcher.Invoke(new Action(delegate { statusTb.Text = "Čistim: " + st.Naziv + "..."; }));
                    if (st.Kanta)
                    {
                        try { string root = st.Putanje.Count > 0 ? st.Putanje[0] : null; Disk.SHEmptyRecycleBin(IntPtr.Zero, root, 7); osl += st.Velicina; } catch { }
                    }
                    else foreach (var put in st.Putanje) osl += ObrisiSadrzaj(put);
                    var fst = st;
                    Dispatcher.Invoke(new Action(delegate { fst.Odabran = false; OslikajC(fst); fst.Velicina = 0; fst.VelTb.Text = "0"; }));
                }
                long fosl = osl;
                Dispatcher.Invoke(new Action(delegate
                {
                    statusTb.Text = "Očišćeno — oslobođeno oko " + Disk.Vel(fosl);
                    OsvjeziZbir(); ocistiDugme.Opacity = 1.0;
                    Skeniraj();
                }));
            });
            t.IsBackground = true; t.Start();
        }

        long ObrisiSadrzaj(string folder)
        {
            long osl = 0;
            try
            {
                var di = new DirectoryInfo(folder);
                if (!di.Exists) return 0;
                foreach (var f in di.GetFiles()) { try { long l = f.Length; f.Delete(); osl += l; } catch { } }
                foreach (var d in di.GetDirectories())
                {
                    try { if ((d.Attributes & FileAttributes.ReparsePoint) != 0) continue; } catch { continue; }
                    long l = Velicina(d.FullName);
                    try { d.Delete(true); osl += l; } catch { osl += l - Velicina(d.FullName); }
                }
            }
            catch { }
            return osl;
        }
    }

    // ================= SMART ZDRAVLJE =================
    class SmartProzor : Window
    {
        StackPanel lista;
        TextBlock statusTb;

        public SmartProzor()
        {
            Title = "Zdravlje diskova";
            Width = 640; Height = 640; MinWidth = 520; MinHeight = 440;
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
            var tb = new Grid(); Disk.TitleBar(tb, this); Grid.SetRow(tb, 0); root.Children.Add(tb);
            var zagl = new StackPanel { Margin = new Thickness(26, 2, 26, 12) };
            zagl.Children.Add(new TextBlock { Text = "Zdravlje diskova (SMART)", FontFamily = Disk.NASLOV, FontSize = 24, FontWeight = FontWeights.SemiBold });
            statusTb = new TextBlock { Text = "Čitam podatke...", FontSize = 13, Foreground = Disk.SIVO, Margin = new Thickness(0, 4, 0, 0) };
            zagl.Children.Add(statusTb);
            Grid.SetRow(zagl, 1); root.Children.Add(zagl);
            lista = new StackPanel { Margin = new Thickness(26, 0, 26, 20) };
            var skrol = new ScrollViewer { Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(0, 0, 8, 0) };
            Grid.SetRow(skrol, 2); root.Children.Add(skrol);
            Content = root;
        }

        void Ucitaj()
        {
            var t = new Thread(delegate()
            {
                string ps = "Get-PhysicalDisk | ForEach-Object { $rc=$_|Get-StorageReliabilityCounter; \"$($_.DeviceId)|$($_.FriendlyName)|$($_.MediaType)|$($_.HealthStatus)|$([math]::Round($_.Size/1GB))|$($rc.Temperature)|$($rc.PowerOnHours)|$($rc.Wear)|$($rc.ReadErrorsTotal)|$($rc.WriteErrorsTotal)\" }";
                string izlaz = Sys.Pokreni("powershell", "-NoProfile -ExecutionPolicy Bypass -Command \"" + ps + "\"");
                var redovi = izlaz.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Where(r => r.Contains("|")).ToList();
                Dispatcher.Invoke(new Action(delegate
                {
                    lista.Children.Clear();
                    if (redovi.Count == 0) { statusTb.Text = "Nije moguće pročitati SMART podatke."; return; }
                    statusTb.Text = redovi.Count + (redovi.Count == 1 ? " disk" : " diska/diskova") + " pronađeno.";
                    foreach (var r in redovi) lista.Children.Add(Kartica(r.Split('|')));
                }));
            });
            t.IsBackground = true; t.Start();
        }

        Border Kartica(string[] p)
        {
            // 0 Id,1 Name,2 Media,3 Health,4 SizeGB,5 Temp,6 Hours,7 Wear,8 ReadErr,9 WriteErr
            string name = Val(p, 1), media = Val(p, 2), health = Val(p, 3);
            long read = Num(p, 8), write = Num(p, 9), hours = Num(p, 6), temp = Num(p, 5), wear = Num(p, 7);
            bool zdrav = health.Equals("Healthy", StringComparison.OrdinalIgnoreCase) || health == "0";
            bool problem = read > 0 || write > 0 || (!zdrav && health.Length > 0);
            Brush boja = problem ? (zdrav ? Disk.ZUTA : Disk.CRVENA) : Disk.ZELENA;
            if (problem && zdrav) boja = Disk.ZUTA;

            var card = new Border { Background = Disk.KARTICA, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 0, 10), Padding = new Thickness(18, 14, 18, 16) };
            var sp = new StackPanel();
            var top = new Grid();
            top.ColumnDefinitions.Add(new ColumnDefinition());
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var naslov = new StackPanel { Orientation = Orientation.Horizontal };
            naslov.Children.Add(new TextBlock { Text = "\uEDA2", FontFamily = Disk.IKONE, FontSize = 18, Foreground = Disk.AKCENT, VerticalAlignment = VerticalAlignment.Center });
            var nsp = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            nsp.Children.Add(new TextBlock { Text = name.Length > 0 ? name : "Disk " + Val(p, 0), FontSize = 15, FontWeight = FontWeights.SemiBold });
            nsp.Children.Add(new TextBlock { Text = PretvoriMedij(media) + " · " + Val(p, 4) + " GB", FontSize = 12, Foreground = Disk.SIVO, Margin = new Thickness(0, 1, 0, 0) });
            naslov.Children.Add(nsp);
            top.Children.Add(naslov);
            var znacka = new Border { Background = Disk.B(0x22000000), CornerRadius = new CornerRadius(6), Padding = new Thickness(10, 4, 10, 4), VerticalAlignment = VerticalAlignment.Center };
            var zsp = new StackPanel { Orientation = Orientation.Horizontal };
            zsp.Children.Add(new System.Windows.Shapes.Ellipse { Width = 9, Height = 9, Fill = boja, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 7, 0) });
            zsp.Children.Add(new TextBlock { Text = problem ? (zdrav ? "Upozorenje" : (health.Length > 0 ? health : "Problem")) : "Zdrav", FontSize = 12, Foreground = boja, VerticalAlignment = VerticalAlignment.Center });
            znacka.Child = zsp; Grid.SetColumn(znacka, 1); top.Children.Add(znacka);
            sp.Children.Add(top);

            var met = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
            met.Children.Add(Metrika("Temperatura", temp > 0 ? temp + " °C" : "—"));
            met.Children.Add(Metrika("Sati rada", hours > 0 ? hours.ToString("N0", CultureInfo.InvariantCulture) : "—"));
            if (PretvoriMedij(media) == "SSD") met.Children.Add(Metrika("Istrošenost", wear + " %"));
            met.Children.Add(Metrika("Greške čitanja", read.ToString(), read > 0));
            met.Children.Add(Metrika("Greške pisanja", write.ToString(), write > 0));
            sp.Children.Add(met);

            if (read > 0 || write > 0)
                sp.Children.Add(new TextBlock { Text = "Disk prijavljuje greške — preporučen backup podataka.", FontSize = 12, Foreground = Disk.CRVENA, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap });

            card.Child = sp;
            card.BorderBrush = problem ? boja : Disk.B(0x00000000);
            card.BorderThickness = new Thickness(problem ? 1 : 0);
            return card;
        }

        Border Metrika(string naziv, string vrijednost) { return Metrika(naziv, vrijednost, false); }
        Border Metrika(string naziv, string vrijednost, bool lose)
        {
            var b = new Border { Background = Disk.B(0x18FFFFFF), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 10, 10), MinWidth = 120 };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = naziv, FontSize = 11.5, Foreground = Disk.SIVO });
            sp.Children.Add(new TextBlock { Text = vrijednost, FontSize = 17, FontWeight = FontWeights.SemiBold, Foreground = lose ? Disk.CRVENA : Disk.B(0xFFF0F0F0), Margin = new Thickness(0, 3, 0, 0) });
            b.Child = sp;
            return b;
        }

        static string PretvoriMedij(string m)
        {
            if (m == "4" || m.Equals("SSD", StringComparison.OrdinalIgnoreCase)) return "SSD";
            if (m == "3" || m.Equals("HDD", StringComparison.OrdinalIgnoreCase)) return "HDD";
            if (m == "5") return "SCM";
            return m.Length > 0 ? m : "Disk";
        }
        static string Val(string[] p, int i) { return i < p.Length ? p[i].Trim() : ""; }
        static long Num(string[] p, int i) { long v; return long.TryParse(Val(p, i), out v) ? v : 0; }
    }
}
