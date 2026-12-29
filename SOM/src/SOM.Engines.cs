// Motori za SOM: Defender, Windows Update, widgeti, MojStart
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using Microsoft.Win32;
using System.Security.AccessControl;
using System.Security.Principal;

namespace SOM
{
    static class Adv
    {
        static string Dir { get { return AppDomain.CurrentDomain.BaseDirectory; } }

        // ---- privilegije (za preuzimanje vlasništva nad reg ključem) ----
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr h, int acc, out IntPtr tok);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Auto)] static extern bool LookupPrivilegeValue(string host, string name, out long luid);
        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        struct TP { public int Count; public long Luid; public int Attr; }
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool AdjustTokenPrivileges(IntPtr tok, bool dis, ref TP n, int len, IntPtr prev, IntPtr relen);

        static void Privilegija(string naziv)
        {
            IntPtr tok;
            if (!OpenProcessToken(GetCurrentProcess(), 0x20 | 0x8, out tok)) return;
            long luid;
            if (LookupPrivilegeValue(null, naziv, out luid)) { var tp = new TP { Count = 1, Luid = luid, Attr = 2 }; AdjustTokenPrivileges(tok, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero); }
        }

        static bool UzmiVlasnistvo(string svcPut)
        {
            try
            {
                Privilegija("SeTakeOwnershipPrivilege"); Privilegija("SeRestorePrivilege");
                using (var k = Registry.LocalMachine.OpenSubKey(svcPut, RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryRights.TakeOwnership))
                {
                    var sec = new RegistrySecurity();
                    sec.SetOwner(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null));
                    k.SetAccessControl(sec);
                }
                using (var k = Registry.LocalMachine.OpenSubKey(svcPut, RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryRights.ChangePermissions))
                {
                    var acl = k.GetAccessControl();
                    acl.AddAccessRule(new RegistryAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null), RegistryRights.FullControl, AccessControlType.Allow));
                    k.SetAccessControl(acl);
                }
                return true;
            }
            catch (Exception e) { Sys.Log("vlasnistvo " + svcPut + ": " + e.Message); return false; }
        }

        // ---- servisi ----
        public static void ServisStart(string svc, int val)
        {
            string put = @"SYSTEM\CurrentControlSet\Services\" + svc;
            try { using (var k = Registry.LocalMachine.OpenSubKey(put, true)) { if (k != null) { k.SetValue("Start", val, RegistryValueKind.DWord); return; } } }
            catch { }
            if (UzmiVlasnistvo(put))
                try { using (var k = Registry.LocalMachine.OpenSubKey(put, true)) { if (k != null) k.SetValue("Start", val, RegistryValueKind.DWord); } }
                catch (Exception e) { Sys.Log("ServisStart " + svc + ": " + e.Message); }
        }
        public static int ServisStanje(string svc) { return Sys.RegInt(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Services\" + svc, "Start", 3); }

        // ---- PowerShell skripte ----
        public static string NapisiPs(string ime, string sadrzaj)
        {
            string p = Path.Combine(Dir, ime);
            File.WriteAllText(p, sadrzaj, new UTF8Encoding(false));
            return p;
        }
        public static string Ps(string put, int cekajMs)
        {
            try
            {
                var psi = new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + put + "\"")
                { UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true, CreateNoWindow = true };
                var p = Process.Start(psi);
                string o = p.StandardOutput.ReadToEnd() + p.StandardError.ReadToEnd();
                p.WaitForExit(cekajMs);
                return o;
            }
            catch (Exception e) { Sys.Log("Ps " + put + ": " + e.Message); return ""; }
        }

        // ---- desktop ikone (live) ----
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string c, string w);
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr p, IntPtr a, string c, string w);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);
        [System.Runtime.InteropServices.DllImport("user32.dll")] static extern bool EnumWindows(EnumProc p, IntPtr l);
        delegate bool EnumProc(IntPtr h, IntPtr l);

        static IntPtr DefView()
        {
            IntPtr prog = FindWindow("Progman", null);
            IntPtr dv = FindWindowEx(prog, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (dv != IntPtr.Zero) return dv;
            IntPtr nadjen = IntPtr.Zero;
            EnumWindows(delegate(IntPtr h, IntPtr l)
            {
                IntPtr d = FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
                if (d != IntPtr.Zero) { nadjen = d; return false; }
                return true;
            }, IntPtr.Zero);
            return nadjen;
        }
        public static void SakrijDesktopIkone(bool sakrij)
        {
            IntPtr dv = DefView();
            if (dv == IntPtr.Zero) return;
            IntPtr lv = FindWindowEx(dv, IntPtr.Zero, "SysListView32", null);
            bool vidljivo = lv != IntPtr.Zero && IsWindowVisible(lv);
            if (vidljivo == sakrij) SendMessage(dv, 0x111, (IntPtr)0x7402, IntPtr.Zero);
        }
    }

    // ---------------- Windows Defender ----------------
    static class DefenderMotor
    {
        const string POL = @"SOFTWARE\Policies\Microsoft\Windows Defender";
        public static bool Stanje()
        {
            return Sys.RegInt(Registry.LocalMachine, POL, "DisableAntiSpyware", 0) == 1
                || Sys.RegInt(Registry.LocalMachine, POL + @"\Real-Time Protection", "DisableRealtimeMonitoring", 0) == 1;
        }
        public static void Postavi(bool ugasi) { if (ugasi) Ugasi(); else Vrati(); }

        static void Ugasi()
        {
            Adv.NapisiPs("defender-off.ps1", PAYLOAD);
            string apply = Adv.NapisiPs("defender-apply.ps1", APPLY);
            Adv.Ps(apply, 60000);
        }
        static void Vrati()
        {
            string on = Adv.NapisiPs("defender-on.ps1", REVERT);
            Adv.Ps(on, 60000);
        }

        const string PAYLOAD =
@"$ErrorActionPreference='SilentlyContinue'
$d='HKLM:\SOFTWARE\Policies\Microsoft\Windows Defender'
New-Item $d -Force | Out-Null
Set-ItemProperty $d DisableAntiSpyware 1 -Type DWord
Set-ItemProperty $d DisableAntiVirus 1 -Type DWord
$r=""$d\Real-Time Protection""; New-Item $r -Force | Out-Null
'DisableRealtimeMonitoring','DisableBehaviorMonitoring','DisableOnAccessProtection','DisableScanOnRealtimeEnable','DisableIOAVProtection' | ForEach-Object { Set-ItemProperty $r $_ 1 -Type DWord }
$s=""$d\Spynet""; New-Item $s -Force | Out-Null
Set-ItemProperty $s SpynetReporting 0 -Type DWord
Set-ItemProperty $s SubmitSamplesConsent 2 -Type DWord
try { Set-MpPreference -DisableRealtimeMonitoring $true -ErrorAction Stop } catch {}
try { Set-MpPreference -MAPSReporting 0 -SubmitSamplesConsent 2 -ErrorAction Stop } catch {}
Remove-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows\CurrentVersion\Run' SecurityHealth -ErrorAction SilentlyContinue
'Windows Defender Cache Maintenance','Windows Defender Cleanup','Windows Defender Scheduled Scan','Windows Defender Verification' | ForEach-Object { schtasks /Change /TN ""\Microsoft\Windows\Windows Defender\$_"" /Disable 2>$null }
";

        const string APPLY =
@"$ps = Join-Path $PSScriptRoot 'defender-off.ps1'
try {
  $a = New-ScheduledTaskAction -Execute 'powershell.exe' -Argument ('-NoProfile -WindowStyle Hidden -ExecutionPolicy Bypass -File ""{0}""' -f $ps)
  $t = New-ScheduledTaskTrigger -AtStartup
  $pr = New-ScheduledTaskPrincipal -UserId 'S-1-5-18' -RunLevel Highest
  Register-ScheduledTask -TaskName 'SOM-DefenderOff' -Action $a -Trigger $t -Principal $pr -Force | Out-Null
} catch {}
& powershell -NoProfile -ExecutionPolicy Bypass -File $ps
";

        const string REVERT =
@"$ErrorActionPreference='SilentlyContinue'
$d='HKLM:\SOFTWARE\Policies\Microsoft\Windows Defender'
Remove-Item ""$d\Real-Time Protection"" -Recurse -Force
Remove-Item ""$d\Spynet"" -Recurse -Force
Remove-ItemProperty $d DisableAntiSpyware
Remove-ItemProperty $d DisableAntiVirus
try { Set-MpPreference -DisableRealtimeMonitoring $false -ErrorAction Stop } catch {}
'Windows Defender Cache Maintenance','Windows Defender Cleanup','Windows Defender Scheduled Scan','Windows Defender Verification' | ForEach-Object { schtasks /Change /TN ""\Microsoft\Windows\Windows Defender\$_"" /Enable 2>$null }
Unregister-ScheduledTask -TaskName 'SOM-DefenderOff' -Confirm:$false -ErrorAction SilentlyContinue
";
    }

    // ---------------- Windows Update ----------------
    static class UpdateMotor
    {
        const string AU = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU";
        const string WU = @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate";
        static readonly string[] SERVISI = { "wuauserv", "UsoSvc", "WaaSMedicSvc" };

        public static bool Stanje()
        {
            return Sys.RegInt(Registry.LocalMachine, AU, "NoAutoUpdate", 0) == 1
                || Adv.ServisStanje("wuauserv") == 4;
        }
        public static void Postavi(bool ugasi) { if (ugasi) Ugasi(); else Vrati(); }

        static void Ugasi()
        {
            Sys.RegSetInt(Registry.LocalMachine, AU, "NoAutoUpdate", 1);
            Sys.RegSetInt(Registry.LocalMachine, AU, "AUOptions", 1);
            Sys.RegSetInt(Registry.LocalMachine, WU, "DoNotConnectToWindowsUpdateInternetLocations", 1);
            foreach (var s in SERVISI) Adv.ServisStart(s, 4);
            string p = Adv.NapisiPs("update-off.ps1", OFF);
            Adv.Ps(p, 40000);
        }
        static void Vrati()
        {
            Sys.RegDel(Registry.LocalMachine, AU, "NoAutoUpdate");
            Sys.RegDel(Registry.LocalMachine, AU, "AUOptions");
            Sys.RegDel(Registry.LocalMachine, WU, "DoNotConnectToWindowsUpdateInternetLocations");
            Adv.ServisStart("wuauserv", 3);
            Adv.ServisStart("UsoSvc", 2);
            Adv.ServisStart("WaaSMedicSvc", 3);
            string p = Adv.NapisiPs("update-on.ps1", ON);
            Adv.Ps(p, 40000);
        }

        const string OFF =
@"$ErrorActionPreference='SilentlyContinue'
'wuauserv','UsoSvc','WaaSMedicSvc','bits' | ForEach-Object { Stop-Service $_ -Force }
Get-ScheduledTask -TaskPath '\Microsoft\Windows\WindowsUpdate\' | Disable-ScheduledTask | Out-Null
Get-ScheduledTask -TaskPath '\Microsoft\Windows\UpdateOrchestrator\' | Disable-ScheduledTask | Out-Null
Get-ScheduledTask -TaskPath '\Microsoft\Windows\WaaSMedic\' | Disable-ScheduledTask | Out-Null
";
        const string ON =
@"$ErrorActionPreference='SilentlyContinue'
Get-ScheduledTask -TaskPath '\Microsoft\Windows\WindowsUpdate\' | Enable-ScheduledTask | Out-Null
Get-ScheduledTask -TaskPath '\Microsoft\Windows\UpdateOrchestrator\' | Enable-ScheduledTask | Out-Null
Get-ScheduledTask -TaskPath '\Microsoft\Windows\WaaSMedic\' | Enable-ScheduledTask | Out-Null
";
    }

    // ---------------- Widgeti / Weather (preko Postavki, zbog UCPD) ----------------
    static class WidgetiMotor
    {
        const string ADV = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        public static bool Stanje() { return Sys.RegInt(Registry.CurrentUser, ADV, "TaskbarDa", 1) == 0; }

        public static void Postavi(bool sakrij)
        {
            // Postavke se otvaraju i prekidač se prebaci preko UIAutomation (sinhrono - zove se iz pozadinske niti).
            Process post = null;
            try { post = Process.Start(new ProcessStartInfo("ms-settings:taskbar") { UseShellExecute = true }); }
            catch (Exception e) { Sys.Log("widgeti open: " + e.Message); return; }
            AutomationElement win = null;
            for (int i = 0; i < 24 && win == null; i++) { Thread.Sleep(500); win = NadjiSettings(); }
            if (win == null) { Zatvori(); return; }
            AutomationElement prekidac = null;
            for (int i = 0; i < 12 && prekidac == null; i++)
            {
                try { prekidac = win.FindFirst(TreeScope.Descendants, new PropertyCondition(AutomationElement.AutomationIdProperty, "SystemSettings_DesktopTaskbar_Da_ToggleSwitch")); }
                catch { }
                if (prekidac == null) Thread.Sleep(500);
            }
            if (prekidac != null)
            {
                try
                {
                    object pat;
                    if (prekidac.TryGetCurrentPattern(TogglePattern.Pattern, out pat))
                    {
                        var tp = (TogglePattern)pat;
                        bool ukljucen = tp.Current.ToggleState == ToggleState.On; // On = widgeti vidljivi
                        bool treba = !sakrij;
                        if (ukljucen != treba) tp.Toggle();
                    }
                }
                catch (Exception e) { Sys.Log("widgeti toggle: " + e.Message); }
            }
            Thread.Sleep(500);
            Zatvori();
        }

        static AutomationElement NadjiSettings()
        {
            try
            {
                var root = AutomationElement.RootElement;
                foreach (var ime in new[] { "Settings", "Postavke" })
                {
                    var e = root.FindFirst(TreeScope.Children, new PropertyCondition(AutomationElement.NameProperty, ime));
                    if (e != null) return e;
                }
                foreach (var p in Process.GetProcessesByName("SystemSettings"))
                    if (p.MainWindowHandle != IntPtr.Zero) return AutomationElement.FromHandle(p.MainWindowHandle);
            }
            catch { }
            return null;
        }
        static void Zatvori()
        {
            foreach (var p in Process.GetProcessesByName("SystemSettings"))
                try { if (!p.CloseMainWindow()) p.Kill(); else { p.WaitForExit(1500); if (!p.HasExited) p.Kill(); } } catch { }
        }
    }

    // ---------------- MojStart ----------------
    static class MojStartMotor
    {
        const string RUN = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ADV = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        const string ZADATAK = "MojStart-Pokretac";

        // ugrađena kopija uz SOM (puni se iz MojStart build.sh)
        static string Baza { get { return AppDomain.CurrentDomain.BaseDirectory; } }
        static string BundleExe { get { return Path.Combine(Baza, @"MojStart\MojStart.exe"); } }
        // ciljna lokacija na računaru
        static string CiljDir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Programs\MojStart"); } }
        static string Exe { get { return Path.Combine(CiljDir, "MojStart.exe"); } }

        static bool ZadatakPostoji()
        {
            string o = Sys.Pokreni("schtasks", "/query /tn \"" + ZADATAK + "\"");
            return o.IndexOf(ZADATAK, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        public static bool Stanje()
        {
            return ZadatakPostoji();
        }

        public static void Postavi(bool ukljuci)
        {
            if (ukljuci)
            {
                try
                {
                    Ugasi();                          // da se exe može prepisati
                    if (File.Exists(BundleExe)) KopirajSve(Path.GetDirectoryName(BundleExe), CiljDir);
                    Sys.RegDel(Registry.CurrentUser, RUN, "MojStart"); // ukloni stari neelevated autostart
                    RegistrujZadatak();               // elevated, logon + na zahtjev (SOM je admin → bez UAC)
                    Sys.RegSetInt(Registry.CurrentUser, ADV, "HideIcons", 1);
                    Adv.SakrijDesktopIkone(true);
                    Sys.Pokreni("schtasks", "/run /tn \"" + ZADATAK + "\"");
                }
                catch (Exception e) { Sys.Log("mojstart postavi: " + e.Message); }
            }
            else
            {
                try
                {
                    Ugasi();
                    Sys.Pokreni("schtasks", "/delete /tn \"" + ZADATAK + "\" /f");
                    Sys.RegDel(Registry.CurrentUser, RUN, "MojStart");
                    Sys.RegSetInt(Registry.CurrentUser, ADV, "HideIcons", 0);
                    Adv.SakrijDesktopIkone(false);
                }
                catch (Exception e) { Sys.Log("mojstart off: " + e.Message); }
            }
        }

        // Auto-update: ako je MojStart uključen i ugrađena kopija novija od instalirane → zamijeni i restartuj.
        public static void AzurirajAkoTreba()
        {
            try
            {
                if (!ZadatakPostoji() || !File.Exists(BundleExe)) return;
                bool noviji = !File.Exists(Exe) || File.GetLastWriteTimeUtc(BundleExe) > File.GetLastWriteTimeUtc(Exe);
                if (!noviji) return;
                Ugasi();
                KopirajSve(Path.GetDirectoryName(BundleExe), CiljDir);
                Sys.Pokreni("schtasks", "/run /tn \"" + ZADATAK + "\"");
                Sys.Log("mojstart auto-update ok");
            }
            catch (Exception e) { Sys.Log("mojstart auto: " + e.Message); }
        }

        static void Ugasi()
        {
            try { Sys.Pokreni("schtasks", "/end /tn \"" + ZADATAK + "\""); } catch { }
            foreach (var p in Process.GetProcessesByName("MojStart")) { try { p.Kill(); p.WaitForExit(3000); } catch { } }
        }

        static void KopirajSve(string src, string dst)
        {
            Directory.CreateDirectory(dst);
            foreach (var f in Directory.GetFiles(src)) File.Copy(f, Path.Combine(dst, Path.GetFileName(f)), true);
            foreach (var d in Directory.GetDirectories(src)) KopirajSve(d, Path.Combine(dst, Path.GetFileName(d)));
        }

        static void RegistrujZadatak()
        {
            string user = Environment.UserDomainName + "\\" + Environment.UserName;
            string xml = XMLT.Replace("%USER%", user).Replace("%TARGET%", Exe).Replace("%DIR%", CiljDir);
            string tmp = Path.Combine(Path.GetTempPath(), "mojstart-task.xml");
            File.WriteAllText(tmp, xml, System.Text.Encoding.Unicode);
            Sys.Pokreni("schtasks", "/create /tn \"" + ZADATAK + "\" /xml \"" + tmp + "\" /f");
            try { File.Delete(tmp); } catch { }
        }

        const string XMLT = @"<?xml version='1.0' encoding='UTF-16'?>
<Task version='1.2' xmlns='http://schemas.microsoft.com/windows/2004/02/mit/task'>
  <RegistrationInfo><Description>MojStart s najvisim pravima (SOM).</Description></RegistrationInfo>
  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>%USER%</UserId><Delay>PT4S</Delay></LogonTrigger></Triggers>
  <Principals><Principal id='Author'><UserId>%USER%</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <AllowHardTerminate>true</AllowHardTerminate>
    <StartWhenAvailable>true</StartWhenAvailable>
    <IdleSettings><StopOnIdleEnd>false</StopOnIdleEnd><RestartOnIdle>false</RestartOnIdle></IdleSettings>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Hidden>false</Hidden>
    <RunOnlyIfIdle>false</RunOnlyIfIdle>
    <WakeToRun>false</WakeToRun>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <Priority>5</Priority>
  </Settings>
  <Actions Context='Author'><Exec><Command>%TARGET%</Command><WorkingDirectory>%DIR%</WorkingDirectory></Exec></Actions>
</Task>";
    }

    // ---------------- Boot: svi procesori + sva memorija (msconfig) ----------------
    static class BootMotor
    {
        static int NumProc()
        {
            try
            {
                string o = Sys.Pokreni("bcdedit", "/enum {current}");
                foreach (var linija in o.Split('\n'))
                {
                    string t = linija.Trim();
                    if (t.StartsWith("numproc", StringComparison.OrdinalIgnoreCase))
                    {
                        var dio = t.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                        int v;
                        if (dio.Length >= 2 && int.TryParse(dio[dio.Length - 1], out v)) return v;
                    }
                }
            }
            catch (Exception e) { Sys.Log("bcdedit enum: " + e.Message); }
            return 0;
        }

        static bool ImaOgranicenjeMemorije()
        {
            try
            {
                string o = Sys.Pokreni("bcdedit", "/enum {current}").ToLowerInvariant();
                return o.Contains("truncatememory") || o.Contains("removememory");
            }
            catch { return false; }
        }

        public static bool Stanje()
        {
            // "uključeno" = broj procesora na maksimumu i nema ograničenja memorije
            return NumProc() == Environment.ProcessorCount && !ImaOgranicenjeMemorije();
        }

        public static void Postavi(bool ukljuci)
        {
            if (ukljuci)
            {
                Sys.Pokreni("bcdedit", "/set {current} numproc " + Environment.ProcessorCount);
                Sys.Pokreni("bcdedit", "/deletevalue {current} truncatememory");
                Sys.Pokreni("bcdedit", "/deletevalue {current} removememory");
            }
            else
            {
                Sys.Pokreni("bcdedit", "/deletevalue {current} numproc");
                Sys.Pokreni("bcdedit", "/deletevalue {current} truncatememory");
                Sys.Pokreni("bcdedit", "/deletevalue {current} removememory");
            }
        }
    }
}
