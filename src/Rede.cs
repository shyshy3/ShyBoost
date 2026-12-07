// Shy Boost - aba Rede: ping, oscilação e perda até servidores de jogos; teste e troca de DNS
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;

namespace OtimizadorJogos
{
    public class NetTarget { public string Nome, Desc, Host; public int Port; }       // Port 0 = ping comum (ICMP)
    public class NetResult { public double Avg = -1, Min, Max, Jitter, Loss; public string Err; }
    public class NetAdapter { public string Id, Nome, Desc, Tipo, Gateway; public long Mbps; public List<string> Dns = new List<string>(); }
    public class DnsOption { public string Nome, P, S; }
    public class DnsResult { public string Nome, P, S; public double Ms = -1; public bool Atual; }

    public static class Rede
    {
        public static readonly DnsOption[] DnsList =
        {
            new DnsOption { Nome = "Cloudflare", P = "1.1.1.1", S = "1.0.0.1" },
            new DnsOption { Nome = "Google", P = "8.8.8.8", S = "8.8.4.4" },
            new DnsOption { Nome = "Quad9", P = "9.9.9.9", S = "149.112.112.112" }
        };

        public static NetAdapter Active()
        {
            foreach (var n in NetworkInterface.GetAllNetworkInterfaces())
            {
                try
                {
                    if (n.OperationalStatus != OperationalStatus.Up) continue;
                    if (n.NetworkInterfaceType == NetworkInterfaceType.Loopback || n.NetworkInterfaceType == NetworkInterfaceType.Tunnel) continue;
                    var p = n.GetIPProperties();
                    var gw = p.GatewayAddresses.Select(g => g.Address).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork && !a.Equals(IPAddress.Any));
                    if (gw == null) continue;
                    return new NetAdapter
                    {
                        Id = n.Id, Nome = n.Name, Desc = n.Description, Gateway = gw.ToString(), Mbps = n.Speed / 1000000,
                        Tipo = n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211 ? "Wi-Fi" : n.NetworkInterfaceType == NetworkInterfaceType.Ethernet ? "Cabo" : "Outro",
                        Dns = p.DnsAddresses.Where(a => a.AddressFamily == AddressFamily.InterNetwork).Select(a => a.ToString()).ToList()
                    };
                }
                catch { }
            }
            return null;
        }

        public static List<NetTarget> Targets(NetAdapter a)
        {
            var l = new List<NetTarget>();
            if (a != null) l.Add(new NetTarget { Nome = "Seu roteador", Desc = "Mostra se a oscilação vem de dentro de casa (Wi-Fi ou cabo).", Host = a.Gateway });
            l.Add(new NetTarget { Nome = "Servidores em São Paulo (Amazon)", Desc = "Onde ficam os servidores brasileiros de muitos jogos online, como o Fortnite.", Host = "ec2.sa-east-1.amazonaws.com", Port = 443 });
            l.Add(new NetTarget { Nome = "League of Legends (Brasil)", Desc = "Servidor da Riot no Brasil.", Host = "104.160.152.3" });
            l.Add(new NetTarget { Nome = "Cloudflare", Desc = "Internet em geral.", Host = "1.1.1.1" });
            l.Add(new NetTarget { Nome = "Google", Desc = "Internet em geral.", Host = "8.8.8.8" });
            return l;
        }

        public static NetResult Test(NetTarget t, int count = 25)
        {
            var r = new NetResult();
            IPAddress ip;
            try
            {
                if (!IPAddress.TryParse(t.Host, out ip))
                    ip = Dns.GetHostAddresses(t.Host).First(a => a.AddressFamily == AddressFamily.InterNetwork);
            }
            catch { r.Err = "não encontrei o endereço"; return r; }

            var times = new List<double>();
            int lost = 0;
            using (var ping = new Ping())
                for (int i = 0; i < count; i++)
                {
                    double ms = -1;
                    try
                    {
                        if (t.Port == 0)
                        {
                            var rep = ping.Send(ip, 1000);
                            if (rep.Status == IPStatus.Success) ms = rep.RoundtripTime < 1 ? 0.5 : rep.RoundtripTime;
                        }
                        else
                        {
                            using (var c = new TcpClient(AddressFamily.InterNetwork))
                            {
                                var sw = Stopwatch.StartNew();
                                var ar = c.BeginConnect(ip, t.Port, null, null);
                                if (ar.AsyncWaitHandle.WaitOne(1000) && c.Connected) ms = sw.Elapsed.TotalMilliseconds;
                                try { c.EndConnect(ar); } catch { }
                            }
                        }
                    }
                    catch { }
                    if (ms < 0) lost++; else times.Add(ms);
                    Thread.Sleep(150);
                }
            r.Loss = 100.0 * lost / count;
            if (times.Count == 0) { r.Err = "não respondeu ao teste"; return r; }
            r.Avg = times.Average(); r.Min = times.Min(); r.Max = times.Max();
            double j = 0;
            for (int i = 1; i < times.Count; i++) j += Math.Abs(times[i] - times[i - 1]);
            r.Jitter = times.Count > 1 ? j / (times.Count - 1) : 0;
            return r;
        }

