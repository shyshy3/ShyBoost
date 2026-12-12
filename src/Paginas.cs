// Shy Boost - páginas principais: Início, Otimização, Jogos, Monitoramento e Configurações
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace OtimizadorJogos
{
    // ------------------------------------------------------------------ preferências do app
    public static class Settings
    {
        public static bool Animacoes = true, VerificarAtualizacao = true, MedirFps = true, TutorialVisto = false;
        public static string LimpezaFreq = "off", LimpezaItens = "tempu,tempw", LimpezaUltima = "";
        static string FilePath { get { return System.IO.Path.Combine(Log.Dir, "config.txt"); } }

        public static void Load()
        {
            try
            {
                if (!File.Exists(FilePath)) return;
                foreach (var l in File.ReadAllLines(FilePath))
                {
                    int i = l.IndexOf('='); if (i < 0) continue;
                    string k = l.Substring(0, i).Trim(), v = l.Substring(i + 1).Trim();
                    if (k == "Animacoes") Animacoes = v == "1";
                    if (k == "VerificarAtualizacao") VerificarAtualizacao = v == "1";
                    if (k == "MedirFps") MedirFps = v == "1";
                    if (k == "TutorialVisto") TutorialVisto = v == "1";
                    if (k == "LimpezaFreq") LimpezaFreq = v;
                    if (k == "LimpezaItens") LimpezaItens = v;
                    if (k == "LimpezaUltima") LimpezaUltima = v;
                }
            }
            catch { }
        }

        public static void Save()
        {
            try
            {
                Directory.CreateDirectory(Log.Dir);
                File.WriteAllText(FilePath, "Animacoes=" + (Animacoes ? "1" : "0") + "\r\nVerificarAtualizacao=" + (VerificarAtualizacao ? "1" : "0") +
                    "\r\nMedirFps=" + (MedirFps ? "1" : "0") + "\r\nTutorialVisto=" + (TutorialVisto ? "1" : "0") + "\r\nLimpezaFreq=" + LimpezaFreq + "\r\nLimpezaItens=" + LimpezaItens + "\r\nLimpezaUltima=" + LimpezaUltima + "\r\n");
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------ abrir o app junto com o Windows
    public static class AppStartup
    {
        const string TaskName = AppInfo.Id + "_Abrir";

        public static bool Get() { return Sys.RunOut("schtasks.exe", "/Query /TN \"" + TaskName + "\"").IndexOf(TaskName, StringComparison.OrdinalIgnoreCase) >= 0; }

        public static void Set(bool on)
        {
            if (!on) { Util.Run("schtasks.exe", "/Delete /TN \"" + TaskName + "\" /F"); return; }
            string exe = Process.GetCurrentProcess().MainModule.FileName;
            string user = SecurityElement.Escape(Environment.UserDomainName + "\\" + Environment.UserName);
            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                "  <RegistrationInfo><Description>Abre o " + AppInfo.Nome + " ao entrar no Windows</Description></RegistrationInfo>\r\n" +
                "  <Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + user + "</UserId><Delay>PT10S</Delay></LogonTrigger></Triggers>\r\n" +
                "  <Principals><Principal id=\"Author\"><UserId>" + user + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>\r\n" +
                "  <Settings><MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
                "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Enabled>true</Enabled></Settings>\r\n" +
                "  <Actions Context=\"Author\"><Exec><Command>" + SecurityElement.Escape(exe) + "</Command></Exec></Actions>\r\n" +
                "</Task>\r\n";
            string tmp = System.IO.Path.Combine(System.IO.Path.GetTempPath(), AppInfo.Id + "_abrir.xml");
            File.WriteAllText(tmp, xml, Encoding.Unicode);
            int rc = Util.Run("schtasks.exe", "/Create /TN \"" + TaskName + "\" /XML \"" + tmp + "\" /F");
            try { File.Delete(tmp); } catch { }
            if (rc != 0) throw new Exception("o Windows não aceitou (código " + rc + ").");
        }
    }

    public partial class Ui
    {
        DispatcherTimer live;
        Action liveUpdate;
        int liveTick;
        Action header;          // cabeçalho fixo de páginas com abas (Otimização)
        string optTab = "Rec";

        static readonly string[] Dicas =
        {
            "Confira se o monitor está na taxa máxima (165 Hz no seu). Abaixo disso, o jogo parece travado mesmo com FPS alto.",
            "No notebook, jogue na tomada e com a GPU dedicada (MUX) ligada no app do fabricante.",
            "Mantenha o driver da NVIDIA atualizado pelo NVIDIA App: cada versão traz otimizações para jogos novos.",
            "Ligue o Modo Jogo: ele dá prioridade ao jogo e fecha o que você escolher quando a partida começa.",
            "Antes de mexer em muita coisa, crie um ponto de restauração. Leva 1 minuto e salva o dia.",
            "Menos programas abrindo com o Windows = PC pronto mais rápido e menos memória ocupada.",
            "Cache de shaders só deve ser limpo se um jogo tiver bug gráfico: limpar à toa causa engasgos.",
            "Poeira nas saídas de ar esquenta o notebook, e calor derruba o FPS. Limpe de tempos em tempos."
        };

        void StartLive()
        {
            Metrics.Start();
            live = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(1500) };
            live.Tick += (s, e) => { liveTick++; if (liveUpdate != null) { try { liveUpdate(); } catch { } } };
            live.Start();
        }

        void ClearContent()
        {
            content.Children.Clear();
            if (header != null) header();
        }

        // atalhos antigos para as páginas novas
        void GoOpt(string sub)
        {
            string page = sub == "Rec" ? "Visao" : sub == "Processos" ? "Monitor" : sub;
            if (current == page) Show(page); else Go(page);
        }

        static Grid ColsW(params double[] stars)
        {
            var g = new Grid();
            foreach (var s in stars)
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = s > 0 ? new GridLength(s, GridUnitType.Star) : new GridLength(-s) });
            return g;
        }

        static string Pct(double v) { return v < 0 ? "—" : Math.Round(v) + "%"; }
        static string Temp(double v) { return v < 0 ? "—" : Math.Round(v) + " °C"; }

        // =============================================================== INÍCIO
        async void BuildInicio()
        {
            int ver = version;
            Loading("Analisando o seu PC...");
            int recTotal = 0, recOk = 0, startupOn = 0; bool lowHz = false; long temp = 0;
            List<Setting> missing = null;
            await Task.Run(() =>
            {
                var recs = Tweaks.All.Where(x => x.Rec == Recs.Sim && x.IsSupported()).ToList();
                var on = recs.Where(x => x.IsOn()).ToList();
                recTotal = recs.Count; recOk = on.Count;
                missing = recs.Where(x => !on.Contains(x)).OrderBy(x => x.Page == "InputLag" ? 0 : 1).ToList();
                try { lowHz = Native.ListMonitors().Any(m => m.Hz < m.MaxHz); } catch { }
                try { temp = Cleaner.Targets.Where(t => t.Id == "tempu" || t.Id == "tempw").Sum(t => Cleaner.SizeOf(t)); } catch { }
                try { startupOn = Startup.List().Count(x => x.Enabled); } catch { }
            });
            if (ver != version) return;
            ClearContent();
            bool mjOn = GameMode.Load().Ativo;
            double score = recTotal == 0 ? 1 : recOk / (double)recTotal;
            if (lowHz) score = Math.Max(0, score - 0.05);
            int pct = (int)Math.Round(score * 100);
            string label = pct >= 85 ? "Ótimo!" : pct >= 60 ? "Bom" : "Pode melhorar";
            string labelColor = pct >= 85 ? Cor.Green : pct >= 60 ? Cor.Blue : Cor.Yellow;

            // ---------- linha 1: destaque + coluna da direita
            var top = ColsW(1, -16, -250);
            var heroGrid = ColsW(1, -10, -300);
            var left = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(Text("Bem-vindo ao", 20, "#D9D4F2", true));
            var big = Wordmark(40); big.Text = ""; big.Inlines.Clear();
            big.Inlines.Add(new System.Windows.Documents.Run("Shy ") { Foreground = Brushes.White });
            big.Inlines.Add(new System.Windows.Documents.Run("Boost!") { Foreground = Grad(theme.B2, theme.A) });
            big.Margin = new Thickness(0, -4, 0, 6);
            left.Children.Add(big);
            var d = Text("Otimize o seu PC e jogue com mais desempenho, menos atraso e nada rodando à toa.", 13, Cor.Sub); d.MaxWidth = 360; d.HorizontalAlignment = HorizontalAlignment.Left;
            left.Children.Add(d);
            var stRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 18) };
            stRow.Children.Add(new Border { Width = 8, Height = 8, CornerRadius = new CornerRadius(4), Background = B(labelColor), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            stRow.Children.Add(Text("Otimização em " + pct + "%  ·  " + recOk + " de " + recTotal + " recomendações aplicadas", 12, Cor.Sub));
            left.Children.Add(stRow);
            left.Children.Add(HeroButton("OTIMIZAR AGORA", "\uE945", OptimizeNow));
            var hx = Text("Aplica os ajustes com selo Recomendado, limpa os arquivos temporários e coloca o monitor na taxa máxima. Antes, você vê a lista e confirma.", 11.5, Cor.Sub);
            hx.MaxWidth = 380; hx.HorizontalAlignment = HorizontalAlignment.Left; hx.Margin = new Thickness(4, 12, 0, 0);
            left.Children.Add(hx);
            heroGrid.Children.Add(left);
            var art = HeroArt(); Grid.SetColumn(art, 2); heroGrid.Children.Add(art);
            var hero = Glass(heroGrid, 26, 22);
            hero.Background = new LinearGradientBrush(Color.FromArgb(0x30, C(theme.A).R, C(theme.A).G, C(theme.A).B), Color.FromArgb(0x10, 255, 255, 255), new Point(0, 0), new Point(1, 1));
            top.Children.Add(hero);

            // coluna da direita: dicas + Modo Jogo
            var right = new StackPanel();
            var tipText = Text(Dicas[0], 12.5, "#E4E1F5"); tipText.MinHeight = 82;
            var dots = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 8, 0, 0) };
            int shown = 0;
            Action paintDots = () =>
            {
                dots.Children.Clear();
                for (int i = 0; i < Dicas.Length; i++)
                    dots.Children.Add(new Border { Width = i == shown ? 14 : 5, Height = 5, CornerRadius = new CornerRadius(3), Margin = new Thickness(2, 0, 2, 0), Background = i == shown ? AccentGrad() : B(Cor.Track) });
            };
            paintDots();
            var tip = new StackPanel();
            var th = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 10) };
            th.Children.Add(Icon("\uEA80", 16, "#FFD66B"));
            var tt = Text("Dicas do Shy Boost", 13, Cor.Text, true); tt.Margin = new Thickness(8, 0, 0, 0); th.Children.Add(tt);
            th.ToolTip = "Dicas rápidas para jogar melhor. Trocam sozinhas a cada poucos segundos.";
            tip.Children.Add(th); tip.Children.Add(tipText); tip.Children.Add(dots);
            right.Children.Add(Glass(tip, 16, 18));

            var mj = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            var mjIc = Icon("\uE7FC", 30, "#FFFFFF"); mjIc.Margin = new Thickness(0, 2, 0, 6); mj.Children.Add(mjIc);
            var mjT = Text("Modo Jogo", 15, "#FFFFFF", true); mjT.HorizontalAlignment = HorizontalAlignment.Center; mj.Children.Add(mjT);
            var mjS = Text((mjOn ? "Ligado. " : "Desligado. ") + "Quando um jogo abre, ele ganha prioridade alta e o PC vai para o máximo de desempenho." + (mjOn ? "" : " Toque para configurar."), 11.5, "#E9E6FF"); mjS.TextAlignment = TextAlignment.Center; mj.Children.Add(mjS);
            var mjCard = Tile(Grad(theme.A, theme.B2), "Jogos", mj);
            mjCard.Margin = new Thickness(0, 10, 0, 0);
            right.Children.Add(mjCard);
            Grid.SetColumn(right, 2);
            top.Children.Add(right);
            Add(top);

            // ---------- o que falta no seu PC
            var rowsMissing = new List<FrameworkElement>();
            if (lowHz)
                foreach (var m in Native.ListMonitors().Where(q => q.Hz < q.MaxHz))
                {
                    var mon = m;
                    rowsMissing.Add(MissingRow("\uE7F4", Cor.Yellow, "Monitor em " + m.Hz + " Hz (pode " + m.MaxHz + " Hz)", "Abaixo do máximo, o jogo parece travado mesmo com FPS alto.",
                                               "Usar " + m.MaxHz + " Hz", () => { Native.SetHz(mon.Device, mon.MaxHz); Status("Monitor em " + mon.MaxHz + " Hz."); Refresh(); },
                                               InfoBox("O monitor consegue mostrar " + m.MaxHz + " imagens por segundo, mas o Windows está mandando só " + m.Hz + ". Mesmo com FPS alto no jogo, a tela só atualiza " + m.Hz + " vezes por segundo, e a imagem parece menos fluida.",
                                                       "Nenhum. Se a tela piscar ou ficar preta, espere 15 segundos que o Windows volta sozinho.")));
                }
            if (!mjOn) rowsMissing.Add(MissingRow("\uE7FC", Cor.Yellow, "Modo Jogo desligado", "Liga sozinho quando um jogo abre: prioridade alta e energia no máximo.", "Ver", () => Go("Jogos"),
                                           InfoBox("Quando um jogo da lista abre, o jogo ganha prioridade alta no processador, o modo de energia vai para Melhor desempenho e os programas que você marcar (OneDrive, Spotify...) fecham. Quando o jogo fecha, tudo volta.",
                                                   "Roda escondido junto com o Windows e gasta quase nada. Você escolhe o que ele fecha.")));
            foreach (var ms in missing)
            {
                var item = ms;
                rowsMissing.Add(MissingRow(GlyphOf(item), Cor.Green, item.Title, item.Desc, "Aplicar", () => { RunSet(item, true); Refresh(); }, Explain(item)));
            }
            if (temp > 500L * 1048576) rowsMissing.Add(MissingRow("\uE74D", Cor.Blue, Util.Fmt(temp) + " em arquivos temporários", "Restos de instalações que podem ser apagados com segurança.", "Limpar", () => Go("Limpeza"),
                                                       InfoBox("Programas e instaladores deixam arquivos temporários para trás, e eles só ocupam espaço.", "Arquivos que estão em uso são pulados. Na tela Limpeza você escolhe exatamente o que apagar.")));
            if (startupOn > 10) rowsMissing.Add(MissingRow("\uE7E8", Cor.Blue, startupOn + " programas abrem com o Windows", "Desligar os que você não usa deixa o PC pronto mais rápido.", "Ver", () => GoOpt("Servicos"),
                                               InfoBox("Cada programa que abre junto com o Windows deixa a inicialização mais lenta e ocupa memória o tempo todo.", "Desligar não desinstala nada. Deixe ligados os marcados como \"Deixe ligado\" (áudio, touchpad, segurança).")));

            var falta = new StackPanel();
            var fh = ColsW(1, -200);
            fh.Children.Add(CardHead("\uE734", "O que falta no seu PC", "Sugestões para o seu PC. Clique numa linha para ver para que serve; cada botão faz só aquele item."));
            var fc = Text(rowsMissing.Count == 0 ? "" : rowsMissing.Count + " sugestão(ões)", 11.5, Cor.Sub); fc.HorizontalAlignment = HorizontalAlignment.Right;
            Grid.SetColumn(fc, 1); fh.Children.Add(fc);
            falta.Children.Add(fh);
            if (rowsMissing.Count == 0)
            {
                var okr = new StackPanel { Orientation = Orientation.Horizontal };
                okr.Children.Add(Icon("\uE73E", 14, Cor.Green));
                var okt = Text("Tudo certo! Todos os ajustes recomendados estão aplicados. Para ir além, veja os perfis em Input Lag.", 12.5, Cor.Text); okt.Margin = new Thickness(10, 0, 0, 0);
                okr.Children.Add(okt);
                falta.Children.Add(okr);
            }
            else
            {
                foreach (var r in rowsMissing.Take(5)) falta.Children.Add(r);
                if (rowsMissing.Count > 5)
                {
                    var rest = new StackPanel { Visibility = showAllRecs ? Visibility.Visible : Visibility.Collapsed };
                    foreach (var r in rowsMissing.Skip(5)) rest.Children.Add(r);
                    var more = Expander("Mostrar menos", "Ver tudo (" + rowsMissing.Count + ")", rest, v => showAllRecs = v);
                    more.Margin = new Thickness(4, 8, 0, 0);
                    falta.Children.Add(rest);
                    falta.Children.Add(more);
                }
            }
            var faltaCard = Glass(falta, 16, 18); faltaCard.Margin = new Thickness(0, 14, 0, 0);
            Add(faltaCard);

            // ---------- linha 2: status, recursos, atalhos
            var row = ColsW(1, -12, 1, -12, 1);
            row.Margin = new Thickness(0, 14, 0, 0);

            var stc = new StackPanel();
            stc.Children.Add(CardHead("\uE7F4", "Status do PC", "Quanto dos ajustes recomendados já está aplicado."));
            var sr = new StackPanel { Orientation = Orientation.Horizontal };
            sr.Children.Add(ScoreRing(score, 96, pct + "%", null));
            var srt = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
            srt.Children.Add(Text(label, 17, labelColor, true));
            var srd = Text(pct >= 85 ? "Seu PC está em excelente estado." : "Toque em Otimizar agora para melhorar.", 11.5, Cor.Sub); srd.MaxWidth = 120;
            srt.Children.Add(srd);
            sr.Children.Add(srt);
            stc.Children.Add(sr);
            var wave = new Border { Height = 34, Margin = new Thickness(0, 10, 0, 0) };
            stc.Children.Add(wave);
            row.Children.Add(Glass(stc));

            var res = new StackPanel();
            res.Children.Add(CardHead("\uE950", "Uso de recursos", "Quanto o PC está usando agora. Atualiza sozinho."));
            var resRows = new StackPanel();
            res.Children.Add(resRows);
            var resCard = Glass(res); Grid.SetColumn(resCard, 2); row.Children.Add(resCard);

            var at = new StackPanel();
            at.Children.Add(CardHead("\uE945", "Atalhos rápidos", "As tarefas mais usadas, a um clique."));
            at.Children.Add(Shortcut("\uE74D", "Limpar arquivos temporários", () => Go("Limpeza")));
            at.Children.Add(Shortcut("\uE7E8", "Gerenciar inicialização", () => GoOpt("Servicos")));
            at.Children.Add(Shortcut("\uE895", "Verificar atualizações", () => CheckUpdate(false)));
            var atCard = Glass(at); Grid.SetColumn(atCard, 4); row.Children.Add(atCard);
            Add(row);

            // ---------- atualização ao vivo
            Action paint = () =>
            {
                resRows.Children.Clear();
                resRows.Children.Add(ResourceRow("CPU", Metrics.Cpu, Metrics.CpuTemp));
                resRows.Children.Add(ResourceRow("Memória", Metrics.Ram, -1));
                resRows.Children.Add(ResourceRow("GPU", Metrics.Gpu, Metrics.GpuTemp));
                wave.Child = LineChart(Metrics.History("cpu"), 230, 34, theme.A, theme.B2);
            };
            paint();
            liveUpdate = () =>
            {
                paint();
                if (liveTick % 4 == 0)
                {
                    shown = (shown + 1) % Dicas.Length;
                    tipText.Text = Dicas[shown];
                    paintDots();
                }
            };
        }

        FrameworkElement CardHead(string glyph, string title, string sub = null)
        {
            var v = new StackPanel { Margin = new Thickness(0, 0, 0, 12) };
            var h = new StackPanel { Orientation = Orientation.Horizontal };
            h.Children.Add(Icon(glyph, 15, Cor.Accent));
            var t = Text(title, 13.5, Cor.Text, true); t.Margin = new Thickness(9, 0, 0, 0);
            h.Children.Add(t);
            v.Children.Add(h);
            if (sub != null)
            {
                var d = Text(sub, 11, Cor.Sub); d.Margin = new Thickness(24, 3, 0, 0);
                v.Children.Add(d);
            }
            return v;
        }

        FrameworkElement ResourceRow(string name, double v, double temp)
        {
            var g = ColsW(-64, 1, -46);
            g.Margin = new Thickness(0, 0, 0, 11);
            var n = Text(name, 12, Cor.Sub); n.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(n);
            var bar = Progress(v < 0 ? 0 : v / 100.0, AccentGrad()); bar.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(bar, 1); g.Children.Add(bar);
            var val = Text(Pct(v), 12, Cor.Text, true); val.HorizontalAlignment = HorizontalAlignment.Right; val.VerticalAlignment = VerticalAlignment.Center;
            if (temp >= 0) val.ToolTip = Temp(temp);
            Grid.SetColumn(val, 2); g.Children.Add(val);
            if (temp >= 0)
            {
                var sp = new StackPanel();
                sp.Children.Add(g);
                var tt = Text("Temperatura: " + Temp(temp), 10.5, temp >= 90 ? Cor.Red : temp >= 80 ? Cor.Yellow : Cor.Sub);
                tt.Margin = new Thickness(64, -8, 0, 8);
                sp.Children.Add(tt);
                return sp;
            }
            return g;
        }

        Border InfoBox(string porque, string atencao)
        {
            var sp = new StackPanel();
            sp.Children.Add(Labeled("Por que ajuda:  ", porque, Cor.Green));
            var a = Labeled("Atenção:  ", atencao, Cor.Yellow); a.Margin = new Thickness(0, 5, 0, 0);
            sp.Children.Add(a);
            return new Border { Background = B(Cor.Inner), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 8, 10, 8), Child = sp };
        }

        // linha do "O que falta": clique na linha para ver para que serve
        FrameworkElement MissingRow(string glyph, string color, string title, string desc, string btn, Action click, FrameworkElement details)
        {
            var g = ColsW(-42, 1, -22, -110);
            var ic = IconSquare(glyph, color, 30); ic.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(ic);
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var tt = Text(title, 12.5, Cor.Text, true); tt.TextWrapping = TextWrapping.NoWrap; tt.TextTrimming = TextTrimming.CharacterEllipsis;
            t.Children.Add(tt);
            var dd = Text(desc, 11, Cor.Sub); dd.TextWrapping = TextWrapping.NoWrap; dd.TextTrimming = TextTrimming.CharacterEllipsis;
            t.Children.Add(dd);
            Grid.SetColumn(t, 1); g.Children.Add(t);
            var chev = Icon("\uE70D", 10, Cor.Sub); chev.ToolTip = "Ver para que serve";
            Grid.SetColumn(chev, 2); g.Children.Add(chev);
            var b = Btn(btn, click, true); b.HorizontalAlignment = HorizontalAlignment.Right; b.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(b, 3); g.Children.Add(b);
            var v = new StackPanel();
            v.Children.Add(g);
            if (details != null)
            {
                details.Margin = new Thickness(42, 8, 0, 2);
                details.Visibility = Visibility.Collapsed;
                v.Children.Add(details);
            }
            var row = new Border { Padding = new Thickness(6, 7, 6, 7), CornerRadius = new CornerRadius(10), Child = v, Background = Brushes.Transparent, Cursor = Cursors.Hand };
            row.MouseEnter += (s, e) => row.Background = B(Cor.CardHover);
            row.MouseLeave += (s, e) => row.Background = Brushes.Transparent;
            row.MouseLeftButtonUp += (s, e) =>
            {
                if (details == null) return;
                bool open = details.Visibility != Visibility.Visible;
                details.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                chev.Text = open ? "\uE70E" : "\uE70D";
                dd.TextWrapping = open ? TextWrapping.Wrap : TextWrapping.NoWrap;
            };
            return row;
        }

        FrameworkElement Shortcut(string glyph, string text, Action click)
        {
            var b = new Border { CornerRadius = new CornerRadius(10), Background = B(Cor.Inner), Padding = new Thickness(10, 8, 10, 8), Margin = new Thickness(0, 0, 0, 7), Cursor = Cursors.Hand };
            var g = ColsW(-26, 1, -14);
            g.Children.Add(Icon(glyph, 13, Cor.Accent));
            var t = Text(text, 12, Cor.Text); Grid.SetColumn(t, 1); g.Children.Add(t);
            var ar = Icon("\uE76C", 10, Cor.Sub); Grid.SetColumn(ar, 2); g.Children.Add(ar);
            b.Child = g;
            b.MouseEnter += (s, e) => b.Background = B(Cor.CardHover);
            b.MouseLeave += (s, e) => b.Background = B(Cor.Inner);
            b.MouseLeftButtonUp += (s, e) => click();
            return b;
        }

        // =============================================================== OTIMIZAR AGORA
        async void OptimizeNow()
        {
            Window.Cursor = Cursors.Wait;
            statusTb.Text = "Vendo o que dá para melhorar...";
            List<Setting> recs = null; long temp = 0;
            await Task.Run(() =>
            {
                recs = Tweaks.All.Where(x => x.Rec == Recs.Sim && x.IsSupported() && !x.IsOn()).ToList();
                temp = Cleaner.Targets.Where(t => t.Id == "tempu" || t.Id == "tempw").Sum(t => Cleaner.SizeOf(t));
            });
            var low = Native.ListMonitors().Where(m => m.Hz < m.MaxHz).ToList();
            Window.Cursor = null;
            bool doTemp = temp > 50L * 1048576;
            if (recs.Count == 0 && !doTemp && low.Count == 0)
            {
                Status("Seu PC já está otimizado: todos os ajustes recomendados estão aplicados.");
                Dlg("Tudo certo! Todos os ajustes recomendados já estão aplicados.\n\nQuer ir além? Veja os perfis Competitivo e Extremo em Otimização → Input Lag (leia os avisos).", AppInfo.Nome, MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }
            int choice = OptimizeDialog(recs, doTemp ? temp : 0, low);
            if (choice == 0) return;
            MessageBoxResult r = choice == 2 ? MessageBoxResult.Yes : MessageBoxResult.No;

            Window.Cursor = Cursors.Wait;
            int ok = 0; bool restart = false; long freed = 0; var errs = new List<string>();
            if (r == MessageBoxResult.Yes)
            {
                statusTb.Text = "Criando ponto de restauração...";
                string rerr = null;
                await Task.Run(() => { try { Restore.Create(); } catch (Exception ex) { rerr = ex.Message; } });
                if (rerr == null) restoreDone = true;
                else
                {
                    Log.Write("Ponto de restauração falhou: " + rerr);
                    Window.Cursor = null;
                    if (Dlg("Não consegui criar o ponto de restauração:\n" + rerr + "\n\nContinuar a otimização mesmo assim?", "Ponto de restauração", MessageBoxButton.YesNo, MessageBoxImage.Warning,
                            "Continuar sem ponto", "Cancelar") != MessageBoxResult.Yes) { Status("Otimização cancelada."); return; }
                    Window.Cursor = Cursors.Wait;
                }
            }
            statusTb.Text = "Otimizando...";
            await Task.Run(() =>
            {
                foreach (var x in recs)
                {
                    try { x.Set(true); ok++; if (x.Restart) restart = true; }
                    catch (Exception ex) { errs.Add(x.Title + ": " + ex.Message); }
                }
                if (doTemp) foreach (var t in Cleaner.Targets.Where(q => q.Id == "tempu" || q.Id == "tempw")) freed += Cleaner.Clean(t);
            });
            foreach (var m in low) Native.SetHz(m.Device, m.MaxHz);
            Sys.ClearCache();
            Window.Cursor = null;
            foreach (var e in errs) Log.Write("Erro: " + e);
            string sum = "Pronto! " + ok + " ajuste(s) aplicado(s)" + (doTemp ? ", " + Util.Fmt(freed) + " liberados" : "") + (low.Count > 0 ? ", monitor no máximo" : "") + ".";
            Status(sum + (restart ? " Reinicie o PC para valer tudo." : ""), errs.Count > 0);
            Dlg(sum + (errs.Count > 0 ? "\n\n" + errs.Count + " item(ns) deram erro (veja o histórico)." : "") + (restart ? "\n\nAlguns ajustes só valem depois de reiniciar o PC." : ""),
                            AppInfo.Nome, MessageBoxButton.OK, MessageBoxImage.Information);
            Refresh();
        }

        // ---------- processos em segundo plano
        static readonly string[] Protegidos =
        {
            "system", "registry", "idle", "smss", "csrss", "wininit", "winlogon", "services", "lsass", "lsaiso", "svchost", "dwm", "explorer", "fontdrvhost",
            "sihost", "ctfmon", "runtimebroker", "searchhost", "startmenuexperiencehost", "shellexperiencehost", "textinputhost", "securityhealthsystray",
            "securityhealthservice", "msmpeng", "nissrv", "audiodg", "conhost", "dllhost", "taskhostw", "memory compression", "spoolsv", "wudfhost",
            "aggregatorhost", "sgrmbroker", "smartscreen", "applicationframehost", "systemsettings", "lockapp", "useroobebroker", "searchindexer",
            "nvcontainer", "nvdisplay.container", "rtkaudservice64", "rtkaudservice", "rtkaudioservice", "shyboost", "shy boost", "wmiprvse", "dashost", "mpdefendercoreservice"
        };

        async void FillProcessos(StackPanel box)
        {
            int ver = version;
            var rows = new List<Tuple<string, long, int, bool, string>>();     // nome, RAM (MB), quantos, tem janela, descrição
            int mySession = Process.GetCurrentProcess().SessionId;
            await Task.Run(() =>
            {
                var groups = new Dictionary<string, Tuple<long, int, bool, string>>(StringComparer.OrdinalIgnoreCase);
                foreach (var p in Process.GetProcesses())
                {
                    try
                    {
                        if (p.SessionId != mySession) continue;
                        string n = p.ProcessName;
                        if (Protegidos.Contains(n.ToLowerInvariant())) continue;
                        long ram = p.WorkingSet64 / 1048576;
                        bool win = p.MainWindowHandle != IntPtr.Zero;
                        string desc = null;
                        try { desc = p.MainModule.FileVersionInfo.FileDescription; } catch { }
                        Tuple<long, int, bool, string> g;
                        if (groups.TryGetValue(n, out g)) groups[n] = Tuple.Create(g.Item1 + ram, g.Item2 + 1, g.Item3 || win, g.Item4 ?? desc);
                        else groups[n] = Tuple.Create(ram, 1, win, desc);
                    }
                    catch { }
                    finally { p.Dispose(); }
                }
                foreach (var kv in groups.OrderByDescending(x => x.Value.Item1).Take(18))
                    rows.Add(Tuple.Create(kv.Key, kv.Value.Item1, kv.Value.Item2, kv.Value.Item3, kv.Value.Item4));
            });
            if (ver != version) return;
            box.Children.Clear();
            foreach (var r in rows)
            {
                string name = r.Item1;
                var g = ColsW(-40, 1, -110, -90);
                g.Margin = new Thickness(6, 7, 6, 7);
                var ic = IconSquare(r.Item4 ? "\uE737" : "\uE9F5", r.Item4 ? Cor.Blue : Cor.Accent, 28); ic.VerticalAlignment = VerticalAlignment.Center;
                g.Children.Add(ic);
                var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                t.Children.Add(Text(name + (r.Item3 > 1 ? "  (" + r.Item3 + ")" : ""), 13, Cor.Text, true));
                t.Children.Add(Text((string.IsNullOrEmpty(r.Item5) ? "" : r.Item5 + "  •  ") + (r.Item4 ? "Janela aberta" : "Segundo plano"), 11.5, Cor.Sub));
                Grid.SetColumn(t, 1); g.Children.Add(t);
                var ram = Text(r.Item2 >= 1024 ? (r.Item2 / 1024.0).ToString("N1") + " GB" : r.Item2 + " MB", 12.5, Cor.Text, true);
                ram.VerticalAlignment = VerticalAlignment.Center; ram.HorizontalAlignment = HorizontalAlignment.Right; ram.Margin = new Thickness(0, 0, 14, 0);
                Grid.SetColumn(ram, 2); g.Children.Add(ram);
                var kill = Btn("Fechar", () =>
                {
                    if (Dlg("Fechar " + name + "?\n\nSe tiver algo não salvo nele, você perde.", AppInfo.Nome, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                    int n = 0;
                    foreach (var p in Process.GetProcessesByName(name)) { try { p.Kill(); n++; } catch { } }
                    Status(name + ": " + n + " processo(s) fechado(s).");
                    FillProcessos(box);
                }, true);
                kill.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(kill, 3); g.Children.Add(kill);
                box.Children.Add(g);
                box.Children.Add(new Border { Height = 1, Background = B(Cor.Track), Opacity = 0.5, Margin = new Thickness(46, 0, 6, 0) });
            }
        }

        // =============================================================== JOGOS
        void BuildJogosPage()
        {
            if (gameView != null) BuildGameDetail(gameView);
            else BuildGameList();
        }

        // =============================================================== MONITORAMENTO
        void BuildMonitor()
        {
            Metrics.Start();
            var grid = ColsW(1, -12, 1);
            var c1 = new StackPanel(); var c2 = new StackPanel();
            Grid.SetColumn(c2, 2);
            grid.Children.Add(c1); grid.Children.Add(c2);

            Func<string, string, Tuple<Border, TextBlock, TextBlock, Border>> chartCard = (glyph, title) =>
            {
                var sp = new StackPanel();
                var head = ColsW(1, -120);
                head.Children.Add(CardHead(glyph, title));
                var val = new TextBlock { FontSize = 22, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Right };
                Grid.SetColumn(val, 1); head.Children.Add(val);
                sp.Children.Add(head);
                var sub = Text("", 11.5, Cor.Sub); sub.Margin = new Thickness(0, -6, 0, 8);
                sp.Children.Add(sub);
                var holder = new Border { Height = 90 };
                sp.Children.Add(holder);
                var card = Glass(sp, 16, 16); card.Margin = new Thickness(0, 0, 0, 12);
                return Tuple.Create(card, val, sub, holder);
            };
            var cpu = chartCard("\uE950", "Processador");
            var gpu = chartCard("\uE7F4", "Placa de vídeo");
            var ram = chartCard("\uE964", "Memória");
            var dsk = chartCard("\uEDA2", "Disco");
            c1.Children.Add(cpu.Item1); c1.Children.Add(ram.Item1);
            c2.Children.Add(gpu.Item1); c2.Children.Add(dsk.Item1);
            Add(grid);

            Section("Processos que mais usam o processador");
            var procBox = new StackPanel();
            Add(Glass(procBox, 10, 14));
            var note = Text("Temperatura do processador: nem todo notebook informa pelo Windows; quando não informa, aparece \"—\". A da placa NVIDIA vem do driver.", 11, Cor.Sub);
            note.Margin = new Thickness(2, 8, 0, 0);
            Add(note);

            Section("Programas abertos agora");
            var pbox = new StackPanel();
            pbox.Children.Add(Text("Lendo os programas abertos...", 12, Cor.Sub));
            Add(Card("Feche o que está pesando", "Os que mais usam memória, sem contar os do Windows. Fechar libera memória na hora, mas o programa pode abrir de novo sozinho; para isso não acontecer, desligue ele em Serviços e apps.",
                     Cor.Accent, null, Btn("Atualizar lista", () => FillProcessos(pbox), true)));
            Add(Glass(pbox, 8, 14));
            FillProcessos(pbox);

            Action paint = () =>
            {
                double w = Math.Max(200, (content.ActualWidth - 40) / 2);
                cpu.Item2.Text = Pct(Metrics.Cpu); cpu.Item3.Text = "Temperatura: " + Temp(Metrics.CpuTemp) + "  •  " + Environment.ProcessorCount + " threads";
                cpu.Item4.Child = LineChart(Metrics.History("cpu"), w, 90, theme.A, theme.B2);
                gpu.Item2.Text = Pct(Metrics.Gpu);
                gpu.Item3.Text = (Metrics.GpuTemp >= 0 ? "Temperatura: " + Temp(Metrics.GpuTemp) + "  •  " : "") +
                                 (Metrics.VramTotalMB > 0 ? "VRAM " + (Metrics.VramUsedMB / 1024.0).ToString("N1") + " de " + (Metrics.VramTotalMB / 1024.0).ToString("N0") + " GB" : (Metrics.Gpu < 0 ? "Uso não informado por este driver" : ""));
                gpu.Item4.Child = LineChart(Metrics.History("gpu"), w, 90, "#38BDF8", theme.A);
                ram.Item2.Text = Pct(Metrics.Ram); ram.Item3.Text = (Metrics.RamUsedMB / 1024.0).ToString("N1") + " de " + (Metrics.RamTotalMB / 1024.0).ToString("N0") + " GB em uso";
                ram.Item4.Child = LineChart(Metrics.History("ram"), w, 90, "#EC6AA8", theme.B2);
                dsk.Item2.Text = Pct(Metrics.Disk); dsk.Item3.Text = "Atividade do disco";
                dsk.Item4.Child = LineChart(Metrics.History("disk"), w, 90, "#34D399", "#38BDF8");
            };
            Action paintProcs = async () =>
            {
                var list = await Task.Run(() => Metrics.Processes());
                procBox.Children.Clear();
                foreach (var p in list.OrderByDescending(x => x.Cpu).ThenByDescending(x => x.RamMB).Take(8))
                {
                    var g = ColsW(1, -80, -90);
                    g.Margin = new Thickness(8, 5, 8, 5);
                    g.Children.Add(Text(p.Nome, 12.5, Cor.Text));
                    var c = Text(p.Cpu.ToString("N1") + "%", 12.5, p.Cpu > 30 ? Cor.Yellow : Cor.Text, true); c.HorizontalAlignment = HorizontalAlignment.Right;
                    Grid.SetColumn(c, 1); g.Children.Add(c);
                    var m = Text(p.RamMB + " MB", 12.5, Cor.Sub); m.HorizontalAlignment = HorizontalAlignment.Right;
                    Grid.SetColumn(m, 2); g.Children.Add(m);
                    procBox.Children.Add(g);
                }
            };
            Window.Dispatcher.BeginInvoke(new Action(() => { paint(); paintProcs(); }), DispatcherPriority.Loaded);
            liveUpdate = () => { paint(); if (liveTick % 2 == 0) paintProcs(); };
        }

        // =============================================================== CONFIGURAÇÕES
        async void BuildConfig()
        {
            int ver = version;
            bool auto = false;
            await Task.Run(() => auto = AppStartup.Get());
            if (ver != version) return;
            ClearContent();

            Section("Ajuda");
            Add(Card("Tutorial: o que ativar e o que não ativar", "Passo a passo de 2 minutos com o caminho seguro para otimizar o PC.", Cor.Accent, null,
                     Btn("Ver tutorial", () => ShowTutorial(tutStep))));

            Section("Preferências");
            Add(Card("Abrir o " + AppInfo.Nome + " junto com o Windows", "O app abre sozinho quando você entra no Windows, sem pedir permissão.", auto ? Cor.Green : Cor.Gray, null,
                     Toggle(auto, v => { try { AppStartup.Set(v); Status(v ? "O app vai abrir com o Windows." : "O app não abre mais com o Windows."); } catch (Exception ex) { Status("Erro: " + ex.Message, true); } Refresh(); })));
            Add(Card("Procurar atualizações ao abrir", "Avisa no topo quando sai versão nova no GitHub.", Settings.VerificarAtualizacao ? Cor.Green : Cor.Gray, null,
                     Toggle(Settings.VerificarAtualizacao, v => { Settings.VerificarAtualizacao = v; Settings.Save(); Refresh(); })));
            Add(Card("Animações", "Brilhos pulsando, foguete flutuando e transições entre páginas. Desligue se preferir tudo parado.", Settings.Animacoes ? Cor.Green : Cor.Gray, null,
                     Toggle(Settings.Animacoes, v => { Settings.Animacoes = v; Settings.Save(); Refresh(); })));

            BuildAparencia();

            BuildTransfer();

            Section("Avançado");
            Add(Card("Ponto de restauração", "Cria um ponto para voltar o Windows exatamente como está agora.", Cor.Accent, null, Btn("Criar", CreateRestorePoint, true)));
            Add(Card("Histórico de mudanças", "Tudo que o " + AppInfo.Nome + " aplicou e desfez, com data e hora.", Cor.Gray, null, Btn("Abrir", OpenLog, true)));
            Add(Card("Desfazer tudo que o " + AppInfo.Nome + " mudou", "Volta todos os ajustes de Input Lag e Windows e os serviços para como estavam antes. Não desfaz limpezas nem apps removidos.", Cor.Yellow, null,
                     Btn("Desfazer tudo", UndoEverything, true)));
            Add(Card("Pasta de dados", Log.Dir, Cor.Gray, null, Btn("Abrir", () => Util.Open(Log.Dir), true)));
        }

        void OpenLog()
        {
            try
            {
                Directory.CreateDirectory(Log.Dir);
                if (!File.Exists(Log.LogFile)) File.WriteAllText(Log.LogFile, "");
                Process.Start("notepad.exe", "\"" + Log.LogFile + "\"");
            }
            catch { }
        }

        async void UndoEverything()
        {
            if (Dlg("Desfazer TODOS os ajustes e voltar os serviços para como estavam?\n\nVocê vai precisar reiniciar o PC depois.", AppInfo.Nome,
                                MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
            Window.Cursor = Cursors.Wait;
            statusTb.Text = "Desfazendo tudo...";
            int n = 0;
            await Task.Run(() =>
            {
                foreach (var x in Tweaks.All.Where(x => x.IsSupported() && x.IsOn() && x.Id != "w_gamemode"))
                {
                    try { x.Set(false); n++; } catch (Exception ex) { Log.Write("Erro ao desfazer " + x.Title + ": " + ex.Message); }
                }
                try { ServiceLevels.RestoreAll(); } catch { }
            });
            Sys.ClearCache();
            Window.Cursor = null;
            Status(n + " ajuste(s) desfeito(s) e serviços restaurados. Reinicie o PC.");
            Refresh();
        }
    }
}
