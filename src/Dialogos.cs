// Shy Boost - janelas de aviso e confirmação dentro do próprio app (no lugar das caixas do Windows)
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Threading;

namespace OtimizadorJogos
{
    public partial class Ui
    {
        Border overlay;
        FrameworkElement sideHost, mainHost;
        bool dialogOpen;

        void InitOverlay()
        {
            overlay = (Border)Window.FindName("Overlay");
            sideHost = (FrameworkElement)Window.FindName("SideHost");
            mainHost = (FrameworkElement)Window.FindName("MainHost");
        }

        // Mostra um cartão por cima de tudo, com o resto do app desfocado
        void OpenOverlay(FrameworkElement card)
        {
            dialogOpen = true;
            overlay.Child = card;
            overlay.Visibility = Visibility.Visible;
            if (Settings.Animacoes)
            {
                sideHost.Effect = new BlurEffect { Radius = 6 };
                mainHost.Effect = new BlurEffect { Radius = 6 };
                var st = new ScaleTransform(0.94, 0.94);
                card.RenderTransformOrigin = new Point(0.5, 0.5);
                card.RenderTransform = st;
                card.Opacity = 0;
                card.BeginAnimation(UIElement.OpacityProperty, Anim(1, 180));
                st.BeginAnimation(ScaleTransform.ScaleXProperty, Anim(1, 220));
                st.BeginAnimation(ScaleTransform.ScaleYProperty, Anim(1, 220));
                overlay.Opacity = 0;
                overlay.BeginAnimation(UIElement.OpacityProperty, Anim(1, 160));
            }
        }

        void CloseOverlay()
        {
            overlay.BeginAnimation(UIElement.OpacityProperty, null);
            overlay.Opacity = 1;
            overlay.Visibility = Visibility.Collapsed;
            overlay.Child = null;
            sideHost.Effect = null;
            mainHost.Effect = null;
            dialogOpen = false;
        }

        Border DialogCard(double width)
        {
            return new Border
            {
                Width = width, MaxHeight = Math.Max(300, Window.ActualHeight - 80),
                Background = new LinearGradientBrush(Color.FromArgb(0xF2, 0x22, 0x1C, 0x44), Color.FromArgb(0xF2, 0x16, 0x13, 0x30), new Point(0, 0), new Point(1, 1)),
                BorderBrush = GlassBorder(), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(20), Padding = new Thickness(24, 22, 24, 20),
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                Effect = new DropShadowEffect { Color = C(theme.Accent), BlurRadius = 50, ShadowDepth = 0, Opacity = 0.35 }
            };
        }

        static string GlyphFor(MessageBoxImage img)
        {
            switch (img)
            {
                case MessageBoxImage.Warning: return "";
                case MessageBoxImage.Error: return "";
                case MessageBoxImage.Question: return "";
                default: return "";
            }
        }

        static string ColorFor(MessageBoxImage img)
        {
            switch (img)
            {
                case MessageBoxImage.Warning: return Cor.Yellow;
                case MessageBoxImage.Error: return Cor.Red;
                default: return Cor.Accent;
            }
        }

        // Igual ao MessageBox.Show, mas desenhado no app. Espera a resposta antes de continuar.
        MessageBoxResult Dlg(string msg, string title, MessageBoxButton buttons = MessageBoxButton.OK, MessageBoxImage img = MessageBoxImage.Information,
                             string yes = null, string no = null, string cancel = null, string ok = null)
        {
            if (overlay == null || dialogOpen) return MessageBox.Show(msg, title, buttons, img);

            var frame = new DispatcherFrame();
            MessageBoxResult result;
            if (buttons == MessageBoxButton.OK) result = MessageBoxResult.OK;
            else if (buttons == MessageBoxButton.YesNo) result = MessageBoxResult.No;
            else result = MessageBoxResult.Cancel;
            MessageBoxResult cancelResult = result;

            var card = DialogCard(470);
            var root = new DockPanel();

            // cabeçalho
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 14) };
            DockPanel.SetDock(head, Dock.Top);
            head.Children.Add(IconSquare(GlyphFor(img), ColorFor(img), 38));
            var tt = Text(title, 16, Cor.Text, true); tt.VerticalAlignment = VerticalAlignment.Center; tt.Margin = new Thickness(12, 0, 0, 0);
            head.Children.Add(tt);
            root.Children.Add(head);

