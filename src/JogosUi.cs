// Shy Boost - aba Jogos: lista de jogos e página de cada jogo com perfis prontos
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using IOPath = System.IO.Path;

namespace OtimizadorJogos
{
    public partial class Ui
    {
        GameEntry gameView;
        string gameFormId;
        Dictionary<string, string> gameForm, gameOrig;

        void OpenGame(GameEntry g)
        {
            gameView = g; gameFormId = null;
            current = null;            // força a animação de troca de página
            Show("Jogos");
        }

        // ================================================================ LISTA
        void BuildGameList()
        {
            BuildModoJogo();

            var known = Games.All.Select(g => new { G = g, Here = Games.Detected(g) }).ToList();
            var here = known.Where(k => k.Here).Select(k => k.G).ToList();
            var other = known.Where(k => !k.Here).Select(k => k.G).ToList();

            if (!Games.ScannedNow && !Games.Scanning) { Games.Scanning = true; StartScan(); }
            var sh = ColsW(1, -12, -150);
            var st = Text("Neste PC", 13, Cor.Sub, true); st.VerticalAlignment = VerticalAlignment.Center;
            sh.Children.Add(st);
            FrameworkElement scanCtl;
            if (Games.Scanning) scanCtl = Text("Procurando jogos...", 11.5, Cor.Accent);
            else scanCtl = Btn("Procurar de novo", () => { Games.Scanning = true; StartScan(); Refresh(); }, true);
            scanCtl.HorizontalAlignment = HorizontalAlignment.Right; scanCtl.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(scanCtl, 2); sh.Children.Add(scanCtl);
            sh.Margin = new Thickness(2, 16, 0, 8);
            Add(sh);
            if (here.Count == 0)
                Add(Glass(Text(Games.Scanning ? "Procurando jogos instalados (Steam, Epic, Riot, Battle.net, Roblox...)." : "Nenhum jogo encontrado. Adicione o .exe em \"Seus jogos\".", 12, Cor.Sub), 16, 14));
            else Add(GameGrid(here.Select(g => GameTile(g, true)).ToList()));

            Section("Seus jogos");
            var tiles = new List<FrameworkElement>();
            foreach (var exe in PerGame.List())
            {
                string name = IOPath.GetFileNameWithoutExtension(exe);
                if (Games.All.Any(g => g.Proc.Equals(name, StringComparison.OrdinalIgnoreCase))) continue;
                tiles.Add(GameTile(CustomGame(exe), true));
            }
            tiles.Add(AddTile());
            Add(GameGrid(tiles));

            if (other.Count > 0)
            {
                Section("Outros jogos");
                Add(GameGrid(other.Select(g => GameTile(g, false)).ToList()));
            }

            BuildTela();
        }

        async void StartScan()
        {
            await System.Threading.Tasks.Task.Run(() => Games.Scan());
            if (current == "Jogos" && gameView == null) Refresh();
        }

        static GameEntry CustomGame(string exe)
        {
            string name = IOPath.GetFileNameWithoutExtension(exe);
            return new GameEntry { Id = "exe:" + name.ToLowerInvariant(), Nome = name, Proc = name, Glyph = "", Running = () => Process.GetProcessesByName(name).Length > 0 };
        }

        FrameworkElement GameGrid(List<FrameworkElement> items)
        {
            var g = new UniformGrid { Columns = 4 };
            foreach (var it in items) g.Children.Add(it);
            return g;
        }