        // ---------- DNS
        static readonly string[] Domains = { "epicgames.com", "riotgames.com", "steampowered.com", "discord.com", "roblox.com", "google.com" };

        static byte[] Query(string name, ushort id)
        {
            var b = new List<byte> { (byte)(id >> 8), (byte)id, 0x01, 0x00, 0, 1, 0, 0, 0, 0, 0, 0 };
            foreach (var part in name.Split('.')) { b.Add((byte)part.Length); b.AddRange(System.Text.Encoding.ASCII.GetBytes(part)); }
            b.AddRange(new byte[] { 0, 0, 1, 0, 1 });
            return b.ToArray();
        }

        static double Resolve(IPAddress server, string name)
        {
            try
            {
                using (var u = new UdpClient(AddressFamily.InterNetwork))
                {
                    u.Client.ReceiveTimeout = 1500;
                    ushort id = (ushort)new Random(Guid.NewGuid().GetHashCode()).Next(1, 65000);
                    var q = Query(name, id);
                    var ep = new IPEndPoint(server, 53);
                    var sw = Stopwatch.StartNew();
                    u.Send(q, q.Length, ep);
                    var from = new IPEndPoint(IPAddress.Any, 0);
                    while (sw.ElapsedMilliseconds < 1500)
                    {
                        var resp = u.Receive(ref from);
                        if (resp.Length > 3 && resp[0] == (byte)(id >> 8) && resp[1] == (byte)id) return sw.Elapsed.TotalMilliseconds;
                    }
                }
            }
            catch { }
            return -1;
        }

        public static double TestDns(string server)
        {
            IPAddress ip;
            if (!IPAddress.TryParse(server, out ip)) return -1;
            var all = new List<double>();
            foreach (var d in Domains)
            {
                double best = -1;
                for (int i = 0; i < 2; i++) { var ms = Resolve(ip, d); if (ms >= 0 && (best < 0 || ms < best)) best = ms; }
                if (best >= 0) all.Add(best);
            }
            return all.Count < Domains.Length / 2 ? -1 : all.Average();
        }

        static string IfKey(NetAdapter a) { return @"SYSTEM\CurrentControlSet\Services\Tcpip\Parameters\Interfaces\" + a.Id; }

        public static string StaticDns(NetAdapter a)
        {
            var v = Reg.Get(Registry.LocalMachine, IfKey(a), "NameServer", "") as string;
            return string.IsNullOrWhiteSpace(v) ? null : v.Trim();
        }

        public static bool HasBackup(NetAdapter a) { return Backup.GetStr("dns|" + a.Id) != null; }

        static void Netsh(string args)
        {
            int rc = Util.Run("netsh.exe", args);
            if (rc != 0) throw new Exception("o Windows recusou a mudança (netsh " + rc + ").");
        }

        static void SetStatic(NetAdapter a, string[] servers)
        {
            Netsh("interface ipv4 set dnsservers name=\"" + a.Nome + "\" static " + servers[0] + " primary validate=no");
            for (int i = 1; i < servers.Length; i++) Netsh("interface ipv4 add dnsservers name=\"" + a.Nome + "\" " + servers[i] + " index=" + (i + 1) + " validate=no");
        }

        public static void SetDns(NetAdapter a, DnsOption o)
        {
            Backup.SetStr("dns|" + a.Id, StaticDns(a) ?? "dhcp");        // guarda só o original
            SetStatic(a, new[] { o.P, o.S });
            Util.Run("ipconfig.exe", "/flushdns");
            Log.Write("Rede: DNS do adaptador " + a.Nome + " trocado para " + o.Nome + " (" + o.P + ", " + o.S + ").");
        }

        public static void RestoreDns(NetAdapter a)
        {
            string v = Backup.GetStr("dns|" + a.Id);
            if (v == null || v == "dhcp") Netsh("interface ipv4 set dnsservers name=\"" + a.Nome + "\" source=dhcp");
            else SetStatic(a, v.Split(new[] { ',', ' ' }, StringSplitOptions.RemoveEmptyEntries));
            Backup.RemoveStr("dns|" + a.Id);
            Util.Run("ipconfig.exe", "/flushdns");
            Log.Write("Rede: DNS do adaptador " + a.Nome + " voltou ao original.");
        }
    }

