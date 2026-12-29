// Slicura Opti-Machine (SOM) - lični optimizator Windowsa
// C# 5 / WPF bez XAML-a, jedan exe, radi kao administrator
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
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;

namespace SOM
{
    enum Rizik { Sigurno, Oprez, Visoko }

    // Jedan modul = jedna stavka koju korisnik čekira. Uvijek čita stvarno stanje sistema.
    abstract class Modul
    {
        public string Naziv = "", Opis = "", Glif = "", Kategorija = "";
        public Rizik Rizik = Rizik.Sigurno;
        public bool UPripremi;              // još nije implementirano (kostur)
        public virtual bool Akcija { get { return false; } }
        public virtual string DugmeTekst { get { return "Pokreni"; } }
        public virtual bool Dostupno() { return true; }
        public virtual bool Stanje() { return false; }       // je li optimizacija aktivna
        public virtual void Postavi(bool ukljuci) { }
        public virtual void Izvrsi(Window w) { }
    }

    // Prekidač sa delegatima (čitaj / postavi).
    class Prekidac : Modul
    {
        public Func<bool> Citaj;
        public Action<bool> Primijeni;
        public Func<bool> JeDostupno;
        public override bool Dostupno() { return JeDostupno == null ? true : JeDostupno(); }
        public override bool Stanje() { return Citaj != null && Citaj(); }
        public override void Postavi(bool u) { if (Primijeni != null) Primijeni(u); }
    }

    class Dugme : Modul
    {
        public Action<Window> Radnja;
        string dugmeTekst = "Pokreni";
        public string Tekst { set { dugmeTekst = value; } }
        public override bool Akcija { get { return true; } }
        public override string DugmeTekst { get { return dugmeTekst; } }
        public override void Izvrsi(Window w) { if (Radnja != null) Radnja(w); }
    }

    // ---------------- sistemski pomoćnici ----------------
    static class Sys
    {
        [DllImport("shell32.dll")] static extern void SHChangeNotify(int eventId, uint flags, IntPtr a, IntPtr b);
        [DllImport("user32.dll", CharSet = CharSet.Auto)] static extern int SystemParametersInfo(int action, int param, IntPtr v, int winIni);
        [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Auto)] static extern IntPtr SendMessageTimeout(IntPtr hWnd, int msg, IntPtr w, string l, int flags, int timeout, out IntPtr res);

