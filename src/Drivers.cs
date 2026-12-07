// Shy Boost - aba Drivers: drivers instalados, dispositivos com problema e onde atualizar
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Management;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace OtimizadorJogos
{
    public class DriverInfo
    {
        public string Nome, Classe, Grupo, Versao, Fornecedor, Fabricante;
        public DateTime Data;
        public bool DoWindows;          // driver genérico que vem com o Windows
    }

    public class DeviceProblem { public string Nome, Classe, Motivo; public int Codigo; }

    public static class Drivers
    {
        static readonly string[][] Groups =
        {
            new[] { "Placa de vídeo", "DISPLAY" },
            new[] { "Rede e Wi-Fi", "NET" },
            new[] { "Áudio", "MEDIA" },
            new[] { "Chipset e sistema", "SYSTEM" },
            new[] { "Armazenamento", "HDC", "SCSIADAPTER", "DISKDRIVE" },
            new[] { "Bluetooth", "BLUETOOTH" },
            new[] { "USB", "USB", "USBDEVICE" },
            new[] { "Mouse, teclado e controles", "HIDCLASS", "MOUSE", "KEYBOARD", "XNACOMPOSITE" },
            new[] { "Monitores", "MONITOR" },
            new[] { "Câmera", "CAMERA", "IMAGE" }
        };

        public static string[] GroupOrder { get { return Groups.Select(g => g[0]).Concat(new[] { "Outros" }).ToArray(); } }

        static string GroupOf(string cls)
        {
            cls = (cls ?? "").ToUpperInvariant();
            foreach (var g in Groups) if (g.Skip(1).Contains(cls)) return g[0];
            return "Outros";
        }

        static DateTime ParseDate(object o)
        {
            var s = o as string;
            DateTime d;
            if (s != null && s.Length >= 8 && DateTime.TryParseExact(s.Substring(0, 8), "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) return d;
            return DateTime.MinValue;
        }

        static string S(ManagementBaseObject o, string p) { try { var v = o[p]; return v == null ? null : v.ToString().Trim(); } catch { return null; } }

        public static List<DriverInfo> List()
        {
            var r = new List<DriverInfo>();
            using (var q = new ManagementObjectSearcher("SELECT DeviceName, DeviceClass, DriverVersion, DriverDate, DriverProviderName, Manufacturer FROM Win32_PnPSignedDriver"))
                foreach (ManagementBaseObject o in q.Get())
                {
                    string name = S(o, "DeviceName");
                    if (string.IsNullOrEmpty(name)) continue;
                    string prov = S(o, "DriverProviderName") ?? "";
                    string cls = S(o, "DeviceClass");
                    if ((cls ?? "").ToUpperInvariant() == "AUDIOENDPOINT" || (cls ?? "").ToUpperInvariant() == "SOFTWARECOMPONENT" || (cls ?? "").ToUpperInvariant() == "VOLUME") continue;
                    r.Add(new DriverInfo
                    {
                        Nome = name, Classe = cls, Grupo = GroupOf(cls), Versao = S(o, "DriverVersion") ?? "?", Fornecedor = prov, Fabricante = S(o, "Manufacturer"),
                        Data = ParseDate(o["DriverDate"]),
                        DoWindows = prov.Length == 0 || prov.IndexOf("Microsoft", StringComparison.OrdinalIgnoreCase) >= 0
                    });
                }
            return r.GroupBy(d => d.Nome + "|" + d.Versao).Select(g => g.First()).OrderBy(d => d.Nome).ToList();
        }

        public static List<DeviceProblem> Problems()
        {
            var r = new List<DeviceProblem>();
            using (var q = new ManagementObjectSearcher("SELECT Name, PNPClass, ConfigManagerErrorCode FROM Win32_PnPEntity WHERE ConfigManagerErrorCode <> 0"))
                foreach (ManagementBaseObject o in q.Get())
                {
                    int code = 0; int.TryParse(S(o, "ConfigManagerErrorCode"), out code);
                    if (code == 0 || code == 45) continue;      // 45 = dispositivo desconectado (normal)
                    r.Add(new DeviceProblem { Nome = S(o, "Name") ?? "Dispositivo desconhecido", Classe = S(o, "PNPClass"), Codigo = code, Motivo = Reason(code) });
                }
            return r;
        }

        static string Reason(int code)
        {
            switch (code)
            {
                case 1: case 18: case 28: return "Sem driver instalado.";
                case 10: return "Não consegue iniciar (driver com problema ou incompatível).";
                case 22: return "Desativado no Gerenciador de Dispositivos.";
                case 31: return "Não está funcionando direito: o Windows não conseguiu carregar o driver.";
                case 39: return "Driver corrompido ou faltando.";
                case 43: return "O Windows parou o dispositivo porque ele relatou um problema (erro 43).";
                case 52: return "O Windows não conseguiu verificar a assinatura do driver.";
                default: return "Erro " + code + " no Gerenciador de Dispositivos.";
            }
        }

        // 32.0.15.6636 -> 566.36 (numeração que a NVIDIA usa no site)
        public static string NvidiaVersion(string v)
        {
            var p = v.Split('.');
            if (p.Length < 4) return null;
            string d = p[2] + p[3];
            if (d.Length < 5) return null;
            d = d.Substring(d.Length - 5);
            return d.Substring(0, 3) + "." + d.Substring(3);
        }

        public static string Vendor(DriverInfo d)
        {
            string s = (d.Fornecedor + " " + d.Fabricante + " " + d.Nome).ToUpperInvariant();
            if (s.Contains("NVIDIA")) return "nvidia";
            if (s.Contains("AMD") || s.Contains("ADVANCED MICRO") || s.Contains("RADEON")) return "amd";
            if (s.Contains("INTEL")) return "intel";
            return null;
        }

        // NVIDIA app (ou o antigo GeForce Experience), se estiver instalado
        public static string NvidiaApp()
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            foreach (var p in new[]
            {
                System.IO.Path.Combine(pf, @"NVIDIA Corporation\NVIDIA app\CEF\NVIDIA app.exe"),
                System.IO.Path.Combine(pf, @"NVIDIA Corporation\NVIDIA App\CEF\NVIDIA App.exe"),
                System.IO.Path.Combine(pf, @"NVIDIA Corporation\NVIDIA GeForce Experience\NVIDIA GeForce Experience.exe"),
                System.IO.Path.Combine(pf86, @"NVIDIA Corporation\NVIDIA GeForce Experience\NVIDIA GeForce Experience.exe")
            })
                if (System.IO.File.Exists(p)) return p;
            // procura pelo registro (instalado em outra pasta)
            foreach (var path in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
            {
                try
                {
                    using (var u = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(path))
                    {
                        if (u == null) continue;
                        foreach (var sub in u.GetSubKeyNames())
                            using (var k = u.OpenSubKey(sub))
                            {
                                var name = k == null ? null : k.GetValue("DisplayName") as string;
                                if (name == null || !(name.StartsWith("NVIDIA app", StringComparison.OrdinalIgnoreCase) || name.StartsWith("NVIDIA GeForce Experience", StringComparison.OrdinalIgnoreCase))) continue;
                                var icon = (k.GetValue("DisplayIcon") as string ?? "").Split(',')[0].Trim('"');
                                if (icon.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && System.IO.File.Exists(icon)) return icon;
                                var loc = k.GetValue("InstallLocation") as string;
                                if (!string.IsNullOrEmpty(loc))
                                {
                                    var exe = System.IO.Directory.GetFiles(loc, "NVIDIA app.exe", System.IO.SearchOption.AllDirectories).FirstOrDefault();
                                    if (exe != null) return exe;
                                }
                            }
                    }
                }
                catch { }
            }
            return null;
        }

        public static string Link(string vendor)
        {
            switch (vendor)
            {
                case "nvidia": return "https://www.nvidia.com/pt-br/drivers/";
                case "amd": return "https://www.amd.com/pt/support/download/drivers.html";
                case "intel": return "https://www.intel.com.br/content/www/br/pt/support/detect.html";
                default: return null;
            }
        }
    }

    public partial class Ui
    {
        List<DriverInfo> driverCache;
        List<DeviceProblem> problemCache;
        bool showWinDrivers;
        HashSet<string> openDriverGroups = new HashSet<string> { "Placa de vídeo" };

        async void BuildDrivers()
        {
            int ver = version;
            if (driverCache == null)
            {
                Loading("Lendo os drivers do PC...");
                List<DriverInfo> l = null; List<DeviceProblem> p = null; string err = null;
                await Task.Run(() =>
                {
                    try { l = Drivers.List(); } catch (Exception ex) { err = ex.Message; }
                    try { p = Drivers.Problems(); } catch { p = new List<DeviceProblem>(); }
                });
                if (ver != version) return;
                ClearContent();
                if (l == null) { Add(Glass(Text("Não consegui ler os drivers: " + err, 12, Cor.Red), 16, 14)); return; }
                driverCache = l; problemCache = p;
            }

            // placa de vídeo em destaque
            var gpus = driverCache.Where(d => d.Grupo == "Placa de vídeo").ToList();
            Section("Placa de vídeo");
            foreach (var d in gpus) Add(GpuCard(d));
            if (gpus.Count == 0) Add(Glass(Text("Nenhuma placa de vídeo encontrada.", 12, Cor.Sub), 16, 14));

            // problemas
            if (problemCache.Count > 0)
            {
                Section("Dispositivos com problema");
                var box = new StackPanel();
                foreach (var pr in problemCache)
                {
                    var row = ColsW(-30, -12, 1);
                    row.Children.Add(IconSquare("", Cor.Yellow, 30));
                    var t = new StackPanel();
                    t.Children.Add(Text(pr.Nome, 12.5, Cor.Text, true));
                    t.Children.Add(Text(pr.Motivo, 11, Cor.Sub));
                    Grid.SetColumn(t, 2); row.Children.Add(t);
                    row.Margin = new Thickness(0, 0, 0, 10);
                    box.Children.Add(row);
                }
                var gm = Btn("Abrir Gerenciador de Dispositivos", () => Util.Open("devmgmt.msc"), true);
                gm.HorizontalAlignment = HorizontalAlignment.Left;
                box.Children.Add(gm);
                Add(Glass(box, 16, 16));
            }

            // onde atualizar
            Section("Onde atualizar");
            var links = new WrapPanel();
            Action<string, string> link = (txt, url) => { var b = Btn(txt, () => Util.Open(url), true); b.Margin = new Thickness(0, 0, 8, 8); links.Children.Add(b); };
            foreach (var v in gpus.Select(Drivers.Vendor).Where(x => x != null).Distinct())
            {
                string nv = v == "nvidia" ? Drivers.NvidiaApp() : null;
                if (nv != null) { var b = Btn("NVIDIA app", () => { try { System.Diagnostics.Process.Start(nv); } catch { } }, true); b.Margin = new Thickness(0, 0, 8, 8); links.Children.Add(b); }
                else link(v == "nvidia" ? "Driver NVIDIA" : v == "amd" ? "Driver AMD" : "Driver Intel", Drivers.Link(v));
            }
            bool intelCpu = (Environment.GetEnvironmentVariable("PROCESSOR_IDENTIFIER") ?? "").IndexOf("Intel", StringComparison.OrdinalIgnoreCase) >= 0;
            if (intelCpu && !gpus.Any(g => Drivers.Vendor(g) == "intel")) link("Chipset e Wi-Fi Intel", Drivers.Link("intel"));
            if (!intelCpu) link("Chipset AMD", Drivers.Link("amd"));
            link("Atualizações opcionais do Windows", "ms-settings:windowsupdate-optionalupdates");
            var lb = new StackPanel();
            lb.Children.Add(Text("Baixe drivers só do site do fabricante ou do Windows Update. Evite programas \"atualizadores de driver\": muitos instalam versões erradas ou propaganda.", 11.5, Cor.Sub));
            links.Margin = new Thickness(0, 10, 0, -8);
            lb.Children.Add(links);
            Add(Glass(lb, 16, 16));

            // lista completa
            var head = ColsW(1, -12, -220);
            var ht = Text("Todos os drivers", 13, Cor.Sub, true); ht.VerticalAlignment = VerticalAlignment.Center;
            head.Children.Add(ht);
            int winCount = driverCache.Count(d => d.DoWindows);
            var hr = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            hr.Children.Add(Text("Mostrar os do Windows (" + winCount + ")  ", 11.5, Cor.Sub));
            var tw = Toggle(showWinDrivers, on => { showWinDrivers = on; Refresh(); });
            hr.Children.Add(tw);
            var rl = Btn("Ler de novo", () => { driverCache = null; current = null; Show("Drivers"); }, true);
            rl.Margin = new Thickness(10, 0, 0, 0);
            hr.Children.Add(rl);
            hr.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(hr, 2); head.Children.Add(hr);
            head.Margin = new Thickness(2, 16, 0, 8);
            Add(head);

            foreach (var g in Drivers.GroupOrder)
            {
                var items = driverCache.Where(d => d.Grupo == g && (showWinDrivers || !d.DoWindows)).ToList();
                if (items.Count == 0) continue;
                bool open = openDriverGroups.Contains(g);
                var box = new StackPanel();
                var gh = ColsW(1, -12, -14);
                gh.Children.Add(Text(g + "  (" + items.Count + ")", 13, Cor.Text, true));
                var ch = Icon(open ? "" : "", 10, Cor.Sub);
                Grid.SetColumn(ch, 2); gh.Children.Add(ch);
                gh.Background = Brushes.Transparent; gh.Cursor = Cursors.Hand;
                string grp = g;
                gh.MouseLeftButtonUp += (s, e) => { if (!openDriverGroups.Remove(grp)) openDriverGroups.Add(grp); Refresh(); };
                box.Children.Add(gh);
                if (open)
                    foreach (var d in items)
                    {
                        box.Children.Add(new Border { Height = 1, Background = B(Cor.Border), Margin = new Thickness(0, 10, 0, 10) });
                        var row = ColsW(1, -12, -150);
                        var t = new StackPanel();
                        t.Children.Add(Text(d.Nome, 12, Cor.Text));
                        t.Children.Add(Text(d.Fornecedor.Length > 0 ? d.Fornecedor : "Fornecedor desconhecido", 10.5, Cor.Sub));
                        row.Children.Add(t);
                        var r = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right };
                        var vt = Text(d.Versao, 11.5, Cor.Text); vt.HorizontalAlignment = HorizontalAlignment.Right; r.Children.Add(vt);
                        var dt = Text(d.Data == DateTime.MinValue ? "" : d.Data.ToString("dd/MM/yyyy"), 10.5, Cor.Sub); dt.HorizontalAlignment = HorizontalAlignment.Right; r.Children.Add(dt);
                        Grid.SetColumn(r, 2); row.Children.Add(r);
                        box.Children.Add(row);
                    }
                var card = Glass(box, 16, 14);
                card.Margin = new Thickness(0, 0, 0, 10);
                Add(card);
            }
        }

        FrameworkElement GpuCard(DriverInfo d)
        {
            string vendor = Drivers.Vendor(d);
            int days = d.Data == DateTime.MinValue ? -1 : (int)(DateTime.Today - d.Data).TotalDays;
            bool old = days > 120;
            var row = ColsW(-44, -14, 1, -12, -150);
            row.Children.Add(IconSquare("", old ? Cor.Yellow : Cor.Green, 44));
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(Text(d.Nome, 14, Cor.Text, true));
            string v = vendor == "nvidia" ? Drivers.NvidiaVersion(d.Versao) : null;
            t.Children.Add(Text("Driver " + (v ?? d.Versao) + (d.Data != DateTime.MinValue ? "  •  de " + d.Data.ToString("dd/MM/yyyy") : ""), 11.5, Cor.Sub));
            var bd = Badge(days < 0 ? "Data desconhecida" : old ? "Pode ter versão nova (" + (days / 30) + " meses)" : "Recente", days < 0 ? Cor.Gray : old ? Cor.Yellow : Cor.Green);
            bd.Margin = new Thickness(0, 6, 0, 0);
            t.Children.Add(bd);
            Grid.SetColumn(t, 2); row.Children.Add(t);
            string url = Drivers.Link(vendor);
            string nvApp = vendor == "nvidia" ? Drivers.NvidiaApp() : null;
            if (vendor == "nvidia")
            {
                var bp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                Button b;
                if (nvApp != null)
                {
                    string label = nvApp.IndexOf("GeForce Experience", StringComparison.OrdinalIgnoreCase) >= 0 ? "Abrir GeForce Experience" : "Abrir NVIDIA app";
                    b = Btn(label, () => { try { System.Diagnostics.Process.Start(nvApp); Status("Abrindo o NVIDIA app: vá em Drivers e clique em Verificar atualizações."); } catch (Exception ex) { Status("Não consegui abrir: " + ex.Message, true); } }, !old);
                }
                else b = Btn("Instalar NVIDIA app", () => Util.Open("https://www.nvidia.com/pt-br/software/nvidia-app/"), !old);
                bp.Children.Add(b);
                var sl = Text(nvApp != null ? "ou baixar no site" : "ou baixar o driver no site", 10.5, Cor.Accent);
                sl.HorizontalAlignment = HorizontalAlignment.Center; sl.Margin = new Thickness(0, 6, 0, 0); sl.Cursor = Cursors.Hand;
                sl.MouseLeftButtonUp += (s, e) => Util.Open(url);
                bp.Children.Add(sl);
                Grid.SetColumn(bp, 4); row.Children.Add(bp);
            }
            else if (url != null)
            {
                var b = Btn(old ? "Baixar driver novo" : "Ver site", () => Util.Open(url), !old);
                b.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(b, 4); row.Children.Add(b);
            }
            var c = Glass(row, 16, 16);
            c.Margin = new Thickness(0, 0, 0, 10);
            return c;
        }
    }
}