            // botões
            var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            DockPanel.SetDock(bar, Dock.Bottom);
            var defs = new List<Tuple<string, MessageBoxResult, bool>>();
            string tYes = yes ?? "Sim", tNo = no ?? "Não", tCancel = cancel ?? "Cancelar", tOk = ok ?? (buttons == MessageBoxButton.OK ? "OK" : "Continuar");
            if (buttons == MessageBoxButton.OK) defs.Add(Tuple.Create(tOk, MessageBoxResult.OK, true));
            if (buttons == MessageBoxButton.OKCancel) { defs.Add(Tuple.Create(tCancel, MessageBoxResult.Cancel, false)); defs.Add(Tuple.Create(tOk, MessageBoxResult.OK, true)); }
            if (buttons == MessageBoxButton.YesNo) { defs.Add(Tuple.Create(tNo, MessageBoxResult.No, false)); defs.Add(Tuple.Create(tYes, MessageBoxResult.Yes, true)); }
            if (buttons == MessageBoxButton.YesNoCancel)
            {
                defs.Add(Tuple.Create(tCancel, MessageBoxResult.Cancel, false));
                defs.Add(Tuple.Create(tNo, MessageBoxResult.No, false));
                defs.Add(Tuple.Create(tYes, MessageBoxResult.Yes, true));
            }
            MessageBoxResult primary = defs.Last().Item2;
            foreach (var d in defs)
            {
                var def = d;
                var b = Btn(def.Item1, () => { result = def.Item2; frame.Continue = false; }, !def.Item3);
                b.Margin = new Thickness(8, 0, 0, 0);
                b.MinWidth = 86;
                bar.Children.Add(b);
            }
            root.Children.Add(bar);

