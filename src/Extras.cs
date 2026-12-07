// Shy Boost - medidor de FPS, limpeza agendada e exportar/importar configurações
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Security;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using IOPath = System.IO.Path;

namespace OtimizadorJogos
{
    // ================================================================ perfil salvo por jogo
    public static class GameProfiles
    {
        static string FilePath { get { return IOPath.Combine(Log.Dir, "perfis-jogos.txt"); } }

        static Dictionary<string, string> Load()
        {
            var d = new Dictionary<string, string>();
            try { foreach (var l in File.ReadAllLines(FilePath)) { int i = l.IndexOf('|'); if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1); } } catch { }
            return d;
        }

        public static string Get(string id) { string v; return Load().TryGetValue(id, out v) ? v : null; }

        public static void Set(string id, string name)
        {
            var d = Load(); d[id] = name;
            try { Directory.CreateDirectory(Log.Dir); File.WriteAllLines(FilePath, d.Select(kv => kv.Key + "|" + kv.Value).ToArray()); } catch { }
        }

        public static string ForProc(string proc)
        {
            var g = Games.All.FirstOrDefault(x => x.Proc.Equals(proc, StringComparison.OrdinalIgnoreCase));
            return g == null ? null : Get(g.Id);
        }
    }

    // ================================================================ medidor de FPS (PresentMon, da Intel, licença MIT)
    public class FpsRecord
    {
        public DateTime Quando;
        public string Jogo, Proc, Perfil;
        public double Seg, Media, Low1, Low01;
        public int Travadas;
    }

    public static class FpsRec
    {
        static string Dir { get { return IOPath.Combine(Log.Dir, "fps"); } }
        static string Pm { get { return IOPath.Combine(Dir, "presentmon.exe"); } }
        static string Pending { get { return IOPath.Combine(Dir, "atual.txt"); } }
        static string Hist { get { return IOPath.Combine(Dir, "historico.txt"); } }
        const string Res = "PresentMon.exe";

        public static bool Available
        {
            get { try { using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(Res)) return s != null; } catch { return false; } }
        }

        static bool Extract()
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(Res))
            {
                if (s == null) return false;
                Directory.CreateDirectory(Dir);
                if (File.Exists(Pm) && new FileInfo(Pm).Length == s.Length) return true;
                using (var f = File.Create(Pm)) s.CopyTo(f);
                return true;
            }
        }

        public static void Start(Process gp, string nome)
        {
            try
            {
                Settings.Load();
                if (!Settings.MedirFps) return;
                Finish();
                if (!Extract()) { Log.Write("[FPS] o medidor não veio nesta versão do app."); return; }
                string csv = IOPath.Combine(Dir, "captura_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".csv");
                var psi = new ProcessStartInfo(Pm, "--process_id " + gp.Id + " --output_file \"" + csv + "\" --terminate_on_proc_exit --no_console_stats --stop_existing_session --session_name ShyBoostFPS --v1_metrics")
                { UseShellExecute = false, CreateNoWindow = true, WindowStyle = ProcessWindowStyle.Hidden };
                var p = Process.Start(psi);
                string perfil = GameProfiles.ForProc(gp.ProcessName) ?? "";
                Log.Write("[FPS] medindo o " + nome + "...");
                File.WriteAllText(Pending, csv + "|" + nome + "|" + gp.ProcessName + "|" + DateTime.Now.ToString("o", CultureInfo.InvariantCulture) + "|" + perfil + "|" + p.Id);
            }
            catch (Exception ex) { Log.Write("[FPS] não consegui iniciar a medição: " + ex.Message); }
        }

        public static void Finish()
        {
            if (!File.Exists(Pending)) return;
            string csv = null;
            try
            {
                var f = File.ReadAllText(Pending).Split('|');
                csv = f[0];
                int pid;
                if (f.Length > 5 && int.TryParse(f[5], out pid))
                {
                    try
                    {
                        var p = Process.GetProcessById(pid);
                        if (p.ProcessName.IndexOf("presentmon", StringComparison.OrdinalIgnoreCase) >= 0 && !p.WaitForExit(15000)) p.Kill();
                    }
                    catch { }
                }
                if (!File.Exists(csv))
                {
                    var alt = Directory.GetFiles(Dir, IOPath.GetFileNameWithoutExtension(csv) + "*.csv").FirstOrDefault();
                    if (alt != null) csv = alt;
                }
                var r = File.Exists(csv) ? Parse(csv) : null;
                if (r == null) Log.Write("[FPS] " + f[1] + ": " + (File.Exists(csv) ? "partida curta demais ou sem quadros registrados." : "o medidor não gerou dados."));
                if (r != null)
                {
                    r.Jogo = f[1]; r.Proc = f[2]; r.Perfil = f.Length > 4 ? f[4] : "";
                    DateTime.TryParse(f[3], CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out r.Quando);
                    var inv = CultureInfo.InvariantCulture;
                    File.AppendAllText(Hist, string.Join("|", r.Quando.ToString("o", inv), r.Jogo, r.Proc, r.Seg.ToString("0", inv), r.Media.ToString("0.0", inv),
                                                         r.Low1.ToString("0.0", inv), r.Low01.ToString("0.0", inv), r.Travadas.ToString(inv), r.Perfil) + "\r\n");
                    Log.Write("[FPS] " + r.Jogo + ": média " + r.Media.ToString("0") + " FPS, 1% low " + r.Low1.ToString("0") + ", " + r.Travadas + " travada(s).");
                }
            }
            catch (Exception ex) { Log.Write("[FPS] erro ao calcular: " + ex.Message); }
            finally
            {
                try { if (csv != null && File.Exists(csv)) File.Delete(csv); } catch { }
                try { File.Delete(Pending); } catch { }
            }
        }

        static double Pct(int[] h, long count, double q)
        {
            long target = (long)Math.Ceiling(q * count), acc = 0;
            for (int i = 0; i < h.Length; i++) { acc += h[i]; if (acc >= target) return i / 10.0 + 0.05; }
            return h.Length / 10.0;
        }

        static FpsRecord Parse(string csv)
        {
            var hist = new Dictionary<string, int[]>();
            var sum = new Dictionary<string, double>();
            var cnt = new Dictionary<string, long>();
            using (var rd = new StreamReader(csv))
            {
                var head = (rd.ReadLine() ?? "").Split(',');
                int iMs = Array.IndexOf(head, "MsBetweenPresents"), iSc = Array.IndexOf(head, "SwapChainAddress");
                if (iMs < 0) return null;
                string line;
                while ((line = rd.ReadLine()) != null)
                {
                    var f = line.Split(',');
                    double ms;
                    if (f.Length <= iMs || !double.TryParse(f[iMs], NumberStyles.Float, CultureInfo.InvariantCulture, out ms) || ms <= 0 || ms > 1000) continue;   // > 1 s = tela de carregamento/minimizado
                    string sc = iSc >= 0 && f.Length > iSc ? f[iSc] : "";
                    int[] h;
                    if (!hist.TryGetValue(sc, out h)) { h = new int[10001]; hist[sc] = h; sum[sc] = 0; cnt[sc] = 0; }
                    h[Math.Min(10000, (int)(ms * 10))]++;
                    sum[sc] += ms; cnt[sc]++;
                }
            }
            if (cnt.Count == 0) return null;
            string best = cnt.OrderByDescending(kv => kv.Value).First().Key;
            long n = cnt[best];
            if (n < 600) return null;       // partida curta demais
            var hb = hist[best];
            double median = Pct(hb, n, 0.5), p99 = Pct(hb, n, 0.99), p999 = Pct(hb, n, 0.999);
            double thr = Math.Max(2.5 * median, 25);
            int st = 0;
            for (int i = (int)(thr * 10) + 1; i < hb.Length; i++) st += hb[i];
            return new FpsRecord { Seg = sum[best] / 1000, Media = n * 1000 / sum[best], Low1 = 1000 / p99, Low01 = 1000 / p999, Travadas = st };
        }

        public static List<FpsRecord> History(string proc, int max = 8)
        {
            var l = new List<FpsRecord>();
            try
            {
                var inv = CultureInfo.InvariantCulture;
                foreach (var line in File.ReadAllLines(Hist).Reverse())
                {
                    var f = line.Split('|');
                    if (f.Length < 9 || !f[2].Equals(proc, StringComparison.OrdinalIgnoreCase)) continue;
                    var r = new FpsRecord { Jogo = f[1], Proc = f[2], Perfil = f[8] };
                    DateTime.TryParse(f[0], inv, DateTimeStyles.RoundtripKind, out r.Quando);
                    double.TryParse(f[3], NumberStyles.Float, inv, out r.Seg); double.TryParse(f[4], NumberStyles.Float, inv, out r.Media);
                    double.TryParse(f[5], NumberStyles.Float, inv, out r.Low1); double.TryParse(f[6], NumberStyles.Float, inv, out r.Low01);
                    int.TryParse(f[7], out r.Travadas);
                    l.Add(r);
                    if (l.Count >= max) break;
                }
            }
            catch { }
            return l;
        }

        public static void ClearHistory(string proc)
        {
            try { File.WriteAllLines(Hist, File.ReadAllLines(Hist).Where(l => { var f = l.Split('|'); return f.Length < 3 || !f[2].Equals(proc, StringComparison.OrdinalIgnoreCase); }).ToArray()); } catch { }
        }
    }

    // ================================================================ limpeza agendada
    public static class ScheduledClean
    {
        const string TaskName = AppInfo.Id + "_Limpeza";
        public static readonly string[] Allowed = { "tempu", "tempw", "wu", "recycle" };     // nunca o cache de shaders

        public static void Apply()
        {
            if (Settings.LimpezaFreq != "semana" && Settings.LimpezaFreq != "mes")
            {
                Util.Run("schtasks.exe", "/Delete /TN \"" + TaskName + "\" /F");
                return;
            }
            string exe = Process.GetCurrentProcess().MainModule.FileName;
            string user = SecurityElement.Escape(Environment.UserDomainName + "\\" + Environment.UserName);
            DateTime start;
            string sched;
            if (Settings.LimpezaFreq == "semana")
            {
                start = DateTime.Today.AddDays(((int)DayOfWeek.Sunday - (int)DateTime.Today.DayOfWeek + 7) % 7).AddHours(13);
                if (start < DateTime.Now) start = start.AddDays(7);
                sched = "<ScheduleByWeek><DaysOfWeek><Sunday/></DaysOfWeek><WeeksInterval>1</WeeksInterval></ScheduleByWeek>";
            }
            else
            {
                start = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(1).AddHours(13);
                sched = "<ScheduleByMonth><DaysOfMonth><Day>1</Day></DaysOfMonth><Months><January/><February/><March/><April/><May/><June/><July/><August/><September/><October/><November/><December/></Months></ScheduleByMonth>";
            }
            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo><Description>Limpeza automática do " + AppInfo.Nome + "</Description></RegistrationInfo>\r\n" +
                "  <Triggers><CalendarTrigger><StartBoundary>" + start.ToString("yyyy-MM-ddTHH:mm:ss") + "</StartBoundary><Enabled>true</Enabled>" + sched + "</CalendarTrigger></Triggers>\r\n" +
                "  <Principals><Principal id=\"Author\"><UserId>" + user + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>\r\n" +
                "  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
                "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><StartWhenAvailable>true</StartWhenAvailable><ExecutionTimeLimit>PT1H</ExecutionTimeLimit><Hidden>true</Hidden><Enabled>true</Enabled></Settings>\r\n" +
                "  <Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(exe) + "</Command><Arguments>--limpeza</Arguments></Exec></Actions>\r\n" +
                "</Task>\r\n";
            string tmp = IOPath.Combine(IOPath.GetTempPath(), AppInfo.Id + "_limpeza.xml");
            File.WriteAllText(tmp, xml, Encoding.Unicode);
            int rc = Util.Run("schtasks.exe", "/Create /TN \"" + TaskName + "\" /XML \"" + tmp + "\" /F");
            try { File.Delete(tmp); } catch { }
            if (rc != 0) throw new Exception("o Windows não aceitou criar a tarefa (código " + rc + ").");
        }

        public static void Run()
        {
            Settings.Load();
            var ids = Settings.LimpezaItens.Split(',').Where(x => Allowed.Contains(x)).ToList();
            long freed = 0;
            foreach (var t in Cleaner.Targets.Where(x => ids.Contains(x.Id)))
            {
                try { freed += Cleaner.Clean(t); } catch (Exception ex) { Log.Write("Limpeza automática: erro em " + t.Nome + ": " + ex.Message); }
            }
            Settings.LimpezaUltima = DateTime.Now.ToString("dd/MM/yyyy HH:mm") + " (" + Util.Fmt(freed) + ")";
            Settings.Save();
            Log.Write("Limpeza automática: " + Util.Fmt(freed) + " liberados.");
        }
    }

    // ================================================================ exportar / importar
    public class ImportData
    {
        public List<string> Ajustes = new List<string>();
        public string Tema;
        public Dictionary<string, string> Prefs = new Dictionary<string, string>();
        public List<string> ModoJogo = new List<string>();
        public Dictionary<string, Dictionary<string, string>> Jogos = new Dictionary<string, Dictionary<string, string>>();
        public Dictionary<string, List<string>> WinJogos = new Dictionary<string, List<string>>();
    }

    public static class ConfigTransfer
    {
        static string ModoJogoFile { get { return IOPath.Combine(Log.Dir, "modojogo.cfg"); } }
        static readonly string[] Kinds = { "gpu", "prio", "net" };

        public static void Export(string path)
        {
            var sb = new StringBuilder("ShyBoost 1\r\n");
            sb.Append("[ajustes]\r\n");
            foreach (var s in Tweaks.All.Where(x => x.IsSupported() && x.IsOn())) sb.Append(s.Id + "\r\n");
            sb.Append("[tema]\r\n" + Themes.Load().Nome + "\r\n");
            sb.Append("[preferencias]\r\nAnimacoes=" + (Settings.Animacoes ? "1" : "0") + "\r\nVerificarAtualizacao=" + (Settings.VerificarAtualizacao ? "1" : "0") +
                      "\r\nMedirFps=" + (Settings.MedirFps ? "1" : "0") + "\r\nLimpezaFreq=" + Settings.LimpezaFreq + "\r\nLimpezaItens=" + Settings.LimpezaItens + "\r\n");
            if (File.Exists(ModoJogoFile))
            {
                sb.Append("[modojogo]\r\n");
                foreach (var l in File.ReadAllLines(ModoJogoFile)) if (l.Trim().Length > 0 && !l.StartsWith("[")) sb.Append(l + "\r\n");
            }
            foreach (var g in Games.All.Where(x => x.Video != null))
            {
                try
                {
                    var v = g.Video();
                    if (!File.Exists(v.Arquivo)) continue;
                    sb.Append("[jogo:" + g.Id + "]\r\n");
                    foreach (var kv in Games.Read(v)) if (kv.Key != "res") sb.Append(kv.Key + "=" + kv.Value + "\r\n");   // resolução depende do monitor
                }
                catch { }
            }
            sb.Append("[windows-jogos]\r\n");
            foreach (var exe in PerGame.List())
            {
                var on = Kinds.Where(k => { try { return PerGame.Get(exe, k); } catch { return false; } }).ToList();
                if (on.Count > 0) sb.Append(IOPath.GetFileName(exe) + "|" + string.Join(",", on) + "\r\n");
            }
            File.WriteAllText(path, sb.ToString(), new UTF8Encoding(false));
        }

        public static ImportData Parse(string path)
        {
            var lines = File.ReadAllLines(path);
            if (lines.Length == 0 || !lines[0].StartsWith("ShyBoost")) throw new Exception("este arquivo não é uma configuração do " + AppInfo.Nome + ".");
            var d = new ImportData();
            string sec = "";
            foreach (var raw in lines.Skip(1))
            {
                var l = raw.Trim();
                if (l.Length == 0) continue;
                if (l.StartsWith("[") && l.EndsWith("]")) { sec = l.Substring(1, l.Length - 2); continue; }
                if (sec == "ajustes") d.Ajustes.Add(l);
                else if (sec == "tema") d.Tema = l;
                else if (sec == "preferencias") { int i = l.IndexOf('='); if (i > 0) d.Prefs[l.Substring(0, i)] = l.Substring(i + 1); }
                else if (sec == "modojogo") d.ModoJogo.Add(raw);
                else if (sec.StartsWith("jogo:"))
                {
                    int i = l.IndexOf('=');
                    if (i <= 0) continue;
                    string id = sec.Substring(5);
                    if (!d.Jogos.ContainsKey(id)) d.Jogos[id] = new Dictionary<string, string>();
                    d.Jogos[id][l.Substring(0, i)] = l.Substring(i + 1);
                }
                else if (sec == "windows-jogos")
                {
                    var p = l.Split('|');
                    if (p.Length == 2) d.WinJogos[p[0]] = p[1].Split(',').Where(k => Kinds.Contains(k)).ToList();
                }
            }
            return d;
        }

        public static void ApplyPrefs(ImportData d)
        {
            string v;
            if (d.Prefs.TryGetValue("Animacoes", out v)) Settings.Animacoes = v == "1";
            if (d.Prefs.TryGetValue("VerificarAtualizacao", out v)) Settings.VerificarAtualizacao = v == "1";
            if (d.Prefs.TryGetValue("MedirFps", out v)) Settings.MedirFps = v == "1";
            if (d.Prefs.TryGetValue("LimpezaFreq", out v)) Settings.LimpezaFreq = v;
            if (d.Prefs.TryGetValue("LimpezaItens", out v)) Settings.LimpezaItens = v;
            Settings.Save();
            try { ScheduledClean.Apply(); } catch { }
        }

        public static void ApplyModoJogo(ImportData d)
        {
            File.WriteAllLines(ModoJogoFile, d.ModoJogo.ToArray());
            var c = GameMode.Load();
            if (c.Ativo) GameMode.Enable(); else GameMode.Disable();
        }

        // devolve quantos jogos foram configurados e quais não deu (jogo aberto, não instalado)
        public static int ApplyGames(ImportData d, List<string> skipped)
        {
            int n = 0;
            foreach (var kv in d.Jogos)
            {
                var g = Games.All.FirstOrDefault(x => x.Id == kv.Key);
                if (g == null || g.Video == null) continue;
                var v = g.Video();
                bool running = false; try { running = g.Running(); } catch { }
                if (!File.Exists(v.Arquivo) || running) { skipped.Add(g.Nome + (running ? " (aberto)" : " (não instalado)")); continue; }
                Games.Save(g, v, kv.Value);
                n++;
            }
            return n;
        }

        public static int ApplyWinGames(ImportData d, List<string> skipped)
        {
            int n = 0;
            foreach (var kv in d.WinJogos)
            {
                string exe = PerGame.List().FirstOrDefault(p => IOPath.GetFileName(p).Equals(kv.Key, StringComparison.OrdinalIgnoreCase));
                if (exe == null)
                {
                    var g = Games.All.FirstOrDefault(x => (x.Proc + ".exe").Equals(kv.Key, StringComparison.OrdinalIgnoreCase));
                    if (g != null) exe = Games.ExeOf(g);
                }
                if (exe == null) { skipped.Add(IOPath.GetFileNameWithoutExtension(kv.Key) + " (não encontrado neste PC)"); continue; }
                PerGame.Add(exe);
                foreach (var k in kv.Value) { try { PerGame.Set(exe, k, true); } catch { } }
                n++;
            }
            return n;
        }
    }

    // ================================================================ telas
    public partial class Ui
    {
        // ---------- FPS na página do jogo
        void BuildFpsHistory(GameEntry g)
        {
            var sh = ColsW(1, -12, -240);
            var st = Text("Desempenho nas últimas partidas", 13, Cor.Sub, true); st.VerticalAlignment = VerticalAlignment.Center;
            sh.Children.Add(st);
            var hr = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            hr.Children.Add(Text("Medir FPS  ", 11.5, Cor.Sub));
            hr.Children.Add(Toggle(Settings.MedirFps, on => { Settings.MedirFps = on; Settings.Save(); Refresh(); }));
            Grid.SetColumn(hr, 2); sh.Children.Add(hr);
            sh.Margin = new Thickness(2, 16, 0, 8);
            Add(sh);

            var box = new StackPanel();
            if (!FpsRec.Available)
            {
                box.Children.Add(Text("O medidor de FPS não veio nesta versão do app. Atualize para a próxima.", 12, Cor.Sub));
                Add(Glass(box, 16, 14));
                return;
            }
            var list = FpsRec.History(g.Proc);
            bool gm = GameMode.Load().Ativo;
            if (list.Count == 0)
            {
                box.Children.Add(Text(!Settings.MedirFps ? "Medição desligada." :
                    !gm ? "Ligue o Modo Jogo (na aba Jogos) e jogue uma partida: o FPS é medido sozinho e aparece aqui quando você fecha o jogo." :
                    "Jogue uma partida: o FPS é medido sozinho e aparece aqui quando você fecha o jogo.", 12, Cor.Sub));
                Add(Glass(box, 16, 14));
                return;
            }
            var head = ColsW(1.3, -10, 1, -10, -80, -10, -80, -10, -80, -10, -70);
            string[] hs = { "Quando", "Perfil", "FPS médio", "1% low", "0,1% low", "Travadas" };
            for (int i = 0; i < hs.Length; i++) { var h = Text(hs[i], 10.5, Cor.Sub, true); if (i > 1) h.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(h, i * 2); head.Children.Add(h); }
            box.Children.Add(head);
            double bestAvg = list.Max(r => r.Media);
            foreach (var r in list)
            {
                box.Children.Add(new Border { Height = 1, Background = B(Cor.Border), Margin = new Thickness(0, 8, 0, 8) });
                var row = ColsW(1.3, -10, 1, -10, -80, -10, -80, -10, -80, -10, -70);
                var w = new StackPanel();
                w.Children.Add(Text(r.Quando.ToString("dd/MM HH:mm"), 12, Cor.Text, true));
                w.Children.Add(Text(r.Seg >= 60 ? (int)(r.Seg / 60) + " min jogados" : (int)r.Seg + " s jogados", 10.5, Cor.Sub));
                row.Children.Add(w);
                var pf = Text(string.IsNullOrEmpty(r.Perfil) ? "—" : r.Perfil, 11.5, Cor.Sub); pf.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(pf, 2); row.Children.Add(pf);
                string[] vals = { r.Media.ToString("0"), r.Low1.ToString("0"), r.Low01.ToString("0"), r.Travadas.ToString() };
                string[] cols = { r.Media >= bestAvg - 0.5 ? Cor.Green : Cor.Text, Cor.Text, Cor.Text, r.Travadas == 0 ? Cor.Green : r.Travadas < 20 ? Cor.Yellow : Cor.Red };
                for (int i = 0; i < 4; i++)
                {
                    var v = Text(vals[i], 12.5, cols[i], true); v.HorizontalAlignment = HorizontalAlignment.Right; v.VerticalAlignment = VerticalAlignment.Center;
                    Grid.SetColumn(v, 4 + i * 2); row.Children.Add(v);
                }
                box.Children.Add(row);
            }
            var foot = ColsW(1, -12, -110);
            foot.Margin = new Thickness(0, 12, 0, 0);
            foot.Children.Add(Text("1% low = o FPS nos piores momentos (quanto mais perto do médio, mais liso). Travadas = quadros que demoraram bem mais que o normal. A medição inclui menus e lobby.", 10.5, Cor.Sub));
            var clr = Btn("Apagar histórico", () =>
            {
                if (Dlg("Apagar o histórico de FPS do " + g.Nome + "?", g.Nome, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                FpsRec.ClearHistory(g.Proc); Refresh();
            }, true);
            clr.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(clr, 2); foot.Children.Add(clr);
            box.Children.Add(foot);
            Add(Glass(box, 16, 16));
        }

        // ---------- limpeza automática (aba Limpeza)
        void BuildLimpezaAuto()
        {
            Section("Limpeza automática");
            var box = new StackPanel();
            box.Children.Add(Text("O Windows roda a limpeza sozinho, escondido, no horário marcado (ou assim que o PC ligar, se estava desligado). O cache de shaders nunca é limpo automaticamente.", 11.5, Cor.Sub));
            var freq = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            string[][] opts = { new[] { "off", "Desligada" }, new[] { "semana", "Todo domingo" }, new[] { "mes", "Todo dia 1º do mês" } };
            foreach (var o in opts)
            {
                string val = o[0];
                freq.Children.Add(Pill(o[1], Settings.LimpezaFreq == val, () =>
                {
                    string old = Settings.LimpezaFreq;
                    Settings.LimpezaFreq = val;
                    try { ScheduledClean.Apply(); Settings.Save(); Status(val == "off" ? "Limpeza automática desligada." : "Limpeza automática ligada."); }
                    catch (Exception ex) { Settings.LimpezaFreq = old; Status("Erro: " + ex.Message, true); }
                    Refresh();
                }));
            }
            box.Children.Add(freq);
            if (Settings.LimpezaFreq != "off")
            {
                var items = new WrapPanel { Margin = new Thickness(0, 6, 0, 0) };
                var sel = Settings.LimpezaItens.Split(',').ToList();
                foreach (var t in Cleaner.Targets.Where(x => ScheduledClean.Allowed.Contains(x.Id)))
                {
                    string id = t.Id;
                    var cb = new CheckBox { Style = (Style)Window.FindResource("Check"), Content = t.Nome, IsChecked = sel.Contains(id) };
                    cb.Click += (s, e) =>
                    {
                        var cur = Settings.LimpezaItens.Split(',').Where(x => x.Length > 0 && x != id).ToList();
                        if (cb.IsChecked == true) cur.Add(id);
                        Settings.LimpezaItens = string.Join(",", cur);
                        Settings.Save();
                    };
                    items.Children.Add(cb);
                }
                box.Children.Add(items);
            }
            var last = Text("Última limpeza automática: " + (Settings.LimpezaUltima.Length > 0 ? Settings.LimpezaUltima : "nenhuma ainda"), 11, Cor.Sub);
            last.Margin = new Thickness(0, 8, 0, 0);
            box.Children.Add(last);
            Add(Glass(box, 16, 16));
        }

        // ---------- exportar / importar (Configurações)
        ImportData importData;
        HashSet<string> importSel = new HashSet<string>();

        void BuildTransfer()
        {
            Section("Levar para outro PC");
            var row = ColsW(1, -10, 1);
            var exp = new StackPanel();
            exp.Children.Add(CardHead("", "Exportar configurações", "Salva num arquivo os ajustes ligados, Modo Jogo, tema, perfis dos jogos e ajustes do Windows por jogo."));
            var be = Btn("Exportar", () =>
            {
                var dlg = new Microsoft.Win32.SaveFileDialog { Filter = AppInfo.Nome + " (*.shyboost)|*.shyboost", FileName = "ShyBoost-config.shyboost", Title = "Salvar configurações" };
                if (dlg.ShowDialog(Window) != true) return;
                try { ConfigTransfer.Export(dlg.FileName); Status("Configurações exportadas para " + dlg.FileName); }
                catch (Exception ex) { Dlg("Não consegui exportar: " + ex.Message, AppInfo.Nome, MessageBoxButton.OK, MessageBoxImage.Error); }
            });
            be.HorizontalAlignment = HorizontalAlignment.Left;
            exp.Children.Add(be);
            row.Children.Add(Glass(exp, 16, 16));
            var imp = new StackPanel();
            imp.Children.Add(CardHead("", "Importar configurações", "Abre um arquivo .shyboost e mostra o que dá para aplicar. Você escolhe o que entra."));
            var bi = Btn("Escolher arquivo", () =>
            {
                var dlg = new Microsoft.Win32.OpenFileDialog { Filter = AppInfo.Nome + " (*.shyboost)|*.shyboost", Title = "Importar configurações" };
                if (dlg.ShowDialog(Window) != true) return;
                try
                {
                    importData = ConfigTransfer.Parse(dlg.FileName);
                    importSel = new HashSet<string> { "ajustes", "modojogo", "tema", "jogos", "winjogos" };
                }
                catch (Exception ex) { Dlg("Não consegui abrir: " + ex.Message, AppInfo.Nome, MessageBoxButton.OK, MessageBoxImage.Error); }
                Refresh();
            }, true);
            bi.HorizontalAlignment = HorizontalAlignment.Left;
            imp.Children.Add(bi);
            var c2 = Glass(imp, 16, 16);
            Grid.SetColumn(c2, 2); row.Children.Add(c2);
            Add(row);

            if (importData == null) return;
            var d = importData;
            var pending = Tweaks.All.Where(x => d.Ajustes.Contains(x.Id) && x.IsSupported() && !x.IsOn()).ToList();
            var box = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            box.Children.Add(CardHead("", "O que tem no arquivo", "Desmarque o que não quiser trazer."));
            Action<string, string, bool> opt = (key, label, enabled) =>
            {
                var cb = new CheckBox { Style = (Style)Window.FindResource("Check"), Content = label, IsChecked = enabled && importSel.Contains(key), IsEnabled = enabled, Margin = new Thickness(0, 0, 0, 6) };
                cb.Click += (s, e) => { if (cb.IsChecked == true) importSel.Add(key); else importSel.Remove(key); };
                box.Children.Add(cb);
            };
            opt("ajustes", "Ajustes de Input Lag e Windows: " + d.Ajustes.Count + " no arquivo, " + pending.Count + " ainda não aplicados aqui", pending.Count > 0);
            opt("modojogo", "Modo Jogo e apps para fechar", d.ModoJogo.Count > 0);
            opt("tema", "Tema (" + (d.Tema ?? "—") + ") e preferências do app", d.Tema != null || d.Prefs.Count > 0);
            opt("jogos", "Perfis de vídeo: " + (d.Jogos.Count == 0 ? "nenhum" : string.Join(", ", d.Jogos.Keys.Select(k => { var gg = Games.All.FirstOrDefault(x => x.Id == k); return gg == null ? k : gg.Nome; }))), d.Jogos.Count > 0);
            opt("winjogos", "Ajustes do Windows por jogo: " + d.WinJogos.Count + " jogo(s)", d.WinJogos.Count > 0);
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            bar.Children.Add(Btn("Importar selecionados", () => DoImport(pending)));
            var cancel = Btn("Cancelar", () => { importData = null; Refresh(); }, true);
            cancel.Margin = new Thickness(8, 0, 0, 0);
            bar.Children.Add(cancel);
            box.Children.Add(bar);
            Add(Glass(box, 16, 16));
        }

        void DoImport(List<Setting> pending)
        {
            var d = importData;
            var done = new List<string>(); var skipped = new List<string>();
            try
            {
                Window.Cursor = Cursors.Wait;
                if (importSel.Contains("tema"))
                {
                    ConfigTransfer.ApplyPrefs(d);
                    var t = Themes.All.FirstOrDefault(x => x.Nome == d.Tema);
                    if (t != null) { ApplyTheme(t); Themes.Save(t); }
                    done.Add("tema e preferências");
                }
                if (importSel.Contains("modojogo") && d.ModoJogo.Count > 0) { ConfigTransfer.ApplyModoJogo(d); done.Add("Modo Jogo"); }
                if (importSel.Contains("jogos")) { int n = ConfigTransfer.ApplyGames(d, skipped); if (n > 0) done.Add(n + " perfil(is) de jogo"); }
                if (importSel.Contains("winjogos")) { int n = ConfigTransfer.ApplyWinGames(d, skipped); if (n > 0) done.Add("ajustes do Windows de " + n + " jogo(s)"); }
            }
            catch (Exception ex) { Status("Erro ao importar: " + ex.Message, true); }
            finally { Window.Cursor = null; }
            importData = null;
            if (done.Count > 0 || skipped.Count > 0)
                Dlg("Importado: " + (done.Count > 0 ? string.Join(", ", done) : "nada") + "." + (skipped.Count > 0 ? "\n\nFicou de fora: " + string.Join(", ", skipped) + "." : ""), "Importar",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            if (importSel.Contains("ajustes") && pending.Count > 0) ConfirmAndApply(pending, "Importar ajustes");
            else Refresh();
        }
    }
}