        FrameworkElement GameTile(GameEntry g, bool available)
        {
            bool running = false;
            try { running = available && g.Running(); } catch { }
            var sp = new StackPanel();
            var top = ColsW(-38, 1);
            top.Children.Add(IconSquare(g.Glyph, available ? Cor.Accent : Cor.Gray, 38));
            if (running)
            {
                var bd = Badge("Rodando", Cor.Green); bd.HorizontalAlignment = HorizontalAlignment.Right; bd.VerticalAlignment = VerticalAlignment.Top;
                Grid.SetColumn(bd, 1); top.Children.Add(bd);
            }
            sp.Children.Add(top);
            var n = Text(g.Nome, 13.5, Cor.Text, true); n.Margin = new Thickness(0, 10, 0, 2); n.TextTrimming = TextTrimming.CharacterEllipsis; n.TextWrapping = TextWrapping.NoWrap;
            sp.Children.Add(n);
            string sub = !available ? "Abra o jogo uma vez neste PC" : g.Video != null ? "Perfis de vídeo prontos" : "Modo Jogo e ajustes do Windows";
            sp.Children.Add(Text(sub, 11, available && g.Video != null ? Cor.Accent : Cor.Sub));
            var b = Glass(sp, 14, 14);
            b.Margin = new Thickness(0, 0, 10, 10);
            if (!available) { b.Opacity = 0.45; b.ToolTip = "Abra o " + g.Nome + " uma vez neste PC (com o Modo Jogo ligado) para ele aparecer aqui."; return b; }
            Hoverable(b);
            b.MouseLeftButtonUp += (s, e) => OpenGame(g);
            return b;
        }

        FrameworkElement AddTile()
        {
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(IconSquare("", Cor.Accent, 38));
            var t = Text("Adicionar jogo", 12.5, Cor.Text, true); t.Margin = new Thickness(0, 8, 0, 0); t.HorizontalAlignment = HorizontalAlignment.Center;
            sp.Children.Add(t);
            var b = Glass(sp, 14, 14);
            b.Margin = new Thickness(0, 0, 10, 10); b.MinHeight = 98;
            b.BorderBrush = B("#40FFFFFF");
            Hoverable(b);
            b.ToolTip = "Escolha o .exe de qualquer jogo";
            b.MouseLeftButtonUp += (s, e) => AddGame();
            return b;
        }

        void Hoverable(Border b)
        {
            b.Cursor = Cursors.Hand;
            b.MouseEnter += (s, e) => b.Background = B(Cor.CardHover);
            b.MouseLeave += (s, e) => b.Background = B(Cor.Card);
        }

        // ================================================================ PÁGINA DO JOGO
        void BuildGameDetail(GameEntry g)
        {
            bool running = false;
            try { running = g.Running(); } catch { }

            // cabeçalho
            var head = ColsW(-44, -14, 1, -10, -110);
            head.Children.Add(IconSquare(g.Glyph, Cor.Accent, 44));
            var hs = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            hs.Children.Add(Text(g.Nome, 18, Cor.Text, true));
            hs.Children.Add(Text(running ? "Rodando agora" : g.Video != null ? "Perfis de vídeo prontos + ajustes do Windows" : "Modo Jogo e ajustes do Windows", 11.5, running ? Cor.Green : Cor.Sub));
            Grid.SetColumn(hs, 2); head.Children.Add(hs);
            var back = Btn("Voltar", () => { gameView = null; current = null; Show("Jogos"); }, true);
            back.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(back, 4); head.Children.Add(back);
            Add(Glass(head, 16, 16));

            if (g.Video != null) BuildVideo(g, running);
            else
            {
                Section("Vídeo");
                Add(Glass(Text("O " + g.Nome + " guarda as configurações de vídeo dentro do próprio jogo" + (g.Id == "valorant" ? " (e na sua conta Riot)" : "") +
                               ", num formato que muda a cada atualização. Para não arriscar estragar o arquivo, ajuste o vídeo no jogo. Aqui você liga o Modo Jogo e os ajustes do Windows para ele.", 12, Cor.Sub), 16, 14));
            }

            BuildFpsHistory(g);
            BuildGameWindows(g);
            BuildGameModeLink();
            BuildShaderCache();
        }

        // ---------------------------------------------------------------- perfis de vídeo
        static readonly string[] PresetNames = { "Competitivo", "Equilibrado", "Qualidade" };
        static readonly string[] PresetDesc = { "Máximo de FPS e menor atraso. Gráfico no mínimo.", "FPS alto e estável, gráfico bom.", "Gráfico bonito, FPS limitado ao monitor." };
        static readonly string[] PresetGlyph = { "", "", "" };