            // mensagem (rolagem se for grande)
            var body = Text(msg, 13, "#DCD8EE");
            body.LineHeight = 19;
            root.Children.Add(new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = Math.Max(160, Window.ActualHeight - 260) });
            card.Child = root;

            KeyEventHandler keys = (s, e) =>
            {
                if (e.Key == Key.Escape) { result = cancelResult; frame.Continue = false; e.Handled = true; }
                else if (e.Key == Key.Enter) { result = primary; frame.Continue = false; e.Handled = true; }
            };
            Window.PreviewKeyDown += keys;
            OpenOverlay(card);
            Dispatcher.PushFrame(frame);
            Window.PreviewKeyDown -= keys;
            CloseOverlay();
            return result;
        }

        // ---------------------------------------------------------- janela do OTIMIZAR AGORA
        // 0 = agora não, 1 = otimizar sem restauração, 2 = otimizar com ponto de restauração
        int OptimizeDialog(List<Setting> recs, long temp, List<MonInfo> low)
        {
            if (dialogOpen) return 0;
            var frame = new DispatcherFrame();
            int result = 0;
            var card = DialogCard(600);
            card.BorderBrush = AccentGrad();
            card.BorderThickness = new Thickness(1.5);
            card.Effect = new DropShadowEffect { Color = C(theme.Accent), BlurRadius = 70, ShadowDepth = 0, Opacity = 0.6 };
            var root = new DockPanel();

            // cabeçalho
            var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 16) };
            DockPanel.SetDock(head, Dock.Top);
            head.Children.Add(LogoMark(46));
            var ht = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
            ht.Children.Add(Text("Otimizar agora", 18, Cor.Text, true));
            ht.Children.Add(Text("Confira o que vai mudar no seu PC antes de continuar.", 12, Cor.Sub));
            head.Children.Add(ht);
            root.Children.Add(head);

            // botões
            var bar = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
            DockPanel.SetDock(bar, Dock.Bottom);
            var bNo = Btn("Agora não", () => { result = 0; frame.Continue = false; }, true);
            var bWithout = Btn("Otimizar sem restauração", () => { result = 1; frame.Continue = false; }, true);
            var bWith = Btn("Otimizar com ponto de restauração", () => { result = 2; frame.Continue = false; });
            bWith.Effect = new DropShadowEffect { Color = C(theme.Accent), BlurRadius = 18, ShadowDepth = 0, Opacity = 0.7 };
            foreach (var b in new[] { bNo, bWithout, bWith }) { b.Margin = new Thickness(8, 0, 0, 6); bar.Children.Add(b); }
            root.Children.Add(bar);

            // destaque do ponto de restauração
            var warn = new Border
            {
                Background = new LinearGradientBrush(Color.FromArgb(0x33, 0xFB, 0xBF, 0x24), Color.FromArgb(0x14, 0xFB, 0xBF, 0x24), new Point(0, 0), new Point(1, 1)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x88, 0xFB, 0xBF, 0x24)), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 12, 14, 12), Margin = new Thickness(0, 16, 0, 0)
            };
            var wg = new DockPanel();
            var wi = Icon("", 22, Cor.Yellow); wi.VerticalAlignment = VerticalAlignment.Top; wi.Margin = new Thickness(0, 2, 12, 0);
            DockPanel.SetDock(wi, Dock.Left);
            wg.Children.Add(wi);
            var wt = new StackPanel();
            wt.Children.Add(Text(restoreDone ? "Você já criou um ponto de restauração nesta sessão" : "Recomendado: otimize com ponto de restauração", 13.5, Cor.Yellow, true));
            var wd = Text("O ponto de restauração é uma cópia das configurações do Windows como estão agora. Se alguma mudança não ficar do seu gosto, você volta tudo em poucos cliques. Leva até 1 minuto e não apaga nenhum arquivo seu.", 12, "#EDE6C8");
            wd.Margin = new Thickness(0, 4, 0, 0);
            wt.Children.Add(wd);
            wg.Children.Add(wt);
            warn.Child = wg;
            DockPanel.SetDock(warn, Dock.Bottom);
            root.Children.Add(warn);

            // resumo + lista
            var body = new StackPanel();
            var chips = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
            if (recs.Count > 0) chips.Children.Add(Chip("", recs.Count + " ajuste(s) recomendado(s)"));
            if (temp > 0) chips.Children.Add(Chip("", "Limpar " + Util.Fmt(temp)));
            foreach (var m in low) chips.Children.Add(Chip("", "Monitor em " + m.MaxHz + " Hz"));
            body.Children.Add(chips);
            foreach (var x in recs)
            {
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 7) };
                var dot = new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Background = AccentGrad(), Margin = new Thickness(2, 6, 10, 0), VerticalAlignment = VerticalAlignment.Top };
                DockPanel.SetDock(dot, Dock.Left);
                row.Children.Add(dot);
                var tx = new StackPanel();
                tx.Children.Add(Text(x.Title, 12.5, Cor.Text, true));
                tx.Children.Add(Text(x.Desc, 11.5, Cor.Sub));
                row.Children.Add(tx);
                body.Children.Add(row);
            }
            var note = Text("Só entram itens com selo Recomendado. Os ajustes podem ser desfeitos depois; a limpeza não.", 11.5, Cor.Sub);
            note.Margin = new Thickness(0, 6, 0, 0);
            body.Children.Add(note);
            root.Children.Add(new Border
            {
                Background = B(Cor.Inner), CornerRadius = new CornerRadius(12), Padding = new Thickness(14, 12, 14, 12),
                Child = new ScrollViewer { Content = body, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = Math.Max(140, Window.ActualHeight - 420) }
            });
            card.Child = root;

            KeyEventHandler keys = (s, e) => { if (e.Key == Key.Escape) { result = 0; frame.Continue = false; e.Handled = true; } };
            Window.PreviewKeyDown += keys;
            OpenOverlay(card);
            Dispatcher.PushFrame(frame);
            Window.PreviewKeyDown -= keys;
            CloseOverlay();
            return result;
        }

        Border Chip(string glyph, string text)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(Icon(glyph, 11, Cor.Accent));
            var t = Text(text, 11.5, Cor.Text, true); t.Margin = new Thickness(6, 0, 0, 0);
            sp.Children.Add(t);
            return new Border { Background = Tint(Cor.Accent), CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 4, 10, 5), Margin = new Thickness(0, 0, 6, 6), Child = sp };
        }

        // ---------------------------------------------------------- janela de atualização
        void ShowUpdateDialog(UpdateInfo info)
        {
            if (dialogOpen) return;
            var card = DialogCard(500);
            var root = new StackPanel();

            var head = new StackPanel { Orientation = Orientation.Horizontal };
            head.Children.Add(LogoMark(50));
            var ht = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(16, 0, 0, 0) };
            ht.Children.Add(Text("Nova versão disponível", 17, Cor.Text, true));
            var vr = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            vr.Children.Add(Badge(AppInfo.Versao, Cor.Gray));
            var arrow = Icon("", 11, Cor.Sub); arrow.Margin = new Thickness(8, 0, 8, 0);
            vr.Children.Add(arrow);
            vr.Children.Add(Badge(info.Ver.ToString(), Cor.Green));
            ht.Children.Add(vr);
            head.Children.Add(ht);
            root.Children.Add(head);

            // o que mudou
            var notes = Updater.CleanNotes(info.Notas);
            var box = new StackPanel();
            if (notes.Count > 0)
            {
                box.Children.Add(Text(notes[0], 13.5, Cor.Text, true));
                foreach (var n in notes.Skip(1))
                {
                    string line = n.TrimStart('-', '•', '*', ' ');
                    var row = new DockPanel { Margin = new Thickness(0, 7, 0, 0) };
                    var dot = new Border { Width = 6, Height = 6, CornerRadius = new CornerRadius(3), Background = AccentGrad(), Margin = new Thickness(2, 6, 10, 0), VerticalAlignment = VerticalAlignment.Top };
                    DockPanel.SetDock(dot, Dock.Left);
                    row.Children.Add(dot);
                    row.Children.Add(Text(line, 12.5, "#CFCAE6"));
                    box.Children.Add(row);
                }
            }
            else box.Children.Add(Text("Melhorias e correções.", 12.5, "#CFCAE6"));
            var notesBox = new Border { Background = B(Cor.Inner), CornerRadius = new CornerRadius(14), Padding = new Thickness(16, 14, 16, 14), Margin = new Thickness(0, 18, 0, 0),
                                        Child = new ScrollViewer { Content = box, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = 260 } };
            var lbl = Text("O que mudou", 11.5, Cor.Sub, true); lbl.Margin = new Thickness(2, 16, 0, -10);
            root.Children.Add(lbl);
            root.Children.Add(notesBox);

            // progresso (aparece ao baixar)
            var prog = new StackPanel { Margin = new Thickness(0, 16, 0, 0), Visibility = Visibility.Collapsed };
            var progText = Text("Baixando...", 12, Cor.Sub);
            var track = new Grid { Height = 8, Margin = new Thickness(0, 8, 0, 0) };
            track.Children.Add(new Border { Background = B(Cor.Track), CornerRadius = new CornerRadius(4) });
            var fill = new Border { Background = AccentGrad(), CornerRadius = new CornerRadius(4), HorizontalAlignment = HorizontalAlignment.Left, Width = 0,
                                    Effect = new DropShadowEffect { Color = C(theme.Accent), BlurRadius = 10, ShadowDepth = 0, Opacity = 0.8 } };
            track.Children.Add(fill);
            prog.Children.Add(progText);
            prog.Children.Add(track);
            root.Children.Add(prog);

            // botões
            var bar = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
            var later = Btn("Depois", CloseOverlay, true);
            later.MinWidth = 90;
            Button go = null;
            go = Btn("Atualizar agora", async () =>
            {
                go.IsEnabled = false; later.IsEnabled = false;
                prog.Visibility = Visibility.Visible;
                string err = null, tmp = null;
                await Task.Run(() =>
                {
                    try
                    {
                        tmp = Updater.Download(info, p => Window.Dispatcher.BeginInvoke(new Action(() =>
                        {
                            progText.Text = "Baixando a versão " + info.Ver + "...  " + p + "%";
                            fill.Width = Math.Max(0, track.ActualWidth * p / 100.0);
                        })));
                    }
                    catch (Exception ex) { err = ex.InnerException != null ? ex.InnerException.Message : ex.Message; }
                });
                if (err != null)
                {
                    progText.Text = "Não consegui baixar: " + err;
                    progText.Foreground = B(Cor.Red);
                    go.IsEnabled = true; later.IsEnabled = true;
                    return;
                }
                fill.Width = track.ActualWidth;
                progText.Text = "Pronto! Reiniciando o " + AppInfo.Nome + "...";
                Log.Write("Atualizando para a versão " + info.Ver + ".");
                await Task.Delay(700);
                try { Updater.Apply(tmp); Application.Current.Shutdown(); }
                catch (Exception ex) { progText.Text = "Não consegui instalar: " + ex.Message; progText.Foreground = B(Cor.Red); later.IsEnabled = true; }
            });
            go.Margin = new Thickness(8, 0, 0, 0);
            bar.Children.Add(later);
            bar.Children.Add(go);
            root.Children.Add(bar);

            card.Child = root;
            OpenOverlay(card);
        }
    }
}
