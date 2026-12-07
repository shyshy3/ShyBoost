// Shy Boost - catálogo de ajustes (Input Lag e Windows)
// Cada ajuste guarda o valor original antes de mudar, para o "Desfazer" voltar exatamente ao que era.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
using IOPath = System.IO.Path;

namespace OtimizadorJogos
{
    public static class Recs
    {
        public const string Sim = "Recomendado", Opc = "Opcional", Leia = "Leia antes", Nao = "Não recomendado";
    }

    public class Setting
    {
        public string Id, Page, Grupo, Nivel, Rec, Title, Desc, PorQue, Cuidado;
        public bool Restart;
        public Func<bool> Get;
        public Action<bool> Set;          // true = aplicar, false = desfazer
        public Func<bool> Supported;      // null = funciona em qualquer PC
        public bool Risky { get { return Rec == Recs.Leia || Rec == Recs.Nao; } }
        public bool IsSupported() { try { return Supported == null || Supported(); } catch { return false; } }
        public bool IsOn() { try { return Get(); } catch { return false; } }
    }

    public class RV
    {
        public RegistryKey Root; public string Path, Name; public object On, Def; public RegistryValueKind Kind;
    }

    // ------------------------------------------------------------------ Backup dos valores originais
    public static class Backup
    {
        static Dictionary<string, string> map;
        static string FilePath { get { return IOPath.Combine(Log.Dir, "backup.txt"); } }

        static void Load()
        {
            if (map != null) return;
            map = new Dictionary<string, string>();
            try
            {
                if (File.Exists(FilePath))
                    foreach (var l in File.ReadAllLines(FilePath, Encoding.UTF8))
                    {
                        int i = l.IndexOf('\t');
                        if (i > 0) map[l.Substring(0, i)] = l.Substring(i + 1);
                    }
            }
            catch { }
        }

        static void Save()
        {
            try { Directory.CreateDirectory(Log.Dir); File.WriteAllLines(FilePath, map.Select(kv => kv.Key + "\t" + kv.Value), Encoding.UTF8); } catch { }
        }

        static string RootName(RegistryKey r)
        {
            if (r == Registry.LocalMachine) return "HKLM";
            if (r == Registry.CurrentUser) return "HKCU";
            if (r == Registry.ClassesRoot) return "HKCR";
            return "HKU";
        }

        static string Key(RegistryKey r, string p, string n) { return "reg|" + RootName(r) + "|" + p + "|" + n; }

        static string B64(string s) { return Convert.ToBase64String(Encoding.UTF8.GetBytes(s ?? "")); }
        static string UnB64(string s) { return Encoding.UTF8.GetString(Convert.FromBase64String(s)); }

        public static void SetStr(string k, string v)
        {
            Load();
            if (map.ContainsKey("str|" + k)) return;      // guarda só o primeiro (o original)
            map["str|" + k] = B64(v); Save();
        }

        public static string GetStr(string k)
        {
            Load(); string v;
            if (!map.TryGetValue("str|" + k, out v)) return null;
            try { return UnB64(v); } catch { return null; }
        }

        public static void RemoveStr(string k) { Load(); if (map.Remove("str|" + k)) Save(); }

        public static void CaptureReg(RegistryKey r, string p, string n)
        {
            Load();
            string k = Key(r, p, n);
            if (map.ContainsKey(k)) return;
            string enc = "0";
            try
            {
                using (var key = r.OpenSubKey(p))
                {
                    if (key != null)
                    {
                        var v = key.GetValue(n, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                        if (v != null) { var kind = key.GetValueKind(n); enc = "1|" + (int)kind + "|" + Ser(v, kind); }
                    }
                }
            }
            catch { }
            map[k] = enc; Save();
        }

        public static bool RestoreReg(RegistryKey r, string p, string n)
        {
            Load();
            string k = Key(r, p, n), enc;
            if (!map.TryGetValue(k, out enc)) return false;
            if (enc == "0") Reg.Delete(r, p, n);
            else
            {
                var parts = enc.Split(new[] { '|' }, 3);
                var kind = (RegistryValueKind)int.Parse(parts[1]);
                Reg.Set(r, p, n, Des(parts[2], kind), kind);
            }
            map.Remove(k); Save();
            return true;
        }

        static string Ser(object v, RegistryValueKind k)
        {
            switch (k)
            {
                case RegistryValueKind.DWord: return Convert.ToInt32(v).ToString();
                case RegistryValueKind.QWord: return Convert.ToInt64(v).ToString();
                case RegistryValueKind.Binary: return Convert.ToBase64String((byte[])v);
                case RegistryValueKind.MultiString: return B64(string.Join("\0", (string[])v));
                default: return B64(v.ToString());
            }
        }

        static object Des(string s, RegistryValueKind k)
        {
            switch (k)
            {
                case RegistryValueKind.DWord: return int.Parse(s);
                case RegistryValueKind.QWord: return long.Parse(s);
                case RegistryValueKind.Binary: return Convert.FromBase64String(s);
                case RegistryValueKind.MultiString: return UnB64(s).Split('\0');
                default: return UnB64(s);
            }
        }
    }

    // ------------------------------------------------------------------ Ajudantes do sistema
    public static class Sys
    {
        static readonly Dictionary<string, Tuple<DateTime, string>> cache = new Dictionary<string, Tuple<DateTime, string>>();

        public static string RunOut(string exe, string args, int timeoutMs = 30000)
        {
            try
            {
                var psi = new ProcessStartInfo(exe, args) { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true };
                using (var p = Process.Start(psi))
                {
                    var t = p.StandardOutput.ReadToEndAsync();
                    p.WaitForExit(timeoutMs);
                    return t.Wait(2000) ? t.Result : "";
                }
            }
            catch { return ""; }
        }

        // Resultado guardado por alguns segundos para a tela não ficar lenta
        public static string Cached(string exe, string args)
        {
            string k = exe + " " + args;
            Tuple<DateTime, string> c;
            if (cache.TryGetValue(k, out c) && (DateTime.Now - c.Item1).TotalSeconds < 8) return c.Item2;
            string o = RunOut(exe, args);
            cache[k] = Tuple.Create(DateTime.Now, o);
            return o;
        }

        public static void ClearCache() { cache.Clear(); }

        public static string PS(string cmd) { return RunOut("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + cmd.Replace("\"", "\\\"") + "\"", 60000); }
        public static string PSCached(string cmd) { return Cached("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -Command \"" + cmd.Replace("\"", "\\\"") + "\""); }
        public static string Q(string s) { return "'" + s.Replace("'", "''") + "'"; }

        public static void Must(int rc, string what)
        {
            if (rc != 0) throw new Exception(what + " (código " + rc + ").");
        }

        // ---------- plano de energia (valor na tomada)
        public static int PowerAC(string sub, string setting)
        {
            string o = Cached("powercfg.exe", "/q SCHEME_CURRENT " + sub + " " + setting);
            var m = Regex.Matches(o, "0x([0-9a-fA-F]{8})");
            if (m.Count < 2) return -1;
            return Convert.ToInt32(m[m.Count - 2].Groups[1].Value, 16);
        }

        public static void PowerSetAC(string sub, string setting, int v)
        {
            Must(Util.Run("powercfg.exe", "/setacvalueindex SCHEME_CURRENT " + sub + " " + setting + " " + v), "O Windows recusou a mudança no plano de energia");
            Util.Run("powercfg.exe", "/setactive SCHEME_CURRENT");
        }

        public static string ActiveScheme()
        {
            var m = Regex.Match(Cached("powercfg.exe", "/getactivescheme"), "[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");
            return m.Success ? m.Value.ToLowerInvariant() : null;
        }