        void BuildVideo(GameEntry g, bool running)
        {
            var v = g.Video();
            Section("Perfis prontos");
            if (!File.Exists(v.Arquivo))
            {
                Add(Glass(Text("Abra o " + g.Nome + " uma vez e feche: ele cria o arquivo de configuração e aí os perfis ficam disponíveis aqui.", 12, Cor.Sub), 16, 14));
                return;
            }
            if (gameFormId != g.Id || gameForm == null)
            {
                try { gameOrig = Games.Read(v); }
                catch (Exception ex) { Add(Glass(Text("Não consegui ler o arquivo do jogo: " + ex.Message, 12, Cor.Red), 16, 14)); return; }
                gameForm = new Dictionary<string, string>(gameOrig);
                gameFormId = g.Id;
            }

            // cartões dos perfis
            var grid = ColsW(1, -10, 1, -10, 1);
            string[] colors = { Cor.Red, Cor.Blue, Cor.Green };
            for (int i = 0; i < 3; i++)
            {
                var preset = v.Presets[PresetNames[i]];
                bool sel = preset.All(kv => { string x; return gameForm.TryGetValue(kv.Key, out x) && x == kv.Value; });
                var sp = new StackPanel();
                var top = ColsW(-32, -10, 1);
                top.Children.Add(IconSquare(PresetGlyph[i], colors[i], 32));
                var nm = Text("Perfil " + PresetNames[i].ToLowerInvariant(), 13, Cor.Text, true); nm.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(nm, 2); top.Children.Add(nm);
                sp.Children.Add(top);
                var d = Text(PresetDesc[i], 11, Cor.Sub); d.Margin = new Thickness(0, 8, 0, 0);
                sp.Children.Add(d);
                if (sel) { var bd = Badge("Selecionado", Cor.Green); bd.Margin = new Thickness(0, 8, 0, 0); sp.Children.Add(bd); }
                var card = Glass(sp, 14, 14);
                if (sel) { card.BorderBrush = B(colors[i]); card.BorderThickness = new Thickness(1.5); }
                Hoverable(card);
                var pr = preset;
                card.MouseLeftButtonUp += (s, e) => { foreach (var kv in pr) gameForm[kv.Key] = kv.Value; Refresh(); };
                Grid.SetColumn(card, i * 2); grid.Children.Add(card);
            }
            Add(grid);

            // salvar / voltar ao original
            int changes = v.Options.Count(o => { string a, b; gameForm.TryGetValue(o.Key, out a); gameOrig.TryGetValue(o.Key, out b); return a != null && a != b; });
            bool hasBackup = File.Exists(Games.BackupPath(g, v));
            var bar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
            var save = Btn(changes == 0 ? "Salvar no jogo" : "Salvar no jogo (" + changes + (changes == 1 ? " mudança)" : " mudanças)"), () => SaveGame(g, v));
            save.IsEnabled = changes > 0;
            bar.Children.Add(save);
            if (changes > 0)
            {
                var undo = Btn("Descartar", () => { gameForm = new Dictionary<string, string>(gameOrig); Refresh(); }, true);
                undo.Margin = new Thickness(8, 0, 0, 0); bar.Children.Add(undo);
            }
            var orig = Btn("Voltar ao original", () => RestoreGame(g, v), true);
            orig.Margin = new Thickness(8, 0, 0, 0); orig.IsEnabled = hasBackup;
            orig.ToolTip = hasBackup ? "Volta o arquivo de antes do Shy Boost mexer pela primeira vez." : "Ainda não tem cópia: ela é guardada sozinha no primeiro salvamento.";
            bar.Children.Add(orig);
            Add(bar);

            var info = Text((running ? "Feche o " + g.Nome + " antes de salvar.  " : "") + v.Aviso + " A primeira vez que salvar, o arquivo original fica guardado.", 11, running ? Cor.Yellow : Cor.Sub);
            info.Margin = new Thickness(2, 8, 0, 0);
            Add(info);

            // opções
            foreach (var section in v.Options.Select(o => o.Section).Distinct())
            {
                Section(section);
                var box = new StackPanel();
                var opts = v.Options.Where(o => o.Section == section).ToList();
                for (int i = 0; i < opts.Count; i++)
                {
                    box.Children.Add(OptionRow(opts[i]));
                    if (i < opts.Count - 1) box.Children.Add(new Border { Height = 1, Background = B(Cor.Border), Margin = new Thickness(0, 10, 0, 10) });
                }
                Add(Glass(box, 16, 16));
            }
        }