    public partial class Ui
    {
        Dictionary<string, NetResult> netResults;
        List<DnsResult> dnsResults;
        bool netTesting, dnsTesting;
        DateTime netWhen;

        void BuildRede()
        {
            NetAdapter a = null;
            try { a = Rede.Active(); } catch { }

            // conexão
            var row = ColsW(-44, -14, 1);
            row.Children.Add(IconSquare(a == null ? "" : a.Tipo == "Wi-Fi" ? "" : "", a == null ? Cor.Red : Cor.Accent, 44));
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            if (a == null) t.Children.Add(Text("Sem conexão com a internet", 14, Cor.Text, true));
            else
            {
                t.Children.Add(Text(a.Tipo == "Wi-Fi" ? "Conectado por Wi-Fi" : a.Tipo == "Cabo" ? "Conectado por cabo" : "Conectado", 14, Cor.Text, true));
                t.Children.Add(Text(a.Desc + (a.Mbps > 0 ? "  •  " + a.Mbps + " Mbps de conexão com o roteador" : ""), 11.5, Cor.Sub));
                if (a.Tipo == "Wi-Fi")
                {
                    var tip = Text("Para jogar, o cabo tem menos oscilação (jitter) e menos perda que o Wi-Fi. Se não der, use o Wi-Fi de 5 GHz e fique perto do roteador.", 11, Cor.Yellow);
                    tip.Margin = new Thickness(0, 6, 0, 0); t.Children.Add(tip);
                }
            }
            Grid.SetColumn(t, 2); row.Children.Add(t);
            Add(Glass(row, 16, 16));
            if (a == null) return;

            // teste de ping
            var sh = ColsW(1, -12, -160);
            var st = Text("Teste de conexão para jogos", 13, Cor.Sub, true); st.VerticalAlignment = VerticalAlignment.Center;
            sh.Children.Add(st);
            FrameworkElement ctl = netTesting ? (FrameworkElement)Text("Testando (uns 5 segundos)...", 11.5, Cor.Accent) : Btn(netResults == null ? "Testar agora" : "Testar de novo", () => RunNetTest(a));
            ctl.HorizontalAlignment = HorizontalAlignment.Right; ctl.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(ctl, 2); sh.Children.Add(ctl);
            sh.Margin = new Thickness(2, 16, 0, 8);
            Add(sh);

            var box = new StackPanel();
            var head = ColsW(1, -10, -70, -10, -80, -10, -70);
            string[] hs = { "Servidor", "Ping", "Oscilação", "Perda" };
            for (int i = 0; i < 4; i++) { var h = Text(hs[i], 10.5, Cor.Sub, true); if (i > 0) h.HorizontalAlignment = HorizontalAlignment.Right; Grid.SetColumn(h, i * 2); head.Children.Add(h); }
            box.Children.Add(head);
            foreach (var tg in Rede.Targets(a))
            {
                box.Children.Add(new Border { Height = 1, Background = B(Cor.Border), Margin = new Thickness(0, 8, 0, 8) });
                var r = ColsW(1, -10, -70, -10, -80, -10, -70);
                var n = new StackPanel();
                n.Children.Add(Text(tg.Nome, 12.5, Cor.Text, true));
                n.Children.Add(Text(tg.Desc, 10.5, Cor.Sub));
                r.Children.Add(n);
                NetResult res = null;
                if (netResults != null) netResults.TryGetValue(tg.Nome, out res);
                if (res != null && res.Err != null)
                {
                    var e = Text(res.Err, 11, Cor.Sub); e.HorizontalAlignment = HorizontalAlignment.Right; e.VerticalAlignment = VerticalAlignment.Center;
                    Grid.SetColumn(e, 2); Grid.SetColumnSpan(e, 5); r.Children.Add(e);
                }
                else
                {
                    string[] vals = res == null ? new[] { "—", "—", "—" } : new[] { Math.Round(res.Avg) + " ms", res.Jitter.ToString("0.0") + " ms", res.Loss.ToString("0") + "%" };
                    string[] cols = res == null ? new[] { Cor.Sub, Cor.Sub, Cor.Sub } : new[]
                    {
                        res.Avg < 40 ? Cor.Green : res.Avg < 80 ? Cor.Yellow : Cor.Red,
                        res.Jitter < 5 ? Cor.Green : res.Jitter < 15 ? Cor.Yellow : Cor.Red,
                        res.Loss < 0.5 ? Cor.Green : res.Loss < 3 ? Cor.Yellow : Cor.Red
                    };
                    for (int i = 0; i < 3; i++)
                    {
                        var v = Text(vals[i], 12.5, cols[i], true); v.HorizontalAlignment = HorizontalAlignment.Right; v.VerticalAlignment = VerticalAlignment.Center;
                        Grid.SetColumn(v, 2 + i * 2); r.Children.Add(v);
                    }
                }
                box.Children.Add(r);
            }
            Add(Glass(box, 16, 16));

            if (netResults != null && !netTesting)
            {
                var verdict = NetVerdict(a);
                var vt = Text(verdict, 11.5, Cor.Text); vt.Margin = new Thickness(2, 8, 0, 0);
                Add(vt);
                var when = Text("Testado às " + netWhen.ToString("HH:mm") + ". Ping: até 40 ms é ótimo. Oscilação acima de 15 ms e qualquer perda causam teleporte e travadas.", 10.5, Cor.Sub);
                when.Margin = new Thickness(2, 4, 0, 0);
                Add(when);
            }

            BuildDns(a);
        }

