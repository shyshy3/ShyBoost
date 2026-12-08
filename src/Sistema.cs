// Shy Boost - parte do sistema (Windows, registro, energia, limpeza, Modo Jogo)
// Compatível com o compilador C# 5 que vem no Windows (.NET Framework 4.x).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Runtime.InteropServices;
using System.Security;
using System.ServiceProcess;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using Microsoft.Win32;
using IOPath = System.IO.Path;

namespace OtimizadorJogos
{
    // ------------------------------------------------------------------ Sobre o programa
    public static class AppInfo
    {
        public const string Nome = "Shy Boost";
        public const string Autor = "Shy";
        public const string Versao = "1.0";
        public const string Id = "ShyBoost";            // pasta de dados, tarefa e processo do Modo Jogo
        public const string Repo = "shyshy3/ShyBoost";          // código (vai ficar privado)
        public const string Versoes = "shyshy3/ShyBoost-versoes"; // de onde vêm as atualizações e o arquivo de ativação
    }

    // ------------------------------------------------------------------ Atualização pelo GitHub
    public class UpdateInfo { public string Tag, Url, Notas; public Version Ver; }

    public static class Updater
    {
        static WebClient Client()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var wc = new WebClient { Encoding = Encoding.UTF8 };
            wc.Headers.Add("User-Agent", AppInfo.Id);
            return wc;
        }

        public static Version Current()
        {
            Version v;
            return Version.TryParse(AppInfo.Versao, out v) ? v : new Version(0, 0);
        }

        // Última versão publicada (null se não deu para consultar).
        // Usa a página de Releases (e não a API do GitHub, que tem limite de consultas por hora).
        public static UpdateInfo Latest()
        {
            UpdateInfo i = null;
            try { i = LatestFrom(AppInfo.Versoes); } catch { }
            return i ?? LatestFrom(AppInfo.Repo);       // enquanto o repositório das versões estiver vazio
        }