        FrameworkElement OptionRow(GameOption o)
        {
            string cur, was;
            gameForm.TryGetValue(o.Key, out cur);
            gameOrig.TryGetValue(o.Key, out was);
            bool changed = cur != null && cur != was;

            var row = ColsW(-30, -12, 1, -12, o.Toggle ? -50 : -1);
            row.Children.Add(IconSquare(o.Glyph, changed ? Cor.Yellow : Cor.Accent, 30));
            var txt = new StackPanel();
            var tl = new StackPanel { Orientation = Orientation.Horizontal };
            tl.Children.Add(Text(o.Label, 12.5, Cor.Text, true));
            if (changed) { var bd = Badge("vai mudar", Cor.Yellow); bd.Margin = new Thickness(8, 0, 0, 0); bd.VerticalAlignment = VerticalAlignment.Center; tl.Children.Add(bd); }
            txt.Children.Add(tl);
            var d = Text(o.Desc, 11, Cor.Sub); d.Margin = new Thickness(0, 2, 0, 0);
            txt.Children.Add(d);
            Grid.SetColumn(txt, 2); row.Children.Add(txt);

            if (o.Toggle)
            {
                var t = Toggle(cur == "1", on => { gameForm[o.Key] = on ? "1" : "0"; Refresh(); });
                t.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(t, 4); row.Children.Add(t);
                return row;
            }

            var pills = new WrapPanel { Margin = new Thickness(0, 8, 0, -6) };
            bool found = false;
            foreach (var c in o.Choices)
            {
                bool sel = c.Key == cur; if (sel) found = true;
                string val = c.Key;
                pills.Children.Add(Pill(c.Value, sel, () => { gameForm[o.Key] = val; Refresh(); }));
            }
            if (!found && cur != null) pills.Children.Insert(0, Pill("Atual: " + cur, true, () => { }));
            txt.Children.Add(pills);
            return row;
        }