        string NetVerdict(NetAdapter a)
        {
            NetResult gw;
            netResults.TryGetValue("Seu roteador", out gw);
            var far = netResults.Where(kv => kv.Key != "Seu roteador" && kv.Value.Err == null).Select(kv => kv.Value).ToList();
            if (gw != null && gw.Err == null && (gw.Jitter >= 5 || gw.Loss >= 1))
                return "Resultado: a oscilação começa dentro de casa (entre o PC e o roteador)." + (a.Tipo == "Wi-Fi" ? " O Wi-Fi é o suspeito principal: teste com cabo." : " Confira o cabo e a porta do roteador.");
            if (far.Count > 0 && far.Any(r => r.Loss >= 1 || r.Jitter >= 15))
                return "Resultado: dentro de casa está bom, mas a conexão oscila depois do roteador. Isso é da operadora; se acontecer sempre, vale reclamar com ela.";
            if (far.Count > 0 && far.Average(r => r.Avg) >= 80)
                return "Resultado: estável, mas o ping está alto. Pode ser a rota da operadora até os servidores.";
            return "Resultado: conexão boa para jogar.";
        }

        async void RunNetTest(NetAdapter a)
        {
            netTesting = true; Refresh();
            var targets = Rede.Targets(a);
            var res = new Dictionary<string, NetResult>();
            await Task.Run(() =>
            {
                var tasks = targets.Select(x => Task.Run(() => new KeyValuePair<string, NetResult>(x.Nome, Rede.Test(x)))).ToArray();
                Task.WaitAll(tasks);
                foreach (var k in tasks) res[k.Result.Key] = k.Result.Value;
            });
            netResults = res; netWhen = DateTime.Now; netTesting = false;
            if (current == "Rede") Refresh();
        }