        static UpdateInfo LatestFrom(string repo)
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            string tag = null;
            var req = (HttpWebRequest)WebRequest.Create("https://github.com/" + repo + "/releases/latest");
            req.AllowAutoRedirect = false;
            req.UserAgent = AppInfo.Id;
            req.Timeout = 15000;
            using (var resp = (HttpWebResponse)req.GetResponse())
            {
                string loc = resp.Headers["Location"] ?? "";
                int k = loc.IndexOf("/tag/", StringComparison.OrdinalIgnoreCase);
                if (k >= 0) tag = Uri.UnescapeDataString(loc.Substring(k + 5).Trim('/'));
            }
            Version v;
            if (string.IsNullOrEmpty(tag) || !Version.TryParse(tag.TrimStart('v', 'V'), out v)) return null;
            return new UpdateInfo
            {
                Tag = tag, Ver = v,
                Url = "https://github.com/" + repo + "/releases/download/" + tag + "/ShyBoost.exe",
                Notas = NotesFor(repo, tag)
            };
        }

        // Texto da versão, lido do feed de Releases (se falhar, fica sem texto)
        static string NotesFor(string repo, string tag)
        {
            try
            {
                string xml;
                using (var wc = Client()) xml = wc.DownloadString("https://github.com/" + repo + "/releases.atom");
                int e = xml.IndexOf("/releases/tag/" + tag, StringComparison.OrdinalIgnoreCase);
                if (e < 0) e = xml.IndexOf("<entry>", StringComparison.Ordinal);
                int c = xml.IndexOf("<content", e, StringComparison.Ordinal);
                if (c < 0) return "";
                c = xml.IndexOf('>', c) + 1;
                int end = xml.IndexOf("</content>", c, StringComparison.Ordinal);
                string html = WebUtility.HtmlDecode(xml.Substring(c, end - c));
                html = Regex.Replace(html, @"<li>", "\n- ", RegexOptions.IgnoreCase);
                html = Regex.Replace(html, @"</p>|<br\s*/?>|</li>|</ul>", "\n", RegexOptions.IgnoreCase);
                html = Regex.Replace(html, "<[^>]+>", "");
                return WebUtility.HtmlDecode(html).Trim();
            }
            catch { return ""; }
        }

        public static bool IsNewer(UpdateInfo i) { return i != null && !string.IsNullOrEmpty(i.Url) && i.Ver > Current(); }

        // Baixa a versão nova e troca o .exe depois que o app fechar
        // Texto do que mudou, sem as linhas técnicas do commit
        public static List<string> CleanNotes(string notas)
        {
            return (notas ?? "").Split('\n').Select(x => x.TrimEnd('\r').Trim())
                .Where(x => x.Length > 0 && !x.StartsWith("Co-Authored-By", StringComparison.OrdinalIgnoreCase) && !x.StartsWith("Claude-Session", StringComparison.OrdinalIgnoreCase))
                .ToList();
        }

        // Baixa a versão nova avisando o progresso (0 a 100)
        public static string Download(UpdateInfo i, Action<int> progress)
        {
            string tmp = IOPath.Combine(IOPath.GetTempPath(), AppInfo.Id + "_novo.exe");
            using (var wc = Client())
            {
                wc.DownloadProgressChanged += (s, e) => progress(e.ProgressPercentage);
                wc.DownloadFileTaskAsync(new Uri(i.Url), tmp).Wait();
            }
            if (new FileInfo(tmp).Length < 50000) throw new Exception("o arquivo baixado veio incompleto.");
            return tmp;
        }

        public static void Install(UpdateInfo i) { Apply(Download(i, p => { })); }

        // Abre a versão nova pedindo para ela se copiar por cima desta depois que este app fechar
        public static void Apply(string tmp)
        {
            string exe = Process.GetCurrentProcess().MainModule.FileName;
            int pid = Process.GetCurrentProcess().Id;
            Process.Start(new ProcessStartInfo(tmp, "--aplicar-atualizacao " + pid + " \"" + exe + "\"") { UseShellExecute = true });
        }

        // Roda dentro da versão nova (baixada na pasta temporária): espera o app antigo fechar, se copia e abre
        public static void Finish(int pid, string target)
        {
            try { Process.GetProcessById(pid).WaitForExit(30000); } catch { }
            string me = Process.GetCurrentProcess().MainModule.FileName;
            Exception last = null;
            for (int i = 0; i < 30; i++)
            {
                try { File.Copy(me, target, true); last = null; break; }
                catch (Exception ex) { last = ex; Thread.Sleep(500); }
            }
            if (last != null) { Log.Write("Atualização: não consegui substituir o arquivo: " + last.Message); target = me; }
            Process.Start(new ProcessStartInfo(target) { UseShellExecute = true });
        }

        // Apaga a cópia temporária que sobra depois de atualizar
        public static void CleanTemp()
        {
            try
            {
                string tmp = IOPath.Combine(IOPath.GetTempPath(), AppInfo.Id + "_novo.exe");
                if (File.Exists(tmp) && !string.Equals(tmp, Process.GetCurrentProcess().MainModule.FileName, StringComparison.OrdinalIgnoreCase)) File.Delete(tmp);
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------ Windows (P/Invoke)
    public class MonInfo { public string Device; public int W; public int H; public int Hz; public int MaxHz; }

    public static class Native
    {
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        struct DEVMODE
        {
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmDeviceName;
            public short dmSpecVersion; public short dmDriverVersion; public short dmSize; public short dmDriverExtra;
            public int dmFields; public int dmPositionX; public int dmPositionY; public int dmDisplayOrientation; public int dmDisplayFixedOutput;
            public short dmColor; public short dmDuplex; public short dmYResolution; public short dmTTOption; public short dmCollate;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string dmFormName;
            public short dmLogPixels; public int dmBitsPerPel; public int dmPelsWidth; public int dmPelsHeight;
            public int dmDisplayFlags; public int dmDisplayFrequency; public int dmICMMethod; public int dmICMIntent;
            public int dmMediaType; public int dmDitherType; public int dmReserved1; public int dmReserved2;
            public int dmPanningWidth; public int dmPanningHeight;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct SYSTEM_POWER_STATUS
        {
            public byte ACLineStatus; public byte BatteryFlag; public byte BatteryLifePercent; public byte SystemStatusFlag;
            public int BatteryLifeTime; public int BatteryFullLifeTime;
        }

        [StructLayout(LayoutKind.Sequential)]
        struct SHQUERYRBINFO { public int cbSize; public long i64Size; public long i64NumItems; }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplayDevices(string dev, uint i, ref DISPLAY_DEVICE d, uint f);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern bool EnumDisplaySettings(string dev, int mode, ref DEVMODE dm);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int ChangeDisplaySettingsEx(string dev, ref DEVMODE dm, IntPtr h, uint f, IntPtr l);
        [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint a, uint b, int[] p, uint f);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int a, ref int v, int s);
        [DllImport("kernel32.dll")] static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS s);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHQueryRecycleBin(string root, ref SHQUERYRBINFO info);
        [DllImport("shell32.dll", CharSet = CharSet.Unicode)] static extern int SHEmptyRecycleBin(IntPtr hwnd, string root, uint flags);

        public static List<MonInfo> ListMonitors()
        {
            var r = new List<MonInfo>();
            for (uint i = 0; ; i++)
            {
                var d = new DISPLAY_DEVICE(); d.cb = Marshal.SizeOf(d);
                if (!EnumDisplayDevices(null, i, ref d, 0)) break;
                if ((d.StateFlags & 1) == 0) continue;
                var cur = new DEVMODE(); cur.dmSize = (short)Marshal.SizeOf(cur);
                if (!EnumDisplaySettings(d.DeviceName, -1, ref cur)) continue;
                int max = cur.dmDisplayFrequency;
                for (int m = 0; ; m++)
                {
                    var dm = new DEVMODE(); dm.dmSize = (short)Marshal.SizeOf(dm);
                    if (!EnumDisplaySettings(d.DeviceName, m, ref dm)) break;
                    if (dm.dmPelsWidth == cur.dmPelsWidth && dm.dmPelsHeight == cur.dmPelsHeight && dm.dmDisplayFrequency > max) max = dm.dmDisplayFrequency;
                }
                r.Add(new MonInfo { Device = d.DeviceName, W = cur.dmPelsWidth, H = cur.dmPelsHeight, Hz = cur.dmDisplayFrequency, MaxHz = max });
            }
            return r;
        }

        // Resoluções que o monitor principal aceita (ex.: "1920x1080"), da maior para a menor
        public static List<string> Resolutions()
        {
            var set = new List<Tuple<int, int>>();
            for (int m = 0; ; m++)
            {
                var dm = new DEVMODE(); dm.dmSize = (short)Marshal.SizeOf(dm);
                if (!EnumDisplaySettings(null, m, ref dm)) break;
                if (dm.dmPelsWidth >= 1280 && dm.dmPelsHeight >= 720 && !set.Any(t => t.Item1 == dm.dmPelsWidth && t.Item2 == dm.dmPelsHeight))
                    set.Add(Tuple.Create(dm.dmPelsWidth, dm.dmPelsHeight));
            }
            return set.OrderByDescending(t => t.Item1 * t.Item2).Select(t => t.Item1 + "x" + t.Item2).ToList();
        }

        public static int SetHz(string dev, int hz)
        {
            var dm = new DEVMODE(); dm.dmSize = (short)Marshal.SizeOf(dm);
            if (!EnumDisplaySettings(dev, -1, ref dm)) return -99;
            dm.dmDisplayFrequency = hz; dm.dmFields = 0x400000;
            return ChangeDisplaySettingsEx(dev, ref dm, IntPtr.Zero, 1, IntPtr.Zero);
        }

        public static void SetMouseAccel(bool on)
        {
            int[] v = on ? new int[] { 6, 10, 1 } : new int[] { 0, 0, 0 };
            SystemParametersInfo(4, 0, v, 3);
        }

        [DllImport("user32.dll", EntryPoint = "SystemParametersInfo")] static extern bool SpiPtr(uint a, uint b, IntPtr p, uint f);
        public static void SetKeyboardDelay(int d) { SpiPtr(0x17, (uint)d, IntPtr.Zero, 3); }

        public static void DarkTitle(IntPtr h) { int v = 1; DwmSetWindowAttribute(h, 20, ref v, 4); }

        // Barra de título escura e na cor do app (cor no formato 0xBBGGRR; a cor só funciona no Windows 11)
        public static void Caption(IntPtr h, int bgr)
        {
            DarkTitle(h);
            int c = bgr; DwmSetWindowAttribute(h, 35, ref c, 4);
            int t = 0xF7F0F1; DwmSetWindowAttribute(h, 36, ref t, 4);
        }

        public static bool OnAC()
        {
            SYSTEM_POWER_STATUS s;
            if (!GetSystemPowerStatus(out s)) return true;
            return s.ACLineStatus != 0;
        }

        public static long RecycleSize()
        {
            var info = new SHQUERYRBINFO(); info.cbSize = Marshal.SizeOf(info);
            return SHQueryRecycleBin(null, ref info) == 0 ? info.i64Size : 0;
        }

        public static void EmptyRecycle() { SHEmptyRecycleBin(IntPtr.Zero, null, 0x7); }
    }

    // ------------------------------------------------------------------ Utilidades
    public static class Reg
    {
        public static object Get(RegistryKey root, string path, string name, object def)
        {
            try
            {
                using (var k = root.OpenSubKey(path))
                {
                    if (k == null) return def;
                    var v = k.GetValue(name);
                    return v ?? def;
                }
            }
            catch { return def; }
        }

        public static int GetInt(RegistryKey root, string path, string name, int def)
        {
            var v = Get(root, path, name, null);
            if (v == null) return def;
            try { return Convert.ToInt32(v); } catch { return def; }
        }

        public static void Set(RegistryKey root, string path, string name, object value, RegistryValueKind kind)
        {
            using (var k = root.CreateSubKey(path)) { k.SetValue(name, value, kind); }
        }

        public static void Delete(RegistryKey root, string path, string name)
        {
            try { using (var k = root.OpenSubKey(path, true)) { if (k != null) k.DeleteValue(name, false); } } catch { }
        }
    }

    public static class Util
    {
        public static int Run(string exe, string args, int timeoutMs = 20000)
        {
            var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true };
            using (var p = Process.Start(psi))
            {
                p.WaitForExit(timeoutMs);
                return p.HasExited ? p.ExitCode : -1;
            }
        }

        public static void Open(string target) { try { Process.Start(target); } catch { } }

        public static string Fmt(long b)
        {
            if (b >= 1L << 30) return (b / (double)(1L << 30)).ToString("N2") + " GB";
            if (b >= 1L << 20) return (b / (double)(1L << 20)).ToString("N0") + " MB";
            return (b / 1024.0).ToString("N0") + " KB";
        }

        public static List<ManagementObject> Wmi(string query)
        {
            try
            {
                using (var s = new ManagementObjectSearcher(query)) return s.Get().Cast<ManagementObject>().ToList();
            }
            catch { return new List<ManagementObject>(); }
        }

        public static string S(ManagementObject o, string prop)
        {
            try { var v = o[prop]; return v == null ? "" : v.ToString().Trim(); } catch { return ""; }
        }

        public static long L(ManagementObject o, string prop)
        {
            try { var v = o[prop]; return v == null ? 0 : Convert.ToInt64(v); } catch { return 0; }
        }
    }

    public static class Log
    {
        public static readonly string Dir = IOPath.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), AppInfo.Id);
        public static string LogFile { get { return IOPath.Combine(Dir, "historico.txt"); } }

        public static void Write(string msg)
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.AppendAllText(LogFile, DateTime.Now.ToString("dd/MM/yyyy HH:mm:ss") + "  " + msg + "\r\n", Encoding.UTF8);
            }
            catch { }
        }

        public static List<string> Last(string filtro, int n)
        {
            try
            {
                if (!File.Exists(LogFile)) return new List<string>();
                var l = File.ReadAllLines(LogFile, Encoding.UTF8).Where(x => x.Contains(filtro)).ToList();
                return l.Skip(Math.Max(0, l.Count - n)).ToList();
            }
            catch { return new List<string>(); }
        }
    }

    // ------------------------------------------------------------------ Energia
    public static class Power
    {
        public const string Best = "ded574b5-45a0-4f42-8737-46345c09c238";
        public const string Balanced = "00000000-0000-0000-0000-000000000000";
        const string Key = @"SYSTEM\CurrentControlSet\Control\Power\User\PowerSchemes";

        public static string GetOverlay()
        {
            string name = Native.OnAC() ? "ActiveOverlayAcPowerScheme" : "ActiveOverlayDcPowerScheme";
            var v = Reg.Get(Registry.LocalMachine, Key, name, null) as string;
            return string.IsNullOrEmpty(v) ? Balanced : v.Trim().ToLowerInvariant();
        }

        public static bool SetOverlay(string guid) { return Util.Run("powercfg.exe", "/overlaysetactive " + guid) == 0; }
    }

    // ------------------------------------------------------------------ Inicialização
    public class StartupItem
    {
        public string Name, Command, ApprovedPath, Origem, Empresa, Descricao, StorePath;
        public RegistryKey Root;
        public bool Enabled, IsStore;
        public string Classe;      // "desligar" = pode desligar, "manter" = deixe ligado, null = você decide
    }

    public static class Startup
    {
        const string AP = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved";
        const string STORE = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\SystemAppData";

        // Programas que costumam abrir sozinhos sem necessidade
        static readonly Regex PodeDesligar = new Regex(
            @"onedrive|discord|steam|epicgames|riotclient|roblox|teams|spotify|battle\.net|eadesktop|origin|ubisoft|upc\.exe|skype|zoom|" +
            @"msedge|microsoftedgeautolaunch|opera|firefox|googledrive|dropbox|ccleaner|utorrent|qbittorrent|whatsapp|telegram|xboxapp|gamingapp|" +
            @"adobe ?(creative|acrobat|updater)|ccxprocess|itunes|ituneshelper|lghub|icue|overwolf|medal|outplayed|parsec|anydesk",
            RegexOptions.IgnoreCase);

        // Coisas que é melhor deixar ligadas (segurança, áudio, touchpad, drivers e app do fabricante)
        static readonly Regex Manter = new Regex(
            @"securityhealth|windows ?defender|rtkaud|realtek|waves|dolby|nahimic|synaptics|syntp|etdctrl|elan|igfx|intel|nvidia|nvcontainer|amd|radeon|" +
            @"acer|nitrosense|predatorsense|lenovo|vantage|legion|asus|armoury|msi center|dragon center|omen|alienware|dell|hp |bluetooth|thunderbolt|" +
            @"antivirus|avast|avg|kaspersky|bitdefender|eset|norton|mcafee|malwarebytes",
            RegexOptions.IgnoreCase);

        static bool IsEnabled(RegistryKey root, string ap, string name)
        {
            var v = Reg.Get(root, ap, name, null) as byte[];
            if (v == null || v.Length == 0) return true;
            return (v[0] & 1) == 0;
        }

        public static string ExePath(string cmd)
        {
            if (string.IsNullOrEmpty(cmd)) return null;
            cmd = Environment.ExpandEnvironmentVariables(cmd.Trim());
            if (cmd.StartsWith("\""))
            {
                int j = cmd.IndexOf('"', 1);
                return j > 1 ? cmd.Substring(1, j - 1) : null;
            }
            int e = cmd.IndexOf(".exe", StringComparison.OrdinalIgnoreCase);
            return e > 0 ? cmd.Substring(0, e + 4) : cmd;
        }

        static void Fill(StartupItem it)
        {
            try
            {
                string exe = ExePath(it.Command);
                if (exe != null && File.Exists(exe) && exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
                {
                    var vi = FileVersionInfo.GetVersionInfo(exe);
                    it.Empresa = (vi.CompanyName ?? "").Trim();
                    it.Descricao = (vi.FileDescription ?? "").Trim();
                }
            }
            catch { }
            string all = it.Name + " " + it.Command + " " + it.Empresa + " " + it.Descricao;
            if (Manter.IsMatch(all)) it.Classe = "manter";
            else if (PodeDesligar.IsMatch(all)) it.Classe = "desligar";
        }

        static void AddRun(List<StartupItem> list, RegistryKey root, string path, string ap, string origem)
        {
            try
            {
                using (var k = root.OpenSubKey(path))
                {
                    if (k == null) return;
                    foreach (var n in k.GetValueNames())
                    {
                        if (string.IsNullOrEmpty(n)) continue;
                        list.Add(new StartupItem { Name = n, Command = Convert.ToString(k.GetValue(n)), Root = root, ApprovedPath = ap, Origem = origem, Enabled = IsEnabled(root, ap, n) });
                    }
                }
            }
            catch { }
        }

        static void AddFolder(List<StartupItem> list, string dir, RegistryKey root, string ap, string origem)
        {
            try
            {
                if (string.IsNullOrEmpty(dir) || !Directory.Exists(dir)) return;
                foreach (var f in Directory.GetFiles(dir))
                {
                    string n = IOPath.GetFileName(f);
                    if (n.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                    list.Add(new StartupItem { Name = n, Command = f, Root = root, ApprovedPath = ap, Origem = origem, Enabled = IsEnabled(root, ap, n) });
                }
            }
            catch { }
        }

        // Apps da Microsoft Store que abrem com o Windows (ex.: Parsec, Spotify da Store)
        static void AddStore(List<StartupItem> list)
        {
            try
            {
                using (var k = Registry.CurrentUser.OpenSubKey(STORE))
                {
                    if (k == null) return;
                    foreach (var pkg in k.GetSubKeyNames())
                        using (var pk = k.OpenSubKey(pkg))
                        {
                            if (pk == null) continue;
                            foreach (var task in pk.GetSubKeyNames())
                                using (var tk = pk.OpenSubKey(task))
                                {
                                    if (tk == null || tk.GetValue("State") == null) continue;
                                    int st = Convert.ToInt32(tk.GetValue("State"));
                                    if (st == 3 || st == 4) continue;     // 3/4 = definido por política, não dá para mudar
                                    string fam = pkg.Split('_')[0];
                                    list.Add(new StartupItem
                                    {
                                        Name = task.Equals("StartupTask", StringComparison.OrdinalIgnoreCase) || task.Equals("StartupId", StringComparison.OrdinalIgnoreCase) ? fam : task,
                                        Command = fam, Origem = "App da Microsoft Store", IsStore = true,
                                        StorePath = STORE + "\\" + pkg + "\\" + task, Enabled = st == 2
                                    });
                                }
                        }
                }
            }
            catch { }
        }

        public static List<StartupItem> List()
        {
            var l = new List<StartupItem>();
            AddRun(l, Registry.CurrentUser, @"Software\Microsoft\Windows\CurrentVersion\Run", AP + @"\Run", "Usuário");
            AddRun(l, Registry.LocalMachine, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run", AP + @"\Run", "Todos os usuários");
            AddRun(l, Registry.LocalMachine, @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Run", AP + @"\Run32", "Todos os usuários (32 bits)");
            AddFolder(l, Environment.GetFolderPath(Environment.SpecialFolder.Startup), Registry.CurrentUser, AP + @"\StartupFolder", "Pasta Inicializar");
            AddFolder(l, Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), Registry.LocalMachine, AP + @"\StartupFolder", "Pasta Inicializar (todos)");
            AddStore(l);
            foreach (var it in l) Fill(it);
            return l.OrderBy(i => i.Name, StringComparer.OrdinalIgnoreCase).ToList();
        }

        public static void SetEnabled(StartupItem it, bool on)
        {
            if (it.IsStore)
            {
                Reg.Set(Registry.CurrentUser, it.StorePath, "State", on ? 2 : 1, RegistryValueKind.DWord);
            }
            else
            {
                var b = new byte[12];
                if (on) b[0] = 2;
                else { b[0] = 3; Array.Copy(BitConverter.GetBytes(DateTime.Now.ToFileTime()), 0, b, 4, 8); }
                Reg.Set(it.Root, it.ApprovedPath, it.Name, b, RegistryValueKind.Binary);
            }
            it.Enabled = on;
        }
    }

    // ------------------------------------------------------------------ Limpeza
    public class CleanTarget
    {
        public string Id, Nome, Path, Desc;
        public bool Sel, Warn;
        public long Size = -1;
    }

    public static class Cleaner
    {
        static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        static string WinDir { get { return Environment.GetFolderPath(Environment.SpecialFolder.Windows); } }

        public static readonly List<CleanTarget> Targets = new List<CleanTarget>
        {
            new CleanTarget { Id = "tempu",   Nome = "Temporários do usuário",      Path = IOPath.GetTempPath(), Sel = true, Desc = "Restos de instalações e programas. Seguro." },
            new CleanTarget { Id = "tempw",   Nome = "Temporários do Windows",      Path = IOPath.Combine(WinDir, "Temp"), Sel = true, Desc = "Arquivos temporários do sistema. Seguro." },
            new CleanTarget { Id = "wu",      Nome = "Cache do Windows Update",     Path = IOPath.Combine(WinDir, @"SoftwareDistribution\Download"), Sel = true, Desc = "Instaladores de atualizações já aplicadas. Seguro; o serviço de atualização pausa só durante a limpeza." },
            new CleanTarget { Id = "recycle", Nome = "Lixeira",                     Path = null, Desc = "Apaga de vez o que está na lixeira." },
            new CleanTarget { Id = "d3d",     Nome = "Cache de shaders do DirectX", Path = IOPath.Combine(Local, "D3DSCache"), Warn = true, Desc = "Cuidado: os jogos podem engasgar nas primeiras partidas enquanto recriam o cache. Só limpe se um jogo tiver bug gráfico." },
            new CleanTarget { Id = "nv",      Nome = "Cache de shaders da NVIDIA",  Path = IOPath.Combine(Local, @"NVIDIA\DXCache"), Warn = true, Desc = "Mesmo cuidado do item acima." }
        };

        public static long FolderSize(string p)
        {
            if (string.IsNullOrEmpty(p) || !Directory.Exists(p)) return 0;
            long t = 0;
            var stack = new Stack<string>(); stack.Push(p);
            while (stack.Count > 0)
            {
                var d = stack.Pop();
                try
                {
                    foreach (var f in Directory.GetFiles(d)) { try { t += new FileInfo(f).Length; } catch { } }
                    foreach (var s in Directory.GetDirectories(d))
                    {
                        try { if ((File.GetAttributes(s) & FileAttributes.ReparsePoint) == 0) stack.Push(s); } catch { }
                    }
                }
                catch { }
            }
            return t;
        }

        public static long SizeOf(CleanTarget t) { return t.Id == "recycle" ? Native.RecycleSize() : FolderSize(t.Path); }

        static void DeleteContents(string p)
        {
            if (string.IsNullOrEmpty(p) || !Directory.Exists(p)) return;
            try { foreach (var f in Directory.GetFiles(p)) { try { File.SetAttributes(f, FileAttributes.Normal); File.Delete(f); } catch { } } } catch { }
            try
            {
                foreach (var d in Directory.GetDirectories(p))
                {
                    try
                    {
                        if ((File.GetAttributes(d) & FileAttributes.ReparsePoint) != 0) { Directory.Delete(d); continue; }
                        DeleteContents(d);
                        Directory.Delete(d);
                    }
                    catch { }
                }
            }
            catch { }
        }

        static void Svc(string name, bool start)
        {
            try
            {
                using (var sc = new ServiceController(name))
                {
                    if (start) { if (sc.Status == ServiceControllerStatus.Stopped) sc.Start(); }
                    else if (sc.Status != ServiceControllerStatus.Stopped) { sc.Stop(); sc.WaitForStatus(ServiceControllerStatus.Stopped, TimeSpan.FromSeconds(20)); }
                }
            }
            catch { }
        }

        public static long Clean(CleanTarget t)
        {
            long before = SizeOf(t);
            if (t.Id == "recycle") Native.EmptyRecycle();
            else
            {
                if (t.Id == "wu") { Svc("wuauserv", false); Svc("bits", false); }
                DeleteContents(t.Path);
                if (t.Id == "wu") { Svc("bits", true); Svc("wuauserv", true); }
            }
            t.Size = SizeOf(t);
            return Math.Max(0, before - t.Size);
        }
    }

    // ------------------------------------------------------------------ Ponto de restauração
    public static class Restore
    {
        public static void Create()
        {
            const string k = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\SystemRestore";
            try
            {
                using (var mc = new ManagementClass(@"\\.\root\default", "SystemRestore", null))
                {
                    try
                    {
                        var en = mc.GetMethodParameters("Enable");
                        en["Drive"] = Environment.GetEnvironmentVariable("SystemDrive") + "\\";
                        mc.InvokeMethod("Enable", en, null);
                    }
                    catch { }
                    Reg.Set(Registry.LocalMachine, k, "SystemRestorePointCreationFrequency", 0, RegistryValueKind.DWord);
                    var p = mc.GetMethodParameters("CreateRestorePoint");
                    p["Description"] = AppInfo.Nome + " " + DateTime.Now.ToString("dd/MM HH:mm");
                    p["RestorePointType"] = 12;
                    p["EventType"] = 100;
                    var r = mc.InvokeMethod("CreateRestorePoint", p, null);
                    uint rv = Convert.ToUInt32(r["ReturnValue"]);
                    if (rv != 0) throw new Exception("o Windows devolveu o código " + rv + " (a Proteção do Sistema pode estar desativada).");
                }
            }
            finally { Reg.Delete(Registry.LocalMachine, k, "SystemRestorePointCreationFrequency"); }
        }
    }

    // ------------------------------------------------------------------ Modo Jogo automático
    public class GameDef { public string Nome, Pattern; public string[] Launchers; }
    public class AppDef { public string Id, Nome; public string[] Procs; }

    public class GameModeConfig
    {
        public bool Ativo;
        public List<string> Fechar = new List<string>();
        public List<string> Extras = new List<string>();
    }

    public static class GameMode
    {
        public const string TaskName = AppInfo.Id + "_ModoJogo";
        const string OldTaskName = "OtimizadorJogos_ModoJogo";
        const string MutexName = @"Local\" + AppInfo.Id + "_ModoJogo";
        static string CfgFile { get { return IOPath.Combine(Log.Dir, "modojogo.cfg"); } }
        static string StateFile { get { return IOPath.Combine(Log.Dir, "modojogo-estado.txt"); } }
        public static string WatcherExe { get { return IOPath.Combine(Log.Dir, AppInfo.Id + ".exe"); } }

        static string[] A(params string[] s) { return s; }

        public static readonly GameDef[] Catalog =
        {
            new GameDef { Nome = "Fortnite",                Pattern = "^FortniteClient-Win64-Shipping$", Launchers = A("epic") },
            new GameDef { Nome = "Valorant",                Pattern = "^VALORANT-Win64-Shipping$",       Launchers = A() },
            new GameDef { Nome = "CS2",                     Pattern = "^cs2$",                           Launchers = A("steam") },
            new GameDef { Nome = "GTA V",                   Pattern = "^GTA5(_Enhanced)?$",              Launchers = A("steam", "epic") },
            new GameDef { Nome = "FiveM",                   Pattern = "^FiveM_.*GTAProcess$",            Launchers = A("steam") },
            new GameDef { Nome = "Apex Legends",            Pattern = "^r5apex(_dx12)?$",                Launchers = A("steam", "ea") },
            new GameDef { Nome = "Rainbow Six Siege",       Pattern = "^RainbowSix(_Vulkan|_BE)?$",      Launchers = A("steam", "ubisoft") },
            new GameDef { Nome = "Call of Duty / Warzone",  Pattern = "^(cod|cod2[0-9]|ModernWarfare)$", Launchers = A("steam", "battlenet") },
            new GameDef { Nome = "PUBG",                    Pattern = "^TslGame$",                       Launchers = A("steam") },
            new GameDef { Nome = "Marvel Rivals",           Pattern = "^Marvel-Win64-Shipping$",         Launchers = A("steam", "epic") },
            new GameDef { Nome = "Rocket League",           Pattern = "^RocketLeague$",                  Launchers = A("steam", "epic") },
            new GameDef { Nome = "Rust",                    Pattern = "^RustClient$",                    Launchers = A("steam") },
            new GameDef { Nome = "Overwatch 2",             Pattern = "^Overwatch$",                     Launchers = A("steam", "battlenet") },
            new GameDef { Nome = "Roblox",                  Pattern = "^RobloxPlayerBeta$",              Launchers = A() },
            new GameDef { Nome = "League of Legends / TFT", Pattern = "^League of Legends$",             Launchers = A() },
            new GameDef { Nome = "Warframe",                Pattern = "^Warframe\\.x64$",                Launchers = A("steam") }
        };

        public static readonly AppDef[] Apps =
        {
            new AppDef { Id = "onedrive",  Nome = "OneDrive",            Procs = A("OneDrive") },
            new AppDef { Id = "teams",     Nome = "Microsoft Teams",     Procs = A("ms-teams", "Teams") },
            new AppDef { Id = "spotify",   Nome = "Spotify",             Procs = A("Spotify") },
            new AppDef { Id = "steam",     Nome = "Steam",               Procs = A("steam") },
            new AppDef { Id = "epic",      Nome = "Epic Games Launcher", Procs = A("EpicGamesLauncher") },
            new AppDef { Id = "ea",        Nome = "EA app",              Procs = A("EADesktop") },
            new AppDef { Id = "ubisoft",   Nome = "Ubisoft Connect",     Procs = A("upc", "UplayWebCore") },
            new AppDef { Id = "battlenet", Nome = "Battle.net",          Procs = A("Battle.net") }
        };

        static List<string> Split(string v)
        {
            return v.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
        }

        public static GameModeConfig Load()
        {
            var c = new GameModeConfig();
            try
            {
                if (!File.Exists(CfgFile)) return c;
                foreach (var line in File.ReadAllLines(CfgFile, Encoding.UTF8))
                {
                    int i = line.IndexOf('=');
                    if (i < 0) continue;
                    string k = line.Substring(0, i).Trim(), v = line.Substring(i + 1).Trim();
                    if (k == "Ativo") c.Ativo = v == "1";
                    else if (k == "Fechar") c.Fechar = Split(v);
                    else if (k == "Extras") c.Extras = Split(v);
                }
            }
            catch { }
            return c;
        }

        public static void Save(GameModeConfig c)
        {
            Directory.CreateDirectory(Log.Dir);
            File.WriteAllText(CfgFile, "Ativo=" + (c.Ativo ? "1" : "0") + "\r\nFechar=" + string.Join(",", c.Fechar) + "\r\nExtras=" + string.Join(",", c.Extras) + "\r\n", Encoding.UTF8);
        }

        public static List<GameDef> AllGames(GameModeConfig c)
        {
            var l = Catalog.ToList();
            foreach (var e in c.Extras)
            {
                string n = Regex.Replace(e.Trim(), @"(?i)\.exe$", "");
                if (n.Length > 0) l.Add(new GameDef { Nome = n, Pattern = "^" + Regex.Escape(n) + "$", Launchers = A() });
            }
            return l;
        }

        // Depois de uma atualização, a cópia do Modo Jogo fica antiga: troca por esta versão
        public static void RefreshWatcherIfOld()
        {
            try
            {
                if (!Load().Ativo || !File.Exists(WatcherExe)) return;
                var me = new FileInfo(Process.GetCurrentProcess().MainModule.FileName);
                var w = new FileInfo(WatcherExe);
                if (me.Length != w.Length || me.LastWriteTimeUtc != w.LastWriteTimeUtc) Enable();
            }
            catch { }
        }

        public static bool IsRunning()
        {
            Mutex m;
            if (Mutex.TryOpenExisting(MutexName, out m)) { m.Dispose(); return true; }
            return false;
        }

        static void KillWatchers()
        {
            // versão nova e a antiga (Otimizador de Jogos)
            foreach (var p in Process.GetProcessesByName(AppInfo.Id).Concat(Process.GetProcessesByName("OtimizadorJogos")))
            {
                try { if (p.Id != Process.GetCurrentProcess().Id) { p.Kill(); p.WaitForExit(3000); } } catch { }
            }
        }

        public static void Enable()
        {
            KillWatchers();
            Util.Run("schtasks.exe", "/Delete /TN \"" + OldTaskName + "\" /F");
            Directory.CreateDirectory(Log.Dir);
            File.Copy(Process.GetCurrentProcess().MainModule.FileName, WatcherExe, true);
            var c = Load(); c.Ativo = true; Save(c);

            string user = SecurityElement.Escape(Environment.UserDomainName + "\\" + Environment.UserName);
            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo><Description>Modo Jogo automático do " + AppInfo.Nome + " (por " + AppInfo.Autor + ")</Description></RegistrationInfo>\r\n" +
                "  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + user + "</UserId></LogonTrigger></Triggers>\r\n" +
                "  <Principals><Principal id=\"Author\"><UserId>" + user + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>\r\n" +
                "  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
                "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>7</Priority>" +
                "<AllowHardTerminate>true</AllowHardTerminate><Enabled>true</Enabled></Settings>\r\n" +
                "  <Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(WatcherExe) + "</Command><Arguments>--modojogo</Arguments></Exec></Actions>\r\n" +
                "</Task>\r\n";
            string tmp = IOPath.Combine(IOPath.GetTempPath(), "otimizador_modojogo.xml");
            File.WriteAllText(tmp, xml, Encoding.Unicode);
            int rc = Util.Run("schtasks.exe", "/Create /TN \"" + TaskName + "\" /XML \"" + tmp + "\" /F");
            try { File.Delete(tmp); } catch { }
            if (rc != 0) throw new Exception("o Windows não aceitou criar a tarefa de inicialização (código " + rc + ").");
            Util.Run("schtasks.exe", "/Run /TN \"" + TaskName + "\"");
        }

        public static void Disable()
        {
            var c = Load(); c.Ativo = false; Save(c);   // o Modo Jogo devolve a energia e se encerra sozinho
            Util.Run("schtasks.exe", "/Delete /TN \"" + TaskName + "\" /F");
            Util.Run("schtasks.exe", "/Delete /TN \"" + OldTaskName + "\" /F");
        }

        // ---------- roda escondido em segundo plano (ShyBoost.exe --modojogo)
        static bool TryHigh(Process p) { try { p.PriorityClass = ProcessPriorityClass.High; return true; } catch { return false; } }

        static void CloseApp(AppDef a, List<Process> ps)
        {
            string path = null;
            try { path = ps[0].MainModule.FileName; } catch { }
            if (a.Id == "onedrive" && path != null) { Process.Start(path, "/shutdown"); return; }
            if (a.Id == "steam" && path != null) { Process.Start(path, "-shutdown"); return; }
            foreach (var p in ps) { try { p.CloseMainWindow(); } catch { } }
            Thread.Sleep(2000);
            foreach (var p in ps) { try { if (!p.HasExited) p.Kill(); } catch { } }
        }

        static void StartMode(GameDef g, Process gp, GameModeConfig cfg)
        {
            if (!File.Exists(StateFile)) File.WriteAllText(StateFile, Power.GetOverlay());
            Power.SetOverlay(Power.Best);
            try { PerGame.Add(gp.MainModule.FileName); } catch { }      // anota onde o jogo está instalado (aba Jogos)
            FpsRec.Start(gp, g.Nome);                                    // mede o FPS da partida (aba Jogos)
            string prio = TryHigh(gp) ? "prioridade alta" : "prioridade não alterada (o jogo bloqueia)";
            string gpuMsg = "";
            try
            {
                string path = gp.MainModule.FileName;
                const string gk = @"Software\Microsoft\DirectX\UserGpuPreferences";
                if (!Convert.ToString(Reg.Get(Registry.CurrentUser, gk, path, "")).Contains("GpuPreference=2"))
                {
                    Reg.Set(Registry.CurrentUser, gk, path, "GpuPreference=2;", RegistryValueKind.String);
                    gpuMsg = ", GPU dedicada definida para este jogo (vale da próxima vez que abrir)";
                }
            }
            catch { }
            var closed = new List<string>();
            foreach (var id in cfg.Fechar)
            {
                if (g.Launchers.Contains(id)) continue;
                var app = Apps.FirstOrDefault(a => a.Id == id);
                if (app == null) continue;
                var ps = app.Procs.SelectMany(n => Process.GetProcessesByName(n)).ToList();
                if (ps.Count == 0) continue;
                CloseApp(app, ps);
                closed.Add(app.Nome);
            }
            Log.Write("[Modo Jogo] " + g.Nome + " abriu: " + prio + ", energia em Melhor desempenho" + gpuMsg +
                      (closed.Count > 0 ? ", fechou: " + string.Join(", ", closed) : "") + ".");
        }

        static void StopMode(string nome)
        {
            string o = Power.Balanced;
            try
            {
                if (File.Exists(StateFile))
                {
                    string s = File.ReadAllText(StateFile).Trim();
                    if (s.Length == 36) o = s;
                    File.Delete(StateFile);
                }
            }
            catch { }
            Power.SetOverlay(o);
            Log.Write("[Modo Jogo] " + nome + " fechou: energia voltou ao que era.");
            FpsRec.Finish();
        }

        public static void RunWatcher()
        {
            bool created;
            using (var mtx = new Mutex(true, MutexName, out created))
            {
                if (!created) return;
                FpsRec.Finish();                 // medição que ficou pela metade (PC desligado no meio do jogo)
                Log.Write("[Modo Jogo] rodando em segundo plano (versão " + AppInfo.Versao + ").");
                string active = null;
                bool stale = File.Exists(StateFile);   // a energia ficou trocada da sessão anterior
                int activePid = -1;
                DateTime cfgTime = DateTime.MinValue;
                GameModeConfig cfg = null;
                List<GameDef> games = null;
                List<Regex> regs = null;

                while (true)
                {
                    try
                    {
                        DateTime t = File.Exists(CfgFile) ? File.GetLastWriteTimeUtc(CfgFile) : DateTime.MinValue;
                        if (cfg == null || t != cfgTime)
                        {
                            cfg = Load(); games = AllGames(cfg);
                            regs = games.Select(g => new Regex(g.Pattern, RegexOptions.IgnoreCase)).ToList();
                            cfgTime = t;
                        }
                        if (!cfg.Ativo)
                        {
                            if (active != null || stale) StopMode(active ?? "Jogo da sessão anterior");
                            return;
                        }

                        var procs = Process.GetProcesses();
                        GameDef game = null; Process gp = null;
                        for (int i = 0; i < games.Count && game == null; i++)
                        {
                            foreach (var p in procs)
                            {
                                if (regs[i].IsMatch(p.ProcessName)) { game = games[i]; gp = p; break; }
                            }
                        }

                        if (game != null && active == null) { StartMode(game, gp, cfg); active = game.Nome; activePid = gp.Id; stale = false; }
                        else if (game != null && activePid != gp.Id) { active = game.Nome; activePid = gp.Id; Power.SetOverlay(Power.Best); TryHigh(gp); FpsRec.Start(gp, game.Nome); }
                        else if (game == null && (active != null || stale)) { StopMode(active ?? "Jogo da sessão anterior"); active = null; activePid = -1; stale = false; }

                        foreach (var p in procs) p.Dispose();
                    }
                    catch (Exception ex) { Log.Write("[Modo Jogo] erro: " + ex.Message); }
                    Thread.Sleep(3000);
                }
            }
        }
    }
}