        Border Pill(string text, bool sel, Action click)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 4, 10, 5), Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand,
                Background = sel ? (Brush)Window.FindResource("AccentGrad") : B(Cor.Inner),
                BorderBrush = B(Cor.Border), BorderThickness = new Thickness(sel ? 0 : 1),
                Child = new TextBlock { Text = text, FontSize = 11.5, Foreground = B(sel ? "#FFFFFF" : Cor.Text), FontWeight = sel ? FontWeights.SemiBold : FontWeights.Normal }
            };
            if (!sel)
            {
                b.MouseEnter += (s, e) => b.Background = B(Cor.CardHover);
                b.MouseLeave += (s, e) => b.Background = B(Cor.Inner);
            }
            b.MouseLeftButtonUp += (s, e) => click();
            return b;
        }

        void SaveGame(GameEntry g, VideoProfile v)
        {
            bool running = false;
            try { running = g.Running(); } catch { }
            if (running) { Dlg("Feche o " + g.Nome + " antes de salvar. Ele regrava o arquivo de configuração quando fecha e desfaria as mudanças.", g.Nome, MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            try
            {
                string pname = "Personalizado";
                foreach (var pn in PresetNames)
                    if (v.Presets[pn].All(kv => { string x; return gameForm.TryGetValue(kv.Key, out x) && x == kv.Value; })) { pname = pn; break; }
                Games.Save(g, v, gameForm);
                GameProfiles.Set(g.Id, pname);
                gameOrig = Games.Read(v);
                gameForm = new Dictionary<string, string>(gameOrig);
                Status(g.Nome + ": configuração salva. Abra o jogo para ver.");
            }
            catch (Exception ex) { Dlg("Não consegui salvar: " + ex.Message, g.Nome, MessageBoxButton.OK, MessageBoxImage.Error); }
            Refresh();
        }

        void RestoreGame(GameEntry g, VideoProfile v)
        {
            bool running = false;
            try { running = g.Running(); } catch { }
            if (running) { Dlg("Feche o " + g.Nome + " antes de voltar ao original.", g.Nome, MessageBoxButton.OK, MessageBoxImage.Warning); return; }
            if (Dlg("Voltar a configuração do " + g.Nome + " para como estava antes do Shy Boost mexer?", g.Nome, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            try
            {
                Games.RestoreOriginal(g, v);
                gameFormId = null;
                Status(g.Nome + ": configuração original de volta.");
            }
            catch (Exception ex) { Dlg("Não consegui voltar: " + ex.Message, g.Nome, MessageBoxButton.OK, MessageBoxImage.Error); }
            Refresh();
        }

        // ---------------------------------------------------------------- Windows para este jogo
        void BuildGameWindows(GameEntry g)
        {
            Section("Windows para este jogo");
            string exe = g.Id.StartsWith("exe:") ? PerGame.List().FirstOrDefault(p => IOPath.GetFileNameWithoutExtension(p).Equals(g.Proc, StringComparison.OrdinalIgnoreCase)) : Games.ExeOf(g);
            var box = new StackPanel();
            if (exe == null)
            {
                var row = ColsW(1, -12, -130);
                row.Children.Add(Text("Ainda não sei onde o " + g.Nome + " está instalado. Abra o jogo com o Modo Jogo ligado (ele anota sozinho) ou escolha o .exe.", 12, Cor.Sub));
                var pick = Btn("Escolher .exe", () =>
                {
                    var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Jogo (*.exe)|*.exe", Title = "Escolha o .exe do " + g.Nome };
                    if (dlg.ShowDialog(Window) == true) { PerGame.Add(dlg.FileName); Status("Anotado: " + dlg.FileName); Refresh(); }
                }, true);
                pick.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(pick, 2); row.Children.Add(pick);
                box.Children.Add(row);
                Add(Glass(box, 16, 16));
                return;
            }

            string[] kinds = { "gpu", "prio", "net" };
            string[] glyphs = { "", "", "" };
            string[] names = { "GPU dedicada", "Prioridade alta", "Prioridade de rede" };
            string[] descs =
            {
                "O notebook sempre roda este jogo na placa de vídeo dedicada (RTX), nunca na integrada.",
                "O jogo abre na frente na fila do processador. O Modo Jogo já faz isso enquanto ele está aberto.",
                "Os pacotes do jogo saem marcados como urgentes. Só ajuda se o roteador respeitar a marcação."
            };
            for (int i = 0; i < kinds.Length; i++)
            {
                string kind = kinds[i], label = names[i];
                var row = ColsW(-30, -12, 1, -12, -50);
                row.Children.Add(IconSquare(glyphs[i], Cor.Accent, 30));
                var t = new StackPanel();
                t.Children.Add(Text(label, 12.5, Cor.Text, true));
                var d = Text(descs[i], 11, Cor.Sub); d.Margin = new Thickness(0, 2, 0, 0); t.Children.Add(d);
                Grid.SetColumn(t, 2); row.Children.Add(t);
                bool on0 = false;
                try { on0 = PerGame.Get(exe, kind); } catch { }
                var tg = Toggle(on0, on =>
                {
                    try { Window.Cursor = Cursors.Wait; PerGame.Set(exe, kind, on); Status(g.Nome + ": " + label + " " + (on ? "ligado." : "desligado.")); }
                    catch (Exception ex) { Status("Erro: " + ex.Message, true); }
                    finally { Window.Cursor = null; }
                    Refresh();
                });
                tg.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(tg, 4); row.Children.Add(tg);
                box.Children.Add(row);
                box.Children.Add(new Border { Height = 1, Background = B(Cor.Border), Margin = new Thickness(0, 10, 0, 10) });
            }
            var foot = ColsW(1, -12, -100);
            var path = Text(exe, 10.5, Cor.Sub); path.TextTrimming = TextTrimming.CharacterEllipsis; path.TextWrapping = TextWrapping.NoWrap; path.VerticalAlignment = VerticalAlignment.Center;
            foot.Children.Add(path);
            var rm = Btn("Esquecer", () =>
            {
                if (Dlg("Esquecer o " + g.Nome + "? Os ajustes do Windows dele são desfeitos.", g.Nome, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                PerGame.Remove(exe);
                Status(g.Nome + ": ajustes desfeitos.");
                if (g.Id.StartsWith("exe:")) gameView = null;
                current = null; Show("Jogos");
            }, true);
            Grid.SetColumn(rm, 2); foot.Children.Add(rm);
            box.Children.Add(foot);
            Add(Glass(box, 16, 16));
        }

        // ---------------------------------------------------------------- Modo Jogo e cache
        void BuildGameModeLink()
        {
            Section("Modo Jogo");
            var cfg = GameMode.Load();
            var row = ColsW(-30, -12, 1, -12, -120);
            row.Children.Add(IconSquare("", cfg.Ativo ? Cor.Green : Cor.Gray, 30));
            var t = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            t.Children.Add(Text(cfg.Ativo ? "Ligado" : "Desligado", 12.5, Cor.Text, true));
            t.Children.Add(Text("Quando o jogo abre: plano de energia máximo, prioridade alta e fecha os apps que você escolheu. Tudo volta ao fechar.", 11, Cor.Sub));
            Grid.SetColumn(t, 2); row.Children.Add(t);
            var b = Btn("Configurar", () => { gameView = null; current = null; Show("Jogos"); }, true);
            b.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(b, 4); row.Children.Add(b);
            Add(Glass(row, 16, 16));
        }

        void BuildShaderCache()
        {
            Section("Cache de shaders");
            var targets = Cleaner.Targets.Where(x => x.Id == "d3d" || x.Id == "nv").ToList();
            long size = 0;
            foreach (var x in targets) { try { size += Cleaner.SizeOf(x); } catch { } }
            var row = ColsW(-30, -12, 1, -12, -90);
            row.Children.Add(IconSquare("", Cor.Yellow, 30));
            var t = new StackPanel();
            t.Children.Add(Text("Shaders guardados: " + Util.Fmt(size), 12.5, Cor.Text, true));
            t.Children.Add(Text("Só limpe se um jogo tiver bug gráfico ou travadas depois de atualizar o driver. Nas primeiras partidas o jogo pode engasgar enquanto recria o cache.", 11, Cor.Sub));
            Grid.SetColumn(t, 2); row.Children.Add(t);
            var b = Btn("Limpar", () =>
            {
                if (Dlg("Limpar o cache de shaders do DirectX e da NVIDIA?\n\nOs jogos vão recriar o cache e podem engasgar nas primeiras partidas.", "Cache de shaders",
                        MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) return;
                long freed = 0;
                Window.Cursor = Cursors.Wait;
                foreach (var x in targets) { try { freed += Cleaner.Clean(x); } catch { } }
                Window.Cursor = null;
                Status("Cache de shaders limpo: " + Util.Fmt(freed) + " liberados.");
                Refresh();
            }, true);
            b.VerticalAlignment = VerticalAlignment.Center; b.IsEnabled = size > 0;
            Grid.SetColumn(b, 4); row.Children.Add(b);
            Add(Glass(row, 16, 16));
        }
    }
}
