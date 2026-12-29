// Dodatni moduli: telemetrija, reklame, hosts bloker, restore tačka,
// info o sistemu (uživo), dnevnik i debloat prozor.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Text.RegularExpressions;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shell;
using System.Windows.Threading;
using Microsoft.Win32;
using LibreHardwareMonitor.Hardware;

namespace SOM
{
    // ---------------- telemetrija ----------------
    static class TelemetrijaMotor
    {
        public static bool Stanje() { return Adv.ServisStanje("DiagTrack") == 4; }
        public static void Postavi(bool u)
        {
            Adv.ServisStart("DiagTrack", u ? 4 : 2);
            Adv.ServisStart("dmwappushservice", u ? 4 : 3);
            Sys.RegSetInt(Registry.LocalMachine, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", u ? 0 : 1);
            Sys.Pokreni("sc", (u ? "stop" : "start") + " DiagTrack");
        }
    }

    // ---------------- reklame / preporuke ----------------
    static class ReklameMotor
    {
        const string INFO = @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo";
        const string CDM = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
        const string ADV = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        static readonly string[] CDM_KLJ = {
            "SubscribedContent-338388Enabled", "SubscribedContent-338389Enabled",
            "SubscribedContent-353694Enabled", "SubscribedContent-353696Enabled",
            "SilentInstalledAppsEnabled", "SystemPaneSuggestionsEnabled",
            "SoftLandingEnabled", "RotatingLockScreenOverlayEnabled"
        };
        public static bool Stanje() { return Sys.RegInt(Registry.CurrentUser, INFO, "Enabled", 1) == 0; }
        public static void Postavi(bool u)
        {
            Sys.RegSetInt(Registry.CurrentUser, INFO, "Enabled", u ? 0 : 1);
            foreach (var k in CDM_KLJ) Sys.RegSetInt(Registry.CurrentUser, CDM, k, u ? 0 : 1);
            Sys.RegSetInt(Registry.CurrentUser, ADV, "Start_IrisRecommendations", u ? 0 : 1);
        }
    }

