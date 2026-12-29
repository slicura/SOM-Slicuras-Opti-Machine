// Dodatni alati: instalirani programi, Windows servisi, zakazano gašenje,
// planovi napajanja, test brzine diska, profili optimizacije.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.ServiceProcess;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using Microsoft.Win32;

namespace SOM
{
    // Zajednički izgled dialoga (tamni, bez standardnog okvira).
    static class AlatUI
    {
        public static Grid Okvir(Window w, string naslov, string podnaslov, int brojRedova)
        {
            w.WindowStartupLocation = WindowStartupLocation.CenterOwner;
            w.WindowStyle = WindowStyle.None; w.Background = Disk.BG; w.Foreground = Disk.B(0xFFF0F0F0);
            w.FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            TextOptions.SetTextFormattingMode(w, TextFormattingMode.Display);
            WindowChrome.SetWindowChrome(w, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(6), CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0) });
            w.Loaded += delegate { Disk.Tamno(w); };

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // titlebar
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto }); // zaglavlje
            // zadnji sadržajni red je rastežljiv (star), ostali auto — tako lista/scroll dobije visinu
            for (int i = 0; i < brojRedova; i++) root.RowDefinitions.Add(i == brojRedova - 1 ? new RowDefinition() : new RowDefinition { Height = GridLength.Auto });

            var tb = new Grid(); Disk.TitleBar(tb, w); Grid.SetRow(tb, 0); root.Children.Add(tb);
            var zagl = new StackPanel { Margin = new Thickness(26, 2, 26, 14) };
            zagl.Children.Add(new TextBlock { Text = naslov, FontFamily = Disk.NASLOV, FontSize = 24, FontWeight = FontWeights.SemiBold });
            if (!string.IsNullOrEmpty(podnaslov)) zagl.Children.Add(new TextBlock { Text = podnaslov, FontSize = 12.5, Foreground = Disk.SIVO, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap });
            Grid.SetRow(zagl, 1); root.Children.Add(zagl);
            w.Content = root;
            return root;
        }

        public static Border Dugme(string tekst, Brush bg, Brush fg)
        {
            var b = new Border { Background = bg, CornerRadius = new CornerRadius(6), Padding = new Thickness(16, 8, 16, 8), Cursor = Cursors.Hand };
            b.Child = new TextBlock { Text = tekst, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = fg, HorizontalAlignment = HorizontalAlignment.Center };
            b.MouseEnter += delegate { b.Opacity = 0.85; };
            b.MouseLeave += delegate { b.Opacity = 1; };
            return b;
        }

        public static TextBox Pretraga(string hint)
        {
            var tbx = new TextBox { FontSize = 13, Padding = new Thickness(8, 7, 8, 7), Background = Disk.KARTICA, Foreground = Disk.B(0xFFF0F0F0), BorderBrush = Disk.B(0x22FFFFFF), BorderThickness = new Thickness(1), CaretBrush = Disk.AKCENT };
            return tbx;
        }
    }

    // ================= INSTALIRANI PROGRAMI (#16) =================
    class ProgramInfo { public string Naziv, Izdavac, Verzija, Uninstall, QuietUninstall; public long Vel; }

    class ProgramiProzor : Window
    {
        StackPanel lista; TextBlock status; TextBox pretraga;
        List<ProgramInfo> svi = new List<ProgramInfo>();

        public ProgramiProzor()
        {
            Title = "Instalirani programi";
            Width = 720; Height = 700; MinWidth = 560; MinHeight = 480;
            var root = AlatUI.Okvir(this, "Instalirani programi", "Pregled i deinstalacija programa. Pretraži po imenu.", 2);

            pretraga = AlatUI.Pretraga("Pretraga...");
            pretraga.Margin = new Thickness(26, 0, 26, 10);
            pretraga.TextChanged += delegate { Filtriraj(); };
            Grid.SetRow(pretraga, 2); root.Children.Add(pretraga);

            lista = new StackPanel { Margin = new Thickness(26, 0, 26, 16) };
            var skrol = new ScrollViewer { Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0) };
            Grid.SetRow(skrol, 3); root.Children.Add(skrol);

            status = new TextBlock { Text = "Učitavam...", FontSize = 12, Foreground = Disk.SIVO, Margin = new Thickness(0, 10, 0, 0) };
            lista.Children.Add(status);
            Loaded += delegate { Ucitaj(); };
        }

        void Ucitaj()
        {
            var t = new Thread(delegate()
            {
                var mapa = new Dictionary<string, ProgramInfo>(StringComparer.OrdinalIgnoreCase);
                Citaj(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", mapa);
                Citaj(Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall", mapa);
                Citaj(Registry.CurrentUser, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", mapa);
                var l = mapa.Values.OrderBy(x => x.Naziv, StringComparer.OrdinalIgnoreCase).ToList();
                Dispatcher.Invoke(new Action(delegate() { svi = l; Filtriraj(); }));
            });
            t.IsBackground = true; t.Start();
        }

        static void Citaj(RegistryKey root, string put, Dictionary<string, ProgramInfo> mapa)
        {
            try
            {
                using (var k = root.OpenSubKey(put))
                {
                    if (k == null) return;
                    foreach (var ime in k.GetSubKeyNames())
                    {
                        try
                        {
                            using (var s = k.OpenSubKey(ime))
                            {
                                if (s == null) continue;
                                string naziv = s.GetValue("DisplayName") as string;
                                if (string.IsNullOrEmpty(naziv)) continue;
                                if (Convert.ToInt32(s.GetValue("SystemComponent", 0)) == 1) continue;
                                if (s.GetValue("ParentKeyName") != null) continue;
                                string rt = s.GetValue("ReleaseType") as string;
                                if (rt != null && (rt.IndexOf("Update", StringComparison.OrdinalIgnoreCase) >= 0 || rt.IndexOf("Hotfix", StringComparison.OrdinalIgnoreCase) >= 0)) continue;
                                string unins = s.GetValue("UninstallString") as string;
                                string quiet = s.GetValue("QuietUninstallString") as string;
                                if (string.IsNullOrEmpty(unins) && string.IsNullOrEmpty(quiet)) continue;
                                long vel = 0; try { vel = Convert.ToInt64(s.GetValue("EstimatedSize", 0)) * 1024L; } catch { }
                                if (mapa.ContainsKey(naziv)) continue;
                                mapa[naziv] = new ProgramInfo { Naziv = naziv, Izdavac = s.GetValue("Publisher") as string ?? "", Verzija = s.GetValue("DisplayVersion") as string ?? "", Uninstall = unins, QuietUninstall = quiet, Vel = vel };
                            }
                        }
                        catch { }
                    }
                }
            }
            catch { }
        }

        void Filtriraj()
        {
            lista.Children.Clear();
            string q = (pretraga.Text ?? "").Trim();
            var prikazani = string.IsNullOrEmpty(q) ? svi : svi.Where(x => x.Naziv.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || (x.Izdavac ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            lista.Children.Add(new TextBlock { Text = prikazani.Count + " programa", FontSize = 12, Foreground = Disk.SIVO, Margin = new Thickness(2, 0, 0, 8) });
            foreach (var p in prikazani) lista.Children.Add(Red(p));
        }

        Border Red(ProgramInfo p)
        {
            var red = new Border { Background = Disk.KARTICA, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(14, 10, 14, 10) };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = p.Naziv, FontSize = 14, TextTrimming = TextTrimming.CharacterEllipsis });
            string det = string.Join("  ·  ", new[] { p.Izdavac, p.Verzija, p.Vel > 0 ? Disk.Vel(p.Vel) : "" }.Where(x => !string.IsNullOrEmpty(x)).ToArray());
            sp.Children.Add(new TextBlock { Text = det, FontSize = 11.5, Foreground = Disk.SIVO, Margin = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
            g.Children.Add(sp);
            var dug = AlatUI.Dugme("Deinstaliraj", Disk.B(0xFF3C3C3C), Disk.B(0xFFF0F0F0));
            dug.VerticalAlignment = VerticalAlignment.Center; dug.Margin = new Thickness(12, 0, 0, 0);
            dug.MouseLeftButtonUp += delegate { Deinstaliraj(p); };
            Grid.SetColumn(dug, 1); g.Children.Add(dug);
            red.Child = g;
            return red;
        }

        void Deinstaliraj(ProgramInfo p)
        {
            if (MessageBox.Show(this, "Pokrenuti deinstalaciju za:\n\n" + p.Naziv + " ?", "Deinstalacija", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            try
            {
                string cmd = !string.IsNullOrEmpty(p.QuietUninstall) ? p.QuietUninstall : p.Uninstall;
                var psi = new ProcessStartInfo("cmd.exe", "/c " + cmd) { UseShellExecute = true };
                Process.Start(psi);
            }
            catch (Exception e) { MessageBox.Show(this, "Greška: " + e.Message, "SOM", MessageBoxButton.OK, MessageBoxImage.Warning); }
        }
    }

    // ================= WINDOWS SERVISI (#17) =================
    class ServisInfo { public string Ime, Naziv; public bool Radi; public int Start; }

    class ServisiProzor : Window
    {
        StackPanel lista; TextBox pretraga;
        List<ServisInfo> svi = new List<ServisInfo>();

        public ServisiProzor()
        {
            Title = "Windows servisi";
            Width = 760; Height = 700; MinWidth = 600; MinHeight = 480;
            var root = AlatUI.Okvir(this, "Windows servisi", "Zaustavi ili promijeni način pokretanja servisa. Oprez: ne diraj servise koje ne poznaješ.", 2);

            pretraga = AlatUI.Pretraga("Pretraga...");
            pretraga.Margin = new Thickness(26, 0, 26, 10);
            pretraga.TextChanged += delegate { Filtriraj(); };
            Grid.SetRow(pretraga, 2); root.Children.Add(pretraga);

            lista = new StackPanel { Margin = new Thickness(26, 0, 26, 16) };
            var skrol = new ScrollViewer { Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0) };
            Grid.SetRow(skrol, 3); root.Children.Add(skrol);
            lista.Children.Add(new TextBlock { Text = "Učitavam...", FontSize = 12, Foreground = Disk.SIVO, Margin = new Thickness(0, 10, 0, 0) });
            Loaded += delegate { Ucitaj(); };
        }

        void Ucitaj()
        {
            var t = new Thread(delegate()
            {
                var l = new List<ServisInfo>();
                try
                {
                    foreach (var sc in ServiceController.GetServices())
                    {
                        try
                        {
                            int st = Sys.RegInt(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Services\" + sc.ServiceName, "Start", 3);
                            l.Add(new ServisInfo { Ime = sc.ServiceName, Naziv = sc.DisplayName, Radi = sc.Status == ServiceControllerStatus.Running, Start = st });
                        }
                        catch { }
                    }
                }
                catch (Exception e) { Sys.Log("servisi: " + e.Message); }
                var sorted = l.OrderBy(x => x.Naziv, StringComparer.OrdinalIgnoreCase).ToList();
                Dispatcher.Invoke(new Action(delegate() { svi = sorted; Filtriraj(); }));
            });
            t.IsBackground = true; t.Start();
        }

        void Filtriraj()
        {
            lista.Children.Clear();
            string q = (pretraga.Text ?? "").Trim();
            var p = string.IsNullOrEmpty(q) ? svi : svi.Where(x => (x.Naziv ?? "").IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0 || x.Ime.IndexOf(q, StringComparison.OrdinalIgnoreCase) >= 0).ToList();
            lista.Children.Add(new TextBlock { Text = p.Count + " servisa", FontSize = 12, Foreground = Disk.SIVO, Margin = new Thickness(2, 0, 0, 8) });
            foreach (var s in p) lista.Children.Add(Red(s));
        }

        static string StartTekst(int s) { if (s == 2) return "Automatski"; if (s == 3) return "Ručno"; if (s == 4) return "Onemogućeno"; return "Boot/Sistem"; }

        Border Red(ServisInfo s)
        {
            var red = new Border { Background = Disk.KARTICA, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(14, 10, 14, 10) };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var nl = new StackPanel { Orientation = Orientation.Horizontal };
            var tacka = new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = s.Radi ? Disk.ZELENA : Disk.B(0xFF666666), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            nl.Children.Add(tacka);
            nl.Children.Add(new TextBlock { Text = s.Naziv, FontSize = 13.5, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(nl);
            sp.Children.Add(new TextBlock { Text = s.Ime + "  ·  " + StartTekst(s.Start), FontSize = 11.5, Foreground = Disk.SIVO, Margin = new Thickness(16, 2, 0, 0) });
            g.Children.Add(sp);

            var sd = AlatUI.Dugme(s.Radi ? "Zaustavi" : "Pokreni", Disk.B(0xFF3C3C3C), Disk.B(0xFFF0F0F0));
            sd.VerticalAlignment = VerticalAlignment.Center; sd.Margin = new Thickness(8, 0, 0, 0);
            sd.MouseLeftButtonUp += delegate { StartStop(s); };
            Grid.SetColumn(sd, 1); g.Children.Add(sd);

            var pd = AlatUI.Dugme(s.Start == 4 ? "Omogući" : "Onemogući", Disk.B(0xFF3C3C3C), s.Start == 4 ? Disk.ZELENA : Disk.ZUTA);
            pd.VerticalAlignment = VerticalAlignment.Center; pd.Margin = new Thickness(8, 0, 0, 0);
            pd.MouseLeftButtonUp += delegate { PromijeniStart(s); };
            Grid.SetColumn(pd, 2); g.Children.Add(pd);

            red.Child = g;
            return red;
        }

        void StartStop(ServisInfo s)
        {
            var t = new Thread(delegate()
            {
                try
                {
                    using (var sc = new ServiceController(s.Ime))
                    {
                        if (s.Radi) { sc.Stop(); sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(10)); }
                        else { sc.Start(); sc.WaitForStatus(ServiceControllerStatus.Running, TimeSpan.FromSeconds(10)); }
                    }
                }
                catch (Exception e) { Dispatcher.Invoke(new Action(delegate() { MessageBox.Show(this, "Greška: " + e.Message, "SOM", MessageBoxButton.OK, MessageBoxImage.Warning); })); }
                Dispatcher.Invoke(new Action(delegate() { Ucitaj(); }));
            });
            t.IsBackground = true; t.Start();
        }

        void PromijeniStart(ServisInfo s)
        {
            int novi = s.Start == 4 ? 3 : 4; // onemogući <-> ručno
            try { Sys.Pokreni("sc.exe", "config \"" + s.Ime + "\" start= " + (novi == 4 ? "disabled" : "demand")); }
            catch (Exception e) { Sys.Log("sc config: " + e.Message); }
            Ucitaj();
        }
    }

    // ================= ZAKAZANO GAŠENJE (#24) =================
    class ZakazanoProzor : Window
    {
        TextBlock status;
        public ZakazanoProzor()
        {
            Title = "Zakazano gašenje";
            Width = 460; Height = 440; MinWidth = 380; MinHeight = 380;
            var root = AlatUI.Okvir(this, "Zakazano gašenje", "Zakaži automatsko gašenje ili restart računara.", 1);

            var sp = new StackPanel { Margin = new Thickness(26, 0, 26, 20) };
            int[] min = { 15, 30, 60, 120 };
            foreach (var m in min)
            {
                int mm = m;
                var b = Kartica("Ugasi za " + mm + " min", "");
                b.MouseLeftButtonUp += delegate { Zakazi("/s", mm); };
                sp.Children.Add(b);
            }
            var r = Kartica("Restartuj za 5 min", "");
            r.MouseLeftButtonUp += delegate { Zakazi("/r", 5); };
            sp.Children.Add(r);
            var otk = Kartica("Otkaži zakazano", "");
            otk.MouseLeftButtonUp += delegate { try { Sys.Pokreni("shutdown.exe", "/a"); status.Text = "Zakazano gašenje otkazano."; } catch { } };
            sp.Children.Add(otk);

            status = new TextBlock { FontSize = 12.5, Foreground = Disk.AKCENT, Margin = new Thickness(2, 10, 0, 0), TextWrapping = TextWrapping.Wrap };
            sp.Children.Add(status);
            Grid.SetRow(sp, 2); root.Children.Add(sp);
        }

        Border Kartica(string tekst, string glif)
        {
            var b = new Border { Background = Disk.KARTICA, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(16, 13, 16, 13), Cursor = Cursors.Hand };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = glif, FontFamily = Disk.IKONE, FontSize = 16, Foreground = Disk.AKCENT, VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = tekst, FontSize = 14, Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            b.Child = sp;
            b.MouseEnter += delegate { b.Background = Disk.KARTICA2; };
            b.MouseLeave += delegate { b.Background = Disk.KARTICA; };
            return b;
        }

        void Zakazi(string nacin, int min)
        {
            try { Sys.Pokreni("shutdown.exe", nacin + " /t " + (min * 60) + " /f"); status.Text = (nacin == "/r" ? "Restart" : "Gašenje") + " zakazano za " + min + " min. (Otkaži dugmetom ispod.)"; }
            catch (Exception e) { status.Text = "Greška: " + e.Message; }
        }
    }

    // ================= PLANOVI NAPAJANJA (#14) =================
    class NapajanjeProzor : Window
    {
        StackPanel lista;
        public NapajanjeProzor()
        {
            Title = "Planovi napajanja";
            Width = 480; Height = 420; MinWidth = 400; MinHeight = 320;
            var root = AlatUI.Okvir(this, "Planovi napajanja", "Odaberi aktivni plan napajanja Windowsa.", 1);
            lista = new StackPanel { Margin = new Thickness(26, 0, 26, 20) };
            var skrol = new ScrollViewer { Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0) };
            Grid.SetRow(skrol, 2); root.Children.Add(skrol);
            Loaded += delegate { Ucitaj(); };
        }

        void Ucitaj()
        {
            lista.Children.Clear();
            string izlaz = Sys.Pokreni("powercfg.exe", "/list");
            foreach (var linija in izlaz.Split('\n'))
            {
                int gi = linija.IndexOf("GUID: ");
                if (gi < 0) continue;
                string rest = linija.Substring(gi + 6).Trim();
                int space = rest.IndexOf(' ');
                if (space < 0) continue;
                string guid = rest.Substring(0, space);
                bool aktivan = rest.IndexOf('*') >= 0;
                int o = rest.IndexOf('('); int c = rest.IndexOf(')');
                string naziv = (o >= 0 && c > o) ? rest.Substring(o + 1, c - o - 1) : guid;
                lista.Children.Add(Red(guid, naziv, aktivan));
            }
            if (lista.Children.Count == 0) lista.Children.Add(new TextBlock { Text = "Nije moguće učitati planove.", Foreground = Disk.SIVO, FontSize = 13 });
        }

        Border Red(string guid, string naziv, bool aktivan)
        {
            var red = new Border { Background = aktivan ? Disk.B(0x224CC2FF) : Disk.KARTICA, BorderBrush = aktivan ? Disk.AKCENT : Disk.B(0x1FFFFFFF), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(16, 13, 16, 13), Cursor = Cursors.Hand };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.Children.Add(new TextBlock { Text = naziv, FontSize = 14, VerticalAlignment = VerticalAlignment.Center });
            if (aktivan)
            {
                var ak = new TextBlock { Text = " aktivno", FontFamily = Disk.IKONE, FontSize = 12, Foreground = Disk.AKCENT, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(ak, 1); g.Children.Add(ak);
            }
            red.Child = g;
            red.MouseLeftButtonUp += delegate { Sys.Pokreni("powercfg.exe", "/setactive " + guid); Ucitaj(); };
            return red;
        }
    }

    // ================= TEST BRZINE DISKA (#5) =================
    class DiskBenchProzor : Window
    {
        StackPanel diskRed; TextBlock rezW, rezR, status; Border startBtn;
        string disk = "C:"; string[] diskovi; volatile bool radi;

        public DiskBenchProzor()
        {
            Title = "Brzina diska";
            Width = 520; Height = 460; MinWidth = 440; MinHeight = 380;
            try { diskovi = DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.Fixed && d.IsReady && d.TotalSize > 2L * 1024 * 1024 * 1024).Select(d => d.Name.Substring(0, 2)).ToArray(); } catch { diskovi = new[] { "C:" }; }
            var root = AlatUI.Okvir(this, "Brzina diska", "Sekvencijalni test pisanja i čitanja (~256 MB privremeni fajl).", 1);

            var sp = new StackPanel { Margin = new Thickness(26, 0, 26, 20) };
            diskRed = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
            foreach (var d in diskovi) diskRed.Children.Add(DiskDugme(d));
            sp.Children.Add(diskRed);

            var g = new Grid { Margin = new Thickness(0, 0, 0, 16) };
            g.ColumnDefinitions.Add(new ColumnDefinition()); g.ColumnDefinitions.Add(new ColumnDefinition());
            var wp = new StackPanel();
            wp.Children.Add(new TextBlock { Text = "Pisanje (write)", FontSize = 12, Foreground = Disk.SIVO });
            rezW = new TextBlock { Text = "—", FontSize = 26, FontWeight = FontWeights.SemiBold };
            wp.Children.Add(rezW); g.Children.Add(wp);
            var rp = new StackPanel();
            rp.Children.Add(new TextBlock { Text = "Čitanje (read)", FontSize = 12, Foreground = Disk.SIVO });
            rezR = new TextBlock { Text = "—", FontSize = 26, FontWeight = FontWeights.SemiBold };
            rp.Children.Add(rezR); Grid.SetColumn(rp, 1); g.Children.Add(rp);
            sp.Children.Add(g);

            startBtn = AlatUI.Dugme("Pokreni test", Disk.AKCENT, Disk.B(0xFF07141C));
            startBtn.HorizontalAlignment = HorizontalAlignment.Left;
            startBtn.MouseLeftButtonUp += delegate { Pokreni(); };
            sp.Children.Add(startBtn);
            status = new TextBlock { FontSize = 12, Foreground = Disk.SIVO, Margin = new Thickness(0, 12, 0, 0), TextWrapping = TextWrapping.Wrap };
            sp.Children.Add(status);
            Grid.SetRow(sp, 2); root.Children.Add(sp);
            Oznaci();
        }

        Border DiskDugme(string d)
        {
            var b = new Border { CornerRadius = new CornerRadius(6), Padding = new Thickness(16, 7, 16, 7), Margin = new Thickness(0, 0, 8, 0), Cursor = Cursors.Hand, BorderThickness = new Thickness(1), Tag = d };
            b.Child = new TextBlock { Text = d, FontSize = 13 };
            b.MouseLeftButtonUp += delegate { if (!radi) { disk = d; Oznaci(); } };
            return b;
        }
        void Oznaci()
        {
            foreach (Border b in diskRed.Children)
            {
                bool akt = (string)b.Tag == disk;
                b.Background = akt ? Disk.B(0x224CC2FF) : Disk.KARTICA;
                b.BorderBrush = akt ? Disk.AKCENT : Disk.B(0x1FFFFFFF);
            }
        }

        void Pokreni()
        {
            if (radi) return;
            radi = true; rezW.Text = "—"; rezR.Text = "—"; status.Text = "Testiram pisanje..."; startBtn.Opacity = 0.5;
            string put = disk + "\\som_benchmark.tmp";
            var t = new Thread(delegate()
            {
                try
                {
                    int blok = 4 * 1024 * 1024; int brojeva = 64; // 256 MB
                    byte[] buf = new byte[blok]; new Random().NextBytes(buf);
                    var sw = Stopwatch.StartNew();
                    using (var fs = new FileStream(put, FileMode.Create, FileAccess.Write, FileShare.None, blok, FileOptions.WriteThrough))
                    { for (int i = 0; i < brojeva; i++) fs.Write(buf, 0, blok); fs.Flush(); }
                    sw.Stop();
                    double wmb = (double)(blok * (long)brojeva) / 1048576.0 / (sw.ElapsedMilliseconds / 1000.0);
                    Dispatcher.Invoke(new Action(delegate() { rezW.Text = wmb.ToString("0") + " MB/s"; status.Text = "Testiram čitanje..."; }));

                    sw.Restart();
                    using (var fs = new FileStream(put, FileMode.Open, FileAccess.Read, FileShare.None, blok, FileOptions.SequentialScan))
                    { int r; while ((r = fs.Read(buf, 0, blok)) > 0) { } }
                    sw.Stop();
                    double rmb = (double)(blok * (long)brojeva) / 1048576.0 / (sw.ElapsedMilliseconds / 1000.0);
                    Dispatcher.Invoke(new Action(delegate() { rezR.Text = rmb.ToString("0") + " MB/s"; status.Text = "Gotovo."; }));
                }
                catch (Exception e) { Dispatcher.Invoke(new Action(delegate() { status.Text = "Greška: " + e.Message; })); }
                finally { try { if (File.Exists(put)) File.Delete(put); } catch { } radi = false; Dispatcher.Invoke(new Action(delegate() { startBtn.Opacity = 1; })); }
            });
            t.IsBackground = true; t.Start();
        }
    }

    // ================= PROFILI OPTIMIZACIJE (#21) =================
    class ProfiliProzor : Window
    {
        readonly List<Modul> moduli; readonly Action osvjezi;
        TextBlock status;

        public ProfiliProzor(List<Modul> moduli, Action osvjezi)
        {
            this.moduli = moduli; this.osvjezi = osvjezi;
            Title = "Profili optimizacije";
            Width = 520; Height = 520; MinWidth = 440; MinHeight = 420;
            var root = AlatUI.Okvir(this, "Profili optimizacije", "Jedan klik primijeni skup optimizacija. Možeš ih uvijek pojedinačno mijenjati poslije.", 1);
            var sp = new StackPanel { Margin = new Thickness(26, 0, 26, 20) };
            sp.Children.Add(Kartica("Gaming", "Maksimalne performanse, Game Mode, HAGS uključeni, animacije i pozadinske aplikacije ugašene.", "", "gaming"));
            sp.Children.Add(Kartica("Tiši rad / štednja", "Uravnoteženo napajanje, animacije uključene, Game Bar ugašen.", "", "stednja"));
            sp.Children.Add(Kartica("Maksimalne performanse", "Plan maksimalnih performansi, bez hibernacije, pozadinske aplikacije ugašene.", "", "max"));
            status = new TextBlock { FontSize = 12.5, Foreground = Disk.AKCENT, Margin = new Thickness(2, 6, 0, 0), TextWrapping = TextWrapping.Wrap };
            sp.Children.Add(status);
            Grid.SetRow(sp, 2); root.Children.Add(sp);
        }

        Border Kartica(string naslov, string opis, string glif, string kljuc)
        {
            var b = new Border { Background = Disk.KARTICA, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 0, 10), Padding = new Thickness(16, 14, 16, 14), Cursor = Cursors.Hand };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.Children.Add(new TextBlock { Text = glif, FontFamily = Disk.IKONE, FontSize = 22, Foreground = Disk.AKCENT, VerticalAlignment = VerticalAlignment.Center, Width = 34 });
            var sp = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = naslov, FontSize = 15, FontWeight = FontWeights.SemiBold });
            sp.Children.Add(new TextBlock { Text = opis, FontSize = 12, Foreground = Disk.SIVO, Margin = new Thickness(0, 3, 0, 0), TextWrapping = TextWrapping.Wrap });
            Grid.SetColumn(sp, 1); g.Children.Add(sp);
            b.Child = g;
            b.MouseEnter += delegate { b.Background = Disk.KARTICA2; };
            b.MouseLeave += delegate { b.Background = Disk.KARTICA; };
            b.MouseLeftButtonUp += delegate { Primijeni(naslov, kljuc); };
            return b;
        }

        void Primijeni(string naslov, string kljuc)
        {
            // mapiranje: dio naziva modula -> željeno stanje
            var zelje = new List<KeyValuePair<string, bool>>();
            if (kljuc == "gaming")
            {
                Dodaj(zelje, "Maksimalne performanse", true); Dodaj(zelje, "Game Mode", true); Dodaj(zelje, "HAGS", true);
                Dodaj(zelje, "animacije", true); Dodaj(zelje, "pozadinske", true); Dodaj(zelje, "hibernaciju", true);
            }
            else if (kljuc == "stednja")
            {
                Dodaj(zelje, "Maksimalne performanse", false); Dodaj(zelje, "animacije", false); Dodaj(zelje, "Game Bar", true);
            }
            else if (kljuc == "max")
            {
                Dodaj(zelje, "Maksimalne performanse", true); Dodaj(zelje, "hibernaciju", true); Dodaj(zelje, "pozadinske", true);
            }
            status.Text = "Primjenjujem profil: " + naslov + " ...";
            var t = new Thread(delegate()
            {
                int n = 0;
                foreach (var z in zelje)
                {
                    var m = moduli.OfType<Prekidac>().FirstOrDefault(x => x.Naziv.IndexOf(z.Key, StringComparison.OrdinalIgnoreCase) >= 0);
                    if (m == null) continue;
                    try { if (m.Dostupno() && m.Stanje() != z.Value) { m.Postavi(z.Value); n++; } }
                    catch (Exception e) { Sys.Log("profil " + z.Key + ": " + e.Message); }
                }
                int fn = n;
                Dispatcher.Invoke(new Action(delegate() { status.Text = "Profil „" + naslov + "\" primijenjen (" + fn + " promjena)."; if (osvjezi != null) osvjezi(); }));
            });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
        }

        static void Dodaj(List<KeyValuePair<string, bool>> l, string k, bool v) { l.Add(new KeyValuePair<string, bool>(k, v)); }
    }

    // ================= HISTORIJA PROMJENA (#23) =================
    class HistorijaProzor : Window
    {
        readonly List<Modul> moduli; readonly Action osvjezi;
        StackPanel lista;

        public HistorijaProzor(List<Modul> moduli, Action osvjezi)
        {
            this.moduli = moduli; this.osvjezi = osvjezi;
            Title = "Historija promjena";
            Width = 640; Height = 640; MinWidth = 520; MinHeight = 420;
            var root = AlatUI.Okvir(this, "Historija promjena", "Hronološki popis uključenih/isključenih optimizacija. Dugme Vrati poništava pojedinu promjenu.", 2);

            var alat = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(26, 0, 26, 10) };
            var ocisti = AlatUI.Dugme("Očisti historiju", Disk.B(0xFF3C3C3C), Disk.B(0xFFF0F0F0));
            ocisti.MouseLeftButtonUp += delegate { Istorija.Ocisti(); Ucitaj(); };
            alat.Children.Add(ocisti);
            Grid.SetRow(alat, 2); root.Children.Add(alat);

            lista = new StackPanel { Margin = new Thickness(26, 0, 26, 16) };
            var skrol = new ScrollViewer { Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0) };
            Grid.SetRow(skrol, 3); root.Children.Add(skrol);
            Loaded += delegate { Ucitaj(); };
        }

        void Ucitaj()
        {
            lista.Children.Clear();
            var zapisi = Istorija.Citaj();
            if (zapisi.Count == 0) { lista.Children.Add(new TextBlock { Text = "Još nema zabilježenih promjena.", Foreground = Disk.SIVO, FontSize = 13, Margin = new Thickness(0, 8, 0, 0) }); return; }
            foreach (var r in zapisi) lista.Children.Add(Red(r));
        }

        Border Red(string[] r)
        {
            string vrijeme = r[0], naziv = r[1]; bool stanje = r[2] == "1";
            var red = new Border { Background = Disk.KARTICA, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(14, 10, 14, 10) };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var tacka = new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(5), Background = stanje ? Disk.ZELENA : Disk.B(0xFF888888), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            g.Children.Add(tacka);
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = naziv, FontSize = 13.5, TextTrimming = TextTrimming.CharacterEllipsis });
            sp.Children.Add(new TextBlock { Text = vrijeme + "  ·  " + (stanje ? "uključeno" : "isključeno"), FontSize = 11.5, Foreground = Disk.SIVO, Margin = new Thickness(0, 2, 0, 0) });
            Grid.SetColumn(sp, 1); g.Children.Add(sp);
            var vrati = AlatUI.Dugme("Vrati", Disk.B(0xFF3C3C3C), Disk.AKCENT);
            vrati.VerticalAlignment = VerticalAlignment.Center; vrati.Margin = new Thickness(10, 0, 0, 0);
            vrati.MouseLeftButtonUp += delegate { Vrati(naziv, stanje); };
            Grid.SetColumn(vrati, 2); g.Children.Add(vrati);
            red.Child = g;
            return red;
        }

        void Vrati(string naziv, bool state)
        {
            var m = moduli.OfType<Prekidac>().FirstOrDefault(x => string.Equals(x.Naziv, naziv, StringComparison.OrdinalIgnoreCase));
            if (m == null) { MessageBox.Show(this, "Modul više ne postoji: " + naziv, "SOM", MessageBoxButton.OK, MessageBoxImage.Information); return; }
            bool cilj = !state; // poništi: vrati na stanje prije ove promjene
            var t = new Thread(delegate()
            {
                try { if (m.Dostupno()) m.Postavi(cilj); } catch (Exception e) { Sys.Log("vrati " + naziv + ": " + e.Message); }
                Istorija.Zapisi(naziv, cilj, m.Kategorija);
                Dispatcher.Invoke(new Action(delegate() { Ucitaj(); if (osvjezi != null) osvjezi(); }));
            });
            t.SetApartmentState(ApartmentState.STA); t.IsBackground = true; t.Start();
        }
    }
}