        public static void Log(string s)
        {
            try { File.AppendAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "som.log"), DateTime.Now.ToString("s") + " " + s + "\r\n"); }
            catch { }
        }

        public static void ObavijestiShell() { SHChangeNotify(0x08000000, 0x1000, IntPtr.Zero, IntPtr.Zero); }

        public static void EmitujPromjenu(string podrucje)
        {
            IntPtr r;
            SendMessageTimeout((IntPtr)0xffff, 0x1A, IntPtr.Zero, podrucje, 2, 2000, out r);
        }

        // --- registry ---
        public static int RegInt(RegistryKey root, string sub, string ime, int def)
        {
            try { using (var k = root.OpenSubKey(sub)) { if (k == null) return def; object o = k.GetValue(ime); return o == null ? def : Convert.ToInt32(o); } }
            catch { return def; }
        }
        public static string RegStr(RegistryKey root, string sub, string ime, string def)
        {
            try { using (var k = root.OpenSubKey(sub)) { if (k == null) return def; object o = k.GetValue(ime); return o == null ? def : o.ToString(); } }
            catch { return def; }
        }
        public static void RegSetInt(RegistryKey root, string sub, string ime, int val)
        {
            using (var k = root.CreateSubKey(sub)) k.SetValue(ime, val, RegistryValueKind.DWord);
        }
        public static void RegDel(RegistryKey root, string sub, string ime)
        {
            try { using (var k = root.OpenSubKey(sub, true)) { if (k != null) k.DeleteValue(ime, false); } } catch { }
        }

        // --- procesi (netsh, powercfg, winget...) ---
        public static string Pokreni(string exe, string args)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                var p = Process.Start(psi);
                string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit(8000);
                return o;
            }
            catch (Exception e) { Log(exe + ": " + e.Message); return ""; }
        }

        // --- animacije prozora (uživo, ne samo registar) ---
        public static void PostaviAnimacije(bool ugasi)
        {
            try
            {
                // ANIMATIONINFO { uint cbSize=8; int iMinAnimate } — minimiziranje/maksimiziranje
                int[] ai = new int[] { 8, ugasi ? 0 : 1 };
                IntPtr p = Marshal.AllocHGlobal(8);
                try { Marshal.Copy(ai, 0, p, 2); SystemParametersInfo(0x0049 /*SPI_SETANIMATION*/, 8, p, 0x01 | 0x02); }
                finally { Marshal.FreeHGlobal(p); }
                // animacije u klijentskoj oblasti (otvaranje/zatvaranje prozora, taskbar, Start...) — „Animation effects"
                SystemParametersInfo(0x1043 /*SPI_SETCLIENTAREAANIMATION*/, 0, (IntPtr)(ugasi ? 0 : 1), 0x01 | 0x02);
            }
            catch { }
        }

        // --- restart Explorer (da promjene taskbara/menija odmah vrijede) ---
        public static void RestartExplorer()
        {
            try
            {
                foreach (var p in Process.GetProcessesByName("explorer")) { try { p.Kill(); } catch { } }
                System.Threading.Thread.Sleep(800);
                if (Process.GetProcessesByName("explorer").Length == 0)
                    try { Process.Start(new ProcessStartInfo("explorer.exe") { UseShellExecute = true }); } catch { }
            }
            catch (Exception e) { Log("restart explorer: " + e.Message); }
        }

        // --- miš akceleracija ---
        public static void PostaviMis(bool bezAkceleracije)
        {
            int[] v = bezAkceleracije ? new int[] { 0, 0, 0 } : new int[] { 6, 10, 1 };
            IntPtr p = Marshal.AllocHGlobal(12);
            try { Marshal.Copy(v, 0, p, 3); SystemParametersInfo(0x0004, 0, p, 0x01 | 0x02); }
            finally { Marshal.FreeHGlobal(p); }
        }
    }

    // ---------------- registar modula ----------------
    static class Moduli
    {
        public static List<Modul> Sve()
        {
            var l = new List<Modul>();

            // ============ IZGLED ============
            l.Add(new Prekidac
            {
                Kategorija = "Izgled", Naziv = "Explorer otvara This PC", Glif = "",
                Opis = "File Explorer se otvara na „This PC\" umjesto na Početnoj.",
                Citaj = delegate { return Sys.RegInt(Registry.CurrentUser, ADV, "LaunchTo", 2) == 1; },
                Primijeni = delegate(bool u) { Sys.RegSetInt(Registry.CurrentUser, ADV, "LaunchTo", u ? 1 : 2); }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Izgled", Naziv = "Prikaži ekstenzije fajlova", Glif = "",
                Opis = "Vidljive ekstenzije (.exe, .txt...) za sve datoteke.",
                Citaj = delegate { return Sys.RegInt(Registry.CurrentUser, ADV, "HideFileExt", 1) == 0; },
                Primijeni = delegate(bool u) { Sys.RegSetInt(Registry.CurrentUser, ADV, "HideFileExt", u ? 0 : 1); Sys.ObavijestiShell(); }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Izgled", Naziv = "Sakrij rezervirane (sistemske) diskove", Glif ="",
                Opis = "Skriva male „System Reserved\"/EFI/Recovery particije (npr. 50 MB) koje su dobile slovo i neupotrebljive su. Otkriva ih automatski.",
                Citaj = delegate
                {
                    int m = RezervisaniBitovi();
                    if (m == 0) return false;
                    return (Sys.RegInt(Registry.CurrentUser, POL, "NoDrives", 0) & m) == m;
                },
                Primijeni = delegate(bool u)
                {
                    int m = RezervisaniBitovi();
                    int cur = Sys.RegInt(Registry.CurrentUser, POL, "NoDrives", 0);
                    cur = u ? (cur | m) : (cur & ~m);
                    if (cur == 0) Sys.RegDel(Registry.CurrentUser, POL, "NoDrives");
                    else Sys.RegSetInt(Registry.CurrentUser, POL, "NoDrives", cur);
                    Sys.ObavijestiShell();
                }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Izgled", Naziv = "Weather / widgeti na taskbaru", Glif = "",
                Opis = "Uklanja dugme za vrijeme i vijesti s taskbara (prebacuje se preko Postavki).", Rizik = Rizik.Oprez,
                Citaj = WidgetiMotor.Stanje,
                Primijeni = WidgetiMotor.Postavi
            });
            l.Add(new Prekidac
            {
                Kategorija = "Izgled", Naziv = "MojStart — custom Start meni", Glif = "", Rizik = Rizik.Oprez,
                Opis = "Naš Start meni: sakriva ikone s desktopa, postavlja autostart i pokreće ga.",
                Citaj = MojStartMotor.Stanje,
                Primijeni = MojStartMotor.Postavi
            });

            l.Add(new Prekidac
            {
                Kategorija = "Izgled", Naziv = "Sakrij pretragu s taskbara", Glif = "",
                Opis = "Potpuno uklanja polje za pretragu s taskbara — nema ni ikonice.",
                Citaj = delegate { return Sys.RegInt(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", 2) == 0; },
                Primijeni = delegate(bool u)
                {
                    Sys.RegSetInt(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search", "SearchboxTaskbarMode", u ? 0 : 2);
                    Sys.EmitujPromjenu("");
                }
            });

            // ============ OPTIMIZACIJA ============
            l.Add(new Prekidac
            {
                Kategorija = "Optimizacija", Naziv = "Ugasi animacije prozora", Glif ="",
                Opis = "Gasi animacije prozora i taskbara. Glatka slova (ClearType) ostaju.", Rizik = Rizik.Oprez,
                Citaj = delegate { return Sys.RegInt(Registry.CurrentUser, @"Control Panel\Desktop\WindowMetrics", "MinAnimate", 1) == 0 && Sys.RegInt(Registry.CurrentUser, ADV, "TaskbarAnimations", 1) == 0; },
                Primijeni = delegate(bool u)
                {
                    using (var k = Registry.CurrentUser.CreateSubKey(@"Control Panel\Desktop\WindowMetrics")) k.SetValue("MinAnimate", u ? "0" : "1", RegistryValueKind.String);
                    Sys.RegSetInt(Registry.CurrentUser, ADV, "TaskbarAnimations", u ? 0 : 1);
                    Sys.PostaviAnimacije(u);
                    Sys.EmitujPromjenu("");
                }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Optimizacija", Naziv = "Isključi ubrzanje miša", Glif = "",
                Opis = "Gasi „Enhance pointer precision\" — tačniji nišan u igrama.",
                Citaj = delegate { return Sys.RegInt(Registry.CurrentUser, @"Control Panel\Mouse", "MouseSpeed", 1) == 0; },
                Primijeni = delegate(bool u)
                {
                    using (var k = Registry.CurrentUser.CreateSubKey(@"Control Panel\Mouse"))
                    {
                        k.SetValue("MouseSpeed", u ? "0" : "1", RegistryValueKind.String);
                        k.SetValue("MouseThreshold1", u ? "0" : "6", RegistryValueKind.String);
                        k.SetValue("MouseThreshold2", u ? "0" : "10", RegistryValueKind.String);
                    }
                    Sys.PostaviMis(u);
                }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Optimizacija", Naziv = "Ugasi Xbox Game Bar snimanje", Glif = "",
                Opis = "Gasi Game Bar i snimanje u pozadini (koristiš NVIDIA Instant Replay).",
                Citaj = delegate { return Sys.RegInt(Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", 1) == 0; },
                Primijeni = delegate(bool u)
                {
                    Sys.RegSetInt(Registry.CurrentUser, @"System\GameConfigStore", "GameDVR_Enabled", u ? 0 : 1);
                    Sys.RegSetInt(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", u ? 0 : 1);
                    Sys.RegSetInt(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", u ? 0 : 1);
                }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Optimizacija", Naziv = "Maksimalne performanse (napajanje)", Glif = "",
                Opis = "Aktivira Ultimate/High Performance plan napajanja.", Rizik = Rizik.Oprez,
                Citaj = delegate
                {
                    string o = Sys.Pokreni("powercfg", "/getactivescheme").ToLowerInvariant();
                    return o.Contains("e9a42b02") || o.Contains("8c5e7fda");
                },
                Primijeni = delegate(bool u)
                {
                    if (u)
                    {
                        Sys.Pokreni("powercfg", "-duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61");
                        string o = Sys.Pokreni("powercfg", "-setactive e9a42b02-d5df-448d-aa00-03f14749eb61");
                        if (o.ToLowerInvariant().Contains("ne") || o.Trim().Length > 0) Sys.Pokreni("powercfg", "-setactive 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
                    }
                    else Sys.Pokreni("powercfg", "-setactive 381b4222-f694-41f0-9685-ff5bb260df2e");
                }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Optimizacija", Naziv = "Boot: svi procesori i sva memorija", Glif = "",
                Opis = "Broj procesora na maksimum + bez ograničenja memorije pri pokretanju (msconfig). Primjenjuje se nakon restarta.", Rizik = Rizik.Oprez,
                Citaj = BootMotor.Stanje,
                Primijeni = BootMotor.Postavi
            });
            l.Add(new Dugme
            {
                Kategorija = "Optimizacija", Naziv = "Analiza diskova", Glif = "",
                Opis = "Skenira disk (C:, F:...) i pokazuje šta zauzima najviše, uz sigurno brisanje keševa i Tempa.",
                Tekst = "Analiziraj",
                Radnja = delegate(Window w) { var a = new AnalizaProzor(); a.Owner = w; a.ShowDialog(); }
            });
            l.Add(new Dugme
            {
                Kategorija = "Razno", Naziv = "Polazni programi (startup)", Glif = "",
                Opis = "Pokaži šta se pokreće s Windowsom i uključi/isključi svaku stavku po želji.",
                Tekst = "Otvori",
                Radnja = delegate(Window w) { var s = new StartupProzor(); s.Owner = w; s.ShowDialog(); }
            });

            l.Add(new Dugme
            {
                Kategorija = "Optimizacija", Naziv = "Profili optimizacije", Glif = "\uE7FC",
                Opis = "Jednim klikom primijeni skup optimizacija: Gaming, Ti\u0161i rad/\u0161tednja ili Maksimalne performanse.",
                Tekst = "Otvori",
                Radnja = delegate(Window w) { var g = w as Glavni; if (g != null) g.OtvoriProfile(); }
            });
            l.Add(new Dugme
            {
                Kategorija = "Optimizacija", Naziv = "Brzina diska (test)", Glif = "\uEDA2",
                Opis = "Sekvencijalni test pisanja i \u010ditanja odabranog diska (~256 MB privremeni fajl), rezultat u MB/s.",
                Tekst = "Testiraj",
                Radnja = delegate(Window w) { var d = new DiskBenchProzor(); d.Owner = w; d.ShowDialog(); }
            });
            l.Add(new Dugme
            {
                Kategorija = "Optimizacija", Naziv = "Planovi napajanja", Glif = "\uE945",
                Opis = "Odaberi aktivni plan napajanja Windowsa (Balansirano, Visoke performanse, \u0160tednja).",
                Tekst = "Otvori",
                Radnja = delegate(Window w) { var n = new NapajanjeProzor(); n.Owner = w; n.ShowDialog(); }
            });
            l.Add(new Dugme
            {
                Kategorija = "Optimizacija", Naziv = "Zakazano ga\u0161enje", Glif = "\uE7E8",
                Opis = "Zaka\u017ei automatsko ga\u0161enje ili restart ra\u010dunara nakon zadanog vremena.",
                Tekst = "Otvori",
                Radnja = delegate(Window w) { var z = new ZakazanoProzor(); z.Owner = w; z.ShowDialog(); }
            });

            // ============ RAZNO ============
            l.Add(new Prekidac
            {
                Kategorija = "Razno", Naziv = "Ugasi Windows Defender", Glif = "",
                Opis = "Trajno gasi Defender (realtime, cloud, zakazani zadaci) + SYSTEM zadatak za Tamper na svakom paljenju.",
                Rizik = Rizik.Visoko,
                Citaj = DefenderMotor.Stanje,
                Primijeni = DefenderMotor.Postavi
            });
            l.Add(new Prekidac
            {
                Kategorija = "Razno", Naziv = "Ugasi Windows Firewall", Glif = "",
                Opis = "Gasi firewall na svim profilima. Pažnja: računar je otvoren prema mreži.",
                Rizik = Rizik.Visoko,
                Citaj = delegate
                {
                    string o = Sys.Pokreni("netsh", "advfirewall show allprofiles state").ToUpperInvariant();
                    int off = 0; foreach (var line in o.Split('\n')) if (line.Contains("STATE") && line.Contains("OFF")) off++;
                    return off >= 3;
                },
                Primijeni = delegate(bool u) { Sys.Pokreni("netsh", "advfirewall set allprofiles state " + (u ? "off" : "on")); }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Razno", Naziv = "Ugasi Windows Update", Glif = "",
                Opis = "Potpuno zaustavlja Windows Update (servisi, police, zakazani zadaci).",
                Rizik = Rizik.Visoko,
                Citaj = UpdateMotor.Stanje,
                Primijeni = UpdateMotor.Postavi
            });
            l.Add(new Dugme
            {
                Kategorija = "Razno", Naziv = "Zdravlje diskova (SMART)", Glif = "",
                Opis = "Provjera SMART stanja diskova. Tvoj F: ima loše sektore — pod prismotrom.",
                Tekst = "Provjeri",
                Radnja = delegate(Window w) { var sp = new SmartProzor(); sp.Owner = w; sp.ShowDialog(); }
            });
            l.Add(new Dugme
            {
                Kategorija = "Razno", Naziv = "Instalirani programi", Glif = "\uECAA",
                Opis = "Pregled svih instaliranih programa s pretragom i deinstalacijom jednim klikom.",
                Tekst = "Otvori",
                Radnja = delegate(Window w) { var pp = new ProgramiProzor(); pp.Owner = w; pp.ShowDialog(); }
            });
            l.Add(new Dugme
            {
                Kategorija = "Razno", Naziv = "Windows servisi", Glif = "\uE9F5",
                Opis = "Pregled servisa: pokreni/zaustavi i omogu\u0107i/onemogu\u0107i pokretanje. Oprez s nepoznatim servisima.",
                Tekst = "Otvori",
                Radnja = delegate(Window w) { var sp = new ServisiProzor(); sp.Owner = w; sp.ShowDialog(); }
            });
            l.Add(new Dugme
            {
                Kategorija = "Razno", Naziv = "Brza instalacija programa", Glif = "",
                Opis = "Označi programe i game launchere pa ih instaliraj jednim klikom (preko winget).",
                Tekst = "Otvori listu",
                Radnja = delegate(Window w) { var ip = new InstalacijaProzor(); ip.Owner = w; ip.ShowDialog(); }
            });

            // ============================================================
            //                    NOVE STAVKE
            // ============================================================

            // ---------- IZGLED ----------
            l.Add(new Prekidac
            {
                Kategorija = "Izgled", Naziv = "Taskbar poravnat lijevo (Win10 stil)", Glif = "",
                Opis = "Ikone taskbara poravnate lijevo umjesto na sredinu.",
                Citaj = delegate { return Sys.RegInt(Registry.CurrentUser, ADV, "TaskbarAl", 1) == 0; },
                Primijeni = delegate(bool u) { Sys.RegSetInt(Registry.CurrentUser, ADV, "TaskbarAl", u ? 0 : 1); Sys.RestartExplorer(); }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Izgled", Naziv = "Manji taskbar", Glif = "",
                Opis = "Smanjuje visinu taskbara. Na najnovijim Win11 buildovima možda nema efekta.", Rizik = Rizik.Oprez,
                Citaj = delegate { return Sys.RegInt(Registry.CurrentUser, ADV, "TaskbarSi", 1) == 0; },
                Primijeni = delegate(bool u) { Sys.RegSetInt(Registry.CurrentUser, ADV, "TaskbarSi", u ? 0 : 1); Sys.RestartExplorer(); }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Izgled", Naziv = "Klasični desni-klik meni (Win10)", Glif = "",
                Opis = "Vraća stari kontekstni meni bez „Show more options\".",
                Citaj = delegate { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32")) return k != null; },
                Primijeni = delegate(bool u)
                {
                    string key = @"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}";
                    if (u) { using (var a = Registry.CurrentUser.CreateSubKey(key + @"\InprocServer32")) a.SetValue("", "", RegistryValueKind.String); }
                    else { try { Registry.CurrentUser.DeleteSubKeyTree(key, false); } catch { } }
                    Sys.RestartExplorer();
                }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Izgled", Naziv = "Taskbar samo na glavnom monitoru", Glif = "",
                Opis = "Ne prikazuje taskbar na dodatnim monitorima.",
                Citaj = delegate { return Sys.RegInt(Registry.CurrentUser, ADV, "MMTaskbarEnabled", 1) == 0; },
                Primijeni = delegate(bool u) { Sys.RegSetInt(Registry.CurrentUser, ADV, "MMTaskbarEnabled", u ? 0 : 1); Sys.RestartExplorer(); }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Izgled", Naziv = "Tamni mod", Glif = "",
                Opis = "Tamna tema za aplikacije i sistem.",
                Citaj = delegate { return Sys.RegInt(Registry.CurrentUser, PERS, "AppsUseLightTheme", 1) == 0; },
                Primijeni = delegate(bool u)
                {
                    Sys.RegSetInt(Registry.CurrentUser, PERS, "AppsUseLightTheme", u ? 0 : 1);
                    Sys.RegSetInt(Registry.CurrentUser, PERS, "SystemUsesLightTheme", u ? 0 : 1);
                    Sys.EmitujPromjenu("ImmersiveColorSet");
                }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Izgled", Naziv = "Prozirnost (taskbar i prozori)", Glif = "",
                Opis = "Uključuje/isključuje efekte prozirnosti u sistemu.",
                Citaj = delegate { return Sys.RegInt(Registry.CurrentUser, PERS, "EnableTransparency", 1) == 1; },
                Primijeni = delegate(bool u) { Sys.RegSetInt(Registry.CurrentUser, PERS, "EnableTransparency", u ? 1 : 0); Sys.EmitujPromjenu("ImmersiveColorSet"); }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Izgled", Naziv = "Ukloni „Preporučeno\" iz Start-a", Glif = "",
                Opis = "Sakriva sekciju preporučenih/nedavnih stavki u Start meniju. Zavisi od verzije Windowsa.", Rizik = Rizik.Oprez,
                Citaj = delegate { return Sys.RegInt(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\Explorer", "HideRecommendedSection", 0) == 1; },
                Primijeni = delegate(bool u)
                {
                    if (u) Sys.RegSetInt(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\Explorer", "HideRecommendedSection", 1);
                    else Sys.RegDel(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\Explorer", "HideRecommendedSection");
                    Sys.RegSetInt(Registry.CurrentUser, ADV, "Start_TrackDocs", u ? 0 : 1);
                    Sys.RestartExplorer();
                }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Izgled", Naziv = "Sakrij Bing iz pretrage", Glif = "",
                Opis = "Uklanja web/Bing prijedloge iz Windows pretrage.",
                Citaj = delegate { return Sys.RegInt(Registry.CurrentUser, @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 0) == 1; },
                Primijeni = delegate(bool u)
                {
                    if (u) Sys.RegSetInt(Registry.CurrentUser, @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1);
                    else Sys.RegDel(Registry.CurrentUser, @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions");
                    Sys.RestartExplorer();
                }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Izgled", Naziv = "Sakrij Task View / Copilot / Chat", Glif = "",
                Opis = "Uklanja dugmad Task View, Copilot i Chat s taskbara.",
                Citaj = delegate { return Sys.RegInt(Registry.CurrentUser, ADV, "ShowTaskViewButton", 1) == 0; },
                Primijeni = delegate(bool u)
                {
                    Sys.RegSetInt(Registry.CurrentUser, ADV, "ShowTaskViewButton", u ? 0 : 1);
                    Sys.RegSetInt(Registry.CurrentUser, ADV, "ShowCopilotButton", u ? 0 : 1);
                    Sys.RegSetInt(Registry.CurrentUser, ADV, "TaskbarMn", u ? 0 : 1);
                    Sys.RestartExplorer();
                }
            });

            // ---------- OPTIMIZACIJA ----------
            l.Add(new Prekidac
            {
                Kategorija = "Optimizacija", Naziv = "Game Mode", Glif = "",
                Opis = "Uključuje Windows Game Mode za bolje performanse u igrama.",
                Citaj = delegate { return Sys.RegInt(Registry.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1) == 1; },
                Primijeni = delegate(bool u)
                {
                    Sys.RegSetInt(Registry.CurrentUser, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", u ? 1 : 0);
                    Sys.RegSetInt(Registry.CurrentUser, @"Software\Microsoft\GameBar", "AllowAutoGameMode", u ? 1 : 0);
                }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Optimizacija", Naziv = "HAGS — hardverski ubrzano GPU raspoređivanje", Glif = "",
                Opis = "Uključuje Hardware-Accelerated GPU Scheduling. Zahtijeva restart računara.", Rizik = Rizik.Oprez,
                Citaj = delegate { return Sys.RegInt(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 1) == 2; },
                Primijeni = delegate(bool u) { Sys.RegSetInt(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", u ? 2 : 1); }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Optimizacija", Naziv = "Isključi pozadinske aplikacije", Glif = "",
                Opis = "Sprječava UWP aplikacije da rade u pozadini (štedi resurse).",
                Citaj = delegate { return Sys.RegInt(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", 0) == 1; },
                Primijeni = delegate(bool u)
                {
                    Sys.RegSetInt(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\BackgroundAccessApplications", "GlobalUserDisabled", u ? 1 : 0);
                    Sys.RegSetInt(Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Search", "BackgroundAppGlobalToggle", u ? 0 : 1);
                }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Optimizacija", Naziv = "Isključi hibernaciju", Glif = "",
                Opis = "Gasi hibernaciju i briše hiberfil.sys — oslobađa nekoliko GB na C:.", Rizik = Rizik.Oprez,
                Citaj = delegate { return Sys.RegInt(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Control\Power", "HibernateEnabled", 1) == 0; },
                Primijeni = delegate(bool u) { Sys.Pokreni("powercfg", "/hibernate " + (u ? "off" : "on")); }
            });

            // ---------- RAZNO: sigurnost/temelj ----------
            l.Add(new Dugme
            {
                Kategorija = "Razno", Naziv = "Napravi System Restore tačku", Glif = "",
                Opis = "Snima trenutno stanje sistema da se možeš vratiti ako nešto krene po zlu.",
                Tekst = "Napravi",
                Radnja = delegate(Window w) { RestoreTacka.Napravi(w); }
            });
            l.Add(new Dugme
            {
                Kategorija = "Razno", Naziv = "Vrati sve na staro", Glif = "",
                Opis = "Isključuje sve uključene optimizacije (vraća sistem u polazno stanje).", Rizik = Rizik.Oprez,
                Tekst = "Vrati sve",
                Radnja = delegate(Window w) { var g = w as Glavni; if (g != null) g.VratiSve(); }
            });
            l.Add(new Dugme
            {
                Kategorija = "Razno", Naziv = "Izvezi postavke", Glif = "",
                Opis = "Snima koje su optimizacije uključene u fajl (za drugi računar/reinstalaciju).",
                Tekst = "Izvezi",
                Radnja = delegate(Window w) { var g = w as Glavni; if (g != null) g.Izvezi(); }
            });
            l.Add(new Dugme
            {
                Kategorija = "Razno", Naziv = "Uvezi postavke", Glif = "",
                Opis = "Učita fajl s postavkama i primijeni iste optimizacije.",
                Tekst = "Uvezi",
                Radnja = delegate(Window w) { var g = w as Glavni; if (g != null) g.Uvezi(); }
            });
            l.Add(new Dugme
            {
                Kategorija = "Razno", Naziv = "Historija promjena", Glif = "\uE81C",
                Opis = "Hronolo\u0161ki popis uklju\u010denih/isklju\u010denih optimizacija s mogu\u0107no\u0161\u0107u vra\u0107anja pojedine promjene.",
                Tekst = "Otvori",
                Radnja = delegate(Window w) { var g = w as Glavni; if (g != null) g.OtvoriHistoriju(); }
            });
            l.Add(new Dugme
            {
                Kategorija = "Razno", Naziv = "A\u017euriraj SOM", Glif = "\uE895",
                Opis = "Provjeri i instaliraj noviju verziju SOM-a iz odabranog foldera. SOM se sam zatvori, a\u017eurira i ponovo otvori.",
                Tekst = "Provjeri",
                Radnja = delegate(Window w) { var g = w as Glavni; if (g != null) g.AzurirajSom(); }
            });
            l.Add(new Dugme
            {
                Kategorija = "Razno", Naziv = "Dnevnik promjena", Glif = "",
                Opis = "Prikaz zapisa svega što je SOM radio (som.log).",
                Tekst = "Otvori",
                Radnja = delegate(Window w) { var lp = new LogProzor(); lp.Owner = w; lp.ShowDialog(); }
            });

            // ---------- RAZNO: privatnost/čišćenje ----------
            l.Add(new Dugme
            {
                Kategorija = "Razno", Naziv = "Ukloni ugrađene aplikacije (debloat)", Glif = "",
                Opis = "Lista predinstaliranih aplikacija (Copilot, Xbox, Teams...) za uklanjanje.",
                Tekst = "Otvori listu",
                Radnja = delegate(Window w) { var dp = new DebloatProzor(); dp.Owner = w; dp.ShowDialog(); }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Razno", Naziv = "Isključi telemetriju", Glif = "",
                Opis = "Gasi DiagTrack i dmwappushservice servise + telemetrijske police.", Rizik = Rizik.Oprez,
                Citaj = TelemetrijaMotor.Stanje,
                Primijeni = TelemetrijaMotor.Postavi
            });
            l.Add(new Prekidac
            {
                Kategorija = "Razno", Naziv = "Isključi reklame i preporuke", Glif = "",
                Opis = "Gasi oglasni ID, „predloženi sadržaj\" i prijedloge aplikacija u sistemu.",
                Citaj = ReklameMotor.Stanje,
                Primijeni = ReklameMotor.Postavi
            });
            l.Add(new Prekidac
            {
                Kategorija = "Razno", Naziv = "Isključi UAC upite", Glif = "",
                Opis = "Admin radnje se izvršavaju bez „Da\" upita. Smanjuje sigurnost — oprez.", Rizik = Rizik.Visoko,
                Citaj = delegate { return Sys.RegInt(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "ConsentPromptBehaviorAdmin", 5) == 0; },
                Primijeni = delegate(bool u) { Sys.RegSetInt(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "ConsentPromptBehaviorAdmin", u ? 0 : 5); }
            });
            l.Add(new Prekidac
            {
                Kategorija = "Razno", Naziv = "Bloker reklama (hosts)", Glif = "",
                Opis = "Dodaje poznate reklamne/telemetrijske domene u hosts fajl (reverzibilno).", Rizik = Rizik.Oprez,
                Citaj = HostsMotor.Stanje,
                Primijeni = HostsMotor.Postavi
            });
            l.Add(new Dugme
            {
                Kategorija = "Razno", Naziv = "Restart Explorer", Glif = "",
                Opis = "Ponovo pokreće Explorer (da promjene taskbara/menija odmah vrijede).",
                Tekst = "Restartuj",
                Radnja = delegate(Window w) { Sys.RestartExplorer(); }
            });

            return l;
        }

        const string ADV = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        const string POL = @"Software\Microsoft\Windows\CurrentVersion\Policies\Explorer";
        const string PERS = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

        // Bitmaska (NoDrives) svih malih rezerviranih/sistemskih fiksnih diskova (<= 1 GB) koji su dobili slovo.
        static int RezervisaniBitovi()
        {
            int maska = 0;
            try
            {
                foreach (var d in System.IO.DriveInfo.GetDrives())
                {
                    try
                    {
                        if (d.DriveType != System.IO.DriveType.Fixed) continue;
                        if (!d.IsReady) continue;
                        long vel = d.TotalSize;
                        if (vel <= 0 || vel > 1073741824L) continue; // > 1 GB = pravi disk, preskoči
                        char slovo = char.ToUpperInvariant(d.Name[0]);
                        int bit = slovo - 'A';
                        if (bit >= 0 && bit < 26) maska |= (1 << bit);
                    }
                    catch { }
                }
            }
            catch { }
            return maska;
        }
    }

    // referenca na jednu sklopivu grupu (za accordion)
    class GrupaUI { public string kljuc; public StackPanel panel; public TextBlock chev; }

    // ---------------- glavni prozor ----------------
    class Glavni : Window
    {
        List<Modul> moduli;
        string[] kategorije = { "Početna", "Izgled", "Optimizacija", "Razno" };
        string[] glifovi = { "", "", "", "" };
        string aktivna = "Početna";
        StackPanel navPanel, sadrzaj;
        TextBlock naslovTb, podnaslovTb, statusTb;
        TextBox pretragaBox;
        ScrollViewer skrol;
        DispatcherTimer statusTimer;
        DispatcherTimer sistemTimer;
        SistemInfo sinfo;
        Dictionary<string, Border> navDugmad = new Dictionary<string, Border>();
        Dictionary<string, bool> grupaStanje = new Dictionary<string, bool>();
        List<GrupaUI> trenutneGrupe = new List<GrupaUI>();

        static SolidColorBrush B(uint argb)
        {
            var b = new SolidColorBrush(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb));
            b.Freeze(); return b;
        }
        static readonly FontFamily IKONE = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        static readonly FontFamily TEKST = new FontFamily("Segoe UI Variable Text, Segoe UI");
        static readonly FontFamily NASLOV = new FontFamily("Segoe UI Variable Display, Segoe UI");
        static readonly Brush BG = B(0xFF1F1F1F), SIDEBG = B(0xFF191919), KARTICA = B(0xFF2B2B2B), KARTICA2 = B(0xFF323232);
        static readonly Brush TEKSTBOJA = B(0xFFF0F0F0), SIVO = B(0xFFB0B0B0), AKCENT = B(0xFF4CC2FF);
        static readonly Brush ZELENA = B(0xFF3FB950), ZUTA = B(0xFFD29922), CRVENA = B(0xFFF85149);

        public Glavni()
        {
            moduli = Moduli.Sve();
            Title = "Slicura Opti-Machine";
            Width = 1040; Height = 700; MinWidth = 820; MinHeight = 560;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            WindowStyle = WindowStyle.None;
            Background = BG;
            FontFamily = TEKST; Foreground = TEKSTBOJA;
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(6), CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0) });
            Izgradi();
            try { Icon = NapraviIkonu(); } catch { }
            Loaded += delegate
            {
                int v = 1; DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref v, 4);
                PrikaziKategoriju("Početna");
                UPrviPlan();
                var t = new System.Threading.Thread(delegate() { try { MojStartMotor.AzurirajAkoTreba(); } catch { } }); t.IsBackground = true; t.Start();
            };
        }

        // Ikona aplikacije (taskbar / Alt+Tab) = isti logo kao u gornjem lijevom uglu: plavi zaobljeni kvadrat + glif.
        ImageSource NapraviIkonu()
        {
            int sz = 64;
            var vis = new DrawingVisual();
            using (var dc = vis.RenderOpen())
            {
                dc.DrawRoundedRectangle(AKCENT, null, new Rect(0, 0, sz, sz), 14, 14);
                var tf = new Typeface(IKONE, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
                var ft = new FormattedText("", CultureInfo.InvariantCulture, FlowDirection.LeftToRight, tf, 36, Brushes.Black);
                dc.DrawText(ft, new Point((sz - ft.Width) / 2, (sz - ft.Height) / 2));
            }
            var rtb = new RenderTargetBitmap(sz, sz, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(vis);
            rtb.Freeze();
            return rtb;
        }

        // Task Scheduler pokreće proces bez prava na prvi plan → ručno forsiramo prozor ispred ostalih.
        void UPrviPlan()
        {
            try
            {
                if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
                IntPtr h = new WindowInteropHelper(this).Handle;
                IntPtr fg = GetForegroundWindow();
                uint pid;
                uint fgThread = GetWindowThreadProcessId(fg, out pid);
                uint mojThread = GetCurrentThreadId();
                if (fgThread != mojThread) AttachThreadInput(fgThread, mojThread, true);
                ShowWindow(h, 5); // SW_SHOW
                BringWindowToTop(h);
                SetForegroundWindow(h);
                if (fgThread != mojThread) AttachThreadInput(fgThread, mojThread, false);
                Activate();
                Topmost = true; Topmost = false;
                Focus();
            }
            catch { }
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] static extern bool BringWindowToTop(IntPtr h);
        [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h, int n);
        [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("kernel32.dll")] static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")] static extern bool AttachThreadInput(uint a, uint b, bool attach);

        void Izgradi()
        {
            var root = new Grid();
            root.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
            root.ColumnDefinitions.Add(new ColumnDefinition());

            // ----- sidebar -----
            var side = new Border { Background = SIDEBG };
            var sideG = new Grid();
            sideG.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            sideG.RowDefinitions.Add(new RowDefinition());
            sideG.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            var logo = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 22, 20, 18) };
            var logoIk = new Border { Width = 34, Height = 34, CornerRadius = new CornerRadius(8), Background = AKCENT };
            logoIk.Child = new TextBlock { Text = "", FontFamily = IKONE, FontSize = 18, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            logo.Children.Add(logoIk);
            var logoTxt = new StackPanel { Margin = new Thickness(12, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            logoTxt.Children.Add(new TextBlock { Text = "slicura's", FontFamily = TEKST, FontSize = 11, Foreground = SIVO });
            logoTxt.Children.Add(new TextBlock { Text = "Opti-Machine", FontFamily = NASLOV, FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, -2, 0, 0) });
            logo.Children.Add(logoTxt);
            Grid.SetRow(logo, 0); sideG.Children.Add(logo);

            navPanel = new StackPanel { Margin = new Thickness(12, 4, 12, 0) };
            for (int i = 0; i < kategorije.Length; i++) navPanel.Children.Add(NavDugme(kategorije[i], glifovi[i]));
            Grid.SetRow(navPanel, 1); sideG.Children.Add(navPanel);

            var adminBox = new Border { Background = B(0x14FFFFFF), CornerRadius = new CornerRadius(8), Margin = new Thickness(14, 0, 14, 16), Padding = new Thickness(12, 10, 12, 10) };
            var adminSp = new StackPanel { Orientation = Orientation.Horizontal };
            adminSp.Children.Add(new TextBlock { Text = "", FontFamily = IKONE, FontSize = 14, Foreground = ZELENA, VerticalAlignment = VerticalAlignment.Center });
            adminSp.Children.Add(new TextBlock { Text = "Administrator", FontSize = 12, Foreground = SIVO, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            adminBox.Child = adminSp;
            Grid.SetRow(adminBox, 2); sideG.Children.Add(adminBox);

            side.Child = sideG;
            Grid.SetColumn(side, 0); root.Children.Add(side);

            // ----- desna strana -----
            var desno = new Grid();
            desno.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            desno.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            desno.RowDefinitions.Add(new RowDefinition());

            // title bar (povlačenje + dugmad)
            var tb = new Grid { Height = 40, Background = Brushes.Transparent };
            tb.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (e.OriginalSource == tb && e.ButtonState == MouseButtonState.Pressed) DragMove(); };
            WindowChrome.SetIsHitTestVisibleInChrome(tb, true);
            // pretraga postavki (#19)
            var pretragaOkvir = new Border { Background = B(0xFF2B2B2B), BorderBrush = B(0x22FFFFFF), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Height = 30, Width = 320, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(32, 0, 0, 0), Padding = new Thickness(10, 0, 8, 0) };
            WindowChrome.SetIsHitTestVisibleInChrome(pretragaOkvir, true);
            var pog = new Grid();
            pog.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            pog.ColumnDefinitions.Add(new ColumnDefinition());
            pog.Children.Add(new TextBlock { Text = "\uE721", FontFamily = IKONE, FontSize = 13, Foreground = SIVO, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            pretragaBox = new TextBox { Background = Brushes.Transparent, Foreground = TEKSTBOJA, BorderThickness = new Thickness(0), FontSize = 13, VerticalContentAlignment = VerticalAlignment.Center, CaretBrush = AKCENT };
            Grid.SetColumn(pretragaBox, 1); pog.Children.Add(pretragaBox);
            var hint = new TextBlock { Text = "Pretra\u017ei postavke...", Foreground = B(0xFF808080), FontSize = 13, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            Grid.SetColumn(hint, 1); pog.Children.Add(hint);
            pretragaBox.TextChanged += delegate { hint.Visibility = string.IsNullOrEmpty(pretragaBox.Text) ? Visibility.Visible : Visibility.Collapsed; Pretrazi(pretragaBox.Text); };
            pretragaOkvir.Child = pog;
            tb.Children.Add(pretragaOkvir);
            var tbDug = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            tbDug.Children.Add(OknoDugme("", false));
            tbDug.Children.Add(OknoDugme("", true));
            tb.Children.Add(tbDug);
            Grid.SetRow(tb, 0); desno.Children.Add(tb);

            // zaglavlje
            var zagl = new StackPanel { Margin = new Thickness(32, 4, 32, 18) };
            naslovTb = new TextBlock { FontFamily = NASLOV, FontSize = 28, FontWeight = FontWeights.SemiBold };
            podnaslovTb = new TextBlock { FontSize = 13, Foreground = SIVO, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap };
            zagl.Children.Add(naslovTb); zagl.Children.Add(podnaslovTb);
            Grid.SetRow(zagl, 1); desno.Children.Add(zagl);

            sadrzaj = new StackPanel { Margin = new Thickness(32, 0, 32, 24) };
            skrol = new ScrollViewer { Content = sadrzaj, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0) };
            Grid.SetRow(skrol, 2); desno.Children.Add(skrol);

            // status toast
            statusTb = new TextBlock { FontSize = 13, Foreground = Brushes.White };
            var statusBox = new Border { Background = B(0xF0303030), CornerRadius = new CornerRadius(8), Padding = new Thickness(18, 10, 18, 10), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 22), Opacity = 0, Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 3, Opacity = 0.4 } };
            statusBox.Child = statusTb; statusBoxRef = statusBox;
            Grid.SetRow(statusBox, 2); desno.Children.Add(statusBox);

            Grid.SetColumn(desno, 1); root.Children.Add(desno);
            Content = root;
        }

        Border statusBoxRef;

        Border NavDugme(string ime, string glif)
        {
            var b = new Border { CornerRadius = new CornerRadius(6), Margin = new Thickness(0, 2, 0, 2), Padding = new Thickness(12, 0, 12, 0), Height = 42, Cursor = Cursors.Hand };
            var sp = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = glif, FontFamily = IKONE, FontSize = 16, Width = 24, VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = ime, FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0) });
            b.Child = sp;
            b.MouseEnter += delegate { if (aktivna != ime) b.Background = B(0x12FFFFFF); };
            b.MouseLeave += delegate { if (aktivna != ime) b.Background = Brushes.Transparent; };
            b.MouseLeftButtonUp += delegate { PrikaziKategoriju(ime); };
            navDugmad[ime] = b;
            return b;
        }

        Border OknoDugme(string glif, bool zatvori)
        {
            var b = new Border { Width = 46, Height = 40, Background = Brushes.Transparent };
            WindowChrome.SetIsHitTestVisibleInChrome(b, true);
            b.Child = new TextBlock { Text = glif, FontFamily = IKONE, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = SIVO };
            b.MouseEnter += delegate { b.Background = zatvori ? B(0xFFC42B1C) : B(0x18FFFFFF); };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.MouseLeftButtonUp += delegate { if (zatvori) Close(); else WindowState = WindowState.Minimized; };
            return b;
        }

        void PrikaziKategoriju(string ime)
        {
            aktivna = ime;
            foreach (var kv in navDugmad)
            {
                bool akt = kv.Key == ime;
                kv.Value.Background = akt ? B(0x1FFFFFFF) : Brushes.Transparent;
                var sp = (StackPanel)kv.Value.Child;
                ((TextBlock)sp.Children[0]).Foreground = akt ? AKCENT : TEKSTBOJA;
            }
            sadrzaj.Children.Clear();
            grupaStanje.Clear(); // svi dropdown meniji zatvoreni pri ulasku u bilo koji tab

            StopSistem();
            if (ime == "Početna") { PrikaziPocetnu(); return; }

            string[] opisi = {
                "", "Taskbar, Start meni, Explorer i sve što mijenja izgled sistema.",
                "Performanse, napajanje, igre i čišćenje diska.",
                "Sigurnost, zaštita, zdravlje diskova i brza instalacija programa."
            };
            naslovTb.Text = ime;
            int idx = Array.IndexOf(kategorije, ime);
            podnaslovTb.Text = idx >= 0 ? opisi[idx] : "";
            podnaslovTb.Visibility = Visibility.Visible;

            // Kad je MojStart uključen, fabričke Start-meni opcije nemaju efekta → sakrij ih (ostaje samo MojStart).
            bool mojStartOn = false;
            if (ime == "Izgled") { try { mojStartOn = MojStartMotor.Stanje(); } catch { mojStartOn = false; } }

            var catModuli = new List<Modul>();
            foreach (var m in moduli)
            {
                if (m.Kategorija != ime) continue;
                if (mojStartOn && GrupaZa(m) == "Start i pretraga" && !Ima(m.Naziv, "MojStart")) continue;
                catModuli.Add(m);
            }
            trenutneGrupe.Clear();
            var red = new List<string>(RedGrupa(ime));
            foreach (var m in catModuli) { string g = GrupaZa(m); if (!red.Contains(g)) red.Add(g); }
            foreach (var gname in red)
            {
                var gm = catModuli.Where(m => GrupaZa(m) == gname).ToList();
                if (gm.Count > 0) DodajGrupu(ime, gname, gm);
            }
            skrol.ScrollToTop();
        }

        void Pretrazi(string q)
        {
            q = (q ?? "").Trim();
            if (q.Length == 0) { PrikaziKategoriju(aktivna); return; }

            StopSistem();
            foreach (var kv in navDugmad)
            {
                kv.Value.Background = Brushes.Transparent;
                var sp0 = (StackPanel)kv.Value.Child;
                ((TextBlock)sp0.Children[0]).Foreground = TEKSTBOJA;
            }
            sadrzaj.Children.Clear();
            naslovTb.Text = "Pretraga";
            podnaslovTb.Text = "Rezultati za: " + q;
            podnaslovTb.Visibility = Visibility.Visible;

            bool mojStartOn = false; try { mojStartOn = MojStartMotor.Stanje(); } catch { }
            var nadjeni = moduli.Where(delegate(Modul m)
            {
                if (mojStartOn && GrupaZa(m) == "Start i pretraga" && !Ima(m.Naziv, "MojStart")) return false;
                return Ima(m.Naziv, q) || Ima(m.Opis, q) || Ima(m.Kategorija, q);
            }).ToList();

            if (nadjeni.Count == 0)
            {
                sadrzaj.Children.Add(new TextBlock { Text = "Nema rezultata.", Foreground = SIVO, FontSize = 14, Margin = new Thickness(2, 6, 0, 0) });
                return;
            }
            sadrzaj.Children.Add(new TextBlock { Text = nadjeni.Count + " rezultata", FontSize = 12, Foreground = SIVO, Margin = new Thickness(2, 0, 0, 10) });
            foreach (var m in nadjeni)
            {
                var kart = Kartica(m);
                var oznaka = new TextBlock { Text = m.Kategorija, FontSize = 11, Foreground = AKCENT, Margin = new Thickness(18, 0, 0, 4) };
                sadrzaj.Children.Add(oznaka);
                sadrzaj.Children.Add(kart);
            }
        }

        static bool Ima(string s, string k) { return (s ?? "").IndexOf(k, StringComparison.OrdinalIgnoreCase) >= 0; }

        static string GrupaZa(Modul m)
        {
            string n = m.Naziv;
            if (m.Kategorija == "Izgled")
            {
                if (Ima(n, "Tamni") || Ima(n, "Prozirnost")) return "Tema i boje";
                if (Ima(n, "askbar") || Ima(n, "Task View") || Ima(n, "widget")) return "Taskbar";
                if (Ima(n, "Start") || Ima(n, "Preporučeno") || Ima(n, "Bing") || Ima(n, "pretrag")) return "Start i pretraga";
                if (Ima(n, "Explorer") || Ima(n, "ekstenzij") || Ima(n, "diskove") || Ima(n, "desni-klik")) return "Explorer i datoteke";
                return "Ostalo";
            }
            if (m.Kategorija == "Optimizacija")
            {
                if (Ima(n, "miš")) return "Miš i unos";
                if (Ima(n, "Game") || Ima(n, "igr") || Ima(n, "HAGS") || Ima(n, "Xbox") || Ima(n, "GPU")) return "Igre i grafika";
                if (Ima(n, "disk") || Ima(n, "hibernaciju") || Ima(n, "Polazni") || Ima(n, "startup")) return "Disk i pokretanje";
                return "Performanse";
            }
            if (m.Kategorija == "Razno")
            {
                if (Ima(n, "Defender") || Ima(n, "Firewall") || Ima(n, "Update") || Ima(n, "UAC")) return "Sigurnost";
                if (Ima(n, "telemetr") || Ima(n, "reklam") || Ima(n, "hosts") || Ima(n, "Bloker")) return "Privatnost";
                if (Ima(n, "Restore") || Ima(n, "Vrati") || Ima(n, "Izvezi") || Ima(n, "Uvezi") || Ima(n, "Dnevnik") || Ima(n, "Historija")) return "Sigurnosna kopija";
                if (Ima(n, "debloat") || Ima(n, "ugrađene") || Ima(n, "Explorer") || Ima(n, "SMART") || Ima(n, "diskova") || Ima(n, "servis") || Ima(n, "Ažuriraj")) return "Održavanje";
                if (Ima(n, "instalacija") || Ima(n, "program")) return "Programi";
                return "Ostalo";
            }
            return "Ostalo";
        }

        static string[] RedGrupa(string kat)
        {
            if (kat == "Izgled") return new[] { "Taskbar", "Start i pretraga", "Explorer i datoteke", "Tema i boje" };
            if (kat == "Optimizacija") return new[] { "Performanse", "Igre i grafika", "Disk i pokretanje", "Miš i unos" };
            if (kat == "Razno") return new[] { "Sigurnost", "Privatnost", "Sigurnosna kopija", "Održavanje", "Programi" };
            return new string[0];
        }

        static string GlifGrupe(string naziv)
        {
            switch (naziv)
            {
                case "Taskbar": return "";
                case "Start i pretraga": return "";
                case "Explorer i datoteke": return "";
                case "Tema i boje": return "";
                case "Performanse": return "";
                case "Igre i grafika": return "";
                case "Disk i pokretanje": return "";
                case "Miš i unos": return "";
                case "Sigurnost": return "";
                case "Privatnost": return "";
                case "Sigurnosna kopija": return "";
                case "Održavanje": return "";
                case "Programi": return "";
                default: return "";
            }
        }

        void DodajGrupu(string kat, string naziv, List<Modul> grupa)
        {
            string kljuc = kat + "/" + naziv;
            bool otvoren; if (!grupaStanje.TryGetValue(kljuc, out otvoren)) otvoren = false;

            var panel = new StackPanel { Margin = new Thickness(18, 2, 0, 14) };
            foreach (var m in grupa) panel.Children.Add(Kartica(m));
            panel.Visibility = otvoren ? Visibility.Visible : Visibility.Collapsed;

            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var ikona = new TextBlock { Text = GlifGrupe(naziv), FontFamily = IKONE, FontSize = 19, Foreground = AKCENT, VerticalAlignment = VerticalAlignment.Center, Width = 30, TextAlignment = TextAlignment.Center };
            g.Children.Add(ikona);
            var mid = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            mid.Children.Add(new TextBlock { Text = naziv, FontSize = 16, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            mid.Children.Add(new TextBlock { Text = grupa.Count + " stavki", FontSize = 12, Foreground = SIVO, Margin = new Thickness(10, 2, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            Grid.SetColumn(mid, 1); g.Children.Add(mid);
            var chev = new TextBlock { Text = otvoren ? "" : "", FontFamily = IKONE, FontSize = 12, Foreground = SIVO, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(chev, 2); g.Children.Add(chev);

            var hdr = new Border { Background = KARTICA, CornerRadius = new CornerRadius(10), Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(18, 15, 18, 15), Cursor = Cursors.Hand, Child = g };
            hdr.MouseEnter += delegate { hdr.Background = KARTICA2; };
            hdr.MouseLeave += delegate { hdr.Background = KARTICA; };

            var ui = new GrupaUI(); ui.kljuc = kljuc; ui.panel = panel; ui.chev = chev;
            trenutneGrupe.Add(ui);

            hdr.MouseLeftButtonUp += delegate
            {
                bool biloOtvoreno = panel.Visibility == Visibility.Visible;
                // zatvori sve ostale (accordion) da ne bude clutterovano
                foreach (var x in trenutneGrupe) { x.panel.Visibility = Visibility.Collapsed; x.chev.Text = ""; grupaStanje[x.kljuc] = false; }
                if (!biloOtvoreno) { panel.Visibility = Visibility.Visible; chev.Text = ""; grupaStanje[kljuc] = true; AnimirajUlaz(panel); }
            };
            sadrzaj.Children.Add(hdr);
            sadrzaj.Children.Add(panel);
        }

        // Stavke „izlaze" iz drop-downa: redom slide odozdo + fade.
        void AnimirajUlaz(StackPanel panel)
        {
            for (int i = 0; i < panel.Children.Count; i++)
            {
                var fe = panel.Children[i] as FrameworkElement;
                if (fe == null) continue;
                var tt = new TranslateTransform(0, 14);
                fe.RenderTransform = tt;
                fe.Opacity = 0;
                var kad = TimeSpan.FromMilliseconds(i * 45);
                var slide = new DoubleAnimation(14, 0, TimeSpan.FromMilliseconds(230)) { BeginTime = kad, EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } };
                var fade = new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(200)) { BeginTime = kad };
                tt.BeginAnimation(TranslateTransform.YProperty, slide);
                fe.BeginAnimation(OpacityProperty, fade);
            }
        }

        void PrikaziPocetnu()
        {
            // idempotentno: očisti sadržaj i zaustavi stari timer (poziva se i iz PrikaziKategoriju i iz „Prilagodi prikaz")
            sadrzaj.Children.Clear();
            StopSistem();

            naslovTb.Text = "Dobrodošao, Nedim";
            podnaslovTb.Text = "Pregled sistema, performansi i brzine interneta.";
            podnaslovTb.Visibility = Visibility.Visible;

            pregrijBaner = new Border { Background = B(0x33F85149), BorderBrush = CRVENA, BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 10, 14, 10), Margin = new Thickness(0, 0, 0, 12), Visibility = Visibility.Collapsed };
            var pbsp = new StackPanel { Orientation = Orientation.Horizontal };
            pbsp.Children.Add(new TextBlock { Text = "", FontFamily = IKONE, FontSize = 16, Foreground = CRVENA, VerticalAlignment = VerticalAlignment.Center });
            pregrijTekst = new TextBlock { FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = B(0xFFFFC9C4), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            pbsp.Children.Add(pregrijTekst);
            pregrijBaner.Child = pbsp;
            sadrzaj.Children.Add(pregrijBaner);

            var wrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
            wrap.Children.Add(InfoKartica("", "Windows", OsVerzija()));
            wrap.Children.Add(InfoKartica("", "Prava", "Administrator"));
            int aktivnih = moduli.Count(m => !m.Akcija && !m.UPripremi && Sigurno(m));
            wrap.Children.Add(InfoKartica("", "Aktivnih optimizacija", aktivnih + " / " + moduli.Count(m => !m.Akcija && !m.UPripremi)));
            sadrzaj.Children.Add(wrap);

            var phdr = new Grid { Margin = new Thickness(2, 10, 2, 8) };
            phdr.ColumnDefinitions.Add(new ColumnDefinition());
            phdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            phdr.Children.Add(new TextBlock { Text = "Performanse", FontSize = 17, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            var pril = DugmeMala("\uE713", "Prilagodi prikaz");
            pril.MouseLeftButtonUp += delegate { var pp = new PrilagodiProzor(UcitajTiles()); pp.Owner = this; if (pp.ShowDialog() == true) PrikaziPocetnu(); };
            Grid.SetColumn(pril, 1); phdr.Children.Add(pril);
            sadrzaj.Children.Add(phdr);

            pocetnaVrijednosti = new Dictionary<string, TextBlock>();
            var tiles = UcitajTiles();
            if (tiles.Count == 0)
            {
                sadrzaj.Children.Add(new TextBlock { Text = "Nema odabranih stavki \u2014 klikni Prilagodi prikaz.", Foreground = SIVO, FontSize = 13, Margin = new Thickness(2, 4, 0, 8) });
            }
            else
            {
                foreach (var kat in Tiles.Kategorije)
                {
                    var uKat = tiles.Where(delegate(string t) { return Tiles.Kat(t) == kat; }).ToList();
                    if (uKat.Count == 0) continue;
                    sadrzaj.Children.Add(new TextBlock { Text = Tiles.KatLabela(kat), FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = SIVO, Margin = new Thickness(2, 10, 0, 8) });
                    var tw = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
                    foreach (var key in uKat)
                    {
                        if (key == "diskc")
                        {
                            // kategorija Diskovi: po jedna pločica za svaki spojeni (fiksni, >2GB) disk
                            foreach (var slovo in FiksniDiskovi())
                            {
                                var vd = ZivaVrijednost();
                                pocetnaVrijednosti["disk:" + slovo] = vd;
                                tw.Children.Add(ZivaKartica(Tiles.Glif("diskc"), "Disk " + slovo, vd));
                            }
                            continue;
                        }
                        var v = ZivaVrijednost();
                        pocetnaVrijednosti[key] = v;
                        tw.Children.Add(ZivaKartica(Tiles.Glif(key), Tiles.Labela(key), v));
                    }
                    sadrzaj.Children.Add(tw);
                }
            }

            sadrzaj.Children.Add(InternetKartica());

            sadrzaj.Children.Add(new TextBlock { Text = "Specifikacije", FontSize = 17, FontWeight = FontWeights.SemiBold, Margin = new Thickness(2, 14, 0, 8) });
            var card = new Border { Background = KARTICA, CornerRadius = new CornerRadius(10), Padding = new Thickness(18, 8, 18, 8) };
            var sp2 = new StackPanel();
            sp2.Children.Add(new TextBlock { Text = "Učitavam...", FontSize = 13, Foreground = SIVO, Margin = new Thickness(0, 10, 0, 10) });
            card.Child = sp2; sadrzaj.Children.Add(card);
            var th = new Thread(delegate()
            {
                var specs = SistemInfo.Specs();
                Dispatcher.Invoke(new Action(delegate()
                {
                    sp2.Children.Clear();
                    for (int i = 0; i < specs.Count; i++)
                    {
                        var row = new Grid { Margin = new Thickness(0, 9, 0, 9) };
                        row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(150) });
                        row.ColumnDefinitions.Add(new ColumnDefinition());
                        row.Children.Add(new TextBlock { Text = specs[i][0], FontSize = 13, Foreground = SIVO, VerticalAlignment = VerticalAlignment.Center });
                        var vv = new TextBlock { Text = specs[i][1], FontSize = 13.5, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
                        Grid.SetColumn(vv, 1); row.Children.Add(vv);
                        sp2.Children.Add(row);
                        if (i < specs.Count - 1) sp2.Children.Add(new Border { Height = 1, Background = B(0x14FFFFFF) });
                    }
                }));
            });
            th.IsBackground = true; th.Start();

            sinfo = new SistemInfo();
            sistemTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            sistemTimer.Tick += delegate { AzurirajPocetnu(); };
            sistemTimer.Start();
            AzurirajPocetnu();
            skrol.ScrollToTop();
        }

        Dictionary<string, TextBlock> pocetnaVrijednosti = new Dictionary<string, TextBlock>();
        TextBlock netDown, netUp, netStat;
        Border netDugme;
        bool mjerim;
        Border pregrijBaner; TextBlock pregrijTekst;
        const int PRAG_CPU = 90, PRAG_GPU = 87;

        void AzurirajPocetnu()
        {
            if (sinfo == null || pocetnaVrijednosti == null) return;
            try
            {
                foreach (var kv in pocetnaVrijednosti)
                {
                    switch (kv.Key)
                    {
                        case "cpu": kv.Value.Text = Math.Round(sinfo.CpuPct()) + " %"; break;
                        case "cputemp": kv.Value.Text = Hardver.CpuTempTekst(); break;
                        case "ram": { double u, t; sinfo.Ram(out u, out t); kv.Value.Text = u.ToString("0.#") + " / " + t.ToString("0.#") + " GB"; break; }
                        case "gpu": kv.Value.Text = GpuMon.Usage(); break;
                        case "gputemp": kv.Value.Text = GpuMon.Temp(); break;
                        case "vram": kv.Value.Text = GpuMon.Vram(); break;
                        case "diskc": { double f, t; SistemInfo.DiskC(out f, out t); kv.Value.Text = f.ToString("0.#") + " / " + t.ToString("0.#") + " GB"; break; }
                        case "uptime": kv.Value.Text = SistemInfo.Uptime(); break;
                        default:
                            if (kv.Key.StartsWith("disk:"))
                            {
                                try
                                {
                                    var di = new System.IO.DriveInfo(kv.Key.Substring(5));
                                    if (di.IsReady) kv.Value.Text = (di.AvailableFreeSpace / 1073741824.0).ToString("0.#") + " / " + (di.TotalSize / 1073741824.0).ToString("0.#") + " GB";
                                    else kv.Value.Text = "nedostupno";
                                }
                                catch { kv.Value.Text = "—"; }
                            }
                            break;
                    }
                }
                ProvjeriPregrijavanje();
            }
            catch { }
        }

        void ProvjeriPregrijavanje()
        {
            if (pregrijBaner == null) return;
            int ct = Hardver.CpuTemp();
            int gt = GpuMon.TempRaw();
            var vruce = new List<string>();
            if (ct >= PRAG_CPU) vruce.Add("CPU " + ct + "°C");
            if (gt >= PRAG_GPU) vruce.Add("GPU " + gt + "°C");
            if (vruce.Count > 0)
            {
                pregrijTekst.Text = "Upozorenje: visoka temperatura — " + string.Join(", ", vruce.ToArray()) + ". Provjeri hlađenje i opterećenje.";
                pregrijBaner.Visibility = Visibility.Visible;
            }
            else pregrijBaner.Visibility = Visibility.Collapsed;
        }

        static List<string> FiksniDiskovi()
        {
            var l = new List<string>();
            try
            {
                foreach (var d in System.IO.DriveInfo.GetDrives())
                    if (d.DriveType == System.IO.DriveType.Fixed && d.IsReady && d.TotalSize > 2L * 1024 * 1024 * 1024)
                        l.Add(d.Name.Substring(0, 2));
            }
            catch { }
            if (l.Count == 0) l.Add("C:");
            return l;
        }

        List<string> UcitajTiles()
        {
            string s = Sys.RegStr(Registry.CurrentUser, @"Software\SOM", "PocetnaTiles", "cpu,ram,diskc");
            var l = new List<string>();
            foreach (var k in s.Split(','))
            {
                string t = k.Trim();
                if (t.Length > 0 && Array.IndexOf(Tiles.Svi, t) >= 0 && !l.Contains(t)) l.Add(t);
            }
            return l;
        }

        Border DugmeMala(string glif, string tekst)
        {
            var b = new Border { Background = KARTICA2, BorderBrush = B(0x1FFFFFFF), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(13, 6, 13, 6), Cursor = Cursors.Hand };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = glif, FontFamily = IKONE, FontSize = 13, Foreground = AKCENT, VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = tekst, FontFamily = TEKST, FontSize = 13, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            b.Child = sp;
            b.MouseEnter += delegate { b.Background = B(0xFF3C3C3C); };
            b.MouseLeave += delegate { b.Background = KARTICA2; };
            return b;
        }

        Border InternetKartica()
        {
            netDown = new TextBlock { Text = "—", FontSize = 22, FontWeight = FontWeights.SemiBold };
            netUp = new TextBlock { Text = "—", FontSize = 22, FontWeight = FontWeights.SemiBold };
            netStat = new TextBlock { Text = "Klikni za mjerenje (fast.com)", FontSize = 12, Foreground = SIVO, Margin = new Thickness(0, 6, 0, 0), TextAlignment = TextAlignment.Right };

            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var dp = new StackPanel();
            var dlh = new StackPanel { Orientation = Orientation.Horizontal };
            dlh.Children.Add(new TextBlock { Text = "", FontFamily = IKONE, FontSize = 14, Foreground = AKCENT });
            dlh.Children.Add(new TextBlock { Text = "Download", FontSize = 12, Foreground = SIVO, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            dp.Children.Add(dlh); dp.Children.Add(netDown);
            Grid.SetColumn(dp, 0); g.Children.Add(dp);

            var up = new StackPanel();
            var ulh = new StackPanel { Orientation = Orientation.Horizontal };
            ulh.Children.Add(new TextBlock { Text = "", FontFamily = IKONE, FontSize = 14, Foreground = AKCENT });
            ulh.Children.Add(new TextBlock { Text = "Upload", FontSize = 12, Foreground = SIVO, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            up.Children.Add(ulh); up.Children.Add(netUp);
            Grid.SetColumn(up, 1); g.Children.Add(up);

            var rp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            netDugme = new Border { Background = AKCENT, CornerRadius = new CornerRadius(6), Padding = new Thickness(16, 8, 16, 8), Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Right };
            netDugme.Child = new TextBlock { Text = "Izmjeri brzinu", FontSize = 13, Foreground = B(0xFF07141C), FontWeight = FontWeights.SemiBold };
            netDugme.MouseEnter += delegate { netDugme.Opacity = 0.85; };
            netDugme.MouseLeave += delegate { netDugme.Opacity = 1; };
            netDugme.MouseLeftButtonUp += delegate { IzmjeriBrzinu(); };
            rp.Children.Add(netDugme);
            rp.Children.Add(netStat);
            Grid.SetColumn(rp, 2); g.Children.Add(rp);

            var card = new Border { Background = KARTICA, CornerRadius = new CornerRadius(10), Padding = new Thickness(18, 16, 18, 16), Margin = new Thickness(0, 0, 0, 4) };
            card.Child = g;
            return card;
        }

        void IzmjeriBrzinu()
        {
            if (mjerim) return;
            mjerim = true;
            netDown.Text = "—"; netUp.Text = "—"; netStat.Text = "Pripremam servere...";
            var th = new Thread(delegate()
            {
                try
                {
                    Dispatcher.Invoke(new Action(delegate() { netStat.Text = "Mjerim ping..."; }));
                    int png = BrzinaTest.Ping();
                    string pingTxt = png >= 0 ? "Ping: " + png + " ms" : "Ping: n/a";
                    var mete = BrzinaTest.Mete();
                    if (mete.Count == 0) { Dispatcher.Invoke(new Action(delegate() { netStat.Text = "Greška: nema servera"; })); return; }
                    Dispatcher.Invoke(new Action(delegate() { netStat.Text = pingTxt + " · mjerim download..."; }));
                    double dlv = BrzinaTest.Download(mete, delegate(double mbs) { Dispatcher.Invoke(new Action(delegate() { netDown.Text = mbs.ToString("0.0") + " MB/s"; })); });
                    Dispatcher.Invoke(new Action(delegate() { netDown.Text = dlv.ToString("0.0") + " MB/s"; netStat.Text = pingTxt + " · mjerim upload..."; }));
                    double ulv = BrzinaTest.Upload(mete, delegate(double mbs) { Dispatcher.Invoke(new Action(delegate() { netUp.Text = mbs.ToString("0.0") + " MB/s"; })); });
                    Dispatcher.Invoke(new Action(delegate() { netUp.Text = ulv.ToString("0.0") + " MB/s"; netStat.Text = pingTxt + " · " + DateTime.Now.ToString("HH:mm"); }));
                }
                catch (Exception e) { Sys.Log("brzina: " + e.Message); Dispatcher.Invoke(new Action(delegate() { netStat.Text = "Greška pri mjerenju"; })); }
                finally { mjerim = false; }
            });
            th.IsBackground = true; th.Start();
        }

        Border InfoKartica(string glif, string naslov, string vrijednost)
        {
            var c = new Border { Background = KARTICA, CornerRadius = new CornerRadius(10), Width = 220, Height = 92, Margin = new Thickness(0, 0, 12, 12), Padding = new Thickness(16, 12, 16, 12) };
            var sp = new StackPanel();
            var top = new StackPanel { Orientation = Orientation.Horizontal };
            top.Children.Add(new TextBlock { Text = glif, FontFamily = IKONE, FontSize = 15, Foreground = AKCENT });
            top.Children.Add(new TextBlock { Text = naslov, FontSize = 12, Foreground = SIVO, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(top);
            sp.Children.Add(new TextBlock { Text = vrijednost, FontSize = 18, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis });
            c.Child = sp;
            return c;
        }

        bool Sigurno(Modul m) { try { return m.Stanje(); } catch (Exception e) { Sys.Log("stanje " + m.Naziv + ": " + e.Message); return false; } }

        Border Kartica(Modul m)
        {
            var card = new Border { Background = KARTICA2, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(16, 12, 16, 12), BorderBrush = B(0x0FFFFFFF), BorderThickness = new Thickness(1) };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            g.Children.Add(new TextBlock { Text = m.Glif, FontFamily = IKONE, FontSize = 20, Foreground = AKCENT, VerticalAlignment = VerticalAlignment.Center, Width = 28 });

            var sp = new StackPanel { Margin = new Thickness(16, 0, 16, 0), VerticalAlignment = VerticalAlignment.Center };
            var naslovLine = new StackPanel { Orientation = Orientation.Horizontal };
            naslovLine.Children.Add(new TextBlock { Text = m.Naziv, FontSize = 15, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            if (!string.IsNullOrEmpty(m.Opis)) naslovLine.Children.Add(PomocIkona(m.Opis));
            if (m.Rizik != Rizik.Sigurno) naslovLine.Children.Add(Znacka(m.Rizik));
            if (m.UPripremi) naslovLine.Children.Add(ZnackaTekst("uskoro", B(0x33FFFFFF), SIVO));
            sp.Children.Add(naslovLine);
            Grid.SetColumn(sp, 1); g.Children.Add(sp);

            FrameworkElement kontrola;
            if (m.Akcija) kontrola = AkcijaDugme(m);
            else kontrola = Prekidac(m);
            kontrola.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(kontrola, 2); g.Children.Add(kontrola);

            card.Child = g;
            return card;
        }

        // Mala ikonica upitnika u krugu; na hover prikazuje detaljan opis stavke.
        FrameworkElement PomocIkona(string opis)
        {
            var ik = new TextBlock { Text = "", FontFamily = IKONE, FontSize = 14, Foreground = SIVO, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(7, 1, 0, 0), Cursor = Cursors.Help };
            var sadr = new Border { Background = B(0xFF2B2B2B), BorderBrush = B(0x1FFFFFFF), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8), Padding = new Thickness(14, 11, 14, 11) };
            sadr.Child = new TextBlock { Text = opis, FontFamily = TEKST, FontSize = 12.5, Foreground = TEKSTBOJA, TextWrapping = TextWrapping.Wrap, MaxWidth = 320 };
            var tt = new ToolTip { Content = sadr, Background = Brushes.Transparent, BorderBrush = Brushes.Transparent, Padding = new Thickness(0), HasDropShadow = true, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            ToolTipService.SetInitialShowDelay(ik, 150);
            ToolTipService.SetShowDuration(ik, 60000);
            ik.ToolTip = tt;
            ik.MouseEnter += delegate { ik.Foreground = AKCENT; };
            ik.MouseLeave += delegate { ik.Foreground = SIVO; };
            return ik;
        }

        Border Znacka(Rizik r)
        {
            if (r == Rizik.Oprez) return ZnackaTekst("oprez", B(0x33D29922), ZUTA);
            return ZnackaTekst("rizik", B(0x33F85149), CRVENA);
        }
        Border ZnackaTekst(string t, Brush bg, Brush fg)
        {
            var b = new Border { Background = bg, CornerRadius = new CornerRadius(5), Padding = new Thickness(7, 1, 7, 2), Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            b.Child = new TextBlock { Text = t, FontSize = 11, Foreground = fg };
            return b;
        }

        FrameworkElement AkcijaDugme(Modul m)
        {
            var b = new Border { Background = KARTICA2, BorderBrush = B(0x1FFFFFFF), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(16, 7, 16, 7), Cursor = Cursors.Hand };
            b.Child = new TextBlock { Text = m.DugmeTekst, FontSize = 13 };
            b.MouseEnter += delegate { b.Background = B(0xFF3C3C3C); };
            b.MouseLeave += delegate { b.Background = KARTICA2; };
            b.MouseLeftButtonUp += delegate
            {
                if (m.UPripremi) { Toast(m.Naziv + " — stiže u sljedećoj verziji"); return; }
                try { m.Izvrsi(this); } catch (Exception e) { Toast("Greška: " + e.Message); Sys.Log(e.ToString()); }
            };
            return b;
        }

        FrameworkElement Prekidac(Modul m)
        {
            bool stanje; bool dostupno = true;
            try { dostupno = m.Dostupno(); stanje = dostupno && m.Stanje(); }
            catch (Exception e) { Sys.Log("init " + m.Naziv + ": " + e.Message); stanje = false; }

            var track = new Border { Width = 44, Height = 24, CornerRadius = new CornerRadius(12), Cursor = m.UPripremi ? Cursors.Arrow : Cursors.Hand };
            var thumb = new System.Windows.Shapes.Ellipse { Width = 16, Height = 16, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0) };
            var tt = new TranslateTransform(); thumb.RenderTransform = tt;
            var grid = new Grid(); grid.Children.Add(thumb); track.Child = grid;
            track.Opacity = m.UPripremi ? 0.45 : 1.0;

            Action<bool, bool> oslikaj = delegate(bool on, bool animiraj)
            {
                track.Background = on ? AKCENT : B(0xFF4A4A4A);
                double cilj = on ? 20 : 0;
                if (animiraj) tt.BeginAnimation(TranslateTransform.XProperty, new DoubleAnimation(cilj, TimeSpan.FromMilliseconds(130)) { EasingFunction = new QuadraticEase() });
                else tt.X = cilj;
                thumb.Fill = on ? Brushes.White : B(0xFFD0D0D0);
            };
            oslikaj(stanje, false);

            if (!m.UPripremi)
            {
                track.MouseLeftButtonUp += delegate
                {
                    bool cilj = !(m.Stanje());
                    oslikaj(cilj, true);
                    Toast(m.Naziv + " — radim...");
                    var th = new Thread(delegate()
                    {
                        string greska = null;
                        try { m.Postavi(cilj); } catch (Exception e) { greska = e.Message; Sys.Log(m.Naziv + ": " + e.ToString()); }
                        bool stvarno; try { stvarno = m.Stanje(); } catch { stvarno = cilj; }
                        Dispatcher.Invoke(new Action(delegate
                        {
                            oslikaj(stvarno, true);
                            if (greska != null) Toast("Greška: " + (greska.Length > 90 ? greska.Substring(0, 90) : greska));
                            else if (stvarno == cilj) { Toast(m.Naziv + (cilj ? " — uključeno" : " — isključeno")); Istorija.Zapisi(m.Naziv, cilj, m.Kategorija); }
                            else Toast(m.Naziv + " — nije uspjelo");
                            // MojStart mijenja koje su Start-meni opcije vidljive → osvježi tab
                            if (greska == null && Ima(m.Naziv, "MojStart") && aktivna == "Izgled") PrikaziKategoriju("Izgled");
                        }));
                    });
                    th.SetApartmentState(ApartmentState.STA);
                    th.IsBackground = true;
                    th.Start();
                };
            }
            else
            {
                track.MouseLeftButtonUp += delegate { Toast(m.Naziv + " — motor stiže u sljedećoj verziji"); };
            }
            return track;
        }

        void Toast(string t)
        {
            statusTb.Text = t;
            statusBoxRef.BeginAnimation(OpacityProperty, new DoubleAnimation(1, TimeSpan.FromMilliseconds(140)));
            if (statusTimer != null) statusTimer.Stop();
            statusTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.6) };
            statusTimer.Tick += delegate { statusTimer.Stop(); statusBoxRef.BeginAnimation(OpacityProperty, new DoubleAnimation(0, TimeSpan.FromMilliseconds(300))); };
            statusTimer.Start();
        }

        // ---------------- Sistem tab (uživo) ----------------
        void StopSistem()
        {
            if (sistemTimer != null) { sistemTimer.Stop(); sistemTimer = null; }
            sinfo = null;
        }

        TextBlock ZivaVrijednost() { return new TextBlock { Text = "—", FontSize = 20, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 10, 0, 0) }; }

        Border ZivaKartica(string glif, string naslov, TextBlock vrijednost)
        {
            var c = new Border { Background = KARTICA, CornerRadius = new CornerRadius(10), Width = 180, Height = 92, Margin = new Thickness(0, 0, 12, 12), Padding = new Thickness(16, 12, 16, 12) };
            var sp = new StackPanel();
            var top = new StackPanel { Orientation = Orientation.Horizontal };
            top.Children.Add(new TextBlock { Text = glif, FontFamily = IKONE, FontSize = 15, Foreground = AKCENT });
            top.Children.Add(new TextBlock { Text = naslov, FontSize = 12, Foreground = SIVO, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(top);
            sp.Children.Add(vrijednost);
            c.Child = sp;
            return c;
        }

        public void OtvoriProfile()
        {
            var p = new ProfiliProzor(moduli, delegate() { PrikaziKategoriju(aktivna); });
            p.Owner = this; p.ShowDialog();
        }

        public void OtvoriHistoriju()
        {
            var h = new HistorijaProzor(moduli, delegate() { PrikaziKategoriju(aktivna); });
            h.Owner = this; h.ShowDialog();
        }

        public void AzurirajSom()
        {
            string src = SomUpdate.ImaNoviju();
            if (src == null)
            {
                if (string.IsNullOrEmpty(SomUpdate.Izvor()))
                {
                    var dlg = new OpenFileDialog { Title = "Odaberi noviji SOM.exe (izvor ažuriranja)", Filter = "SOM.exe|SOM.exe|Sve datoteke|*.*" };
                    if (dlg.ShowDialog(this) == true) { SomUpdate.PostaviIzvor(System.IO.Path.GetDirectoryName(dlg.FileName)); AzurirajSom(); }
                    return;
                }
                Toast("Već imaš najnoviju verziju SOM-a.");
                return;
            }
            if (MessageBox.Show(this, "Dostupna je novija verzija SOM-a.\n\nAžurirati sada? SOM će se zatvoriti i ponovo otvoriti.", "Ažuriranje SOM-a", MessageBoxButton.YesNo, MessageBoxImage.Question) == MessageBoxResult.Yes)
            {
                SomUpdate.Azuriraj(src);
                Close();
            }
        }

        // ---------------- Vrati sve / izvoz / uvoz ----------------
        public void VratiSve()
        {
            var prekidaci = moduli.OfType<Prekidac>().Where(p => { try { return p.Dostupno() && p.Stanje(); } catch { return false; } }).ToList();
            if (prekidaci.Count == 0) { Toast("Nema aktivnih optimizacija."); return; }
            if (MessageBox.Show(this, "Isključiti svih " + prekidaci.Count + " aktivnih optimizacija?", "Vrati sve na staro", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            Toast("Vraćam sve...");
            var th = new Thread(delegate()
            {
                foreach (var p in prekidaci) { try { p.Postavi(false); } catch (Exception e) { Sys.Log("vrati " + p.Naziv + ": " + e.Message); } }
                Dispatcher.Invoke(new Action(delegate() { Toast("Vraćeno na staro."); PrikaziKategoriju(aktivna); }));
            });
            th.SetApartmentState(ApartmentState.STA); th.IsBackground = true; th.Start();
        }

        public void Izvezi()
        {
            var dlg = new SaveFileDialog { Title = "Izvezi SOM postavke", Filter = "SOM postavke (*.som)|*.som|Tekst (*.txt)|*.txt", FileName = "som-postavke.som" };
            if (dlg.ShowDialog(this) != true) return;
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("# SOM postavke");
                foreach (var p in moduli.OfType<Prekidac>())
                {
                    bool st; try { st = p.Stanje(); } catch { st = false; }
                    sb.AppendLine(p.Naziv + "=" + (st ? "1" : "0"));
                }
                File.WriteAllText(dlg.FileName, sb.ToString());
                Toast("Postavke izvezene.");
            }
            catch (Exception e) { Toast("Greška: " + e.Message); }
        }

        public void Uvezi()
        {
            var dlg = new OpenFileDialog { Title = "Uvezi SOM postavke", Filter = "SOM postavke (*.som;*.txt)|*.som;*.txt|Svi fajlovi (*.*)|*.*" };
            if (dlg.ShowDialog(this) != true) return;
            Dictionary<string, bool> zelim = new Dictionary<string, bool>();
            try
            {
                foreach (var linija in File.ReadAllLines(dlg.FileName))
                {
                    string t = linija.Trim();
                    if (t.Length == 0 || t.StartsWith("#")) continue;
                    int eq = t.LastIndexOf('=');
                    if (eq <= 0) continue;
                    zelim[t.Substring(0, eq).Trim()] = t.Substring(eq + 1).Trim() == "1";
                }
            }
            catch (Exception e) { Toast("Greška pri čitanju: " + e.Message); return; }
            Toast("Primjenjujem postavke...");
            var th = new Thread(delegate()
            {
                int n = 0;
                foreach (var p in moduli.OfType<Prekidac>())
                {
                    bool cilj;
                    if (!zelim.TryGetValue(p.Naziv, out cilj)) continue;
                    bool trenutno; try { trenutno = p.Stanje(); } catch { trenutno = false; }
                    if (trenutno == cilj) continue;
                    try { p.Postavi(cilj); n++; } catch (Exception e) { Sys.Log("uvoz " + p.Naziv + ": " + e.Message); }
                }
                int br = n;
                Dispatcher.Invoke(new Action(delegate() { Toast("Primijenjeno: " + br + " promjena."); PrikaziKategoriju(aktivna); }));
            });
            th.SetApartmentState(ApartmentState.STA); th.IsBackground = true; th.Start();
        }

        static string OsVerzija()
        {
            try
            {
                string prod = Sys.RegStr(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "ProductName", "Windows");
                int build = Sys.RegInt(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", 0);
                if (build >= 22000) prod = prod.Replace("Windows 10", "Windows 11");
                return prod.Replace("Windows ", "Win ");
            }
            catch { return "Windows"; }
        }
    }

    // trik: Kategorija = "X" postavlja Kategorija polje u inicijalizatoru
    partial class ModulInit { }

    // ---------------- lista programa za instalaciju ----------------
    class ProgramStavka
    {
        public string Naziv, Id, Kategorija;
        public bool Odabran;
        public Border Red;
        public Border Kvadrat;
        public TextBlock StatusIk;
        public Border DeinstDugme;
        public bool Instalirano;
        public ProgramStavka(string kat, string naziv, string id) { Kategorija = kat; Naziv = naziv; Id = id; }
    }

    static class Programi
    {
        public static List<ProgramStavka> Lista()
        {
            var l = new List<ProgramStavka>();
            string k;
            k = "Preglednici";
            l.Add(new ProgramStavka(k, "Brave", "Brave.Brave"));
            l.Add(new ProgramStavka(k, "Google Chrome", "Google.Chrome"));
            l.Add(new ProgramStavka(k, "Mozilla Firefox", "Mozilla.Firefox"));
            k = "Komunikacija";
            l.Add(new ProgramStavka(k, "Discord", "Discord.Discord"));
            l.Add(new ProgramStavka(k, "Telegram", "Telegram.TelegramDesktop"));
            l.Add(new ProgramStavka(k, "Zoom", "Zoom.Zoom"));
            k = "Game launcheri";
            l.Add(new ProgramStavka(k, "Steam", "Valve.Steam"));
            l.Add(new ProgramStavka(k, "Epic Games", "EpicGames.EpicGamesLauncher"));
            l.Add(new ProgramStavka(k, "Ubisoft Connect", "Ubisoft.Connect"));
            l.Add(new ProgramStavka(k, "EA App", "ElectronicArts.EADesktop"));
            l.Add(new ProgramStavka(k, "Battle.net", "Blizzard.BattleNet"));
            l.Add(new ProgramStavka(k, "GOG Galaxy", "GOG.Galaxy"));
            l.Add(new ProgramStavka(k, "Rockstar Launcher", "RockstarGames.Launcher"));
            k = "Multimedija";
            l.Add(new ProgramStavka(k, "Spotify", "Spotify.Spotify"));
            l.Add(new ProgramStavka(k, "VLC", "VideoLAN.VLC"));
            l.Add(new ProgramStavka(k, "OBS Studio", "OBSProject.OBSStudio"));
            k = "Alati";
            l.Add(new ProgramStavka(k, "7-Zip", "7zip.7zip"));
            l.Add(new ProgramStavka(k, "WinRAR", "RARLab.WinRAR"));
            l.Add(new ProgramStavka(k, "Notepad++", "Notepad++.Notepad++"));
            l.Add(new ProgramStavka(k, "qBittorrent", "qBittorrent.qBittorrent"));
            l.Add(new ProgramStavka(k, "Free Download Manager", "SoftDeluxe.FreeDownloadManager"));
            l.Add(new ProgramStavka(k, "VS Code", "Microsoft.VisualStudioCode"));
            l.Add(new ProgramStavka(k, "PowerToys", "Microsoft.PowerToys"));
            l.Add(new ProgramStavka(k, "MSI Afterburner", "Guru3D.Afterburner"));
            l.Add(new ProgramStavka(k, "VC++ Redistributable", "Microsoft.VCRedist.2015+.x64"));
            return l;
        }

        static string wingetPutanja;
        public static string Winget()
        {
            if (wingetPutanja != null) return wingetPutanja;
            string p = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\WindowsApps\winget.exe");
            wingetPutanja = File.Exists(p) ? p : "winget";
            return wingetPutanja;
        }

        public static string PopisInstalacija()
        {
            try
            {
                var psi = new ProcessStartInfo(Winget(), "list --disable-interactivity --accept-source-agreements")
                { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                var p = Process.Start(psi);
                string o = p.StandardOutput.ReadToEnd();
                p.WaitForExit();
                return o.ToLowerInvariant();
            }
            catch (Exception e) { Sys.Log("winget list: " + e.Message); return ""; }
        }

        // 0 = ok, 1 = nije bilo instalirano, 2 = greška
        public static int Deinstaliraj(string id)
        {
            try
            {
                var psi = new ProcessStartInfo(Winget(), "uninstall --id " + id + " -e --silent --disable-interactivity")
                { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                var p = Process.Start(psi);
                string o = (p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd()).ToLowerInvariant();
                p.WaitForExit();
                if (p.ExitCode == 0) return 0;
                if (o.Contains("no installed package") || o.Contains("not installed") || o.Contains("nije prona") || o.Contains("nije inst")) return 1;
                Sys.Log("winget uninstall " + id + " exit " + p.ExitCode);
                return 2;
            }
            catch (Exception e) { Sys.Log("winget uninstall " + id + ": " + e.Message); return 2; }
        }

        // 0 = ok, 1 = već instalirano, 2 = greška
        public static int Instaliraj(string id)
        {
            try
            {
                var psi = new ProcessStartInfo(Winget(), "install --id " + id + " -e --silent --accept-package-agreements --accept-source-agreements --disable-interactivity")
                { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                var p = Process.Start(psi);
                string o = (p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd()).ToLowerInvariant();
                p.WaitForExit();
                if (p.ExitCode == 0) return 0;
                if (o.Contains("already installed") || o.Contains("vec je inst") || o.Contains("no newer") || o.Contains("no applicable") || o.Contains("nije dostupno nijedno")) return 1;
                uint ec = unchecked((uint)p.ExitCode);
                if (ec == 0x8A15002B || ec == 0x8A15010C) return 1; // already installed / no upgrade
                Sys.Log("winget " + id + " exit " + p.ExitCode + " :: " + o.Substring(0, Math.Min(o.Length, 300)));
                return 2;
            }
            catch (Exception e) { Sys.Log("winget " + id + ": " + e.Message); return 2; }
        }
    }

    class InstalacijaProzor : Window
    {
        List<ProgramStavka> programi;
        bool instaliram;
        TextBlock brojTb, statusTb;
        Border instalDugme;
        TextBlock instalTekst;

        static SolidColorBrush B(uint argb) { var b = new SolidColorBrush(Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb)); b.Freeze(); return b; }
        static readonly FontFamily IKONE = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");
        static readonly FontFamily NASLOV = new FontFamily("Segoe UI Variable Display, Segoe UI");
        static readonly Brush BG = B(0xFF1F1F1F), KARTICA = B(0xFF2B2B2B), KARTICA2 = B(0xFF323232);
        static readonly Brush SIVO = B(0xFFB0B0B0), AKCENT = B(0xFF4CC2FF), ZELENA = B(0xFF3FB950), CRVENA = B(0xFFF85149);

        public InstalacijaProzor()
        {
            programi = Programi.Lista();
            Title = "Brza instalacija";
            Width = 640; Height = 680; MinWidth = 520; MinHeight = 480;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            WindowStyle = WindowStyle.None;
            Background = BG; Foreground = B(0xFFF0F0F0);
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(6), CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0) });
            Loaded += delegate { int v = 1; DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, 20, ref v, 4); };
            Izgradi();
            OsvjeziBroj();
            DetektujInstalirane();
        }
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);

        void Izgradi()
        {
            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            // titlebar
            var tb = new Grid { Height = 40, Background = Brushes.Transparent };
            tb.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { if (e.OriginalSource == tb && e.ButtonState == MouseButtonState.Pressed) DragMove(); };
            var x = new Border { Width = 46, Height = 40, HorizontalAlignment = HorizontalAlignment.Right, Background = Brushes.Transparent };
            WindowChrome.SetIsHitTestVisibleInChrome(x, true);
            x.Child = new TextBlock { Text = "", FontFamily = IKONE, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Foreground = SIVO };
            x.MouseEnter += delegate { x.Background = B(0xFFC42B1C); };
            x.MouseLeave += delegate { x.Background = Brushes.Transparent; };
            x.MouseLeftButtonUp += delegate { if (!instaliram) Close(); };
            tb.Children.Add(x);
            Grid.SetRow(tb, 0); root.Children.Add(tb);

            var zagl = new StackPanel { Margin = new Thickness(26, 2, 26, 14) };
            zagl.Children.Add(new TextBlock { Text = "Brza instalacija programa", FontFamily = NASLOV, FontSize = 24, FontWeight = FontWeights.SemiBold });
            zagl.Children.Add(new TextBlock { Text = "Označi što želiš, pa klikni Instaliraj. Preskače već instalirano.", FontSize = 13, Foreground = SIVO, Margin = new Thickness(0, 4, 0, 0) });
            Grid.SetRow(zagl, 1); root.Children.Add(zagl);

            var lista = new StackPanel { Margin = new Thickness(26, 0, 26, 10) };
            string zadnja = null;
            foreach (var pr in programi)
            {
                if (pr.Kategorija != zadnja)
                {
                    var hdr = new Grid { Margin = new Thickness(2, zadnja == null ? 0 : 14, 0, 6) };
                    hdr.ColumnDefinitions.Add(new ColumnDefinition());
                    hdr.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                    hdr.Children.Add(new TextBlock { Text = pr.Kategorija, FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = SIVO });
                    string kat = pr.Kategorija;
                    var ozn = new TextBlock { Text = "označi sve", FontSize = 12, Foreground = AKCENT, Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Right };
                    ozn.MouseLeftButtonUp += delegate { OznaciKategoriju(kat); };
                    Grid.SetColumn(ozn, 1); hdr.Children.Add(ozn);
                    lista.Children.Add(hdr);
                    zadnja = pr.Kategorija;
                }
                lista.Children.Add(Red(pr));
            }
            var skrol = new ScrollViewer { Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0) };
            Grid.SetRow(skrol, 2); root.Children.Add(skrol);

            // donja traka
            var traka = new Border { Background = B(0xFF171717), BorderBrush = B(0x14FFFFFF), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(26, 14, 26, 14) };
            var tg = new Grid();
            tg.ColumnDefinitions.Add(new ColumnDefinition());
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var lijevo = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            brojTb = new TextBlock { FontSize = 14, FontWeight = FontWeights.SemiBold };
            statusTb = new TextBlock { FontSize = 12, Foreground = SIVO, Margin = new Thickness(0, 2, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis };
            lijevo.Children.Add(brojTb); lijevo.Children.Add(statusTb);
            tg.Children.Add(lijevo);

            instalDugme = new Border { Background = AKCENT, CornerRadius = new CornerRadius(6), Padding = new Thickness(22, 9, 22, 9), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
            instalTekst = new TextBlock { Text = "Instaliraj označene", FontSize = 13, FontWeight = FontWeights.SemiBold, Foreground = Brushes.Black };
            instalDugme.Child = instalTekst;
            instalDugme.MouseLeftButtonUp += delegate { Kreni(); };
            Grid.SetColumn(instalDugme, 1); tg.Children.Add(instalDugme);
            traka.Child = tg;
            Grid.SetRow(traka, 3); root.Children.Add(traka);

            Content = root;
        }

        static string San(string s)
        {
            var sb = new StringBuilder();
            foreach (char c in s) sb.Append(char.IsLetterOrDigit(c) ? c : '_');
            return sb.ToString();
        }

        static Image Ikona(string id)
        {
            try
            {
                string p = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "ikone", San(id) + ".png");
                if (!File.Exists(p)) return null;
                var bi = new BitmapImage();
                bi.BeginInit(); bi.UriSource = new Uri(p); bi.CacheOption = BitmapCacheOption.OnLoad; bi.DecodePixelWidth = 56; bi.EndInit(); bi.Freeze();
                var img = new Image { Width = 24, Height = 24, Source = bi, VerticalAlignment = VerticalAlignment.Center };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                return img;
            }
            catch { return null; }
        }

        Border Red(ProgramStavka pr)
        {
            var red = new Border { Background = KARTICA, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(12, 9, 14, 9), Cursor = Cursors.Hand };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var kv = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(4), BorderBrush = B(0x55FFFFFF), BorderThickness = new Thickness(1.5), VerticalAlignment = VerticalAlignment.Center };
            var kvIk = new TextBlock { Text = "", FontFamily = IKONE, FontSize = 12, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
            kv.Child = kvIk;
            pr.Kvadrat = kv;
            g.Children.Add(kv);

            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(14, 0, 10, 0), VerticalAlignment = VerticalAlignment.Center };
            var ik = Ikona(pr.Id);
            if (ik != null) sp.Children.Add(ik);
            sp.Children.Add(new TextBlock { Text = pr.Naziv, FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(ik != null ? 12 : 0, 0, 0, 0) });
            Grid.SetColumn(sp, 1); g.Children.Add(sp);

            var desni = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            pr.DeinstDugme = NapraviDeinst(pr);
            pr.DeinstDugme.Visibility = Visibility.Collapsed;
            desni.Children.Add(pr.DeinstDugme);
            pr.StatusIk = new TextBlock { FontFamily = IKONE, FontSize = 15, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed, Margin = new Thickness(8, 0, 0, 0) };
            desni.Children.Add(pr.StatusIk);
            Grid.SetColumn(desni, 2); g.Children.Add(desni);

            red.Child = g;
            pr.Red = red;
            red.MouseLeftButtonUp += delegate { if (!instaliram) { pr.Odabran = !pr.Odabran; OslikajRed(pr); OsvjeziBroj(); } };
            OslikajRed(pr);
            return red;
        }

        void OslikajRed(ProgramStavka pr)
        {
            var kvIk = (TextBlock)pr.Kvadrat.Child;
            if (pr.Odabran) { pr.Kvadrat.Background = AKCENT; pr.Kvadrat.BorderBrush = AKCENT; kvIk.Visibility = Visibility.Visible; }
            else { pr.Kvadrat.Background = Brushes.Transparent; pr.Kvadrat.BorderBrush = B(0x55FFFFFF); kvIk.Visibility = Visibility.Collapsed; }
            if (pr.DeinstDugme != null) pr.DeinstDugme.Visibility = (pr.Instalirano && !pr.Odabran && !instaliram) ? Visibility.Visible : Visibility.Collapsed;
        }

        void OsvjeziSve() { foreach (var p in programi) OslikajRed(p); }

        Border NapraviDeinst(ProgramStavka pr)
        {
            var b = new Border { Background = Brushes.Transparent, BorderBrush = B(0x40FFFFFF), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(5), Padding = new Thickness(10, 4, 10, 4), Cursor = Cursors.Hand };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = "\uE74D", FontFamily = IKONE, FontSize = 12, Foreground = CRVENA, VerticalAlignment = VerticalAlignment.Center });
            sp.Children.Add(new TextBlock { Text = "Deinstaliraj", FontSize = 12, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            b.Child = sp;
            b.MouseEnter += delegate { b.Background = B(0x22F85149); };
            b.MouseLeave += delegate { b.Background = Brushes.Transparent; };
            b.MouseLeftButtonDown += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; };
            b.MouseLeftButtonUp += delegate(object s, MouseButtonEventArgs e) { e.Handled = true; Deinstaliraj(pr); };
            return b;
        }

        void DetektujInstalirane()
        {
            var t = new Thread(delegate()
            {
                string popis = Programi.PopisInstalacija();
                if (popis.Length == 0) return;
                Dispatcher.Invoke(new Action(delegate
                {
                    foreach (var p in programi)
                        if (popis.Contains(p.Id.ToLowerInvariant()) || popis.Contains(p.Naziv.ToLowerInvariant())) p.Instalirano = true;
                    OsvjeziSve();
                }));
            });
            t.IsBackground = true; t.Start();
        }

        void Deinstaliraj(ProgramStavka pr)
        {
            if (instaliram) return;
            var r = MessageBox.Show(this, "Deinstalirati \u201E" + pr.Naziv + "\u201C?", "Slicura Opti-Machine", MessageBoxButton.YesNo, MessageBoxImage.Question);
            if (r != MessageBoxResult.Yes) return;
            instaliram = true;
            pr.DeinstDugme.Visibility = Visibility.Collapsed;
            pr.StatusIk.Visibility = Visibility.Visible; pr.StatusIk.Text = "\uE895"; pr.StatusIk.Foreground = AKCENT;
            statusTb.Text = "Deinstaliram " + pr.Naziv + "...";
            OsvjeziBroj();
            var t = new Thread(delegate()
            {
                int res = Programi.Deinstaliraj(pr.Id);
                Dispatcher.Invoke(new Action(delegate
                {
                    instaliram = false;
                    if (res == 0) { pr.Instalirano = false; pr.StatusIk.Text = "\uE73E"; pr.StatusIk.Foreground = ZELENA; statusTb.Text = pr.Naziv + " \u2014 deinstaliran"; }
                    else if (res == 1) { pr.Instalirano = false; pr.StatusIk.Visibility = Visibility.Collapsed; statusTb.Text = pr.Naziv + " \u2014 nije bio instaliran"; }
                    else { pr.StatusIk.Text = "\uEA39"; pr.StatusIk.Foreground = CRVENA; statusTb.Text = "Greška pri deinstalaciji " + pr.Naziv; }
                    OsvjeziSve(); OsvjeziBroj();
                }));
            });
            t.IsBackground = true; t.Start();
        }

        void OznaciKategoriju(string kat)
        {
            if (instaliram) return;
            bool sviVec = programi.Where(p => p.Kategorija == kat).All(p => p.Odabran);
            foreach (var p in programi) if (p.Kategorija == kat) { p.Odabran = !sviVec; OslikajRed(p); }
            OsvjeziBroj();
        }

        void OsvjeziBroj()
        {
            int n = programi.Count(p => p.Odabran);
            brojTb.Text = n == 0 ? "Ništa označeno" : n + (n == 1 ? " program označen" : (n >= 2 && n <= 4 ? " programa označena" : " programa označeno"));
            instalDugme.Opacity = (n == 0 || instaliram) ? 0.5 : 1.0;
        }

        void Kreni()
        {
            if (instaliram) return;
            var odabrani = programi.Where(p => p.Odabran).ToList();
            if (odabrani.Count == 0) { statusTb.Text = "Prvo označi bar jedan program."; return; }
            instaliram = true;
            instalTekst.Text = "Instaliram...";
            instalDugme.Opacity = 0.5; instalDugme.Cursor = Cursors.Arrow;
            foreach (var p in odabrani) { p.StatusIk.Visibility = Visibility.Visible; p.StatusIk.Text = ""; p.StatusIk.Foreground = SIVO; }

            var t = new Thread(delegate()
            {
                int ok = 0, vec = 0, gr = 0;
                for (int i = 0; i < odabrani.Count; i++)
                {
                    var p = odabrani[i];
                    int ii = i;
                    Dispatcher.Invoke(new Action(delegate
                    {
                        statusTb.Text = "(" + (ii + 1) + "/" + odabrani.Count + ") " + p.Naziv + "...";
                        p.StatusIk.Text = ""; p.StatusIk.Foreground = AKCENT;
                        p.Red.BringIntoView();
                    }));
                    int r = Programi.Instaliraj(p.Id);
                    if (r == 0) ok++; else if (r == 1) vec++; else gr++;
                    if (r == 0 || r == 1) p.Instalirano = true;
                    Dispatcher.Invoke(new Action(delegate
                    {
                        if (r == 0) { p.StatusIk.Text = ""; p.StatusIk.Foreground = ZELENA; }
                        else if (r == 1) { p.StatusIk.Text = ""; p.StatusIk.Foreground = SIVO; }
                        else { p.StatusIk.Text = ""; p.StatusIk.Foreground = CRVENA; }
                    }));
                }
                int fok = ok, fvec = vec, fgr = gr;
                Dispatcher.Invoke(new Action(delegate
                {
                    instaliram = false;
                    instalTekst.Text = "Instaliraj označene";
                    instalDugme.Cursor = Cursors.Hand;
                    var d = new List<string>();
                    if (fok > 0) d.Add(fok + " instalirano");
                    if (fvec > 0) d.Add(fvec + " već bilo");
                    if (fgr > 0) d.Add(fgr + " greška");
                    statusTb.Text = "Gotovo — " + string.Join(", ", d.ToArray());
                    OsvjeziBroj(); OsvjeziSve();
                }));
            });
            t.IsBackground = true;
            t.Start();
        }
    }

    static class Program
    {
        // Tanak, prozirni scrollbar u stilu Windows Postavki (primjenjuje se na sve ScrollBar-ove).
        const string SB_XAML =
@"<ResourceDictionary xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Style x:Key='{x:Type ScrollBar}' TargetType='ScrollBar'>
    <Setter Property='Width' Value='10'/>
    <Setter Property='MinWidth' Value='10'/>
    <Setter Property='Background' Value='Transparent'/>
    <Setter Property='Foreground' Value='Transparent'/>
    <Setter Property='Template'>
      <Setter.Value>
        <ControlTemplate TargetType='ScrollBar'>
          <Grid Background='Transparent'>
            <Track x:Name='PART_Track' IsDirectionReversed='True'>
              <Track.DecreaseRepeatButton>
                <RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0' Focusable='False' IsTabStop='False'/>
              </Track.DecreaseRepeatButton>
              <Track.IncreaseRepeatButton>
                <RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0' Focusable='False' IsTabStop='False'/>
              </Track.IncreaseRepeatButton>
              <Track.Thumb>
                <Thumb MinHeight='28'>
                  <Thumb.Template>
                    <ControlTemplate TargetType='Thumb'>
                      <Border x:Name='tb' Background='#4DFFFFFF' CornerRadius='3' Margin='3,2,3,2'/>
                      <ControlTemplate.Triggers>
                        <Trigger Property='IsMouseOver' Value='True'>
                          <Setter TargetName='tb' Property='Background' Value='#80FFFFFF'/>
                        </Trigger>
                        <Trigger Property='IsDragging' Value='True'>
                          <Setter TargetName='tb' Property='Background' Value='#A6FFFFFF'/>
                        </Trigger>
                      </ControlTemplate.Triggers>
                    </ControlTemplate>
                  </Thumb.Template>
                </Thumb>
              </Track.Thumb>
            </Track>
          </Grid>
        </ControlTemplate>
      </Setter.Value>
    </Setter>
  </Style>
</ResourceDictionary>";

        [STAThread]
        static void Main()
        {
            bool nov;
            using (var mx = new Mutex(true, "Local\\SlicuraOptiMachine", out nov))
            {
                if (!nov) return;
                var app = new Application();
                try { app.Resources.MergedDictionaries.Add((ResourceDictionary)XamlReader.Parse(SB_XAML)); } catch (Exception e) { Sys.Log("scrollbar stil: " + e.Message); }
                app.DispatcherUnhandledException += delegate(object s, DispatcherUnhandledExceptionEventArgs e) { Sys.Log("neuhvaceno: " + e.Exception); MessageBox.Show(e.Exception.Message, "SOM greška"); e.Handled = true; };
                app.Run(new Glavni());
            }
        }
    }
}