    // ---------------- hosts bloker reklama ----------------
    static class HostsMotor
    {
        static string Put { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.System), @"drivers\etc\hosts"); } }
        const string POC = "# SOM-BLOK-START";
        const string KRAJ = "# SOM-BLOK-END";
        static readonly string[] Domene = {
            "ads.google.com", "pagead2.googlesyndication.com", "googleads.g.doubleclick.net",
            "doubleclick.net", "ad.doubleclick.net", "stats.g.doubleclick.net",
            "adservice.google.com", "ads.youtube.com", "ads.facebook.com", "an.facebook.com",
            "ads.twitter.com", "analytics.twitter.com", "ads.yahoo.com",
            "adnxs.com", "advertising.com", "adsystem.com", "scorecardresearch.com",
            "quantserve.com", "moatads.com", "adcolony.com", "applovin.com",
            "vungle.com", "chartboost.com", "flurry.com",
            "telemetry.microsoft.com", "vortex.data.microsoft.com", "settings-win.data.microsoft.com"
        };
        public static bool Stanje() { try { return File.Exists(Put) && File.ReadAllText(Put).Contains(POC); } catch { return false; } }
        public static void Postavi(bool u)
        {
            string t = "";
            try { if (File.Exists(Put)) t = File.ReadAllText(Put); } catch { }
            int a = t.IndexOf(POC, StringComparison.Ordinal);
            if (a >= 0)
            {
                int b = t.IndexOf(KRAJ, a, StringComparison.Ordinal);
                b = b >= 0 ? b + KRAJ.Length : t.Length;
                t = t.Substring(0, a).TrimEnd() + t.Substring(b);
            }
            t = t.TrimEnd();
            if (u)
            {
                var sb = new StringBuilder();
                sb.Append(t);
                sb.Append("\r\n").Append(POC).Append("\r\n");
                foreach (var d in Domene) sb.Append("0.0.0.0 ").Append(d).Append("\r\n");
                sb.Append(KRAJ).Append("\r\n");
                t = sb.ToString();
            }
            else t = t + "\r\n";
            File.WriteAllText(Put, t);
            Sys.Pokreni("ipconfig", "/flushdns");
        }
    }

    // ---------------- System Restore tačka ----------------
    static class RestoreTacka
    {
        public static void Napravi(Window w)
        {
            var th = new System.Threading.Thread(delegate()
            {
                string rez;
                try
                {
                    Sys.RegSetInt(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore", "SystemRestorePointCreationFrequency", 0);
                    var psi = new ProcessStartInfo("powershell",
                        "-NoProfile -ExecutionPolicy Bypass -Command \"Enable-ComputerRestore -Drive 'C:\\'; Checkpoint-Computer -Description 'SOM optimizacija' -RestorePointType 'MODIFY_SETTINGS'\"")
                    { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                    var p = Process.Start(psi);
                    string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                    p.WaitForExit(90000);
                    rez = o.Trim().Length == 0 ? "Restore tačka je napravljena." : ("Gotovo.\n\n" + o.Trim());
                    Sys.Log("restore tacka napravljena");
                }
                catch (Exception e) { rez = "Greška: " + e.Message; Sys.Log("restore: " + e.Message); }
                try { w.Dispatcher.Invoke(new Action(delegate() { MessageBox.Show(w, rez, "System Restore", MessageBoxButton.OK, MessageBoxImage.Information); })); }
                catch { }
            });
            th.IsBackground = true; th.Start();
            MessageBox.Show(w, "Pravim restore tačku — može potrajati 10–30 sekundi. Javit ću kad bude gotovo.", "System Restore", MessageBoxButton.OK, MessageBoxImage.Information);
        }
    }

    // ---------------- info o sistemu (uživo) ----------------
    class SistemInfo
    {
        [StructLayout(LayoutKind.Sequential)]
        struct MEMORYSTATUSEX
        {
            public uint dwLength, dwMemoryLoad;
            public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX m);
        [DllImport("kernel32.dll")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        long lastIdle, lastKern, lastUser; bool imaCpu;
        long lastRx, lastTx; DateTime lastT; bool imaNet;

        public double CpuPct()
        {
            long idle, kern, user;
            if (!GetSystemTimes(out idle, out kern, out user)) return 0;
            if (!imaCpu) { lastIdle = idle; lastKern = kern; lastUser = user; imaCpu = true; return 0; }
            long dIdle = idle - lastIdle, total = (kern - lastKern) + (user - lastUser);
            lastIdle = idle; lastKern = kern; lastUser = user;
            if (total <= 0) return 0;
            double p = (1.0 - (double)dIdle / total) * 100.0;
            return p < 0 ? 0 : (p > 100 ? 100 : p);
        }

        public void Ram(out double usedGB, out double totalGB)
        {
            var m = new MEMORYSTATUSEX(); m.dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            usedGB = 0; totalGB = 0;
            if (GlobalMemoryStatusEx(ref m))
            {
                totalGB = m.ullTotalPhys / 1073741824.0;
                usedGB = (m.ullTotalPhys - m.ullAvailPhys) / 1073741824.0;
            }
        }

        public void Net(out double downMB, out double upMB)
        {
            long rx = 0, tx = 0;
            try
            {
                foreach (var ni in NetworkInterface.GetAllNetworkInterfaces())
                {
                    if (ni.OperationalStatus != OperationalStatus.Up) continue;
                    if (ni.NetworkInterfaceType == NetworkInterfaceType.Loopback || ni.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    var s = ni.GetIPv4Statistics();
                    rx += s.BytesReceived; tx += s.BytesSent;
                }
            }
            catch { }
            var now = DateTime.UtcNow;
            downMB = 0; upMB = 0;
            if (imaNet)
            {
                double secs = (now - lastT).TotalSeconds; if (secs <= 0) secs = 1;
                downMB = Math.Max(0, (rx - lastRx) / 1048576.0 / secs);
                upMB = Math.Max(0, (tx - lastTx) / 1048576.0 / secs);
            }
            lastRx = rx; lastTx = tx; lastT = now; imaNet = true;
        }

        [DllImport("kernel32.dll")] static extern ulong GetTickCount64();

        public static void DiskC(out double freeGB, out double totalGB)
        {
            freeGB = 0; totalGB = 0;
            try { var d = new DriveInfo("C"); if (d.IsReady) { freeGB = d.AvailableFreeSpace / 1073741824.0; totalGB = d.TotalSize / 1073741824.0; } }
            catch { }
        }

        public static string Uptime()
        {
            try
            {
                var ts = TimeSpan.FromMilliseconds(GetTickCount64());
                if (ts.TotalDays >= 1) return (int)ts.TotalDays + "d " + ts.Hours + "h";
                if (ts.TotalHours >= 1) return ts.Hours + "h " + ts.Minutes + "m";
                return ts.Minutes + "m";
            }
            catch { return "n/a"; }
        }

        public static List<string[]> Specs()
        {
            var l = new List<string[]>();
            string cpu = Sys.RegStr(Registry.LocalMachine, @"HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "").Trim();
            l.Add(new[] { "Procesor", cpu.Length > 0 ? cpu : "n/a" });
            l.Add(new[] { "Jezgra (logička)", Environment.ProcessorCount.ToString() });
            double ug, tg; new SistemInfo().Ram(out ug, out tg);
            l.Add(new[] { "RAM", tg.ToString("0.#") + " GB" });
            l.Add(new[] { "Grafička", Gpu() });
            string bbm = Sys.RegStr(Registry.LocalMachine, @"HARDWARE\DESCRIPTION\System\BIOS", "BaseBoardManufacturer", "");
            string bbp = Sys.RegStr(Registry.LocalMachine, @"HARDWARE\DESCRIPTION\System\BIOS", "BaseBoardProduct", "");
            l.Add(new[] { "Matična ploča", (bbm + " " + bbp).Trim() });
            string bv = Sys.RegStr(Registry.LocalMachine, @"HARDWARE\DESCRIPTION\System\BIOS", "BIOSVendor", "");
            string bver = Sys.RegStr(Registry.LocalMachine, @"HARDWARE\DESCRIPTION\System\BIOS", "BIOSVersion", "");
            l.Add(new[] { "BIOS", (bv + " " + bver).Trim() });
            l.Add(new[] { "Windows", OsString() });
            return l;
        }

        static string Gpu()
        {
            try
            {
                string baza = @"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}";
                for (int i = 0; i < 6; i++)
                {
                    string d = Sys.RegStr(Registry.LocalMachine, baza + "\\" + i.ToString("0000"), "DriverDesc", "");
                    if (d.Length > 0 && d.IndexOf("Basic", StringComparison.OrdinalIgnoreCase) < 0) return d;
                }
            }
            catch { }
            return "n/a";
        }

        static string OsString()
        {
            try
            {
                string prod = Sys.RegStr(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "ProductName", "Windows");
                int build = Sys.RegInt(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "CurrentBuildNumber", 0);
                string disp = Sys.RegStr(Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion", "DisplayVersion", "");
                if (build >= 22000) prod = prod.Replace("Windows 10", "Windows 11");
                return prod + (disp.Length > 0 ? " " + disp : "") + " (build " + build + ")";
            }
            catch { return "Windows"; }
        }
    }

    // ---------------- auto-ažuriranje SOM-a (#26) ----------------
    static class SomUpdate
    {
        const string KLJUC = @"Software\SOM";
        static string BaseDir { get { return AppDomain.CurrentDomain.BaseDirectory.TrimEnd('\\'); } }
        static string RunningExe { get { return Path.Combine(BaseDir, "SOM.exe"); } }

        public static string Izvor() { return Sys.RegStr(Registry.CurrentUser, KLJUC, "IzvorAzuriranja", ""); }
        public static void PostaviIzvor(string p) { try { using (var k = Registry.CurrentUser.CreateSubKey(KLJUC)) k.SetValue("IzvorAzuriranja", p); } catch { } }

        // Putanja do novijeg SOM.exe ako postoji, inače null.
        public static string ImaNoviju()
        {
            try
            {
                string izvor = Izvor();
                if (string.IsNullOrEmpty(izvor)) return null;
                string srcExe = Directory.Exists(izvor) ? Path.Combine(izvor, "SOM.exe") : izvor;
                if (!File.Exists(srcExe)) return null;
                if (string.Equals(Path.GetFullPath(srcExe), Path.GetFullPath(RunningExe), StringComparison.OrdinalIgnoreCase)) return null;
                if (File.GetLastWriteTimeUtc(srcExe) > File.GetLastWriteTimeUtc(RunningExe).AddSeconds(2)) return srcExe;
            }
            catch { }
            return null;
        }

        public static void Azuriraj(string srcExe)
        {
            string srcDir = Path.GetDirectoryName(srcExe);
            string dst = BaseDir;
            string cmd = Path.Combine(Path.GetTempPath(), "som-update.cmd");
            var sb = new StringBuilder();
            sb.Append("@echo off\r\n");
            sb.Append("timeout /t 1 >nul\r\n");
            sb.Append("schtasks /run /tn \"SOM-Stop\" >nul 2>&1\r\n");
            sb.Append("timeout /t 3 >nul\r\n");
            sb.Append("copy /y \"" + srcDir + "\\SOM.exe\" \"" + dst + "\\SOM.exe\" >nul\r\n");
            sb.Append("if exist \"" + srcDir + "\\SOM.exe.config\" copy /y \"" + srcDir + "\\SOM.exe.config\" \"" + dst + "\\SOM.exe.config\" >nul\r\n");
            sb.Append("copy /y \"" + srcDir + "\\*.dll\" \"" + dst + "\\\" >nul 2>&1\r\n");
            sb.Append("schtasks /run /tn \"SOM-Pokretac\" >nul 2>&1\r\n");
            sb.Append("del \"%~f0\"\r\n");
            File.WriteAllText(cmd, sb.ToString(), Encoding.Default);
            var psi = new ProcessStartInfo("cmd.exe", "/c \"" + cmd + "\"") { UseShellExecute = true, WindowStyle = ProcessWindowStyle.Hidden, CreateNoWindow = true };
            Process.Start(psi);
        }
    }

    // ---------------- historija promjena (#23) ----------------
    static class Istorija
    {
        static string Put { get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "som-istorija.tsv"); } }
        public static void Zapisi(string naziv, bool stanje, string kat)
        {
            try { File.AppendAllText(Put, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "\t" + naziv + "\t" + (stanje ? "1" : "0") + "\t" + kat + "\r\n", Encoding.UTF8); }
            catch { }
        }
        public static List<string[]> Citaj()
        {
            var l = new List<string[]>();
            try { if (File.Exists(Put)) foreach (var ln in File.ReadAllLines(Put, Encoding.UTF8)) { var d = ln.Split('\t'); if (d.Length >= 3) l.Add(d); } }
            catch { }
            l.Reverse();
            return l;
        }
        public static void Ocisti() { try { if (File.Exists(Put)) File.Delete(Put); } catch { } }
    }

    // ---------------- hardverski senzori (LibreHardwareMonitor) ----------------
    // Daje temperaturu CPU jezgara (i GPU) preko LHM-a; pozadinska nit otvara LHM jednom, osvježava dok se traži, sama se gasi kad miruje.
    static class Hardver
    {
        static Computer comp;
        static Thread nit;
        static readonly object zak = new object();
        static DateTime zadnji;
        static volatile int cpuTemp = -1, gpuTemp = -1;
        static bool probano, radi;
        static int citanja; static volatile bool cpuNema;

        static void Dodirni()
        {
            zadnji = DateTime.UtcNow;
            lock (zak) { if (nit == null) { nit = new Thread(Petlja); nit.IsBackground = true; nit.Start(); } }
        }

        static void Petlja()
        {
            try { comp = new Computer { IsCpuEnabled = true, IsGpuEnabled = true, IsMotherboardEnabled = true }; comp.Open(); radi = true; }
            catch (Exception e) { Sys.Log("LHM open: " + e.Message); probano = true; radi = false; lock (zak) { nit = null; } return; }
            probano = true;
            try
            {
                // dva očitanja na početku (prvo zna vratiti 0)
                Ocitaj(); Thread.Sleep(400); Ocitaj();
                while ((DateTime.UtcNow - zadnji).TotalSeconds <= 6)
                {
                    Ocitaj();
                    Thread.Sleep(1500);
                }
            }
            catch (Exception e) { Sys.Log("LHM petlja: " + e.Message); }
            try { comp.Close(); } catch { }
            comp = null; radi = false;
            lock (zak) { nit = null; }
        }

        static void Ocitaj()
        {
            citanja++;
            if (citanja >= 3 && cpuTemp <= 0) cpuNema = true;
            foreach (var hw in comp.Hardware)
            {
                hw.Update();
                if (hw.HardwareType == HardwareType.Cpu)
                {
                    int t = Temp(hw, new[] { "Tctl", "Package", "Core Average", "Core Max", "Core (Tctl" });
                    if (t > 0) cpuTemp = t;
                }
                else if (hw.HardwareType == HardwareType.Motherboard || hw.HardwareType == HardwareType.SuperIO)
                {
                    int t = Temp(hw, new[] { "CPU", "System", "Temperature" });
                    if (t > 0 && cpuTemp <= 0) cpuTemp = t;
                    foreach (var sh in hw.SubHardware) { sh.Update(); int t2 = Temp(sh, new[] { "CPU", "System", "Temperature" }); if (t2 > 0 && cpuTemp <= 0) cpuTemp = t2; }
                }
                else if (hw.HardwareType == HardwareType.GpuNvidia || hw.HardwareType == HardwareType.GpuAmd || hw.HardwareType == HardwareType.GpuIntel)
                {
                    int t = Temp(hw, new[] { "GPU Core", "Core", "GPU" });
                    if (t > 0) gpuTemp = t;
                }
            }
        }

        static int Temp(IHardware hw, string[] prioritet)
        {
            foreach (var p in prioritet)
                foreach (var s in hw.Sensors)
                    if (s.SensorType == SensorType.Temperature && s.Value.HasValue && s.Value.Value > 0 && s.Name.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0)
                        return (int)Math.Round(s.Value.Value);
            foreach (var s in hw.Sensors)
                if (s.SensorType == SensorType.Temperature && s.Value.HasValue && s.Value.Value > 0)
                    return (int)Math.Round(s.Value.Value);
            return -1;
        }

        public static string CpuTempTekst() { Dodirni(); if ((probano && !radi) || cpuNema) return "n/a"; return cpuTemp < 0 ? "…" : cpuTemp + " °C"; }
        public static int CpuTemp() { Dodirni(); return radi ? cpuTemp : -1; }
        public static int GpuTemp() { Dodirni(); return radi ? gpuTemp : -1; }
    }

    // ---------------- GPU uživo (nvidia-smi, s fallbackom) ----------------
    // Pozadinska nit čita nvidia-smi svakih ~1.5s dok se vrijednosti traže; sama se gasi kad ih niko ne traži >5s.
    static class GpuMon
    {
        static volatile int usage = -1, temp = -1;
        static volatile int vramUsed = -1, vramTotal = -1;
        static Thread nit;
        static readonly object zak = new object();
        static DateTime zadnji;
        static bool probano, imaSmi;

        static void Dodirni()
        {
            zadnji = DateTime.UtcNow;
            lock (zak)
            {
                if (nit == null) { nit = new Thread(Petlja); nit.IsBackground = true; nit.Start(); }
            }
        }

        static void Petlja()
        {
            while (true)
            {
                if ((DateTime.UtcNow - zadnji).TotalSeconds > 5) { lock (zak) { nit = null; } return; }
                Ocitaj();
                if (!imaSmi) { lock (zak) { nit = null; } return; }
                Thread.Sleep(1500);
            }
        }

        static void Ocitaj()
        {
            probano = true;
            try
            {
                var psi = new ProcessStartInfo("nvidia-smi", "--query-gpu=utilization.gpu,temperature.gpu,memory.used,memory.total --format=csv,noheader,nounits");
                psi.UseShellExecute = false; psi.RedirectStandardOutput = true; psi.RedirectStandardError = true; psi.CreateNoWindow = true;
                using (var p = Process.Start(psi))
                {
                    string line = p.StandardOutput.ReadLine();
                    p.WaitForExit(4000);
                    if (!string.IsNullOrEmpty(line))
                    {
                        imaSmi = true;
                        var d = line.Split(',');
                        if (d.Length >= 4)
                        {
                            double v;
                            if (double.TryParse(d[0].Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out v)) usage = (int)Math.Round(v);
                            if (double.TryParse(d[1].Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out v)) temp = (int)Math.Round(v);
                            if (double.TryParse(d[2].Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out v)) vramUsed = (int)Math.Round(v);
                            if (double.TryParse(d[3].Trim(), System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out v)) vramTotal = (int)Math.Round(v);
                        }
                    }
                }
            }
            catch { imaSmi = false; }
        }

        public static string Usage() { Dodirni(); if (probano && !imaSmi) return "n/a"; return usage < 0 ? "…" : usage + " %"; }
        public static string Temp() { Dodirni(); if (probano && !imaSmi) return "n/a"; return temp < 0 ? "…" : temp + " °C"; }
        public static int TempRaw() { Dodirni(); return (probano && !imaSmi) ? -1 : temp; }
        public static string Vram()
        {
            Dodirni();
            if (probano && !imaSmi) return "n/a";
            if (vramUsed < 0 || vramTotal <= 0) return "…";
            return (vramUsed / 1024.0).ToString("0.0") + " / " + (vramTotal / 1024.0).ToString("0.0") + " GB";
        }
    }

    // ---------------- stavke performansi na Početnoj ----------------
    static class Tiles
    {
        public static readonly string[] Svi = { "cpu", "cputemp", "ram", "gpu", "gputemp", "vram", "diskc", "uptime" };
        public static readonly string[] Kategorije = { "cpu", "gpu", "diskovi", "vrijeme" };
        public static string Kat(string tileKey)
        {
            switch (tileKey)
            {
                case "cpu": case "cputemp": case "ram": return "cpu";
                case "gpu": case "gputemp": case "vram": return "gpu";
                case "diskc": return "diskovi";
                case "uptime": return "vrijeme";
                default: return "cpu";
            }
        }
        public static string KatLabela(string kat)
        {
            switch (kat)
            {
                case "cpu": return "CPU";
                case "gpu": return "GPU";
                case "diskovi": return "Diskovi";
                case "vrijeme": return "Vrijeme rada";
                default: return kat;
            }
        }
        public static string Labela(string k)
        {
            switch (k)
            {
                case "cpu": return "Procesor";
                case "cputemp": return "CPU temperatura";
                case "ram": return "Memorija";
                case "gpu": return "GPU iskorištenost";
                case "gputemp": return "GPU temperatura";
                case "vram": return "VRAM (video memorija)";
                case "diskc": return "Diskovi (svi spojeni)";
                case "uptime": return "Vrijeme rada";
                default: return k;
            }
        }
        public static string Glif(string k)
        {
            switch (k)
            {
                case "cpu": return "";
                case "cputemp": return "";
                case "ram": return "";
                case "gpu": return "";
                case "gputemp": return "";
                case "vram": return "";
                case "diskc": return "";
                case "uptime": return "";
                default: return "";
            }
        }
    }

    // ---------------- mjerenje brzine interneta (fast.com) ----------------
    static class BrzinaTest
    {
        const string TOKEN = "YXNkZmFzZGxmbnNkYWZoYXNkZmhrYWxm";

        static BrzinaTest()
        {
            try { ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072; } catch { }
            try { ServicePointManager.DefaultConnectionLimit = 64; } catch { }
            try { ServicePointManager.Expect100Continue = false; } catch { }
        }

        public static int Ping()
        {
            try
            {
                using (var p = new System.Net.NetworkInformation.Ping())
                {
                    long zbroj = 0; int ok = 0;
                    foreach (var host in new[] { "1.1.1.1", "8.8.8.8" })
                    {
                        for (int i = 0; i < 2; i++)
                        {
                            try { var r = p.Send(host, 1500); if (r != null && r.Status == System.Net.NetworkInformation.IPStatus.Success) { zbroj += r.RoundtripTime; ok++; } }
                            catch { }
                        }
                    }
                    if (ok > 0) return (int)(zbroj / ok);
                }
            }
            catch (Exception e) { Sys.Log("ping: " + e.Message); }
            return -1;
        }

        public static List<string> Mete()
        {
            var l = new List<string>();
            try
            {
                string url = "https://api.fast.com/netflix/speedtest/v2?https=true&token=" + TOKEN + "&urlCount=5";
                var req = (HttpWebRequest)WebRequest.Create(url);
                req.UserAgent = "Mozilla/5.0"; req.Timeout = 10000;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var sr = new StreamReader(resp.GetResponseStream()))
                {
                    string json = sr.ReadToEnd();
                    foreach (Match m in Regex.Matches(json, "\"url\":\"(https[^\"]+)\""))
                        l.Add(m.Groups[1].Value.Replace("\\/", "/"));
                }
            }
            catch (Exception e) { Sys.Log("fast mete: " + e.Message); }
            return l;
        }

        public static double Download(List<string> mete, Action<double> napredak)
        {
            if (mete.Count == 0) return 0;
            long ukupno = 0;
            var sw = Stopwatch.StartNew();
            long trajanje = 10000;
            byte[] buf = new byte[65536];
            int idx = 0; long zadnji = 0;
            while (sw.ElapsedMilliseconds < trajanje)
            {
                string url = mete[idx % mete.Count]; idx++;
                try
                {
                    var req = (HttpWebRequest)WebRequest.Create(url);
                    req.UserAgent = "Mozilla/5.0"; req.Timeout = 8000; req.ReadWriteTimeout = 8000;
                    using (var resp = (HttpWebResponse)req.GetResponse())
                    using (var s = resp.GetResponseStream())
                    {
                        int r;
                        while ((r = s.Read(buf, 0, buf.Length)) > 0)
                        {
                            ukupno += r;
                            long el = sw.ElapsedMilliseconds;
                            if (el >= trajanje) break;
                            if (napredak != null && el - zadnji > 400) { zadnji = el; napredak(ukupno / 1048576.0 / (el / 1000.0)); }
                        }
                    }
                }
                catch { }
            }
            sw.Stop();
            double secs = sw.ElapsedMilliseconds / 1000.0; if (secs <= 0) secs = 1;
            return ukupno / 1048576.0 / secs;
        }

        public static double Upload(List<string> mete, Action<double> napredak)
        {
            if (mete.Count == 0) return 0;
            long ukupno = 0;
            var sw = Stopwatch.StartNew();
            long trajanje = 10000;
            byte[] blok = new byte[262144];
            int idx = 0; long zadnji = 0;
            while (sw.ElapsedMilliseconds < trajanje)
            {
                string url = mete[idx % mete.Count]; idx++;
                try
                {
                    var req = (HttpWebRequest)WebRequest.Create(url);
                    req.Method = "POST"; req.UserAgent = "Mozilla/5.0"; req.Timeout = 8000; req.ReadWriteTimeout = 8000;
                    req.AllowWriteStreamBuffering = false; req.SendChunked = true;
                    using (var rs = req.GetRequestStream())
                    {
                        long start = sw.ElapsedMilliseconds;
                        while (sw.ElapsedMilliseconds - start < 3000 && sw.ElapsedMilliseconds < trajanje)
                        {
                            rs.Write(blok, 0, blok.Length);
                            ukupno += blok.Length;
                            long el = sw.ElapsedMilliseconds;
                            if (napredak != null && el - zadnji > 400) { zadnji = el; napredak(ukupno / 1048576.0 / (el / 1000.0)); }
                        }
                    }
                    try { using (var resp = (HttpWebResponse)req.GetResponse()) { } } catch { }
                }
                catch { }
            }
            sw.Stop();
            double secs = sw.ElapsedMilliseconds / 1000.0; if (secs <= 0) secs = 1;
            return ukupno / 1048576.0 / secs;
        }
    }

    // ---------------- prilagodba prikaza na Početnoj ----------------
    class PrilagodiProzor : Window
    {
        public PrilagodiProzor(List<string> trenutno)
        {
            Title = "Prilagodi prikaz";
            Width = 420; Height = 560; MinWidth = 360; MinHeight = 360;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            WindowStyle = WindowStyle.None; Background = Disk.BG; Foreground = Disk.B(0xFFF0F0F0);
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(6), CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0) });
            Loaded += delegate { Disk.Tamno(this); };

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var tb = new Grid(); Disk.TitleBar(tb, this); Grid.SetRow(tb, 0); root.Children.Add(tb);
            var zg = new StackPanel { Margin = new Thickness(24, 2, 24, 10) };
            zg.Children.Add(new TextBlock { Text = "Prilagodi prikaz", FontFamily = Disk.NASLOV, FontSize = 20, FontWeight = FontWeights.SemiBold });
            zg.Children.Add(new TextBlock { Text = "Odaberi koje performanse se prikazuju na Početnoj.", FontSize = 12.5, Foreground = Disk.SIVO, Margin = new Thickness(0, 4, 0, 0) });
            Grid.SetRow(zg, 1); root.Children.Add(zg);

            var lista = new StackPanel { Margin = new Thickness(24, 0, 24, 10) };
            var skrolL = new ScrollViewer { Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 6, 0) };
            var odabir = new Dictionary<string, Border>();
            foreach (var key in Tiles.Svi)
            {
                bool on = trenutno.Contains(key);
                string kljuc = key;
                var red = new Border { Background = Disk.KARTICA, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 7), Padding = new Thickness(14, 11, 14, 11), Cursor = Cursors.Hand };
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.ColumnDefinitions.Add(new ColumnDefinition());
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.Children.Add(new TextBlock { Text = Tiles.Glif(key), FontFamily = Disk.IKONE, FontSize = 17, Foreground = Disk.AKCENT, VerticalAlignment = VerticalAlignment.Center, Width = 26, TextAlignment = TextAlignment.Center });
                var lbl = new TextBlock { Text = Tiles.Labela(key), FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0) };
                Grid.SetColumn(lbl, 1); g.Children.Add(lbl);
                var kv = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(4), BorderBrush = Disk.B(0x55FFFFFF), BorderThickness = new Thickness(1.5), VerticalAlignment = VerticalAlignment.Center, Background = on ? Disk.AKCENT : Brushes.Transparent };
                var cek = new TextBlock { Text = "", FontFamily = Disk.IKONE, FontSize = 13, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Visibility = on ? Visibility.Visible : Visibility.Collapsed };
                kv.Child = cek; Grid.SetColumn(kv, 2); g.Children.Add(kv);
                red.Child = g;
                red.Tag = on;
                red.MouseLeftButtonUp += delegate
                {
                    bool novo = !(bool)red.Tag; red.Tag = novo;
                    cek.Visibility = novo ? Visibility.Visible : Visibility.Collapsed;
                    kv.Background = novo ? Disk.AKCENT : Brushes.Transparent;
                    kv.BorderBrush = novo ? Disk.AKCENT : Disk.B(0x55FFFFFF);
                };
                odabir[kljuc] = red;
                lista.Children.Add(red);
            }
            Grid.SetRow(skrolL, 2); root.Children.Add(skrolL);

            var traka = new Border { Background = Disk.B(0xFF171717), BorderBrush = Disk.B(0x14FFFFFF), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(24, 12, 24, 12) };
            var sacuvaj = new Border { Background = Disk.AKCENT, CornerRadius = new CornerRadius(6), Padding = new Thickness(16, 8, 16, 8), Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Right };
            sacuvaj.Child = new TextBlock { Text = "Sačuvaj", FontSize = 13, Foreground = Disk.B(0xFF07141C), FontWeight = FontWeights.SemiBold };
            sacuvaj.MouseLeftButtonUp += delegate
            {
                var keys = new List<string>();
                foreach (var key in Tiles.Svi) if ((bool)odabir[key].Tag) keys.Add(key);
                try { using (var k = Registry.CurrentUser.CreateSubKey(@"Software\SOM")) k.SetValue("PocetnaTiles", string.Join(",", keys.ToArray())); }
                catch (Exception e) { Sys.Log("tiles save: " + e.Message); }
                DialogResult = true; Close();
            };
            traka.Child = sacuvaj; Grid.SetRow(traka, 3); root.Children.Add(traka);
            Content = root;
        }
    }

    // ---------------- dnevnik (som.log) ----------------
    class LogProzor : Window
    {
        public LogProzor()
        {
            Title = "Dnevnik promjena";
            Width = 720; Height = 560; MinWidth = 520; MinHeight = 360;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            WindowStyle = WindowStyle.None; Background = Disk.BG; Foreground = Disk.B(0xFFF0F0F0);
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(6), CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0) });
            Loaded += delegate { Disk.Tamno(this); };

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var tb = new Grid(); Disk.TitleBar(tb, this); Grid.SetRow(tb, 0); root.Children.Add(tb);
            var zagl = new TextBlock { Text = "Dnevnik promjena", FontFamily = Disk.NASLOV, FontSize = 22, FontWeight = FontWeights.SemiBold, Margin = new Thickness(26, 2, 26, 12) };
            Grid.SetRow(zagl, 1); root.Children.Add(zagl);

            string put = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "som.log");
            string sadrzaj = "";
            try { if (File.Exists(put)) sadrzaj = File.ReadAllText(put); } catch (Exception e) { sadrzaj = "Greška: " + e.Message; }
            if (sadrzaj.Trim().Length == 0) sadrzaj = "(dnevnik je prazan)";
            var box = new TextBox
            {
                Text = sadrzaj, IsReadOnly = true, Background = Disk.B(0xFF141414), Foreground = Disk.B(0xFFD8D8D8),
                BorderThickness = new Thickness(0), FontFamily = new FontFamily("Consolas, Cascadia Mono"), FontSize = 12.5,
                TextWrapping = TextWrapping.NoWrap, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                Padding = new Thickness(14), Margin = new Thickness(26, 0, 26, 12)
            };
            Grid.SetRow(box, 2); root.Children.Add(box);

            var traka = new Border { Background = Disk.B(0xFF171717), BorderBrush = Disk.B(0x14FFFFFF), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(26, 10, 26, 10) };
            var ocisti = new Border { Background = Disk.B(0xFF2B2B2B), BorderBrush = Disk.B(0x1FFFFFFF), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6), Padding = new Thickness(14, 7, 14, 7), Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Right };
            ocisti.Child = new TextBlock { Text = "Očisti dnevnik", FontSize = 13 };
            ocisti.MouseLeftButtonUp += delegate { try { File.WriteAllText(put, ""); box.Text = "(dnevnik je prazan)"; } catch { } };
            traka.Child = ocisti; Grid.SetRow(traka, 3); root.Children.Add(traka);
            Content = root;
        }
    }

    // ---------------- debloat ----------------
    class DebloatStavka
    {
        public string Naziv, Uzorak; public bool Odabran;
        public DebloatStavka(string n, string u) { Naziv = n; Uzorak = u; }
    }

    class DebloatProzor : Window
    {
        StackPanel lista; TextBlock status; List<DebloatStavka> stavke;

        static List<DebloatStavka> Lista()
        {
            return new List<DebloatStavka>
            {
                new DebloatStavka("Copilot", "*Copilot*"),
                new DebloatStavka("Xbox aplikacije", "*Xbox*"),
                new DebloatStavka("Gaming App (Xbox)", "Microsoft.GamingApp"),
                new DebloatStavka("Microsoft Teams / Chat", "*Teams*"),
                new DebloatStavka("Clipchamp", "Clipchamp.Clipchamp"),
                new DebloatStavka("Bing Vijesti", "Microsoft.BingNews"),
                new DebloatStavka("Bing Vrijeme", "Microsoft.BingWeather"),
                new DebloatStavka("Solitaire Collection", "*SolitaireCollection*"),
                new DebloatStavka("Mape", "Microsoft.WindowsMaps"),
                new DebloatStavka("People", "Microsoft.People"),
                new DebloatStavka("Feedback Hub", "Microsoft.WindowsFeedbackHub"),
                new DebloatStavka("Get Help", "Microsoft.GetHelp"),
                new DebloatStavka("Savjeti (Tips)", "Microsoft.Getstarted"),
                new DebloatStavka("Office Hub", "Microsoft.MicrosoftOfficeHub"),
                new DebloatStavka("To Do", "Microsoft.Todos"),
                new DebloatStavka("Phone Link", "Microsoft.YourPhone"),
                new DebloatStavka("Snimač zvuka", "Microsoft.WindowsSoundRecorder"),
                new DebloatStavka("Quick Assist", "MicrosoftCorporationII.QuickAssist")
            };
        }

        public DebloatProzor()
        {
            stavke = Lista();
            Title = "Debloat";
            Width = 640; Height = 620; MinWidth = 500; MinHeight = 420;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            WindowStyle = WindowStyle.None; Background = Disk.BG; Foreground = Disk.B(0xFFF0F0F0);
            FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(6), CornerRadius = new CornerRadius(0), GlassFrameThickness = new Thickness(0) });
            Loaded += delegate { Disk.Tamno(this); };

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition());
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var tb = new Grid(); Disk.TitleBar(tb, this); Grid.SetRow(tb, 0); root.Children.Add(tb);

            var zg = new StackPanel { Margin = new Thickness(26, 2, 26, 12) };
            zg.Children.Add(new TextBlock { Text = "Ukloni ugrađene aplikacije", FontFamily = Disk.NASLOV, FontSize = 22, FontWeight = FontWeights.SemiBold });
            zg.Children.Add(new TextBlock { Text = "Označi šta želiš ukloniti pa klikni „Ukloni označene\". Uklanja i za nove korisnike.", FontSize = 12.5, Foreground = Disk.SIVO, Margin = new Thickness(0, 4, 0, 0) });
            Grid.SetRow(zg, 1); root.Children.Add(zg);

            lista = new StackPanel { Margin = new Thickness(26, 0, 26, 12) };
            foreach (var s in stavke) lista.Children.Add(Red(s));
            var skrol = new ScrollViewer { Content = lista, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled, Padding = new Thickness(0, 0, 8, 0) };
            Grid.SetRow(skrol, 2); root.Children.Add(skrol);

            var traka = new Border { Background = Disk.B(0xFF171717), BorderBrush = Disk.B(0x14FFFFFF), BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(26, 10, 26, 10) };
            var tg = new Grid();
            tg.ColumnDefinitions.Add(new ColumnDefinition());
            tg.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            status = new TextBlock { FontSize = 12.5, Foreground = Disk.SIVO, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(status, 0); tg.Children.Add(status);
            var ukloni = new Border { Background = Disk.B(0xFFC42B1C), CornerRadius = new CornerRadius(6), Padding = new Thickness(14, 7, 14, 7), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
            ukloni.Child = new TextBlock { Text = "Ukloni označene", FontSize = 13, Foreground = Brushes.White, FontWeight = FontWeights.SemiBold };
            ukloni.MouseLeftButtonUp += delegate { Ukloni(); };
            Grid.SetColumn(ukloni, 1); tg.Children.Add(ukloni);
            traka.Child = tg; Grid.SetRow(traka, 3); root.Children.Add(traka);
            Content = root;
        }

        Border Red(DebloatStavka s)
        {
            var red = new Border { Background = Disk.KARTICA, CornerRadius = new CornerRadius(8), Margin = new Thickness(0, 0, 0, 6), Padding = new Thickness(14, 10, 14, 10), Cursor = Cursors.Hand };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            var kv = new Border { Width = 20, Height = 20, CornerRadius = new CornerRadius(4), BorderBrush = Disk.B(0x55FFFFFF), BorderThickness = new Thickness(1.5), VerticalAlignment = VerticalAlignment.Center };
            var cek = new TextBlock { Text = "\uE73E", FontFamily = Disk.IKONE, FontSize = 13, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };
            kv.Child = cek;
            Grid.SetColumn(kv, 0); g.Children.Add(kv);
            g.Children.Add(new TextBlock { Text = s.Naziv, FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) });
            var naslov = (TextBlock)g.Children[g.Children.Count - 1]; Grid.SetColumn(naslov, 1);
            red.Child = g;
            red.MouseLeftButtonUp += delegate
            {
                s.Odabran = !s.Odabran;
                cek.Visibility = s.Odabran ? Visibility.Visible : Visibility.Collapsed;
                kv.Background = s.Odabran ? Disk.AKCENT : Brushes.Transparent;
                kv.BorderBrush = s.Odabran ? Disk.AKCENT : Disk.B(0x55FFFFFF);
            };
            return red;
        }

        void Ukloni()
        {
            var odabrani = stavke.Where(x => x.Odabran).ToList();
            if (odabrani.Count == 0) { status.Text = "Ništa nije označeno."; return; }
            status.Text = "Uklanjam...";
            var th = new System.Threading.Thread(delegate()
            {
                int ok = 0;
                foreach (var s in odabrani)
                {
                    try
                    {
                        Sys.Pokreni("powershell", "-NoProfile -ExecutionPolicy Bypass -Command \"Get-AppxPackage -AllUsers '" + s.Uzorak + "' | Remove-AppxPackage -AllUsers\"");
                        Sys.Pokreni("powershell", "-NoProfile -ExecutionPolicy Bypass -Command \"Get-AppxProvisionedPackage -Online | Where-Object { $_.DisplayName -like '" + s.Uzorak + "' } | Remove-AppxProvisionedPackage -Online\"");
                        ok++;
                    }
                    catch (Exception e) { Sys.Log("debloat " + s.Naziv + ": " + e.Message); }
                }
                int uk = ok;
                try { Dispatcher.Invoke(new Action(delegate() { status.Text = "Uklonjeno/obrađeno: " + uk + " od " + odabrani.Count + "."; })); }
                catch { }
            });
            th.IsBackground = true; th.Start();
        }
    }
}