        void BuildDns(NetAdapter a)
        {
            var sh = ColsW(1, -12, -160);
            var st = Text("DNS", 13, Cor.Sub, true); st.VerticalAlignment = VerticalAlignment.Center;
            sh.Children.Add(st);
            FrameworkElement ctl = dnsTesting ? (FrameworkElement)Text("Testando DNS...", 11.5, Cor.Accent) : Btn(dnsResults == null ? "Testar DNS" : "Testar de novo", () => RunDnsTest(a), true);
            ctl.HorizontalAlignment = HorizontalAlignment.Right; ctl.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(ctl, 2); sh.Children.Add(ctl);
            sh.Margin = new Thickness(2, 16, 0, 8);
            Add(sh);

            string stat = null;
            try { stat = Rede.StaticDns(a); } catch { }
            bool backup = Rede.HasBackup(a);
            var box = new StackPanel();
            box.Children.Add(Text("O DNS traduz nomes (epicgames.com) em endereços. Ele não muda o ping dentro do jogo, mas um DNS rápido deixa lojas, launchers e o login mais rápidos e evita erros de \"não foi possível conectar\".", 11.5, Cor.Sub));
            var cur = Text("Agora: " + (stat == null ? "automático (do roteador/operadora)" : "fixo em " + stat) + (a.Dns.Count > 0 ? "  •  em uso: " + string.Join(", ", a.Dns) : ""), 11.5, Cor.Text, true);
            cur.Margin = new Thickness(0, 8, 0, 4);
            box.Children.Add(cur);

            var opts = new List<DnsResult>();
            if (a.Dns.Count > 0) opts.Add(new DnsResult { Nome = "Atual", P = a.Dns[0], S = a.Dns.Count > 1 ? a.Dns[1] : null, Atual = true });
            foreach (var o in Rede.DnsList) opts.Add(new DnsResult { Nome = o.Nome, P = o.P, S = o.S, Atual = a.Dns.Contains(o.P) });
            if (dnsResults != null) foreach (var o in opts) { var m = dnsResults.FirstOrDefault(x => x.P == o.P); if (m != null) o.Ms = m.Ms; }
            var fastest = opts.Where(o => o.Ms >= 0).OrderBy(o => o.Ms).FirstOrDefault();

            foreach (var o in opts)
            {
                box.Children.Add(new Border { Height = 1, Background = B(Cor.Border), Margin = new Thickness(0, 8, 0, 8) });
                var r = ColsW(1, -10, -90, -10, -120);
                var n = new StackPanel { Orientation = Orientation.Horizontal };
                n.Children.Add(Text(o.Nome + "  ", 12.5, Cor.Text, true));
                n.Children.Add(Text(o.P + (o.S != null ? ", " + o.S : ""), 11, Cor.Sub));
                if (o.Atual && o.Nome != "Atual") { var bd = Badge("Em uso", Cor.Green); bd.Margin = new Thickness(8, 0, 0, 0); n.Children.Add(bd); }
                if (fastest != null && o == fastest) { var bd = Badge("Mais rápido", Cor.Accent); bd.Margin = new Thickness(8, 0, 0, 0); n.Children.Add(bd); }
                n.VerticalAlignment = VerticalAlignment.Center;
                r.Children.Add(n);
                var ms = Text(o.Ms < 0 ? (dnsResults == null ? "—" : "falhou") : Math.Round(o.Ms) + " ms", 12.5, o.Ms < 0 ? Cor.Sub : o.Ms < 30 ? Cor.Green : o.Ms < 80 ? Cor.Yellow : Cor.Red, true);
                ms.HorizontalAlignment = HorizontalAlignment.Right; ms.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(ms, 2); r.Children.Add(ms);
                if (o.Nome != "Atual" && !o.Atual)
                {
                    var opt = Rede.DnsList.First(x => x.P == o.P);
                    var b = Btn("Usar este", () =>
                    {
                        if (Dlg("Trocar o DNS do adaptador \"" + a.Nome + "\" para " + opt.Nome + " (" + opt.P + ", " + opt.S + ")?\n\nO original fica guardado e dá para voltar aqui mesmo.", "DNS",
                                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                        try { Rede.SetDns(a, opt); Status("DNS trocado para " + opt.Nome + "."); dnsResults = null; }
                        catch (Exception ex) { Dlg("Não consegui trocar o DNS: " + ex.Message, "DNS", MessageBoxButton.OK, MessageBoxImage.Error); }
                        Refresh();
                    }, true);
                    b.HorizontalAlignment = HorizontalAlignment.Right;
                    Grid.SetColumn(b, 4); r.Children.Add(b);
                }
                box.Children.Add(r);
            }
            if (backup)
            {
                var rb = Btn("Voltar ao DNS original", () =>
                {
                    try { Rede.RestoreDns(a); Status("DNS voltou ao original."); dnsResults = null; }
                    catch (Exception ex) { Dlg("Não consegui voltar: " + ex.Message, "DNS", MessageBoxButton.OK, MessageBoxImage.Error); }
                    Refresh();
                }, true);
                rb.HorizontalAlignment = HorizontalAlignment.Left; rb.Margin = new Thickness(0, 12, 0, 0);
                box.Children.Add(rb);
            }
            Add(Glass(box, 16, 16));
        }

        async void RunDnsTest(NetAdapter a)
        {
            dnsTesting = true; Refresh();
            var servers = a.Dns.Take(1).Concat(Rede.DnsList.Select(o => o.P)).Distinct().ToList();
            var res = new List<DnsResult>();
            await Task.Run(() =>
            {
                foreach (var s in servers) res.Add(new DnsResult { P = s, Ms = Rede.TestDns(s) });
            });
            dnsResults = res; dnsTesting = false;
            if (current == "Rede") Refresh();
        }
    }
}