        // ---------- configuração de inicialização (bcdedit)
        public static bool BcdHas(string name)
        {
            return Cached("bcdedit.exe", "/enum {current}").IndexOf(name, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // ---------- hardware
        static long ramGb = -1;
        public static long RamGB()
        {
            if (ramGb < 0)
            {
                var l = Util.Wmi("SELECT TotalPhysicalMemory FROM Win32_ComputerSystem");
                ramGb = l.Count > 0 ? (long)Math.Round(Util.L(l[0], "TotalPhysicalMemory") / 1073741824.0) : 0;
            }
            return ramGb;
        }

        public static List<string> ClassInstances(string classGuid)
        {
            var l = new List<string>();
            string basePath = @"SYSTEM\CurrentControlSet\Control\Class\" + classGuid;
            try
            {
                using (var k = Registry.LocalMachine.OpenSubKey(basePath))
                {
                    if (k == null) return l;
                    foreach (var n in k.GetSubKeyNames())
                        if (Regex.IsMatch(n, @"^\d{4}$")) l.Add(basePath + "\\" + n);
                }
            }
            catch { }
            return l;
        }

        public static List<string> PciDevices(params string[] classGuids)
        {
            var l = new List<string>();
            try
            {
                using (var pci = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\PCI"))
                {
                    if (pci == null) return l;
                    foreach (var dev in pci.GetSubKeyNames())
                        using (var dk = pci.OpenSubKey(dev))
                        {
                            if (dk == null) continue;
                            foreach (var inst in dk.GetSubKeyNames())
                                using (var ik = dk.OpenSubKey(inst))
                                {
                                    if (ik == null) continue;
                                    string cg = Convert.ToString(ik.GetValue("ClassGUID", "")).ToLowerInvariant();
                                    if (classGuids.Contains(cg)) l.Add(@"SYSTEM\CurrentControlSet\Enum\PCI\" + dev + "\\" + inst);
                                }
                        }
                }
            }
            catch { }
            return l;
        }

        public const string GuidDisplay = "{4d36e968-e325-11ce-bfc1-08002be10318}";
        public const string GuidNet = "{4d36e972-e325-11ce-bfc1-08002be10318}";
        public const string GuidUsb = "{36fc9e60-c465-11cf-8056-444553540000}";
        public const string GuidMedia = "{4d36e96c-e325-11ce-bfc1-08002be10318}";

        // placas de rede físicas: (caminho no registro, é Wi-Fi?)
        public static List<Tuple<string, bool>> PhysicalNics()
        {
            var l = new List<Tuple<string, bool>>();
            foreach (var p in ClassInstances(GuidNet))
            {
                try
                {
                    using (var k = Registry.LocalMachine.OpenSubKey(p))
                    {
                        if (k == null || k.GetValue("NetCfgInstanceId") == null) continue;
                        int ifType;
                        if (!int.TryParse(Convert.ToString(k.GetValue("*IfType", "")), out ifType)) continue;
                        string desc = Convert.ToString(k.GetValue("DriverDesc", ""));
                        if (Regex.IsMatch(desc, "virtual|vpn|tap|hyper-v|wan miniport|bluetooth", RegexOptions.IgnoreCase)) continue;
                        if (ifType == 6 || ifType == 71) l.Add(Tuple.Create(p, ifType == 71));
                    }
                }
                catch { }
            }
            return l;
        }
    }

    // ------------------------------------------------------------------ Catálogo
    public static class Tweaks
    {
        static readonly RegistryKey HKLM = Registry.LocalMachine, HKCU = Registry.CurrentUser, HKCR = Registry.ClassesRoot;
        const RegistryValueKind DW = RegistryValueKind.DWord, SZ = RegistryValueKind.String, BIN = RegistryValueKind.Binary;
        const string MM = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Multimedia\SystemProfile";
        const string IFACES = @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces";
        const string DxKey = @"Software\Microsoft\DirectX\UserGpuPreferences", DxVal = "DirectXUserGlobalSettings";
        const string ADV = @"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced";
        const string CDM = @"Software\Microsoft\Windows\CurrentVersion\ContentDeliveryManager";
        const string USB_SUB = "2a737441-1930-4402-8d77-b2bebba308a3", USB_SUSPEND = "48e6b7a6-50f5-4782-a5d4-53bb8f07e226";
        public const string PlanGuid = "5b0b5100-0000-4000-8000-00005b0b5100";

        public static readonly string[] Niveis = { "Seguro", "Competitivo", "Extremo" };
        public static readonly string[] GruposWindows = { "Jogos", "Desempenho", "Energia", "Privacidade", "Interface", "Programas" };
        public static readonly List<Setting> All = Build();

        // ---------- construtores
        static RV V(RegistryKey r, string p, string n, object on, object def, RegistryValueKind k)
        {
            return new RV { Root = r, Path = p, Name = n, On = on, Def = def, Kind = k };
        }

        static string Norm(object v)
        {
            if (v == null) return null;
            if (v is int) return unchecked((uint)(int)v).ToString();
            if (v is byte[]) return BitConverter.ToString((byte[])v);
            if (v is string[]) return string.Join("|", (string[])v);
            return v.ToString();
        }

        static bool IsOn(RV x)
        {
            object cur = Reg.Get(x.Root, x.Path, x.Name, null) ?? x.Def;
            return Norm(cur) == Norm(x.On);
        }

        static void ApplyVals(IEnumerable<RV> vals, bool on)
        {
            int ok = 0; string err = null;
            foreach (var x in vals)
            {
                try
                {
                    if (on) { Backup.CaptureReg(x.Root, x.Path, x.Name); Reg.Set(x.Root, x.Path, x.Name, x.On, x.Kind); }
                    else if (!Backup.RestoreReg(x.Root, x.Path, x.Name))
                    {
                        if (x.Def == null) Reg.Delete(x.Root, x.Path, x.Name);
                        else Reg.Set(x.Root, x.Path, x.Name, x.Def, x.Kind);
                    }
                    ok++;
                }
                catch (Exception ex) { if (err == null) err = ex.Message; }
            }
            if (ok == 0 && err != null) throw new Exception(err);
        }

        static Setting Mk(string id, string page, string grupo, string nivel, string rec, bool restart, string title, string desc, string porque, string cuidado)
        {
            return new Setting { Id = id, Page = page, Grupo = grupo, Nivel = nivel, Rec = rec, Restart = restart, Title = title, Desc = desc, PorQue = porque, Cuidado = cuidado };
        }

        static Setting R(Setting s, params RV[] vals)
        {
            s.Get = () => vals.All(IsOn);
            s.Set = on => ApplyVals(vals, on);
            return s;
        }

        static Setting RD(Setting s, Func<List<RV>> vals)
        {
            s.Get = () => { var l = vals(); return l.Count > 0 && l.All(IsOn); };
            s.Set = on =>
            {
                var l = vals();
                if (l.Count == 0) throw new Exception("não encontrei nada compatível neste PC.");
                ApplyVals(l, on);
            };
            s.Supported = () => vals().Count > 0;
            return s;
        }

        static Setting C(Setting s, Func<bool> get, Action<bool> set)
        {
            s.Get = get;
            s.Set = on => { set(on); Sys.ClearCache(); };
            return s;
        }

        static Setting Sup(Setting s, Func<bool> supported) { s.Supported = supported; return s; }

        // ajuste de um valor do plano de energia atual (na tomada), guardando o original
        static Setting PowerTweak(Setting s, string sub, string setting, int on, int def)
        {
            return C(s, () => Sys.PowerAC(sub, setting) == on, v =>
            {
                string key = "power|" + sub + "|" + setting;
                if (v) { Backup.SetStr(key, Sys.PowerAC(sub, setting).ToString()); Sys.PowerSetAC(sub, setting, on); }
                else
                {
                    int orig; if (!int.TryParse(Backup.GetStr(key), out orig) || orig < 0) orig = def;
                    Sys.PowerSetAC(sub, setting, orig); Backup.RemoveStr(key);
                }
            });
        }

        // ajuste por bcdedit (configuração de inicialização)
        static Setting BcdTweak(Setting s, string name, bool appliedWhenPresent, string setArgs, string undoArgs)
        {
            return C(s, () => Sys.BcdHas(name) == appliedWhenPresent, v =>
                Sys.Must(Util.Run("bcdedit.exe", v ? setArgs : undoArgs), "O bcdedit recusou a mudança"));
        }

        static int StickyFlags()
        {
            int f;
            if (!int.TryParse(Convert.ToString(Reg.Get(HKCU, @"Control Panel\Accessibility\StickyKeys", "Flags", "510")), out f)) f = 510;
            return f;
        }

        static void SetDx(string name, int val)
        {
            string v = Convert.ToString(Reg.Get(HKCU, DxKey, DxVal, ""));
            string pat = Regex.Escape(name) + "=\\d";
            if (Regex.IsMatch(v, pat)) v = Regex.Replace(v, pat, name + "=" + val);
            else { if (v.Length > 0 && !v.EndsWith(";")) v += ";"; v += name + "=" + val + ";"; }
            Reg.Set(HKCU, DxKey, DxVal, v, SZ);
        }

        static int vmpCache = -1;
        static bool VmpOn()
        {
            if (vmpCache < 0)
            {
                var l = Util.Wmi("SELECT InstallState FROM Win32_OptionalFeature WHERE Name='VirtualMachinePlatform'");
                vmpCache = (l.Count > 0 && Util.L(l[0], "InstallState") == 1) ? 1 : 0;
            }
            return vmpCache == 1;
        }

        static readonly string[] TeleTasks =
        {
            @"\Microsoft\Windows\Application Experience\Microsoft Compatibility Appraiser",
            @"\Microsoft\Windows\Application Experience\ProgramDataUpdater",
            @"\Microsoft\Windows\Customer Experience Improvement Program\Consolidator",
            @"\Microsoft\Windows\Customer Experience Improvement Program\UsbCeip",
            @"\Microsoft\Windows\Autochk\Proxy",
            @"\Microsoft\Windows\DiskDiagnostic\Microsoft-Windows-DiskDiagnosticDataCollector"
        };

        static List<string> ExistingTeleTasks()
        {
            return TeleTasks.Where(t => Sys.Cached("schtasks.exe", "/Query /TN \"" + t + "\" /XML").Contains("<Task")).ToList();
        }

        // ================================================================ lista completa
        static List<Setting> Build()
        {
            var l = new List<Setting>();
            const string IL = "InputLag", WIN = "Windows";

            // ------------------------------------------------------------ INPUT LAG > SEGURO
            l.Add(R(Mk("il_timer", IL, "Seguro", "Seguro", Recs.Sim, true,
                "Timer de alta resolução",
                "O Windows atende o pedido de relógio preciso dos jogos o tempo todo.",
                "Muitos jogos pedem ao Windows um relógio de 1 ms para controlar quadros e mouse. Desde 2020 o Windows só atende esse pedido em alguns casos; com o ajuste, atende sempre, e o tempo entre os quadros fica mais regular.",
                "Gasta um pouco mais de bateria enquanto algum programa usa o timer. Só tem efeito no Windows 11. Precisa reiniciar."),
                V(HKLM, @"SYSTEM\CurrentControlSet\Control\Session Manager\kernel", "GlobalTimerResolutionRequests", 1, null, DW)));

            l.Add(C(Mk("il_bcd_clock", IL, "Seguro", "Seguro", Recs.Sim, true,
                "Relógio da inicialização no padrão",
                "Tira o HPET forçado (useplatformclock), se algum programa antigo tiver ligado.",
                "Alguns tweaks antigos forçam o Windows a usar o relógio HPET, que é mais lento de ler e aumenta o atraso. No padrão, o Windows usa o relógio mais rápido do processador.",
                "Se o seu PC já está no padrão (o normal), aparece como aplicado e não muda nada. Precisa reiniciar. Com BitLocker/criptografia ligada, mexer na inicialização pode pedir a chave de recuperação: tenha ela anotada."),
                () => !Sys.BcdHas("useplatformclock"),
                v =>
                {
                    if (v)
                    {
                        if (!Sys.BcdHas("useplatformclock")) return;          // já está no padrão
                        Backup.SetStr("bcd_upc", "1");
                        Sys.Must(Util.Run("bcdedit.exe", "/deletevalue {current} useplatformclock"), "O bcdedit recusou a mudança");
                    }
                    else if (Backup.GetStr("bcd_upc") == "1")
                    {
                        Util.Run("bcdedit.exe", "/set {current} useplatformclock yes");
                        Backup.RemoveStr("bcd_upc");
                    }
                }));

            l.Add(C(Mk("il_overlay", IL, "Seguro", "Seguro", Recs.Sim, false,
                "Modo de energia: Melhor desempenho",
                "O processador e a placa de vídeo não economizam energia no meio da partida.",
                "Para economizar energia, o Windows baixa a velocidade do processador e da placa. No modo Melhor desempenho ele mantém tudo rápido, e o FPS cai menos nas cenas pesadas.",
                "Na bateria a carga dura bem menos e o notebook esquenta mais. Ao desfazer, volta para o modo que você usava."),
                () => Power.GetOverlay() == Power.Best,
                v =>
                {
                    if (v) { Backup.SetStr("overlay", Power.GetOverlay()); if (!Power.SetOverlay(Power.Best)) throw new Exception("o Windows recusou (há um plano de energia clássico ativo; desfaça o plano Shy Boost primeiro)."); }
                    else { Power.SetOverlay(Backup.GetStr("overlay") ?? Power.Balanced); Backup.RemoveStr("overlay"); }
                }));

            l.Add(C(Mk("il_plan", IL, "Seguro", "Seguro", Recs.Opc, false,
                "Plano de energia Shy Boost Baixa Latência",
                "Cria e ativa um plano próprio: processador sempre a 100%, núcleos sem estacionar, PCIe e USB sem economia.",
                "Vai além do modo Melhor desempenho: impede o Windows de desligar núcleos e de colocar a placa de vídeo e o USB para dormir, o que tira pequenos engasgos.",
                "Esquenta e gasta mais energia até parado. Em notebook, prefira o item de cima; muitos notebooks modernos só aceitam o plano Equilibrado e aí o app avisa. Ao desfazer, volta o plano anterior e apaga este."),
                () => Sys.ActiveScheme() == PlanGuid,
                v =>
                {
                    if (v)
                    {
                        Backup.SetStr("plan_prev", Sys.ActiveScheme() ?? "381b4222-f694-41f0-9685-ff5bb260df2e");
                        Util.Run("powercfg.exe", "-delete " + PlanGuid);
                        if (Util.Run("powercfg.exe", "-duplicatescheme e9a42b02-d5df-448d-aa00-03f14749eb61 " + PlanGuid) != 0)
                            Sys.Must(Util.Run("powercfg.exe", "-duplicatescheme 8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c " + PlanGuid), "Não consegui criar o plano");
                        Util.Run("powercfg.exe", "-changename " + PlanGuid + " \"" + AppInfo.Nome + " Baixa Latência\" \"Criado pelo " + AppInfo.Nome + "\"");
                        Util.Run("powercfg.exe", "/setacvalueindex " + PlanGuid + " SUB_PROCESSOR PROCTHROTTLEMIN 100");
                        Util.Run("powercfg.exe", "/setacvalueindex " + PlanGuid + " SUB_PROCESSOR CPMINCORES 100");
                        Util.Run("powercfg.exe", "/setacvalueindex " + PlanGuid + " SUB_PCIEXPRESS ASPM 0");
                        Util.Run("powercfg.exe", "/setacvalueindex " + PlanGuid + " " + USB_SUB + " " + USB_SUSPEND + " 0");
                        Util.Run("powercfg.exe", "/setacvalueindex " + PlanGuid + " SUB_DISK DISKIDLE 0");
                        Util.Run("powercfg.exe", "/setactive " + PlanGuid);
                        Sys.ClearCache();
                        if (Sys.ActiveScheme() != PlanGuid)
                        {
                            Util.Run("powercfg.exe", "-delete " + PlanGuid);
                            throw new Exception("este PC só aceita o plano Equilibrado (comum em notebooks). Use o Modo de energia: Melhor desempenho.");
                        }
                    }
                    else
                    {
                        Util.Run("powercfg.exe", "/setactive " + (Backup.GetStr("plan_prev") ?? "381b4222-f694-41f0-9685-ff5bb260df2e"));
                        Util.Run("powercfg.exe", "-delete " + PlanGuid);
                        Backup.RemoveStr("plan_prev");
                    }
                }));

            l.Add(R(Mk("il_hags", IL, "Seguro", "Seguro", Recs.Sim, true,
                "Agendamento de GPU acelerado por hardware (HAGS)",
                "A placa de vídeo organiza a própria fila de trabalho.",
                "Normalmente é o processador que organiza a fila da placa de vídeo. Com o HAGS, a própria placa faz isso: tira carga da CPU e reduz um pouco o atraso. É obrigatório para a Geração de Quadros do DLSS na RTX.",
                "Só vale depois de reiniciar. Em casos raros causa travadas ao gravar com OBS; se acontecer, desfaça."),
                V(HKLM, @"SYSTEM\CurrentControlSet\Control\GraphicsDrivers", "HwSchMode", 2, null, DW)));

            l.Add(C(Mk("il_windowed", IL, "Seguro", "Seguro", Recs.Sim, false,
                "Otimizações para jogos em janela",
                "Jogos DirectX 10/11 em janela ou sem bordas mostram os quadros do jeito moderno.",
                "Dá atraso parecido com o da tela cheia de verdade, além de suporte a G-Sync/VRR e Auto HDR, mesmo jogando em janela sem bordas.",
                "Não muda nada em jogos DirectX 12 ou Vulkan. Se algum jogo antigo ficar com tela preta ou piscando, desfaça."),
                () => Regex.IsMatch(Convert.ToString(Reg.Get(HKCU, DxKey, DxVal, "")), "SwapEffectUpgradeEnable=1"),
                v =>
                {
                    if (v) { Backup.CaptureReg(HKCU, DxKey, DxVal); SetDx("SwapEffectUpgradeEnable", 1); }
                    else if (!Backup.RestoreReg(HKCU, DxKey, DxVal)) SetDx("SwapEffectUpgradeEnable", 0);
                }));

            l.Add(R(Mk("il_mmcss", IL, "Seguro", "Seguro", Recs.Sim, false,
                "Prioridade de jogos no agendador (MMCSS)",
                "Menos processador reservado para tarefas de fundo e prioridade alta para jogos.",
                "O agendador de multimídia do Windows reserva 20% do processador para tarefas de fundo. O ajuste baixa para 10% (o mínimo que o Windows aceita; colocar 0 é tratado como 10) e põe a categoria Jogos em prioridade alta de CPU e disco.",
                "Só ajuda jogos que usam esse agendador; o ganho varia. Ao desfazer, volta aos valores originais."),
                V(HKLM, MM, "SystemResponsiveness", 10, 20, DW),
                V(HKLM, MM + @"\Tasks\Games", "Priority", 6, 2, DW),
                V(HKLM, MM + @"\Tasks\Games", "Scheduling Category", "High", "Medium", SZ),
                V(HKLM, MM + @"\Tasks\Games", "SFIO Priority", "High", "Normal", SZ)));

            l.Add(R(Mk("il_priosep", IL, "Seguro", "Seguro", Recs.Sim, false,
                "Mais processador para o programa em primeiro plano",
                "O jogo aberto na frente recebe fatias de tempo maiores que os programas de fundo.",
                "O Windows divide o processador em fatias de tempo. Com o valor 0x26, o programa da frente recebe fatias curtas e frequentes, com reforço três vezes maior, o que pode deixar a resposta mais rápida.",
                "Ganho pequeno, que varia de PC para PC. Downloads e renderizações em segundo plano podem ficar um pouco mais lentos enquanto você joga."),
                V(HKLM, @"SYSTEM\CurrentControlSet\Control\PriorityControl", "Win32PrioritySeparation", 0x26, 2, DW)));

            l.Add(C(Mk("il_mouse", IL, "Seguro", "Seguro", Recs.Sim, false,
                "Mouse sem aceleração",
                "Desliga o \"Aprimorar precisão do ponteiro\".",
                "Com aceleração, mexer o mouse rápido leva o cursor mais longe do que mexer devagar a mesma distância. Sem ela, a mesma distância na mesa sempre dá a mesma distância na tela, e a memória muscular da mira funciona.",
                "O cursor pode parecer mais lento no Windows no começo; ajuste a sensibilidade se precisar."),
                () => Convert.ToString(Reg.Get(HKCU, @"Control Panel\Mouse", "MouseSpeed", "1")) == "0",
                v => Native.SetMouseAccel(!v)));

            l.Add(C(Mk("il_kbd", IL, "Seguro", "Seguro", Recs.Opc, false,
                "Teclas repetem mais rápido",
                "Menos espera até uma tecla segurada começar a repetir.",
                "Quando você segura uma tecla, o Windows espera antes de começar a repetir. O ajuste deixa essa espera no mínimo, o que ajuda em jogos e no chat.",
                "Não acelera o primeiro toque nem o clique. Se começar a repetir letras sem querer ao digitar, desfaça."),
                () => Convert.ToString(Reg.Get(HKCU, @"Control Panel\Keyboard", "KeyboardDelay", "1")) == "0",
                v => Native.SetKeyboardDelay(v ? 0 : 1)));

            l.Add(R(Mk("il_delivery", IL, "Seguro", "Seguro", Recs.Sim, false,
                "Não enviar atualizações para outros PCs",
                "O Windows para de usar sua internet para mandar atualizações a outros computadores.",
                "A Otimização de Entrega pode ocupar seu upload mandando pedaços de atualizações para outros PCs, o que aumenta o ping no meio da partida. Com o ajuste, ele só baixa direto da Microsoft.",
                "Nenhum risco para uso em casa; as atualizações continuam chegando normalmente."),
                V(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\DeliveryOptimization", "DODownloadMode", 0, null, DW)));

            l.Add(RD(Mk("il_nagle", IL, "Seguro", "Seguro", Recs.Opc, true,
                "Rede: algoritmo de Nagle desligado",
                "Pacotes TCP saem na hora em vez de esperar para juntar.",
                "Por padrão, o Windows junta pacotes pequenos de TCP antes de enviar e espera um pouco para confirmar. Desligar faz cada pacote sair na hora, o que ajuda jogos que usam TCP (MMOs e alguns antigos).",
                "Valorant, CS2, Fortnite e a maioria dos jogos de tiro usam UDP, então neles não muda nada. Downloads grandes podem ficar um pouco menos eficientes."),
                () =>
                {
                    var r = new List<RV>();
                    try
                    {
                        using (var k = HKLM.OpenSubKey(IFACES))
                        {
                            if (k != null)
                                foreach (var n in k.GetSubKeyNames())
                                    using (var s = k.OpenSubKey(n))
                                    {
                                        if (s == null) continue;
                                        string dhcp = Convert.ToString(s.GetValue("DhcpIPAddress", ""));
                                        var ip = s.GetValue("IPAddress") as string[];
                                        if ((dhcp.Length > 0 && dhcp != "0.0.0.0") || (ip != null && ip.Any(x => x.Length > 0 && x != "0.0.0.0")))
                                        {
                                            r.Add(V(HKLM, IFACES + "\\" + n, "TcpAckFrequency", 1, null, DW));
                                            r.Add(V(HKLM, IFACES + "\\" + n, "TCPNoDelay", 1, null, DW));
                                        }
                                    }
                        }
                    }
                    catch { }
                    return r;
                }));

            l.Add(RD(Mk("il_msi", IL, "Seguro", "Seguro", Recs.Leia, true,
                "Interrupções MSI (placa de vídeo, USB e rede)",
                "Esses dispositivos avisam o processador por um caminho mais rápido. O disco não é mexido.",
                "Com MSI, o dispositivo manda o aviso direto para o processador em vez de usar a linha de interrupção antiga, que pode ser compartilhada e mais lenta.",
                "Em PCs novos (como uma RTX série 50) isso quase sempre já vem ligado, então aparece como aplicado. Precisa reiniciar. Se algum dispositivo parar de funcionar, desfaça (ou use o ponto de restauração)."),
                () => Sys.PciDevices(Sys.GuidDisplay, Sys.GuidNet, Sys.GuidUsb)
                         .Select(p => V(HKLM, p + @"\Device Parameters\Interrupt Management\MessageSignaledInterruptProperties", "MSISupported", 1, null, DW)).ToList()));

            // ------------------------------------------------------------ INPUT LAG > COMPETITIVO
            l.Add(BcdTweak(Mk("il_dyntick", IL, "Competitivo", "Competitivo", Recs.Leia, true,
                "Desligar o dynamic tick",
                "O relógio do Windows bate sempre no mesmo ritmo, mesmo com o PC parado.",
                "Para economizar energia, o Windows para o relógio interno quando não há nada acontecendo. Desligar isso deixa o tempo de resposta mais constante.",
                "Gasta mais bateria e o ganho é pequeno; em notebook vale mais na tomada. Precisa reiniciar. Com BitLocker/criptografia ligada, pode pedir a chave de recuperação na próxima inicialização."),
                "disabledynamictick", true, "/set {current} disabledynamictick yes", "/deletevalue {current} disabledynamictick"));

            l.Add(R(Mk("il_mpo", IL, "Competitivo", "Competitivo", Recs.Leia, true,
                "MPO desligado",
                "Desliga os Multiplane Overlays do Windows.",
                "Em algumas combinações de driver e monitor, o MPO causa tela piscando, faixas pretas ou engasgos em jogos sem bordas. Desligar resolve esses casos.",
                "Só use se você TEM esses problemas: sem eles, desligar pode até aumentar o atraso em jogos em janela. Versões novas do Windows 11 podem ignorar esse ajuste. Precisa reiniciar."),
                V(HKLM, @"SOFTWARE\Microsoft\Windows\Dwm", "OverlayTestMode", 5, null, DW)));

            l.Add(Sup(C(Mk("il_compress", IL, "Competitivo", "Competitivo", Recs.Opc, true,
                "Compressão de memória desligada",
                "O Windows para de comprimir a RAM. Só com 16 GB ou mais.",
                "Comprimir memória gasta um pouco de processador. Com bastante RAM, isso raramente é necessário, e desligar tira esse trabalho extra.",
                "Com pouca RAM, o PC passa a usar mais o disco e fica mais lento. Precisa reiniciar."),
                () => Sys.PSCached("(Get-MMAgent).MemoryCompression").Trim().Equals("False", StringComparison.OrdinalIgnoreCase),
                v => Sys.PS(v ? "Disable-MMAgent -MemoryCompression" : "Enable-MMAgent -MemoryCompression")), () => Sys.RamGB() >= 16));

            l.Add(RD(Mk("il_wifi", IL, "Competitivo", "Competitivo", Recs.Opc, true,
                "Wi-Fi em modo partida",
                "A placa Wi-Fi para de procurar outras redes e não economiza energia no meio do jogo.",
                "Placas Intel procuram outros roteadores de tempos em tempos (roaming) e entram em economia de energia, o que dá picos de ping. O ajuste deixa a procura no mínimo e desliga a economia.",
                "Só funciona em placas que têm essas opções (Intel e algumas Killer). Se você anda pela casa com o notebook, a troca de roteador fica mais lenta. Vale depois de reiniciar."),
                () =>
                {
                    var r = new List<RV>();
                    foreach (var n in Sys.PhysicalNics().Where(x => x.Item2))
                    {
                        if (Reg.Get(HKLM, n.Item1, "RoamAggressiveness", null) != null) r.Add(V(HKLM, n.Item1, "RoamAggressiveness", "0", null, SZ));
                        if (Reg.Get(HKLM, n.Item1, "MIMOPowerSaveMode", null) != null) r.Add(V(HKLM, n.Item1, "MIMOPowerSaveMode", "3", null, SZ));
                    }
                    return r;
                }));

            l.Add(RD(Mk("il_nicpower", IL, "Competitivo", "Competitivo", Recs.Opc, true,
                "Placa de rede sem economia de energia",
                "O Windows não pode desligar a placa de rede para economizar energia.",
                "Quando a placa de rede é desligada e religada pelo Windows, a conexão pode dar um soluço. Com o ajuste, ela fica sempre acordada.",
                "Gasta um pouco mais de bateria. Vale depois de reiniciar."),
                () => Sys.PhysicalNics().Select(n => V(HKLM, n.Item1, "PnPCapabilities", 24, null, DW)).ToList()));

            l.Add(R(Mk("il_ndu", IL, "Competitivo", "Competitivo", Recs.Opc, true,
                "Monitor de uso de dados desligado",
                "Desliga o driver Ndu, que conta quanto cada app usa de internet.",
                "Esse driver fica medindo todo o tráfego de rede. Em alguns PCs ele consome memória e processador à toa.",
                "A tela Configurações > Rede > Uso de dados para de mostrar números, e o limite de dados não funciona. Precisa reiniciar."),
                V(HKLM, @"SYSTEM\CurrentControlSet\Services\Ndu", "Start", 4, 2, DW)));

            l.Add(R(Mk("il_audio", IL, "Competitivo", "Competitivo", Recs.Opc, false,
                "Áudio de baixa latência",
                "As tarefas de áudio do Windows ganham prioridade alta.",
                "Dá prioridade alta de processador e de disco às tarefas de áudio no agendador de multimídia, o que reduz falhas e atraso no som quando o PC está ocupado.",
                "Efeito pequeno; não muda nada no mouse nem no FPS."),
                V(HKLM, MM + @"\Tasks\Audio", "Scheduling Category", "High", "Medium", SZ),
                V(HKLM, MM + @"\Tasks\Audio", "SFIO Priority", "High", "Normal", SZ)));

            l.Add(RD(Mk("il_codec", IL, "Competitivo", "Competitivo", Recs.Opc, false,
                "Energia do codec e ducking",
                "A placa de som não dorme e o jogo não fica mais baixo em chamadas.",
                "O codec de áudio desliga quando fica em silêncio e demora um pouco para voltar (o começo do som some). E o Windows abaixa o volume do jogo quando detecta uma chamada. O ajuste desliga os dois.",
                "Gasta um pouco mais de bateria. Se você gostava de o jogo abaixar sozinho em chamadas, desfaça."),
                () =>
                {
                    var r = new List<RV> { V(HKCU, @"Software\Microsoft\Multimedia\Audio", "UserDuckingPreference", 3, null, DW) };
                    foreach (var p in Sys.ClassInstances(Sys.GuidMedia))
                    {
                        using (var k = HKLM.OpenSubKey(p + @"\PowerSettings"))
                        {
                            if (k == null) continue;
                            foreach (var n in new[] { "ConservationIdleTime", "PerformanceIdleTime", "IdlePowerState" })
                                if (k.GetValue(n) != null) r.Add(V(HKLM, p + @"\PowerSettings", n, new byte[] { 0, 0, 0, 0 }, null, BIN));
                        }
                    }
                    return r;
                }));

            // ------------------------------------------------------------ INPUT LAG > EXTREMO
            l.Add(PowerTweak(Mk("il_idle", IL, "Extremo", "Extremo", Recs.Nao, false,
                "Idle desligado",
                "O processador nunca descansa, nem com o PC parado.",
                "Tira o pequeno atraso de o processador \"acordar\" para atender o jogo.",
                "O processador fica em 100% o tempo todo: esquenta muito, a ventoinha não para e o notebook pode baixar a velocidade por calor, o que dá MENOS FPS. Não use em notebook."),
                "SUB_PROCESSOR", "IDLEDISABLE", 1, 0));

            l.Add(PowerTweak(Mk("il_cstate", IL, "Extremo", "Extremo", Recs.Nao, false,
                "C-states limitados a C1",
                "O processador só pode entrar no sono mais leve.",
                "Sonos mais profundos economizam mais energia, mas demoram mais para acordar. Limitar a C1 reduz esse tempo.",
                "Esquenta e gasta bem mais energia. Em notebook o calor extra costuma custar desempenho. Não recomendado."),
                "SUB_PROCESSOR", "IDLESTATEMAX", 1, 0));

            l.Add(R(Mk("il_mitig", IL, "Extremo", "Extremo", Recs.Nao, true,
                "Mitigações de CPU desligadas",
                "Desliga as proteções contra falhas de processador (Spectre/Meltdown).",
                "Essas proteções custavam desempenho em processadores antigos (até 2018).",
                "Deixa o PC vulnerável a ataques pelo navegador e por programas. Em processadores novos como o seu Core Ultra, o ganho é praticamente zero. Não recomendado. Precisa reiniciar."),
                V(HKLM, @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management", "FeatureSettingsOverride", 3, null, DW),
                V(HKLM, @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management", "FeatureSettingsOverrideMask", 3, null, DW)));

            l.Add(R(Mk("il_hvci", IL, "Extremo", "Extremo", Recs.Leia, true,
                "Integridade de Memória (HVCI) desligada",
                "Desliga a proteção que vigia os drivers usando virtualização.",
                "Essa vigilância constante custa desempenho do processador. Em testes, desligar a segurança por virtualização deu em média uns 5% de FPS.",
                "O PC fica mais exposto a vírus que atacam drivers. A Segurança do Windows vai avisar, e alguns anti-cheats podem pedir que fique ligada; se um jogo reclamar, desfaça. Precisa reiniciar."),
                V(HKLM, @"SYSTEM\CurrentControlSet\Control\DeviceGuard\Scenarios\HypervisorEnforcedCodeIntegrity", "Enabled", 0, 0, DW)));

            l.Add(C(Mk("il_vmp", IL, "Extremo", "Extremo", Recs.Leia, true,
                "Plataforma de Máquina Virtual desligada",
                "Junto com o item de cima, tira a segurança por virtualização (VBS) do caminho.",
                "É a base de virtualização usada pela proteção acima. Sem ela, o processador não tem a camada extra rodando por baixo dos jogos.",
                "WSL, Subsistema Android, Docker e Hyper-V param de funcionar até você desfazer. Precisa reiniciar. O comando leva até 1 minuto."),
                () => !VmpOn(),
                v =>
                {
                    int rc = Util.Run("dism.exe", "/online /" + (v ? "disable" : "enable") + "-feature /featurename:VirtualMachinePlatform /norestart" + (v ? "" : " /all"), 180000);
                    if (rc != 0 && rc != 3010) throw new Exception("o DISM devolveu o código " + rc + ".");
                    vmpCache = v ? 0 : 1;
                }));

            l.Add(RD(Mk("il_affinity", IL, "Extremo", "Extremo", Recs.Nao, true,
                "Afinidade de interrupção da placa de vídeo",
                "As interrupções da placa de vídeo vão sempre para o núcleo 2 do processador.",
                "A ideia é tirar o trabalho da placa de vídeo do núcleo 0, que o Windows usa para quase tudo.",
                "Em processadores com núcleos P e E (como o seu Core Ultra), o núcleo 2 pode não ser o mais rápido e o resultado pode ser pior. O Windows já distribui isso bem sozinho. Não recomendado. Precisa reiniciar."),
                () => Sys.PciDevices(Sys.GuidDisplay).SelectMany(p => new[]
                {
                    V(HKLM, p + @"\Device Parameters\Interrupt Management\Affinity Policy", "DevicePolicy", 4, null, DW),
                    V(HKLM, p + @"\Device Parameters\Interrupt Management\Affinity Policy", "AssignmentSetOverride", new byte[] { 4, 0, 0, 0, 0, 0, 0, 0 }, null, BIN)
                }).ToList()));

            // ------------------------------------------------------------ WINDOWS > JOGOS
            l.Add(R(Mk("w_dvr_user", WIN, "Jogos", null, Recs.Sim, false,
                "Gravação do Xbox desligada (sua conta)",
                "O Game DVR para de gravar o jogo em segundo plano.",
                "A gravação em segundo plano grava o jogo o tempo todo para você salvar os últimos minutos. Isso usa o codificador da placa, memória e disco sem parar.",
                "O atalho Win+Alt+G (gravar o que aconteceu) para de funcionar. Se quer clipes, o NVIDIA App faz isso de forma mais leve."),
                V(HKCU, @"System\GameConfigStore", "GameDVR_Enabled", 0, 1, DW),
                V(HKCU, @"Software\Microsoft\Windows\CurrentVersion\GameDVR", "AppCaptureEnabled", 0, 1, DW)));

            l.Add(R(Mk("w_dvr_policy", WIN, "Jogos", null, Recs.Sim, false,
                "Gravação do Xbox desligada (todo o PC)",
                "Bloqueia a gravação em segundo plano por política, para todas as contas.",
                "Garante que nenhuma atualização ou app ligue a gravação de novo sem você saber.",
                "Mesmo aviso do item de cima: o Game Bar ainda abre, mas não grava."),
                V(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\GameDVR", "AllowGameDVR", 0, null, DW)));

            l.Add(R(Mk("w_nexus", WIN, "Jogos", null, Recs.Opc, false,
                "Sem aviso \"ms-gamebar\" no botão Xbox",
                "O botão Xbox do controle para de abrir o Game Bar.",
                "Se você removeu o Game Bar, apertar o botão Xbox mostra um aviso pedindo um app para abrir \"ms-gamebar\". O ajuste acaba com isso.",
                "O botão Xbox do controle deixa de abrir o Game Bar."),
                V(HKCU, @"Software\Microsoft\GameBar", "UseNexusForGameBarEnabled", 0, 1, DW)));

            l.Add(R(Mk("w_gamemode", WIN, "Jogos", null, Recs.Sim, false,
                "Modo de Jogo do Windows ligado",
                "O Windows prioriza o jogo aberto e segura atualizações no meio da partida.",
                "Quando detecta um jogo, o Windows dá prioridade de processador e placa de vídeo para ele e adia atualizações e notificações.",
                "Já vem ligado no Windows 11 (aparece como aplicado). Raramente algum jogo antigo roda pior; nesse caso, desfaça."),
                V(HKCU, @"Software\Microsoft\GameBar", "AutoGameModeEnabled", 1, 1, DW)));

            l.Add(R(Mk("w_bcast", WIN, "Jogos", null, Recs.Opc, true,
                "Serviço de gravação do Xbox desligado",
                "Desliga o serviço BcastDVRUserService, que faz as gravações e transmissões do Game Bar.",
                "Com a gravação desligada, esse serviço fica rodando à toa.",
                "As gravações e transmissões do Game Bar param de funcionar até desfazer. Precisa reiniciar."),
                V(HKLM, @"SYSTEM\CurrentControlSet\Services\BcastDVRUserService", "Start", 4, 3, DW)));

            l.Add(R(Mk("w_netthrottle", WIN, "Jogos", null, Recs.Opc, false,
                "Rede sem limite durante áudio e vídeo",
                "O Windows para de limitar a rede enquanto toca áudio ou vídeo.",
                "Para proteger áudio e vídeo, o Windows limita o processamento de pacotes de rede enquanto eles tocam. Tirar o limite pode ajudar quem joga com música ou live aberta.",
                "Relatos são mistos: em alguns PCs não muda nada, em outros piora. Teste e desfaça se notar diferença ruim."),
                V(HKLM, MM, "NetworkThrottlingIndex", unchecked((int)0xFFFFFFFF), 10, DW)));

            l.Add(R(Mk("w_nolazy", WIN, "Jogos", null, Recs.Opc, false,
                "Modo de baixa latência do MMCSS",
                "As tarefas sensíveis a atraso não entram em modo econômico.",
                "Impede que o agendador de multimídia entre no modo \"preguiçoso\" de economia entre uma tarefa e outra.",
                "Ajuste não documentado pela Microsoft e com efeito não comprovado em testes. Pode gastar um pouco mais de energia."),
                V(HKLM, MM, "NoLazyMode", 1, null, DW)));

            l.Add(R(Mk("w_prio_fn", WIN, "Jogos", null, Recs.Opc, false,
                "Prioridade alta para o Fortnite",
                "O Windows abre o Fortnite sempre com prioridade alta.",
                "O jogo passa na frente dos outros programas na fila do processador, desde o momento em que abre.",
                "O Modo Jogo do " + AppInfo.Nome + " já faz isso automaticamente. Se o PC travar quando o jogo pesa, desfaça."),
                V(HKLM, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\FortniteClient-Win64-Shipping.exe\PerfOptions", "CpuPriorityClass", 3, null, DW)));

            l.Add(R(Mk("w_prio_val", WIN, "Jogos", null, Recs.Opc, false,
                "Prioridade alta para o Valorant",
                "O Windows abre o Valorant sempre com prioridade alta.",
                "O jogo passa na frente dos outros programas na fila do processador, desde o momento em que abre.",
                "O Modo Jogo do " + AppInfo.Nome + " já faz isso automaticamente. Se o PC travar quando o jogo pesa, desfaça."),
                V(HKLM, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\VALORANT-Win64-Shipping.exe\PerfOptions", "CpuPriorityClass", 3, null, DW)));

            // ------------------------------------------------------------ WINDOWS > DESEMPENHO
            l.Add(R(Mk("w_maint", WIN, "Desempenho", null, Recs.Nao, false,
                "Desligar a manutenção automática",
                "O Windows para de rodar verificações sozinho quando o PC fica parado.",
                "Evita que a manutenção comece logo depois que você para de usar o PC.",
                "A manutenção é quem otimiza o SSD (TRIM), limpa atualizações antigas e faz verificações de segurança. Desligar deixa o PC pior com o tempo. Não recomendado."),
                V(HKLM, @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\Maintenance", "MaintenanceDisabled", 1, null, DW)));

            l.Add(R(Mk("w_prefetch", WIN, "Desempenho", null, Recs.Nao, true,
                "Prefetch desligado",
                "O Windows para de pré-carregar os programas que você usa.",
                "Era recomendado em HDs antigos para diminuir uso de disco.",
                "Em SSD, o Prefetch só ajuda: programas e jogos abrem mais rápido com ele. Desligar deixa tudo mais lento para abrir. Não recomendado."),
                V(HKLM, @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters", "EnablePrefetcher", 0, 3, DW),
                V(HKLM, @"SYSTEM\CurrentControlSet\Control\Session Manager\Memory Management\PrefetchParameters", "EnableSuperfetch", 0, 3, DW)));

            l.Add(R(Mk("w_startdelay", WIN, "Desempenho", null, Recs.Sim, false,
                "Sem espera ao ligar",
                "Os programas que abrem com o Windows começam na hora.",
                "O Windows espera alguns segundos depois do login para abrir os programas de inicialização. O ajuste tira essa espera.",
                "Se você tem muitos programas na inicialização, os primeiros segundos podem ficar mais pesados. Revise a tela Inicialização."),
                V(HKCU, @"Software\Microsoft\Windows\CurrentVersion\Explorer\Serialize", "StartupDelayInMSec", 0, null, DW)));

            l.Add(R(Mk("w_bgapps", WIN, "Desempenho", null, Recs.Opc, false,
                "Apps da Store em segundo plano desligados",
                "Apps como Fotos, Clima e Vincular ao Celular param de rodar escondidos.",
                "Apps da Microsoft Store continuam rodando para atualizar notificações. Bloquear libera memória e um pouco de processador.",
                "Esses apps param de avisar com o app fechado. Programas normais (Discord, Steam) não são afetados."),
                V(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\AppPrivacy", "LetAppsRunInBackground", 2, null, DW)));

            l.Add(R(Mk("w_svchost", WIN, "Desempenho", null, Recs.Leia, true,
                "Serviços agrupados",
                "Menos processos svchost abertos.",
                "O Windows separa cada serviço num processo próprio quando há bastante RAM. O ajuste agrupa vários no mesmo processo, o que diminui a lista no Gerenciador de Tarefas.",
                "O ganho de desempenho é praticamente zero, e se um serviço travar, ele derruba os outros do mesmo grupo. Mais estético do que útil. Precisa reiniciar."),
                V(HKLM, @"SYSTEM\CurrentControlSet\Control", "SvcHostSplitThresholdInKB", unchecked((int)0xFFFFFFFF), 0x380000, DW)));

            l.Add(R(Mk("w_edge", WIN, "Desempenho", null, Recs.Sim, false,
                "Edge fechado de verdade",
                "O Edge não fica aberto em segundo plano nem pré-carrega ao ligar o PC.",
                "Mesmo fechado, o Edge deixa processos rodando para abrir mais rápido. O ajuste libera essa memória.",
                "O Edge abre um pouco mais devagar e mostra \"gerenciado pela sua organização\" nas configurações (é só por causa da política)."),
                V(HKLM, @"SOFTWARE\Policies\Microsoft\Edge", "StartupBoostEnabled", 0, null, DW),
                V(HKLM, @"SOFTWARE\Policies\Microsoft\Edge", "BackgroundModeEnabled", 0, null, DW)));

            l.Add(R(Mk("w_visual", WIN, "Desempenho", null, Recs.Opc, true,
                "Efeitos visuais no modo desempenho",
                "Sem animações de janelas, barra de tarefas e sombras. Fontes suaves e miniaturas continuam.",
                "Animações gastam um pouquinho da placa de vídeo e deixam a sensação de abrir janelas mais lenta.",
                "Só muda a aparência; num PC forte o ganho em jogo é mínimo. Vale depois de sair e entrar na conta."),
                V(HKCU, @"Software\Microsoft\Windows\CurrentVersion\Explorer\VisualEffects", "VisualFXSetting", 3, null, DW),
                V(HKCU, @"Control Panel\Desktop\WindowMetrics", "MinAnimate", "0", "1", SZ),
                V(HKCU, ADV, "TaskbarAnimations", 0, 1, DW),
                V(HKCU, ADV, "ListviewShadow", 0, 1, DW),
                V(HKCU, @"Software\Microsoft\Windows\DWM", "EnableAeroPeek", 0, 1, DW)));

            l.Add(R(Mk("w_ntfs", WIN, "Desempenho", null, Recs.Opc, true,
                "Ajustes do NTFS",
                "O disco para de registrar a data de último acesso e de criar nomes curtos (8.3) e criptografia EFS fica desligada.",
                "Cada vez que um arquivo é aberto, o Windows pode anotar a data do acesso. Desligar isso e os nomes curtos antigos tira escritas desnecessárias do SSD.",
                "Programas de backup que usam a data de acesso podem ser afetados, e a criptografia de arquivos EFS (Windows Pro) deixa de funcionar. Precisa reiniciar."),
                V(HKLM, @"SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsDisableLastAccessUpdate", unchecked((int)0x80000001), unchecked((int)0x80000002), DW),
                V(HKLM, @"SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsDisable8dot3NameCreation", 1, 2, DW),
                V(HKLM, @"SYSTEM\CurrentControlSet\Control\FileSystem", "NtfsDisableEncryption", 1, null, DW)));

            // ------------------------------------------------------------ WINDOWS > ENERGIA
            l.Add(C(Mk("w_hiber", WIN, "Energia", null, Recs.Leia, false,
                "Hibernação desligada",
                "Libera no disco o espaço do arquivo de hibernação (do tamanho de uma boa parte da RAM).",
                "Libera vários GB no SSD e desliga a Inicialização Rápida, que às vezes deixa o Windows com problemas depois de desligar.",
                "Em notebook, a hibernação salva seu trabalho quando a bateria acaba ou a tampa fica fechada muito tempo; sem ela, a bateria pode zerar durante o sono. Recomendado só em PC de mesa."),
                () => Reg.GetInt(HKLM, @"SYSTEM\CurrentControlSet\Control\Power", "HibernateEnabled", 1) == 0,
                v => Sys.Must(Util.Run("powercfg.exe", v ? "/hibernate off" : "/hibernate on"), "O Windows recusou")));

            l.Add(PowerTweak(Mk("w_usb", WIN, "Energia", null, Recs.Opc, false,
                "USB sem economia de energia",
                "O Windows não coloca as portas USB para dormir (suspensão seletiva).",
                "Quando o USB dorme e acorda, mouse, teclado ou headset podem dar um soluço ou desconectar por um instante.",
                "Gasta um pouco mais de bateria. Vale só no plano de energia atual."),
                USB_SUB, USB_SUSPEND, 0, 1));

            l.Add(RD(Mk("w_gpupstate", WIN, "Energia", null, Recs.Nao, true,
                "Driver de energia da GPU desligado (NVIDIA)",
                "A placa NVIDIA fica sempre na velocidade máxima, mesmo parada.",
                "Tira o tempo que a placa leva para subir a velocidade quando o jogo começa a pesar.",
                "A placa esquenta e gasta energia até no desktop. Em notebook, o calor extra reduz o desempenho e a bateria some. Não recomendado. Precisa reiniciar."),
                () => Sys.ClassInstances(Sys.GuidDisplay)
                         .Where(p => Convert.ToString(Reg.Get(HKLM, p, "ProviderName", "")).IndexOf("NVIDIA", StringComparison.OrdinalIgnoreCase) >= 0)
                         .Select(p => V(HKLM, p, "DisableDynamicPstate", 1, null, DW)).ToList()));

            l.Add(R(Mk("w_throttle", WIN, "Energia", null, Recs.Opc, false,
                "Sem limitação de energia (Power Throttling)",
                "O Windows para de deixar programas de fundo em modo econômico.",
                "O Windows coloca programas que ele julga de fundo nos núcleos mais lentos do seu Core Ultra. Às vezes ele erra com launchers, Discord ou o próprio jogo em janela.",
                "Na bateria a carga dura menos. Vale a pena se você joga na tomada."),
                V(HKLM, @"SYSTEM\CurrentControlSet\Control\Power\PowerThrottling", "PowerThrottlingOff", 1, null, DW)));

            // ------------------------------------------------------------ WINDOWS > PRIVACIDADE
            l.Add(R(Mk("w_location", WIN, "Privacidade", null, Recs.Leia, false,
                "Localização e Vincular ao Celular desligados",
                "Desliga a localização do Windows e a ligação com o celular.",
                "Menos serviços rodando e menos dados enviados.",
                "Clima, Mapas, Encontrar meu dispositivo e o app Vincular ao Celular param de funcionar."),
                V(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\LocationAndSensors", "DisableLocation", 1, null, DW),
                V(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableMmx", 0, null, DW)));

            l.Add(R(Mk("w_telemetry", WIN, "Privacidade", null, Recs.Sim, false,
                "Telemetria no mínimo",
                "O Windows envia o mínimo de dados de uso para a Microsoft.",
                "Menos dados enviados e menos trabalho de fundo.",
                "Não dá FPS, é por privacidade. No Windows Home o mínimo aceito é o nível básico."),
                V(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\DataCollection", "AllowTelemetry", 0, null, DW)));

            l.Add(C(Mk("w_teletasks", WIN, "Privacidade", null, Recs.Opc, false,
                "Tarefas de telemetria desligadas",
                "Desliga as tarefas agendadas que coletam dados de compatibilidade e uso.",
                "Essas tarefas rodam sozinhas e às vezes usam bastante disco e processador por alguns minutos.",
                "Não dá FPS no jogo; evita picos de uso aleatórios. O Windows Update pode religar alguma delas."),
                () => { var t = ExistingTeleTasks(); return t.Count > 0 && t.All(x => Sys.Cached("schtasks.exe", "/Query /TN \"" + x + "\" /XML").Contains("<Enabled>false</Enabled>")); },
                v => { foreach (var t in ExistingTeleTasks()) Util.Run("schtasks.exe", "/Change /TN \"" + t + "\" " + (v ? "/Disable" : "/Enable")); }));

            l.Add(R(Mk("w_cdp", WIN, "Privacidade", null, Recs.Opc, false,
                "Sem compartilhar entre dispositivos",
                "Desliga as experiências compartilhadas (continuar no outro PC, compartilhar por proximidade).",
                "Menos um serviço procurando outros dispositivos na rede.",
                "O Compartilhamento por Proximidade e o \"continuar no outro dispositivo\" param de funcionar."),
                V(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\System", "EnableCdp", 0, null, DW)));

            l.Add(R(Mk("w_adid", WIN, "Privacidade", null, Recs.Sim, false,
                "ID de anúncios desligado",
                "Os apps não recebem um identificador para mostrar anúncios personalizados.",
                "Menos rastreamento entre apps.",
                "Nenhum efeito colateral; anúncios continuam, só que não personalizados."),
                V(HKCU, @"Software\Microsoft\Windows\CurrentVersion\AdvertisingInfo", "Enabled", 0, 1, DW)));

            l.Add(R(Mk("w_activation", WIN, "Privacidade", null, Recs.Opc, false,
                "Não reportar a ativação à Microsoft",
                "O Windows para de mandar o comprovante de ativação para os servidores.",
                "Menos uma comunicação automática com a Microsoft.",
                "Não muda nada no desempenho nem na ativação do seu Windows."),
                V(HKLM, @"SOFTWARE\Policies\Microsoft\Windows NT\CurrentVersion\Software Protection Platform", "NoGenTicket", 1, null, DW)));

            l.Add(R(Mk("w_autoplay", WIN, "Privacidade", null, Recs.Sim, false,
                "Reprodução automática desligada",
                "Pen drive, cartão e CD não abrem nem executam nada sozinhos.",
                "É uma proteção: vírus de pen drive usavam a reprodução automática para se instalar.",
                "Você abre o pen drive pelo Explorador, como qualquer pasta."),
                V(HKCU, @"Software\Microsoft\Windows\CurrentVersion\Explorer\AutoplayHandlers", "DisableAutoplay", 1, 0, DW)));

            l.Add(R(Mk("w_ads", WIN, "Privacidade", null, Recs.Sim, false,
                "Sem anúncios e sugestões",
                "Sem apps instalados sozinhos, dicas e propaganda no Iniciar e na tela de bloqueio.",
                "O Windows instala apps patrocinados e mostra sugestões; isso para, e o Iniciar fica limpo.",
                "Nenhum efeito colateral importante."),
                V(HKCU, CDM, "SilentInstalledAppsEnabled", 0, 1, DW),
                V(HKCU, CDM, "SystemPaneSuggestionsEnabled", 0, 1, DW),
                V(HKCU, CDM, "SoftLandingEnabled", 0, 1, DW),
                V(HKCU, CDM, "SubscribedContent-338388Enabled", 0, 1, DW),
                V(HKCU, CDM, "SubscribedContent-338389Enabled", 0, 1, DW),
                V(HKCU, CDM, "SubscribedContent-353694Enabled", 0, 1, DW),
                V(HKCU, ADV, "Start_IrisRecommendations", 0, 1, DW)));

            l.Add(R(Mk("w_copilot", WIN, "Privacidade", null, Recs.Opc, false,
                "Copilot e Recall desligados",
                "Desliga o Copilot do Windows e o Recall (capturas de tela da sua atividade).",
                "O Recall tira fotos da tela o tempo todo para busca com IA; desligar economiza disco e é melhor para privacidade.",
                "O novo app do Copilot pode continuar instalado; se quiser, desinstale em Configurações > Apps."),
                V(HKCU, @"Software\Policies\Microsoft\Windows\WindowsCopilot", "TurnOffWindowsCopilot", 1, null, DW),
                V(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "DisableAIDataAnalysis", 1, null, DW),
                V(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\WindowsAI", "AllowRecallEnablement", 0, null, DW)));

            l.Add(R(Mk("w_bing", WIN, "Privacidade", null, Recs.Sim, true,
                "Busca do Iniciar sem Bing",
                "Pesquisar no Iniciar mostra só arquivos e apps do PC, sem resultados da internet.",
                "A busca fica mais rápida e não manda o que você digita para o Bing.",
                "Para pesquisar na internet, use o navegador. Vale depois de reiniciar."),
                V(HKCU, @"Software\Policies\Microsoft\Windows\Explorer", "DisableSearchBoxSuggestions", 1, null, DW)));

            l.Add(R(Mk("w_uac", WIN, "Privacidade", null, Recs.Nao, true,
                "Controle de Conta de Usuário (UAC) desligado",
                "Programas rodam como administrador sem pedir permissão.",
                "Acaba com as janelas de \"Deseja permitir...\".",
                "Qualquer programa (inclusive vírus) ganha controle total sem você saber. Também quebra apps da Microsoft Store e jogos do Game Pass/Xbox. Não recomendado. Precisa reiniciar."),
                V(HKLM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "EnableLUA", 0, 1, DW)));

            // ------------------------------------------------------------ WINDOWS > INTERFACE
            l.Add(R(Mk("w_hover", WIN, "Interface", null, Recs.Opc, false,
                "Dicas do mouse na hora",
                "As dicas ao passar o mouse aparecem sem espera.",
                "O Windows espera quase meio segundo para mostrar a dica de um botão. O ajuste deixa quase instantâneo.",
                "Só muda a sensação; dicas podem aparecer sem você querer."),
                V(HKCU, @"Control Panel\Mouse", "MouseHoverTime", "10", "400", SZ)));

            l.Add(R(Mk("w_menu", WIN, "Interface", null, Recs.Sim, false,
                "Menus abrem sem espera",
                "Submenus abrem na hora ao passar o mouse.",
                "Por padrão o Windows espera 400 ms antes de abrir um submenu. Zerar deixa a navegação mais ágil.",
                "Nenhum efeito colateral. Vale depois de sair e entrar na conta."),
                V(HKCU, @"Control Panel\Desktop", "MenuShowDelay", "0", "400", SZ)));

            l.Add(R(Mk("w_print", WIN, "Interface", null, Recs.Opc, false,
                "Tirar \"Imprimir\" do botão direito",
                "A opção Imprimir some do menu de imagens.",
                "Menos itens no menu e menos chance de mandar algo para a impressora sem querer.",
                "Para imprimir uma imagem, abra no app de Fotos."),
                V(HKCR, @"SystemFileAssociations\image\shell\print", "ProgrammaticAccessOnly", "", null, SZ)));

            l.Add(R(Mk("w_tiles", WIN, "Interface", null, Recs.Opc, false,
                "Blocos dinâmicos desligados",
                "Os blocos do Iniciar param de mostrar notificações.",
                "Menos apps atualizando blocos em segundo plano.",
                "Só tem efeito no Windows 10; no Windows 11 não existem blocos."),
                V(HKCU, @"Software\Policies\Microsoft\Windows\CurrentVersion\PushNotifications", "NoTileApplicationNotification", 1, null, DW)));

            l.Add(R(Mk("w_folder", WIN, "Interface", null, Recs.Sim, false,
                "Pastas abrem mais rápido",
                "O Explorador para de adivinhar o tipo de cada pasta (fotos, músicas...).",
                "Em pastas grandes, o Explorador lê vários arquivos para escolher o tipo, o que deixa a abertura lenta. O ajuste usa o tipo genérico.",
                "As pastas passam a abrir sempre no mesmo modo de exibição."),
                V(HKCU, @"Software\Classes\Local Settings\Software\Microsoft\Windows\Shell\Bags\AllFolders\Shell", "FolderType", "NotSpecified", null, SZ)));

            l.Add(R(Mk("w_fus", WIN, "Interface", null, Recs.Opc, false,
                "Esconder a troca rápida de usuário",
                "Tira a opção de trocar de conta sem sair da atual.",
                "Evita deixar outra conta aberta consumindo memória em segundo plano.",
                "Para usar outra conta, é preciso sair da sua primeiro."),
                V(HKLM, @"SOFTWARE\Microsoft\Windows\CurrentVersion\Policies\System", "HideFastUserSwitching", 1, null, DW)));

            l.Add(R(Mk("w_ink", WIN, "Interface", null, Recs.Opc, false,
                "Área de trabalho do Windows Ink desligada",
                "Desliga o painel de anotações para caneta.",
                "Se você não usa caneta, é um recurso a menos rodando.",
                "Quem usa caneta perde o atalho do Windows Ink."),
                V(HKLM, @"SOFTWARE\Policies\Microsoft\WindowsInkWorkspace", "AllowWindowsInkWorkspace", 0, null, DW)));

            l.Add(R(Mk("w_ext", WIN, "Interface", null, Recs.Opc, false,
                "Mostrar extensões e arquivos ocultos",
                "O Explorador mostra o final dos nomes (.exe, .txt) e arquivos escondidos.",
                "Ajuda a perceber arquivos falsos, como \"foto.jpg.exe\".",
                "Arquivos ocultos aparecem meio transparentes; não apague o que não conhece."),
                V(HKCU, ADV, "HideFileExt", 0, 1, DW),
                V(HKCU, ADV, "Hidden", 1, 2, DW)));

            l.Add(R(Mk("w_endtask", WIN, "Interface", null, Recs.Sim, false,
                "Finalizar tarefa na barra de tarefas",
                "Clique direito no ícone de um app travado mostra \"Finalizar tarefa\".",
                "Fecha um jogo ou app travado sem abrir o Gerenciador de Tarefas.",
                "Nenhum efeito colateral."),
                V(HKCU, ADV + @"\TaskbarDeveloperSettings", "TaskbarEndTask", 1, null, DW)));

            l.Add(R(Mk("w_transp", WIN, "Interface", null, Recs.Opc, false,
                "Efeitos de transparência desligados",
                "Barra de tarefas e menus ficam opacos.",
                "O vidro fosco é desenhado o tempo todo pelo Windows; desligar alivia um pouquinho a placa de vídeo.",
                "Só muda a aparência; num PC forte o ganho é mínimo."),
                V(HKCU, @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "EnableTransparency", 0, 1, DW)));

            l.Add(C(Mk("w_sticky", WIN, "Interface", null, Recs.Sim, true,
                "Sem o atalho Shift 5x (Teclas de Aderência)",
                "Apertar Shift várias vezes no jogo não abre mais a janela de acessibilidade.",
                "Essa janela tira o foco do jogo e às vezes minimiza a tela. O recurso continua nas configurações.",
                "Vale depois de sair e entrar na conta."),
                () => (StickyFlags() & 4) == 0,
                v =>
                {
                    if (v) Backup.CaptureReg(HKCU, @"Control Panel\Accessibility\StickyKeys", "Flags");
                    else if (Backup.RestoreReg(HKCU, @"Control Panel\Accessibility\StickyKeys", "Flags")) return;
                    int f = StickyFlags();
                    Reg.Set(HKCU, @"Control Panel\Accessibility\StickyKeys", "Flags", (v ? (f & ~4) : (f | 4)).ToString(), SZ);
                }));

            // ------------------------------------------------------------ WINDOWS > PROGRAMAS
            l.Add(C(Mk("w_classic", WIN, "Programas", null, Recs.Opc, true,
                "Menu do botão direito completo (estilo Windows 10)",
                "O botão direito mostra todas as opções de uma vez, sem \"Mostrar mais opções\".",
                "O menu novo do Windows 11 esconde opções e às vezes demora para abrir com muitos programas instalados.",
                "Fica com o visual antigo. Vale depois de reiniciar o PC."),
                () => HKCU.OpenSubKey(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32") != null,
                v =>
                {
                    if (v)
                    {
                        using (var k = HKCU.CreateSubKey(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}\InprocServer32")) k.SetValue("", "");
                    }
                    else HKCU.DeleteSubKeyTree(@"Software\Classes\CLSID\{86ca1aa0-34aa-4e8b-a509-50c905bae2a2}", false);
                }));

            l.Add(R(Mk("w_onedrive", WIN, "Programas", null, Recs.Leia, false,
                "Sincronização do OneDrive desligada",
                "O OneDrive para de sincronizar arquivos.",
                "O OneDrive usa disco, internet e processador quando sincroniza, às vezes no meio do jogo.",
                "Seus arquivos param de ir para a nuvem: se você usa o OneDrive como backup (Área de Trabalho, Documentos), eles ficam sem cópia. Arquivos só online podem ficar inacessíveis."),
                V(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\OneDrive", "DisableFileSyncNGSC", 1, null, DW)));

            l.Add(R(Mk("w_noupdate", WIN, "Programas", null, Recs.Nao, false,
                "Atualizações automáticas desligadas",
                "O Windows Update para de baixar e instalar sozinho.",
                "Evita downloads e reinícios inesperados.",
                "Você fica sem correções de segurança e de drivers, e alguns anti-cheats exigem Windows atualizado. O Modo de Jogo já impede atualizações no meio da partida. Não recomendado."),
                V(HKLM, @"SOFTWARE\Policies\Microsoft\Windows\WindowsUpdate\AU", "NoAutoUpdate", 1, null, DW)));

            return l;
        }
    }

    // ------------------------------------------------------------------ Ajustes por jogo
    public static class PerGame
    {
        static string FilePath { get { return IOPath.Combine(Log.Dir, "jogos.txt"); } }
        const string GpuKey = @"Software\Microsoft\DirectX\UserGpuPreferences";

        public static List<string> List()
        {
            try { return File.Exists(FilePath) ? File.ReadAllLines(FilePath, Encoding.UTF8).Where(x => x.Trim().Length > 0).Distinct().ToList() : new List<string>(); }
            catch { return new List<string>(); }
        }

        static void SaveList(List<string> l) { Directory.CreateDirectory(Log.Dir); File.WriteAllLines(FilePath, l, Encoding.UTF8); }

        public static void Add(string exe) { var l = List(); if (!l.Contains(exe)) { l.Add(exe); SaveList(l); } }

        public static void Remove(string exe)
        {
            foreach (var k in new[] { "gpu", "prio", "net", "def" }) { try { Set(exe, k, false); } catch { } }
            var l = List(); l.Remove(exe); SaveList(l);
        }

        static string Ifeo(string exe) { return @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Image File Execution Options\" + IOPath.GetFileName(exe) + @"\PerfOptions"; }
        static string QosName(string exe) { return AppInfo.Id + "_" + IOPath.GetFileNameWithoutExtension(exe); }
        static string Folder(string exe) { return IOPath.GetDirectoryName(exe); }

        public static bool Get(string exe, string kind)
        {
            try
            {
                switch (kind)
                {
                    case "gpu": return Convert.ToString(Reg.Get(Registry.CurrentUser, GpuKey, exe, "")).Contains("GpuPreference=2");
                    case "prio": return Reg.GetInt(Registry.LocalMachine, Ifeo(exe), "CpuPriorityClass", 0) == 3;
                    case "net": return Sys.PSCached("Get-NetQosPolicy -Name " + Sys.Q(QosName(exe)) + " -ErrorAction SilentlyContinue | Select-Object -ExpandProperty Name").Trim().Length > 0;
                    case "def": return Sys.PSCached("(Get-MpPreference).ExclusionPath -contains " + Sys.Q(Folder(exe))).Trim().Equals("True", StringComparison.OrdinalIgnoreCase);
                }
            }
            catch { }
            return false;
        }

        public static void Set(string exe, string kind, bool on)
        {
            switch (kind)
            {
                case "gpu":
                    if (on) { Backup.CaptureReg(Registry.CurrentUser, GpuKey, exe); Reg.Set(Registry.CurrentUser, GpuKey, exe, "GpuPreference=2;", RegistryValueKind.String); }
                    else if (!Backup.RestoreReg(Registry.CurrentUser, GpuKey, exe)) Reg.Delete(Registry.CurrentUser, GpuKey, exe);
                    break;
                case "prio":
                    if (on) Reg.Set(Registry.LocalMachine, Ifeo(exe), "CpuPriorityClass", 3, RegistryValueKind.DWord);
                    else Reg.Delete(Registry.LocalMachine, Ifeo(exe), "CpuPriorityClass");
                    break;
                case "net":
                    if (on)
                    {
                        Reg.Set(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Services\Tcpip\QoS", "Do not use NLA", "1", RegistryValueKind.String);
                        Sys.PS("Remove-NetQosPolicy -Name " + Sys.Q(QosName(exe)) + " -Confirm:$false -ErrorAction SilentlyContinue; New-NetQosPolicy -Name " + Sys.Q(QosName(exe)) +
                               " -AppPathNameMatchCondition " + Sys.Q(IOPath.GetFileName(exe)) + " -DSCPAction 46 -NetworkProfile All -IPProtocolMatchCondition Both | Out-Null");
                    }
                    else Sys.PS("Remove-NetQosPolicy -Name " + Sys.Q(QosName(exe)) + " -Confirm:$false -ErrorAction SilentlyContinue");
                    break;
                case "def":
                    Sys.PS((on ? "Add-MpPreference" : "Remove-MpPreference") + " -ExclusionPath " + Sys.Q(Folder(exe)));
                    break;
            }
            Sys.ClearCache();
            if (Get(exe, kind) != on) throw new Exception("o Windows não aceitou a mudança" + (kind == "def" ? " (a Proteção contra Adulteração ou outro antivírus pode estar bloqueando)." : "."));
        }
    }

    // ------------------------------------------------------------------ Correções (voltam ao padrão do Windows)
    public static class Fixes
    {
        public static void VrrDefault()
        {
            const string k = @"Software\Microsoft\DirectX\UserGpuPreferences";
            string v = Convert.ToString(Reg.Get(Registry.CurrentUser, k, "DirectXUserGlobalSettings", ""));
            string n = Regex.Replace(v, @"VRROptimizeEnable=\d;?", "");
            if (n != v) Reg.Set(Registry.CurrentUser, k, "DirectXUserGlobalSettings", n, RegistryValueKind.String);
        }

        // serviço -> tipo de início padrão (2 = automático, 3 = manual)
        static readonly Dictionary<string, int> DefaultServices = new Dictionary<string, int>
        {
            { "SysMain", 2 }, { "WSearch", 2 }, { "DiagTrack", 2 }, { "dmwappushservice", 3 }, { "BITS", 3 }, { "wuauserv", 3 },
            { "UsoSvc", 2 }, { "DPS", 2 }, { "WerSvc", 3 }, { "Spooler", 2 }, { "Themes", 2 }, { "TrkWks", 2 }, { "WpnService", 2 },
            { "Audiosrv", 2 }, { "AudioEndpointBuilder", 2 }, { "XblAuthManager", 3 }, { "XblGameSave", 3 }, { "XboxGipSvc", 3 },
            { "XboxNetApiSvc", 3 }, { "BcastDVRUserService", 3 }, { "Ndu", 2 }, { "lfsvc", 3 }, { "MapsBroker", 2 }, { "TabletInputService", 3 }
        };

        public static List<string> RepairServices()
        {
            var fixedList = new List<string>();
            var managed = ServiceLevels.ManagedNow();     // não desfaz o nível de serviços que você escolheu
            foreach (var kv in DefaultServices)
            {
                if (managed.Contains(kv.Key)) continue;
                string p = @"SYSTEM\CurrentControlSet\Services\" + kv.Key;
                if (Registry.LocalMachine.OpenSubKey(p) == null) continue;
                if (Reg.GetInt(Registry.LocalMachine, p, "Start", -1) != 4) continue;
                try { Reg.Set(Registry.LocalMachine, p, "Start", kv.Value, RegistryValueKind.DWord); fixedList.Add(kv.Key); } catch { }
            }
            return fixedList;
        }

        public static void QueuesDefault()
        {
            Reg.Delete(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Services\mouclass\Parameters", "MouseDataQueueSize");
            Reg.Delete(Registry.LocalMachine, @"SYSTEM\CurrentControlSet\Services\kbdclass\Parameters", "KeyboardDataQueueSize");
        }

        public static int DismCleanup() { return Util.Run("dism.exe", "/Online /Cleanup-Image /StartComponentCleanup", 3600000); }
    }

    // ------------------------------------------------------------------ Serviços do Windows (níveis)
    public class SvcLevel
    {
        public string Id, Nome, Rec, Risco, RiscoCor, Desc, Ganha, Perde, RiscoTxt;
        public string[][] Servicos;      // { nome do serviço, tipo de início (3 = manual, 4 = desativado), nome amigável }
    }

    public static class ServiceLevels
    {
        static string FilePath { get { return IOPath.Combine(Log.Dir, "servicos.txt"); } }
        const string SVC = @"SYSTEM\CurrentControlSet\Services\";

        static readonly string[][] Minimo =
        {
            new[] { "DiagTrack", "4", "Telemetria (Experiências do Usuário Conectado)" },
            new[] { "dmwappushservice", "4", "Roteamento de mensagens de telemetria" },
            new[] { "Fax", "4", "Fax" },
            new[] { "MapsBroker", "4", "Atualização dos mapas offline" },
            new[] { "RemoteRegistry", "4", "Registro remoto" },
            new[] { "RetailDemo", "4", "Modo de demonstração de loja" },
            new[] { "WMPNetworkSvc", "4", "Compartilhamento do Windows Media Player" }
        };
        static readonly string[][] Medio =
        {
            new[] { "DPS", "3", "Diagnóstico automático" },
            new[] { "WdiServiceHost", "3", "Host do diagnóstico (serviço)" },
            new[] { "WdiSystemHost", "3", "Host do diagnóstico (sistema)" },
            new[] { "TrkWks", "3", "Rastreamento de links distribuídos" },
            new[] { "iphlpsvc", "3", "Auxiliar de IP (túneis IPv6 antigos)" },
            new[] { "edgeupdate", "3", "Atualizador do Edge" },
            new[] { "edgeupdatem", "3", "Atualizador do Edge (agendado)" }
        };
        static readonly string[][] Extremo =
        {
            new[] { "SysMain", "4", "SysMain (pré-carregamento na memória)" },
            new[] { "WSearch", "4", "Indexação da busca do Windows" },
            new[] { "Spooler", "4", "Spooler de impressão" },
            new[] { "XblAuthManager", "4", "Login do Xbox Live" },
            new[] { "XblGameSave", "4", "Salvamento na nuvem do Xbox" },
            new[] { "XboxNetApiSvc", "4", "Rede do Xbox Live" }
        };

        public static readonly List<SvcLevel> Levels = new List<SvcLevel>
        {
            new SvcLevel { Id = "minimo", Nome = "Mínimo", Rec = Recs.Sim, Risco = "Risco muito baixo", RiscoCor = "green",
                Desc = "Telemetria, fax, mapas offline, registro remoto, modo de loja e compartilhamento do Media Player.",
                Ganha = "Menos coisa rodando e menos dados enviados para a Microsoft. O ganho de FPS é pequeno, mas não custa nada.",
                Perde = "Fax, atualização automática dos mapas offline, compartilhar mídia pelo Windows Media Player na rede e acesso ao registro deste PC por outro PC (coisa de empresa).",
                RiscoTxt = "Muito baixo: nada que se usa no dia a dia depende desses serviços.",
                Servicos = Minimo },
            new SvcLevel { Id = "medio", Nome = "Médio", Rec = Recs.Opc, Risco = "Risco baixo", RiscoCor = "blue",
                Desc = "O Mínimo e também diagnóstico automático, rastreamento de links, túneis IPv6 antigos e atualizador do Edge.",
                Ganha = "Alguns serviços a menos ligados desde o início. Ganho pequeno, um pouco maior que o Mínimo.",
                Perde = "Esses serviços não são desligados: ficam em \"manual\" e ligam sozinhos quando algum programa precisa. A solução de problemas automática do Windows pode demorar mais, o Edge só se atualiza quando você abre ele, e atalhos para arquivos em outro PC da rede podem não achar o arquivo se ele mudar de lugar.",
                RiscoTxt = "Baixo: tudo volta a ligar quando um programa pede.",
                Servicos = Minimo.Concat(Medio).ToArray() },
            new SvcLevel { Id = "extremo", Nome = "Extremo", Rec = Recs.Leia, Risco = "Risco médio", RiscoCor = "yellow",
                Desc = "O Médio e também SysMain, indexação da busca, impressora e Xbox Live.",
                Ganha = "Menos uso de disco e de memória em segundo plano. Faz mais diferença em PC com HD (não SSD) ou com 8 GB de memória ou menos; no seu PC, com SSD e bastante memória, a diferença tende a ser pequena.",
                Perde = "A impressora para de funcionar. A busca do Iniciar e do Explorador fica bem mais lenta. Programas podem demorar um pouco mais para abrir nas primeiras vezes. O app Xbox, o Game Pass, o login de jogos da Microsoft Store e o salvamento na nuvem do Xbox param.",
                RiscoTxt = "Médio: se você imprime ou joga pelo Game Pass/app Xbox, não use. Para voltar, é só escolher outro nível.",
                Servicos = Minimo.Concat(Medio).Concat(Extremo).ToArray() }
        };

        public static IEnumerable<string> AllNames() { return Minimo.Concat(Medio).Concat(Extremo).Select(x => x[0]); }

        public static string Current()
        {
            try { return File.Exists(FilePath) ? File.ReadAllText(FilePath).Trim() : "padrao"; } catch { return "padrao"; }
        }

        static bool Exists(string svc) { using (var k = Registry.LocalMachine.OpenSubKey(SVC + svc)) return k != null; }

        static void StopSvc(string name)
        {
            try
            {
                using (var sc = new System.ServiceProcess.ServiceController(name))
                    if (sc.Status != System.ServiceProcess.ServiceControllerStatus.Stopped && sc.CanStop) sc.Stop();
            }
            catch { }
        }

        // Volta tudo para como estava antes do primeiro nível aplicado
        public static void RestoreAll()
        {
            foreach (var n in AllNames()) Backup.RestoreReg(Registry.LocalMachine, SVC + n, "Start");
            Directory.CreateDirectory(Log.Dir);
            File.WriteAllText(FilePath, "padrao");
        }

        // Aplica um nível; devolve quantos serviços mudaram
        public static int Apply(SvcLevel lv)
        {
            RestoreAll();
            int n = 0;
            foreach (var s in lv.Servicos)
            {
                if (!Exists(s[0])) continue;
                try
                {
                    Backup.CaptureReg(Registry.LocalMachine, SVC + s[0], "Start");
                    int target = int.Parse(s[1]);
                    int cur = Reg.GetInt(Registry.LocalMachine, SVC + s[0], "Start", -1);
                    if (cur == 4 && target == 3) continue;          // já estava desativado: não liga de volta
                    Reg.Set(Registry.LocalMachine, SVC + s[0], "Start", target, RegistryValueKind.DWord);
                    if (target == 4) StopSvc(s[0]);
                    n++;
                }
                catch { }
            }
            File.WriteAllText(FilePath, lv.Id);
            return n;
        }

        public static HashSet<string> ManagedNow()
        {
            var lv = Levels.FirstOrDefault(x => x.Id == Current());
            return new HashSet<string>(lv == null ? new string[0] : lv.Servicos.Select(x => x[0]), StringComparer.OrdinalIgnoreCase);
        }
    }

    // ------------------------------------------------------------------ Apps que vêm com o Windows
    public class StoreApp { public string Nome, Pacote, Desc; }

    public static class BuiltinApps
    {
        public static readonly List<StoreApp> Catalog = new List<StoreApp>
        {
            new StoreApp { Nome = "Notícias", Pacote = "Microsoft.BingNews", Desc = "App de notícias do MSN. Sem ele, nada muda no Windows." },
            new StoreApp { Nome = "Clima", Pacote = "Microsoft.BingWeather", Desc = "Previsão do tempo. Sem ele, o clima some do app; o resto do Windows segue igual." },
            new StoreApp { Nome = "Bing", Pacote = "Microsoft.BingSearch", Desc = "Pesquisa do Bing integrada. A busca do Iniciar continua funcionando no PC." },
            new StoreApp { Nome = "Obter Ajuda", Pacote = "Microsoft.GetHelp", Desc = "Suporte da Microsoft por chat. Alguns botões de \"obter ajuda\" do Windows deixam de abrir." },
            new StoreApp { Nome = "Paciência", Pacote = "Microsoft.MicrosoftSolitaireCollection", Desc = "Jogos de cartas da Microsoft, com propaganda." },
            new StoreApp { Nome = "Microsoft 365 (Office)", Pacote = "Microsoft.MicrosoftOfficeHub", Desc = "Atalho para o Office online e propaganda do Microsoft 365. O Office instalado não é afetado." },
            new StoreApp { Nome = "Power Automate", Pacote = "Microsoft.PowerAutomateDesktop", Desc = "Automação de tarefas para empresas." },
            new StoreApp { Nome = "Microsoft To Do", Pacote = "Microsoft.Todos", Desc = "Lista de tarefas. Se você usa, mantenha: as listas ficam na conta, mas o app sai do PC." },
            new StoreApp { Nome = "Hub de Comentários", Pacote = "Microsoft.WindowsFeedbackHub", Desc = "Envio de opinião e erros para a Microsoft." },
            new StoreApp { Nome = "Clipchamp", Pacote = "Clipchamp.Clipchamp", Desc = "Editor de vídeo da Microsoft. Se você edita vídeo nele, mantenha." },
            new StoreApp { Nome = "Teams", Pacote = "MSTeams", Desc = "Teams novo. Se a faculdade ou o trabalho usa, mantenha." },
            new StoreApp { Nome = "Vincular ao Celular", Pacote = "Microsoft.YourPhone", Desc = "Mostra notificações e mensagens do celular no PC. Se você usa, mantenha." },
            new StoreApp { Nome = "Outlook (novo)", Pacote = "Microsoft.OutlookForWindows", Desc = "App de e-mail novo. Se você lê e-mail nele, mantenha." },
            new StoreApp { Nome = "Dev Home", Pacote = "Microsoft.Windows.DevHome", Desc = "Painel para programadores. A Microsoft já descontinuou esse app." },
            new StoreApp { Nome = "Assistência Rápida", Pacote = "MicrosoftCorporationII.QuickAssist", Desc = "Para alguém acessar o seu PC e ajudar à distância. Também é usado em golpes: sem ele, ninguém pede para você abrir." },
            new StoreApp { Nome = "Mapas", Pacote = "Microsoft.WindowsMaps", Desc = "Mapas offline do Windows. O Google Maps no navegador continua igual." },
            new StoreApp { Nome = "Cortana", Pacote = "Microsoft.549981C3F5F10", Desc = "Assistente antiga, já descontinuada pela Microsoft." },
            new StoreApp { Nome = "Copilot", Pacote = "Microsoft.Copilot", Desc = "Assistente de IA da Microsoft. Se você usa, mantenha; também funciona pelo site." }
        };

        // Nomes dos pacotes instalados para este usuário
        public static HashSet<string> Installed()
        {
            var o = Sys.PS("Get-AppxPackage | Select-Object -ExpandProperty Name");
            return new HashSet<string>(o.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim()), StringComparer.OrdinalIgnoreCase);
        }

        public static void Remove(IEnumerable<StoreApp> apps)
        {
            foreach (var a in apps)
                Sys.PS("Get-AppxPackage -Name " + Sys.Q(a.Pacote) + " | Remove-AppxPackage -ErrorAction SilentlyContinue");
        }
    }
}
