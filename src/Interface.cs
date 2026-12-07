// Shy Boost - interface (WPF)
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using System.Management;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace OtimizadorJogos
{
    public static class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            if (args.Any(a => a.Equals("--modojogo", StringComparison.OrdinalIgnoreCase)))
            {
                GameMode.RunWatcher();
                return;
            }
            var app = new Application();
            app.DispatcherUnhandledException += (s, e) =>
            {
                MessageBox.Show("Algo deu errado:\n\n" + e.Exception.Message, AppInfo.Nome, MessageBoxButton.OK, MessageBoxImage.Error);
                e.Handled = true;
            };
            var ui = new Ui();
            app.Run(ui.Window);
        }
    }

    static class Cor
    {
        public static string Green = "#34D399", Yellow = "#FBBF24", Red = "#F87171", Gray = "#6B6884", Text = "#F1F0F7", Sub = "#8E8BA8",
                             Card = "#211F35", CardHover = "#28263F", Border = "#2A2842", Accent = "#A26BFA", Pink = "#EC6AA8", Blue = "#4F8BFF",
                             Inner = "#1A1930", Track = "#2E2B47";
    }

    // ------------------------------------------------------------------ Temas de cor
    class Theme { public string Nome, A, B2, Accent, Bg1, Bg2, Side, Card, Hover, Track, Inner, Ghost, Sub, Muted; }

    static class Themes
    {
        public static readonly Theme[] All =
        {
            new Theme { Nome = "Roxo Neon",        A = "#7C3AED", B2 = "#B26BFF", Accent = "#A26BFA", Bg1 = "#17162A", Bg2 = "#1D1A33", Side = "#141325", Card = "#211F35", Hover = "#28263F", Track = "#2E2B47", Inner = "#1A1930", Ghost = "#2B2944", Sub = "#8E8BA8", Muted = "#5F5C7A" },
            new Theme { Nome = "Azul Oceano",      A = "#2563EB", B2 = "#38BDF8", Accent = "#5AA9FF", Bg1 = "#101827", Bg2 = "#132033", Side = "#0D1422", Card = "#17223A", Hover = "#1D2A46", Track = "#263452", Inner = "#121B2E", Ghost = "#1F2B45", Sub = "#8A9BB8", Muted = "#55657F" },
            new Theme { Nome = "Ciano Cyber",      A = "#06B6D4", B2 = "#A855F7", Accent = "#22D3EE", Bg1 = "#0E1322", Bg2 = "#141A2E", Side = "#0B1020", Card = "#18203A", Hover = "#1E2846", Track = "#28324F", Inner = "#121A30", Ghost = "#1F2944", Sub = "#8C9AB8", Muted = "#56637F" },
            new Theme { Nome = "Rosa Sakura",      A = "#DB2777", B2 = "#F472B6", Accent = "#F472B6", Bg1 = "#1E1420", Bg2 = "#25172A", Side = "#191019", Card = "#2A1A2C", Hover = "#332036", Track = "#3D2740", Inner = "#211523", Ghost = "#33213A", Sub = "#B08DA8", Muted = "#7A5C74" },
            new Theme { Nome = "Verde Esmeralda",  A = "#059669", B2 = "#34D399", Accent = "#34D399", Bg1 = "#0F1A17", Bg2 = "#11211C", Side = "#0C1512", Card = "#16261F", Hover = "#1B2F27", Track = "#24392F", Inner = "#12201A", Ghost = "#1D3029", Sub = "#8BAA9D", Muted = "#557568" },
            new Theme { Nome = "Pôr do Sol",       A = "#EA580C", B2 = "#FBBF24", Accent = "#FB923C", Bg1 = "#1C1612", Bg2 = "#231A14", Side = "#17120E", Card = "#2A1F18", Hover = "#33261D", Track = "#3E2F24", Inner = "#211813", Ghost = "#352A20", Sub = "#B39C88", Muted = "#7D6855" },
            new Theme { Nome = "Vermelho Rubi",    A = "#DC2626", B2 = "#FB7185", Accent = "#F87171", Bg1 = "#1C1214", Bg2 = "#231518", Side = "#170E10", Card = "#2A191C", Hover = "#331E22", Track = "#3E262A", Inner = "#211416", Ghost = "#352024", Sub = "#B38E93", Muted = "#7D5A60" },
            new Theme { Nome = "Grafite",          A = "#52525B", B2 = "#A1A1AA", Accent = "#D4D4D8", Bg1 = "#111113", Bg2 = "#18181B", Side = "#0E0E10", Card = "#1F1F23", Hover = "#27272A", Track = "#2F2F35", Inner = "#18181B", Ghost = "#2A2A2F", Sub = "#9A9AA3", Muted = "#63636B" }
        };

        static string FilePath { get { return System.IO.Path.Combine(Log.Dir, "tema.cfg"); } }

        public static Theme Load()
        {
            try
            {
                string n = System.IO.File.ReadAllText(FilePath).Trim();
                var t = All.FirstOrDefault(x => x.Nome == n);
                if (t != null) return t;
            }
            catch { }
            return All[0];
        }

        public static void Save(Theme t)
        {
            try { System.IO.Directory.CreateDirectory(Log.Dir); System.IO.File.WriteAllText(FilePath, t.Nome); } catch { }
        }
    }

    class PageDef { public string Title, Sub; public Action Build; }

    public class Ui
    {
        public Window Window;
        StackPanel content;
        TextBlock titleTb, subTb, statusTb;
        ScrollViewer scroll;
        Dictionary<string, RadioButton> navs = new Dictionary<string, RadioButton>();
        Dictionary<string, PageDef> pages;
        string current;
        int version;
        bool restoreDone;
        Ellipse statusDot;
        TextBlock chipText;
        Border chipIcon;
        Theme theme;
        UpdateInfo update;
        IntPtr hwnd;
        static readonly FontFamily IconFont = new FontFamily("Segoe Fluent Icons, Segoe MDL2 Assets");

        public Ui()
        {
            Window = (Window)XamlReader.Parse(Xaml.Main);
            Window.Title = AppInfo.Nome;
            ((TextBlock)Window.FindName("AppName")).Text = AppInfo.Nome;
            ((TextBlock)Window.FindName("AppBy")).Text = "por " + AppInfo.Autor;
            ((TextBlock)Window.FindName("Credit")).Text = AppInfo.Nome + " " + AppInfo.Versao + "  •  feito por " + AppInfo.Autor;
            ApplyTheme(Themes.Load());
            content = (StackPanel)Window.FindName("PageContent");
            titleTb = (TextBlock)Window.FindName("PageTitle");
            subTb = (TextBlock)Window.FindName("PageSub");
            statusTb = (TextBlock)Window.FindName("StatusText");
            scroll = (ScrollViewer)Window.FindName("Scroll");

            pages = new Dictionary<string, PageDef>
            {
                { "Visao",         new PageDef { Title = "Visão geral",   Sub = "Resumo do PC. Verde = como recomendado, amarelo = vale olhar. Nada muda até você clicar.", Build = BuildVisao } },
                { "InputLag",      new PageDef { Title = "Input Lag",     Sub = "Menos atraso entre o clique e a tela. Cada ajuste guarda o valor original e pode ser desfeito.", Build = BuildInputLag } },
                { "Windows",       new PageDef { Title = "Windows",       Sub = "Ajustes do Windows para jogo, desempenho, privacidade e interface. Cada um guarda o valor original e pode ser desfeito.", Build = BuildWindows } },
                { "Tela",          new PageDef { Title = "Tela e notebook", Sub = "Taxa de atualização dos monitores e dicas do app do fabricante.", Build = BuildTela } },
                { "ModoJogo",      new PageDef { Title = "Modo Jogo",     Sub = "Quando um jogo abre, ele ganha prioridade e o PC vai para o máximo de desempenho. Ao fechar o jogo, tudo volta.", Build = BuildModoJogo } },
                { "Inicializacao", new PageDef { Title = "Serviços e apps", Sub = "Desligue o que roda à toa, o que abre junto com o Windows e os apps de fábrica. Tudo pode ser desfeito, menos remover apps (esses voltam pela Microsoft Store).", Build = BuildInicializacao } },
                { "Limpeza",       new PageDef { Title = "Limpeza",       Sub = "Libere espaço escolhendo exatamente o que apagar.", Build = BuildLimpeza } },
                { "Aparencia",     new PageDef { Title = "Aparência", Sub = "Escolha o tema de cores do " + AppInfo.Nome + ". Muda na hora e fica salvo.", Build = BuildAparencia } },
                { "Hardware",      new PageDef { Title = "Hardware",      Sub = "Só leitura: processador, placa de vídeo, memória e discos.", Build = BuildHardware } }
            };

            foreach (var n in pages.Keys)
            {
                var r = (RadioButton)Window.FindName("Nav" + n);
                navs[n] = r;
                string page = n;
                r.Checked += (s, e) => Show(page);
            }
            ((Button)Window.FindName("BtnRestore")).Click += (s, e) => CreateRestorePoint();
            ((Button)Window.FindName("BtnLog")).Click += (s, e) =>
            {
                try
                {
                    System.IO.Directory.CreateDirectory(Log.Dir);
                    if (!System.IO.File.Exists(Log.LogFile)) System.IO.File.WriteAllText(Log.LogFile, "");
                    Process.Start("notepad.exe", "\"" + Log.LogFile + "\"");
                }
                catch { }
            };
            statusDot = (Ellipse)Window.FindName("StatusDot");
            chipText = (TextBlock)Window.FindName("ModoChipText");
            chipIcon = (Border)Window.FindName("ModoChipIcon");
            ((Border)Window.FindName("ModoChip")).MouseLeftButtonUp += (s, e) => Go("ModoJogo");
            Window.SourceInitialized += (s, e) => { hwnd = new WindowInteropHelper(Window).Handle; ApplyCaption(); };
            ((Button)Window.FindName("BtnTheme")).Click += (s, e) => Go("Aparencia");
            ((Button)Window.FindName("BtnUpdate")).Click += (s, e) => InstallUpdate();
            Window.Loaded += (s, e) =>
            {
                navs["Visao"].IsChecked = true;
                CheckUpdate(true);
                Task.Run(() => GameMode.RefreshWatcherIfOld());
            };
        }

        // ---------------------------------------------------------- componentes
        static Brush B(string hex) { return (Brush)new BrushConverter().ConvertFromString(hex); }

        static TextBlock Text(string t, double size, string color, bool bold = false)
        {
            return new TextBlock { Text = t, FontSize = size, Foreground = B(color), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        }

        bool pendingClear;
        double savedOffset;

        void Add(UIElement e)
        {
            if (pendingClear)
            {
                pendingClear = false;
                content.Children.Clear();
                double off = savedOffset;
                Window.Dispatcher.BeginInvoke(new Action(() => scroll.ScrollToVerticalOffset(off)), System.Windows.Threading.DispatcherPriority.Loaded);
            }
            content.Children.Add(e);
        }

        static int ToBgr(string hex)
        {
            var c = C(hex);
            return c.R | (c.G << 8) | (c.B << 16);
        }

        void ApplyCaption() { try { if (hwnd != IntPtr.Zero) Native.Caption(hwnd, ToBgr(theme.Bg1)); } catch { } }

        void ApplyTheme(Theme t)
        {
            theme = t;
            Cor.Accent = t.Accent; Cor.Card = t.Card; Cor.CardHover = t.Hover; Cor.Track = t.Track;
            Cor.Inner = t.Inner; Cor.Sub = t.Sub; Cor.Border = t.Track;
            var r = Window.Resources;
            r["AccentColor"] = C(t.Accent);
            r["AccentGrad"] = Grad(t.A, t.B2);
            r["BgGrad"] = Grad(t.Bg1, t.Bg2);
            r["SideBrush"] = B(t.Side); r["CardBrush"] = B(t.Card); r["HoverBrush"] = B(t.Hover); r["TrackBrush"] = B(t.Track);
            r["GhostBrush"] = B(t.Ghost); r["SubBrush"] = B(t.Sub); r["MutedBrush"] = B(t.Muted);
            ApplyCaption();
        }

        static DoubleAnimation Anim(double to, int ms = 200)
        {
            return new DoubleAnimation(to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } };
        }

        void Section(string t)
        {
            var x = Text(t, 13, Cor.Sub, true);
            x.Margin = new Thickness(2, 16, 0, 8);
            Add(x);
        }

        Button Btn(string text, Action onClick, bool ghost = false)
        {
            var b = new Button { Content = text, Style = (Style)Window.FindResource(ghost ? "BtnGhost" : "Btn") };
            b.Click += (s, e) => onClick();
            return b;
        }

        CheckBox Toggle(bool state, Action<bool> onClick)
        {
            var t = new CheckBox { Style = (Style)Window.FindResource("Toggle"), IsChecked = state };
            t.Click += (s, e) => onClick(t.IsChecked == true);
            return t;
        }

        static Color C(string hex) { return (Color)ColorConverter.ConvertFromString(hex); }
        static Brush Grad(string a, string b) { return new LinearGradientBrush(C(a), C(b), new Point(0, 0), new Point(1, 1)); }
        static Brush Tint(string hex) { return B("#2A" + hex.Substring(1)); }

        static TextBlock Icon(string glyph, double size, string color)
        {
            return new TextBlock { Text = glyph, FontFamily = IconFont, FontSize = size, Foreground = B(color), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        }

        static Border IconSquare(string glyph, string color, double size = 32)
        {
            return new Border { Width = size, Height = size, CornerRadius = new CornerRadius(size * 0.3), Background = Tint(color), Child = Icon(glyph, size * 0.4, color) };
        }

        static string GlyphFor(string color)
        {
            if (color == Cor.Green) return "\uE73E";
            if (color == Cor.Yellow) return "\uE7BA";
            if (color == Cor.Red) return "\uE783";
            if (color == Cor.Accent) return "\uE945";
            return "\uE946";
        }

        static Border Badge(string text, string color)
        {
            return new Border
            {
                Background = Tint(color), CornerRadius = new CornerRadius(7), Padding = new Thickness(7, 2, 7, 3),
                HorizontalAlignment = HorizontalAlignment.Left,
                Child = new TextBlock { Text = text, FontSize = 10.5, FontWeight = FontWeights.SemiBold, Foreground = B(color) }
            };
        }

        static FrameworkElement Progress(double f, Brush fill)
        {
            f = Math.Max(0, Math.Min(1, f));
            var g = new Grid { Height = 6 };
            g.Children.Add(new Border { Background = B(Cor.Track), CornerRadius = new CornerRadius(3) });
            var inner = new Grid();
            inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(f, 0.0001), GridUnitType.Star) });
            inner.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(1 - f, 0.0001), GridUnitType.Star) });
            var bar = new Border { Background = fill, CornerRadius = new CornerRadius(3) };
            if (f <= 0) bar.Visibility = Visibility.Collapsed;
            inner.Children.Add(bar);
            g.Children.Add(inner);
            return g;
        }

        static UIElement Arc(double cx, double cy, double r, double f, Brush br, double thick)
        {
            if (f >= 0.999)
            {
                var e = new Ellipse { Width = r * 2, Height = r * 2, Stroke = br, StrokeThickness = thick };
                Canvas.SetLeft(e, cx - r); Canvas.SetTop(e, cy - r);
                return e;
            }
            double a0 = -Math.PI / 2, a1 = a0 + 2 * Math.PI * f;
            var fig = new PathFigure { StartPoint = new Point(cx + r * Math.Cos(a0), cy + r * Math.Sin(a0)) };
            fig.Segments.Add(new ArcSegment(new Point(cx + r * Math.Cos(a1), cy + r * Math.Sin(a1)), new Size(r, r), 0, f > 0.5, SweepDirection.Clockwise, true));
            var geo = new PathGeometry(); geo.Figures.Add(fig);
            return new Path { Data = geo, Stroke = br, StrokeThickness = thick, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        }

        static FrameworkElement Rings(double[] fr, Brush[] brushes)
        {
            var c = new Canvas { Width = 112, Height = 112 };
            double[] radii = { 51, 39, 27 };
            for (int i = 0; i < 3; i++)
            {
                var t = new Ellipse { Width = radii[i] * 2, Height = radii[i] * 2, Stroke = B(Cor.Track), StrokeThickness = 7 };
                Canvas.SetLeft(t, 56 - radii[i]); Canvas.SetTop(t, 56 - radii[i]);
                c.Children.Add(t);
                if (fr[i] > 0) c.Children.Add(Arc(56, 56, radii[i], fr[i], brushes[i], 7));
            }
            return c;
        }

        // Cartão clicável para o painel (Visão geral)
        Border Tile(Brush bg, string page, UIElement child, double height = 0)
        {
            var b = new Border { Background = bg, CornerRadius = new CornerRadius(16), Padding = new Thickness(16), Margin = new Thickness(0, 0, 10, 10), Child = child };
            if (height > 0) b.Height = height;
            var tt = new TranslateTransform();
            b.RenderTransform = tt;
            var glow = new DropShadowEffect { Color = C(Cor.Accent), BlurRadius = 28, ShadowDepth = 0, Opacity = 0 };
            b.Effect = glow;
            bool solid = bg is SolidColorBrush;
            var normal = bg;
            b.MouseEnter += (s, e) =>
            {
                tt.BeginAnimation(TranslateTransform.YProperty, Anim(-4));
                glow.BeginAnimation(DropShadowEffect.OpacityProperty, Anim(0.35));
                if (solid) b.Background = B(Cor.CardHover);
            };
            b.MouseLeave += (s, e) =>
            {
                tt.BeginAnimation(TranslateTransform.YProperty, Anim(0, 260));
                glow.BeginAnimation(DropShadowEffect.OpacityProperty, Anim(0, 260));
                b.Background = normal;
            };
            if (page != null)
            {
                b.Cursor = Cursors.Hand;
                b.MouseLeftButtonUp += (s, e) => Go(page);
            }
            return b;
        }

        Border Card(string title, string desc, string color, string status, FrameworkElement control, FrameworkElement extra = null, Border badge = null)
        {
            var border = new Border
            {
                Background = B(Cor.Card), CornerRadius = new CornerRadius(14),
                Padding = new Thickness(14, 11, 14, 11), Margin = new Thickness(0, 0, 0, 7)
            };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var ic = IconSquare(GlyphFor(color), color);
            ic.VerticalAlignment = VerticalAlignment.Top;
            ic.Margin = new Thickness(0, 0, 12, 0);
            g.Children.Add(ic);

            var sp = new StackPanel();
            Grid.SetColumn(sp, 1);
            if (badge == null) sp.Children.Add(Text(title, 13.5, Cor.Text, true));
            else
            {
                var tr = new WrapPanel();
                var tt = Text(title, 13.5, Cor.Text, true); tt.TextWrapping = TextWrapping.NoWrap; tt.Margin = new Thickness(0, 0, 8, 2);
                tr.Children.Add(tt);
                badge.VerticalAlignment = VerticalAlignment.Center;
                tr.Children.Add(badge);
                sp.Children.Add(tr);
            }
            if (!string.IsNullOrEmpty(desc)) { var d = Text(desc, 12, Cor.Sub); d.Margin = new Thickness(0, 2, 0, 0); sp.Children.Add(d); }
            if (!string.IsNullOrEmpty(status)) { var st = Text(status, 11.5, color); st.Margin = new Thickness(0, 5, 0, 0); sp.Children.Add(st); }
            if (extra != null) { extra.Margin = new Thickness(0, 9, 0, 0); sp.Children.Add(extra); }
            g.Children.Add(sp);

            if (control != null)
            {
                control.Margin = new Thickness(14, 0, 0, 0);
                control.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(control, 2);
                g.Children.Add(control);
            }
            border.Child = g;
            border.MouseEnter += (s, e) => border.Background = B(Cor.CardHover);
            border.MouseLeave += (s, e) => border.Background = B(Cor.Card);
            return border;
        }

        static string[] RecStatus(bool cur, bool rec)
        {
            string estado = cur ? "Ligado" : "Desligado";
            string r = rec ? "ligado" : "desligado";
            return new[] { cur == rec ? Cor.Green : Cor.Yellow, estado + "  •  recomendado: " + r };
        }

        void Status(string msg, bool err = false)
        {
            Log.Write(msg);
            statusTb.Text = msg;
            statusTb.Foreground = B(err ? Cor.Red : Cor.Text);
            statusDot.Fill = B(err ? Cor.Red : Cor.Green);
        }

        void Go(string page) { navs[page].IsChecked = true; }

        void Show(string name)
        {
            bool changed = name != current;
            double offset = scroll.VerticalOffset;
            current = name;
            version++;
            var p = pages[name];
            titleTb.Text = p.Title; subTb.Text = p.Sub;
            UpdateChip();
            if (changed) { pendingClear = false; content.Children.Clear(); }
            else { pendingClear = true; savedOffset = offset; }
            try { p.Build(); }
            catch (Exception ex) { Status("Erro ao montar a página: " + ex.Message, true); }
            if (changed)
            {
                scroll.ScrollToTop();
                var tr = new TranslateTransform(0, 16);
                content.RenderTransform = tr;
                content.Opacity = 0;
                content.BeginAnimation(UIElement.OpacityProperty, Anim(1, 260));
                tr.BeginAnimation(TranslateTransform.YProperty, Anim(0, 320));
            }
            else if (!pendingClear) { scroll.UpdateLayout(); scroll.ScrollToVerticalOffset(offset); }
        }

        void Refresh() { Show(current); }

        void Loading(string what)
        {
            if (pendingClear) return;     // atualizando a mesma página: mantém o conteúdo antigo até o novo ficar pronto
            var t = Text(what, 13, Cor.Sub);
            t.Margin = new Thickness(2, 10, 0, 0);
            Add(t);
        }

        // ---------------------------------------------------------- ajustes
        static string RecColor(string rec)
        {
            if (rec == Recs.Sim) return Cor.Green;
            if (rec == Recs.Leia) return Cor.Yellow;
            if (rec == Recs.Nao) return Cor.Red;
            return Cor.Blue;
        }

        // estado calculado fora da tela (para não travar): [0] = funciona neste PC, [1] = aplicado
        static Dictionary<string, bool[]> States(IEnumerable<Setting> list)
        {
            var d = new Dictionary<string, bool[]>();
            foreach (var x in list) { bool sup = x.IsSupported(); d[x.Id] = new[] { sup, sup && x.IsOn() }; }
            return d;
        }

        Border SettingCard(Setting s, Dictionary<string, bool[]> states)
        {
            bool[] st;
            if (states == null || !states.TryGetValue(s.Id, out st)) { bool sp = s.IsSupported(); st = new[] { sp, sp && s.IsOn() }; }
            bool sup = st[0], cur = st[1];
            string color = !sup ? Cor.Gray : cur ? Cor.Green : (s.Rec == Recs.Sim ? Cor.Yellow : Cor.Gray);
            string txt = !sup ? "Não disponível neste PC" : (cur ? "Aplicado" : "Não aplicado") + (s.Restart ? "  •  precisa reiniciar para valer" : "");
            FrameworkElement ctrl = sup ? ToggleFor(s, cur) : null;
            return Card(s.Title, s.Desc, color, txt, ctrl, Explain(s), Badge(s.Rec, RecColor(s.Rec)));
        }

        CheckBox ToggleFor(Setting s, bool cur)
        {
            return Toggle(cur, on =>
            {
                if (on && s.Risky)
                {
                    var r = MessageBox.Show(s.Title + "\n\n" + s.Rec.ToUpperInvariant() + ": " + s.Cuidado + "\n\nAplicar mesmo assim?", AppInfo.Nome,
                                            MessageBoxButton.YesNo, s.Rec == Recs.Nao ? MessageBoxImage.Warning : MessageBoxImage.Question);
                    if (r != MessageBoxResult.Yes) { Refresh(); return; }
                }
                RunSet(s, on);
                Refresh();
            });
        }

        // ---------- lista de ajustes (estilo lista, com explicação que abre ao clicar)
        readonly HashSet<string> expanded = new HashSet<string>();

        static readonly Dictionary<string, string> Glyphs = new Dictionary<string, string>
        {
            { "il_timer", "\uE823" }, { "il_bcd_clock", "\uE823" }, { "il_dyntick", "\uE823" },
            { "il_overlay", "\uE945" }, { "il_plan", "\uE945" }, { "il_idle", "\uE945" }, { "il_cstate", "\uE945" },
            { "il_hags", "\uE7F4" }, { "il_windowed", "\uE7F4" }, { "il_mpo", "\uE7F4" }, { "il_affinity", "\uE7F4" },
            { "il_mmcss", "\uE950" }, { "il_priosep", "\uE950" }, { "il_compress", "\uE950" }, { "il_msi", "\uE950" }, { "il_mitig", "\uE950" },
            { "il_mouse", "\uE962" }, { "il_kbd", "\uE765" },
            { "il_delivery", "\uE839" }, { "il_nagle", "\uE839" }, { "il_nicpower", "\uE839" }, { "il_ndu", "\uE839" }, { "il_wifi", "\uE701" },
            { "il_audio", "\uE767" }, { "il_codec", "\uE767" },
            { "il_hvci", "\uEA18" }, { "il_vmp", "\uEA18" }
        };

        static string GlyphOf(Setting s)
        {
            string g;
            if (Glyphs.TryGetValue(s.Id, out g)) return g;
            switch (s.Grupo)
            {
                case "Jogos": return "\uE7FC";
                case "Desempenho": return "\uE9D9";
                case "Energia": return "\uE945";
                case "Privacidade": return "\uE72E";
                case "Interface": return "\uE790";
                case "Programas": return "\uE71D";
            }
            return "\uE713";
        }

        FrameworkElement SettingsList(List<Setting> items, Dictionary<string, bool[]> st)
        {
            var box = new Border { Background = B(Cor.Card), CornerRadius = new CornerRadius(14), Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(4) };
            var sp = new StackPanel();
            for (int i = 0; i < items.Count; i++)
            {
                if (i > 0) sp.Children.Add(new Border { Height = 1, Background = B(Cor.Track), Margin = new Thickness(54, 0, 12, 0), Opacity = 0.55 });
                sp.Children.Add(SettingRow(items[i], st));
            }
            box.Child = sp;
            return box;
        }

        FrameworkElement SettingRow(Setting s, Dictionary<string, bool[]> states)
        {
            bool[] stt;
            if (states == null || !states.TryGetValue(s.Id, out stt)) { bool sp0 = s.IsSupported(); stt = new[] { sp0, sp0 && s.IsOn() }; }
            bool sup = stt[0], cur = stt[1];
            bool open = expanded.Contains(s.Id);

            var row = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(10, 8, 10, 8), Background = Brushes.Transparent, Cursor = Cursors.Hand };
            var v = new StackPanel();
            var g = new Grid();
            foreach (var w in new[] { GridLength.Auto, new GridLength(1, GridUnitType.Star), GridLength.Auto, GridLength.Auto, GridLength.Auto })
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = w });

            var ic = IconSquare(GlyphOf(s), RecColor(s.Rec), 30);
            ic.Margin = new Thickness(0, 0, 12, 0);
            ic.VerticalAlignment = VerticalAlignment.Center;
            g.Children.Add(ic);

            var txt = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var tr = new WrapPanel();
            var tt = Text(s.Title, 13, Cor.Text, true); tt.TextWrapping = TextWrapping.NoWrap; tt.Margin = new Thickness(0, 0, 8, 1);
            tr.Children.Add(tt);
            var bd = Badge(s.Rec, RecColor(s.Rec)); bd.VerticalAlignment = VerticalAlignment.Center;
            tr.Children.Add(bd);
            if (s.Restart)
            {
                var rs = Icon("\uE72C", 11, Cor.Sub); rs.Margin = new Thickness(6, 0, 0, 0); rs.ToolTip = "Precisa reiniciar o PC para valer";
                tr.Children.Add(rs);
            }
            txt.Children.Add(tr);
            var desc = Text(s.Desc, 11.5, Cor.Sub);
            desc.TextWrapping = open ? TextWrapping.Wrap : TextWrapping.NoWrap;
            desc.TextTrimming = TextTrimming.CharacterEllipsis;
            txt.Children.Add(desc);
            Grid.SetColumn(txt, 1);
            g.Children.Add(txt);

            var chip = Badge(!sup ? "Indisponível" : cur ? "Aplicado" : "Não aplicado", !sup ? Cor.Gray : cur ? Cor.Green : Cor.Gray);
            chip.Margin = new Thickness(12, 0, 6, 0); chip.VerticalAlignment = VerticalAlignment.Center;
            Grid.SetColumn(chip, 2);
            g.Children.Add(chip);

            var chev = Icon(open ? "\uE70E" : "\uE70D", 10, Cor.Sub);
            chev.Margin = new Thickness(4, 0, 10, 0); chev.ToolTip = "Ver explicação";
            Grid.SetColumn(chev, 3);
            g.Children.Add(chev);

            if (sup)
            {
                var tg = ToggleFor(s, cur);
                tg.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(tg, 4);
                g.Children.Add(tg);
            }
            v.Children.Add(g);

            var ex = Explain(s);
            if (ex != null)
            {
                ex.Margin = new Thickness(42, 8, 0, 2);
                ex.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
                v.Children.Add(ex);
            }
            row.Child = v;

            row.MouseEnter += (o, e) => row.Background = B(Cor.CardHover);
            row.MouseLeave += (o, e) => row.Background = Brushes.Transparent;
            row.MouseLeftButtonUp += (o, e) =>
            {
                if (ex == null) return;
                bool now = ex.Visibility != Visibility.Visible;
                ex.Visibility = now ? Visibility.Visible : Visibility.Collapsed;
                chev.Text = now ? "\uE70E" : "\uE70D";
                desc.TextWrapping = now ? TextWrapping.Wrap : TextWrapping.NoWrap;
                if (now) expanded.Add(s.Id); else expanded.Remove(s.Id);
            };
            return row;
        }

        // seletor de perfis em abas
        FrameworkElement ProfileTabs(string tab, Dictionary<string, bool[]> st)
        {
            var box = new Border { Background = B(Cor.Card), CornerRadius = new CornerRadius(14), Padding = new Thickness(4), Margin = new Thickness(0, 0, 0, 10) };
            var grid = new UniformGrid { Columns = Niveis.Length };
            string[] glyphs = { "\uEA18", "\uEC4A", "\uE945" };
            for (int i = 0; i < Niveis.Length; i++)
            {
                string nv = Niveis[i];
                var items = Tweaks.All.Where(x => x.Page == "InputLag" && x.Nivel == nv && x.Rec != Recs.Nao && st[x.Id][0]).ToList();
                int ok = items.Count(x => st[x.Id][1]);
                bool sel = nv == tab;
                var b = new Border { CornerRadius = new CornerRadius(11), Padding = new Thickness(12, 8, 12, 8), Cursor = Cursors.Hand,
                                     Background = sel ? (Brush)Window.FindResource("AccentGrad") : Brushes.Transparent };
                var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
                var ic = Icon(glyphs[i], 15, sel ? "#FFFFFF" : Cor.Sub); ic.Margin = new Thickness(0, 0, 10, 0);
                sp.Children.Add(ic);
                var t = new StackPanel();
                t.Children.Add(Text(nv, 13, sel ? "#FFFFFF" : Cor.Text, true));
                t.Children.Add(Text(ok + " de " + items.Count + " aplicados", 11, sel ? "#E9E6FF" : Cor.Sub));
                sp.Children.Add(t);
                b.Child = sp;
                if (!sel)
                {
                    b.MouseEnter += (o, e) => b.Background = B(Cor.CardHover);
                    b.MouseLeave += (o, e) => b.Background = Brushes.Transparent;
                }
                b.MouseLeftButtonUp += (o, e) => { ilTab = nv; Show("InputLag"); };
                grid.Children.Add(b);
            }
            box.Child = grid;
            return box;
        }

        bool RunSet(Setting s, bool on)
        {
            try
            {
                Window.Cursor = Cursors.Wait;
                s.Set(on);
                Status(s.Title + ": " + (on ? "aplicado" : "desfeito") + (s.Restart ? ". Reinicie o PC para valer." : "."));
                return true;
            }
            catch (Exception ex) { Status("Erro em '" + s.Title + "': " + ex.Message, true); return false; }
            finally { Window.Cursor = null; Sys.ClearCache(); }
        }

        // legenda dos selos
        void Legend()
        {
            var w = new WrapPanel { Margin = new Thickness(2, 4, 0, 4) };
            string[][] items =
            {
                new[] { Recs.Sim, "vale para quase todo mundo" },
                new[] { Recs.Opc, "depende do seu uso" },
                new[] { Recs.Leia, "tem efeito colateral; leia o aviso" },
                new[] { Recs.Nao, "risco maior que o ganho; nunca entra em perfil" }
            };
            foreach (var it in items)
            {
                var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 18, 8) };
                sp.Children.Add(Badge(it[0], RecColor(it[0])));
                var t = Text(it[1], 12, Cor.Sub); t.Margin = new Thickness(8, 0, 0, 0); t.VerticalAlignment = VerticalAlignment.Center;
                sp.Children.Add(t);
                w.Children.Add(sp);
            }
            Add(w);
        }

        // Bloco "Por que ajuda" / "Atenção" embaixo de cada ajuste
        FrameworkElement Explain(Setting s)
        {
            if (string.IsNullOrEmpty(s.PorQue) && string.IsNullOrEmpty(s.Cuidado)) return null;
            var box = new Border
            {
                Background = B(Cor.Inner), BorderThickness = new Thickness(0),
                CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 8, 10, 8)
            };
            var sp = new StackPanel();
            if (!string.IsNullOrEmpty(s.PorQue)) sp.Children.Add(Labeled("Por que ajuda:  ", s.PorQue, Cor.Green));
            if (!string.IsNullOrEmpty(s.Cuidado))
            {
                var c = Labeled("Atenção:  ", s.Cuidado, Cor.Yellow);
                c.Margin = new Thickness(0, 5, 0, 0);
                sp.Children.Add(c);
            }
            box.Child = sp;
            return box;
        }

        static TextBlock Labeled(string label, string text, string color)
        {
            var t = new TextBlock { FontSize = 12, TextWrapping = TextWrapping.Wrap, Foreground = B("#B4BACB") };
            t.Inlines.Add(new Run(label) { Foreground = B(color), FontWeight = FontWeights.SemiBold });
            t.Inlines.Add(new Run(text));
            return t;
        }

        // ---------------------------------------------------------- páginas
        void UpdateChip()
        {
            bool on = GameMode.Load().Ativo;
            chipText.Text = on ? (GameMode.IsRunning() ? "Ligado e ativo" : "Ligado") : "Desligado";
            chipText.Foreground = B(on ? Cor.Green : Cor.Sub);
            chipIcon.Background = on ? (Brush)Window.FindResource("AccentGrad") : B(Cor.Track);
        }

        static string FirstName()
        {
            string n = Environment.UserName ?? "";
            n = n.Split(' ', '.', '_')[0];
            return n.Length == 0 ? "jogador" : char.ToUpper(n[0]) + n.Substring(1);
        }

        static Grid Cols(int n)
        {
            var g = new Grid();
            for (int i = 0; i < n; i++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            return g;
        }

        static void Put(Grid g, UIElement e, int col) { Grid.SetColumn(e, col); g.Children.Add(e); }

        async void BuildVisao()
        {
            int ver = version;
            Loading("Analisando o PC...");
            int[] okc = new int[3], tot = new int[3];
            List<StartupItem> items = null;
            await Task.Run(() =>
            {
                for (int k = 0; k < 3; k++)
                {
                    string nv = Niveis[k];
                    var lst = Tweaks.All.Where(x => x.Page == "InputLag" && x.Nivel == nv && x.Rec != Recs.Nao && x.IsSupported()).ToList();
                    tot[k] = lst.Count; okc[k] = lst.Count(x => x.IsOn());
                }
                items = Startup.List();
            });
            if (ver != version) return;
            content.Children.Clear();

            // Saudação
            var hello = new StackPanel { Margin = new Thickness(2, 0, 0, 14) };
            hello.Children.Add(Text("Olá,", 17, Cor.Sub));
            var name = new TextBlock { FontSize = 28, FontWeight = FontWeights.Bold, Foreground = B(Cor.Text), FontFamily = new FontFamily("Segoe UI Variable Display, Segoe UI") };
            name.Inlines.Add(new Run(AppInfo.Autor + " "));
            name.Inlines.Add(new Run("\uE945") { FontFamily = IconFont, FontSize = 21, Foreground = Grad("#F59E0B", "#EC4899") });
            hello.Children.Add(name);
            Add(hello);

            if (!restoreDone)
                Add(Card("Antes de mudar algo, crie um ponto de restauração", "Se alguma mudança não ficar do seu gosto, dá para voltar o Windows exatamente para como estava.", Cor.Accent, null, Btn("Criar agora", CreateRestorePoint)));

            // Linha 1: Modo Jogo, Otimização, Disco
            var row = Cols(3);

            var cfg = GameMode.Load();
            bool mjOn = cfg.Ativo;
            var mj = new Grid();
            mj.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            mj.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            mj.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            var top = new DockPanel();
            var more = Icon("\uE712", 16, "#FFFFFF"); DockPanel.SetDock(more, Dock.Right); top.Children.Add(more);
            top.Children.Add(Text("Modo Jogo", 16, "#FFFFFF", true));
            mj.Children.Add(top);
            var mjDesc = Text("Prioridade alta e energia no máximo sempre que um jogo abre.", 12.5, "#E6E9FF");
            mjDesc.Margin = new Thickness(0, 8, 0, 0); Grid.SetRow(mjDesc, 1); mj.Children.Add(mjDesc);
            var bottom = new DockPanel(); Grid.SetRow(bottom, 2);
            var count = Text(GameMode.AllGames(cfg).Count + " jogos", 12.5, "#E6E9FF"); DockPanel.SetDock(count, Dock.Right); count.VerticalAlignment = VerticalAlignment.Center;
            bottom.Children.Add(count);
            var pill = new Border { Background = B(mjOn ? "#3334D399" : "#33FFFFFF"), CornerRadius = new CornerRadius(10), Padding = new Thickness(12, 4, 12, 5), HorizontalAlignment = HorizontalAlignment.Left,
                                    Child = new TextBlock { Text = mjOn ? "LIGADO" : "DESLIGADO", FontSize = 10.5, FontWeight = FontWeights.Bold, Foreground = B(mjOn ? "#A7F3D0" : "#FFFFFF") } };
            bottom.Children.Add(pill);
            mj.Children.Add(bottom);
            Put(row, Tile(Grad(theme.A, theme.B2), "ModoJogo", mj, 160), 0);

            // anéis por perfil
            var fr = new double[3]; var legend = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(18, 0, 0, 0) };
            string[] ringColors = { Cor.Accent, Cor.Pink, Cor.Blue };
            for (int i = 0; i < 3; i++)
            {
                string nivel = Niveis[i];
                int ok = okc[i], total = tot[i];
                fr[i] = total == 0 ? 0 : ok / (double)total;
                var item = new StackPanel { Margin = new Thickness(0, 0, 0, 8) };
                var head = new StackPanel { Orientation = Orientation.Horizontal };
                head.Children.Add(new Border { Width = 9, Height = 9, CornerRadius = new CornerRadius(3), Background = B(ringColors[i]), Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center });
                head.Children.Add(Text(nivel, 13, Cor.Text));
                item.Children.Add(head);
                var pct = Text(ok + " de " + total, 11.5, Cor.Sub); pct.Margin = new Thickness(17, 1, 0, 0);
                item.Children.Add(pct);
                legend.Children.Add(item);
            }
            var ringsRow = new StackPanel { Orientation = Orientation.Horizontal };
            ringsRow.Children.Add(Rings(fr, new Brush[] { Grad(theme.A, theme.B2), Grad("#DB2777", "#F472B6"), Grad("#2563EB", "#60A5FA") }));
            ringsRow.Children.Add(legend);
            Put(row, Tile(B(Cor.Card), "InputLag", ringsRow, 160), 1);

            // disco do sistema
            var sys = System.IO.DriveInfo.GetDrives().FirstOrDefault(dr => dr.IsReady && dr.DriveType == System.IO.DriveType.Fixed &&
                         dr.Name.StartsWith(Environment.GetEnvironmentVariable("SystemDrive") ?? "C:", StringComparison.OrdinalIgnoreCase));
            var disk = new StackPanel();
            var dh = new DockPanel();
            var dIc = IconSquare("\uEDA2", Cor.Blue, 36); DockPanel.SetDock(dIc, Dock.Right); dh.Children.Add(dIc);
            dh.Children.Add(Text("Disco " + (sys != null ? sys.Name.TrimEnd('\\') : ""), 15, Cor.Text, true));
            disk.Children.Add(dh);
            if (sys != null)
            {
                double free = sys.TotalFreeSpace / (double)sys.TotalSize;
                var big = Text(Math.Round(free * 100) + "% livre", 22, Cor.Text, true); big.Margin = new Thickness(0, 10, 0, 2);
                disk.Children.Add(big);
                disk.Children.Add(Text(Util.Fmt(sys.TotalFreeSpace) + " de " + Util.Fmt(sys.TotalSize), 12.5, Cor.Sub));
                var pr = Progress(1 - free, free < 0.15 ? Grad("#DB2777", "#F87171") : Grad("#2563EB", "#60A5FA")); pr.Margin = new Thickness(0, 10, 0, 0);
                disk.Children.Add(pr);
            }
            Put(row, Tile(B(Cor.Card), "Limpeza", disk, 160), 2);
            Add(row);

            // Linha 2: perfis
            Section("Perfis de otimização");
            var row2 = Cols(3);
            string[] icons = { "\uE83D", "\uEC4A", "\uE945" };
            Brush[] bars = { Grad(theme.A, theme.B2), Grad("#DB2777", "#F472B6"), Grad("#2563EB", "#60A5FA") };
            for (int i = 0; i < 3; i++)
            {
                string nivel = Niveis[i];
                int ok = okc[i], total = tot[i];
                var sp = new StackPanel();
                var h = new DockPanel();
                var ic = IconSquare(icons[i], ringColors[i], 38); DockPanel.SetDock(ic, Dock.Left); ic.Margin = new Thickness(0, 0, 12, 0); h.Children.Add(ic);
                var tt = Text("Perfil " + nivel, 15, Cor.Text, true); tt.VerticalAlignment = VerticalAlignment.Center; h.Children.Add(tt);
                sp.Children.Add(h);
                var d = Text(DescNivel(nivel), 11.5, Cor.Sub); d.Margin = new Thickness(0, 8, 0, 10); d.Height = 44;
                sp.Children.Add(d);
                var pr = new DockPanel();
                var n = Text(ok + "/" + total, 11.5, Cor.Sub); n.Margin = new Thickness(12, -5, 0, 0); DockPanel.SetDock(n, Dock.Right); pr.Children.Add(n);
                pr.Children.Add(Progress(total == 0 ? 0 : ok / (double)total, bars[i]));
                sp.Children.Add(pr);
                var tile = Tile(B(Cor.Card), null, sp);
                tile.Cursor = Cursors.Hand;
                tile.MouseLeftButtonUp += (s2, e2) => { ilTab = nivel; Go("InputLag"); };
                Put(row2, tile, i);
            }
            Add(row2);

            // Linha 3: monitores e inicialização
            Section("Para ficar de olho");
            var row3 = Cols(2);
            var mons = Native.ListMonitors();
            bool low = mons.Any(m => m.Hz < m.MaxHz);
            var mp = new DockPanel();
            var mic = IconSquare("\uE7F4", low ? Cor.Yellow : Cor.Green, 44); mic.Margin = new Thickness(0, 0, 16, 0); DockPanel.SetDock(mic, Dock.Left); mp.Children.Add(mic);
            var ms = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            ms.Children.Add(Text("Monitores", 15, Cor.Text, true));
            ms.Children.Add(Text(string.Join("   •   ", mons.Select(m => m.Hz + " Hz de " + m.MaxHz)) + (low ? "   •   dá para subir" : "   •   tudo no máximo"), 12.5, low ? Cor.Yellow : Cor.Sub));
            mp.Children.Add(ms);
            Put(row3, Tile(B(Cor.Card), "Tela", mp), 0);

            int on = items.Count(it => it.Enabled);
            var ip = new DockPanel();
            var iic = IconSquare("\uE7E8", on > 10 ? Cor.Yellow : Cor.Green, 44); iic.Margin = new Thickness(0, 0, 16, 0); DockPanel.SetDock(iic, Dock.Left); ip.Children.Add(iic);
            var isp = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            isp.Children.Add(Text("Inicialização", 15, Cor.Text, true));
            isp.Children.Add(Text(on + " de " + items.Count + " programas abrem com o Windows" + (on > 10 ? "   •   vale revisar" : ""), 12.5, on > 10 ? Cor.Yellow : Cor.Sub));
            ip.Children.Add(isp);
            Put(row3, Tile(B(Cor.Card), "Inicializacao", ip), 1);
            Add(row3);
        }

        static readonly string[] Niveis = Tweaks.Niveis;
        string ilTab = "Seguro";

        static string DescNivel(string n)
        {
            if (n == "Seguro") return "Vale para qualquer PC, inclusive notebook. Não tira nenhuma proteção.";
            if (n == "Competitivo") return "Mais desempenho; gasta mais bateria e mexe em rede, áudio e memória.";
            return "Mexe em segurança e energia do processador. Leia cada aviso antes de ligar.";
        }

        async void BuildInputLag()
        {
            int ver = version;
            string tab = ilTab;
            int idx = Array.IndexOf(Niveis, tab);
            var list = Tweaks.All.Where(x => x.Page == "InputLag" && x.Nivel == tab).ToList();
            var perfil = Tweaks.All.Where(x => x.Page == "InputLag" && Array.IndexOf(Niveis, x.Nivel) <= idx).ToList();
            Loading("Lendo como o Windows está configurado...");
            Dictionary<string, bool[]> st = null;
            var allIl = Tweaks.All.Where(x => x.Page == "InputLag").ToList();
            await Task.Run(() => st = States(allIl));
            if (ver != version) return;
            content.Children.Clear();

            Add(ProfileTabs(tab, st));

            var pend = perfil.Where(x => x.Rec != Recs.Nao && st[x.Id][0] && !st[x.Id][1]).ToList();
            var applied = list.Where(x => st[x.Id][1]).ToList();
            var actions = new StackPanel { Orientation = Orientation.Horizontal };
            var ap = Btn(pend.Count > 0 ? "Aplicar perfil (" + pend.Count + ")" : "Perfil aplicado", () => ConfirmAndApply(pend, "Aplicar perfil " + tab));
            ap.IsEnabled = pend.Count > 0;
            ap.Margin = new Thickness(0, 0, 8, 0);
            actions.Children.Add(ap);
            var un = Btn("Desfazer (" + applied.Count + ")", () => UndoList(applied, "perfil " + tab), true);
            un.IsEnabled = applied.Count > 0;
            actions.Children.Add(un);
            var visible = list.Where(x => st[x.Id][0] && x.Rec != Recs.Nao).ToList();
            int okTab = visible.Count(x => st[x.Id][1]);
            var info = new StackPanel();
            info.Children.Add(Text(DescNivel(tab), 12, Cor.Sub));
            var bar = Progress(visible.Count == 0 ? 0 : okTab / (double)visible.Count, (Brush)Window.FindResource("AccentGrad"));
            bar.Margin = new Thickness(0, 8, 0, 0); bar.MaxWidth = 420; bar.HorizontalAlignment = HorizontalAlignment.Left; bar.Width = 420;
            info.Children.Add(bar);
            var note2 = Text("O perfil inclui os anteriores e nunca liga itens \"Não recomendado\". Clique numa linha para ver a explicação.", 11, Cor.Sub);
            note2.Margin = new Thickness(0, 6, 0, 0);
            info.Children.Add(note2);
            Add(Card("Perfil " + tab + "  ·  " + okTab + " de " + visible.Count, null, Cor.Accent, null, actions, info));
            Legend();

            Section("Ajustes do perfil " + tab);
            Add(SettingsList(list, st));

            if (tab == "Competitivo") PerGameSection(false);
            if (tab == "Extremo") PerGameSection(true);

            Section("Correções: voltam ao padrão do Windows");
            Add(Card("VRR no padrão do Windows", "Tira o ajuste de VRR em jogos em janela que outros otimizadores costumam mudar.", Cor.Gray, null,
                     Btn("Voltar ao padrão", () => { try { Fixes.VrrDefault(); Status("VRR voltou ao padrão do Windows."); } catch (Exception ex) { Status("Erro: " + ex.Message, true); } }, true)));
            Add(Card("Reparar serviços desligados por tweaks antigos", "Religa serviços do Windows (busca, atualização, áudio, Xbox e outros) que algum otimizador tenha desativado. Só mexe nos que estão desativados.", Cor.Gray, null,
                     Btn("Reparar", () =>
                     {
                         var f = Fixes.RepairServices();
                         Status(f.Count == 0 ? "Nenhum serviço estava desativado." : "Serviços religados: " + string.Join(", ", f) + ". Reinicie o PC.");
                     }, true)));
            Add(Card("Filas do mouse e teclado no padrão", "Volta o tamanho da fila do driver do mouse e do teclado para o padrão. Use se algum tweak antigo mexeu e o mouse está \"pulando\".", Cor.Gray, null,
                     Btn("Voltar ao padrão", () => { try { Fixes.QueuesDefault(); Status("Filas do mouse e teclado no padrão. Reinicie o PC."); } catch (Exception ex) { Status("Erro: " + ex.Message, true); } }, true)));
            var note = Text("Estas opções não otimizam nada: elas desfazem estragos de tweaks antigos ou de outros programas. Use só se tiver o problema descrito.", 12, Cor.Sub);
            note.Margin = new Thickness(2, 0, 0, 0);
            Add(note);
        }

        void PerGameSection(bool defender)
        {
            Section(defender ? "Pasta do jogo fora do Defender" : "Ajustes por jogo");
            var add = Btn("Adicionar jogo (.exe)", AddGame, true);
            string desc = defender
                ? "O Windows Defender deixa de examinar os arquivos da pasta do jogo, o que diminui uso de disco e processador ao carregar mapas."
                : "Escolha o .exe do jogo e ligue o que quiser: GPU dedicada (o notebook sempre usa a RTX nesse jogo), Prioridade alta (o jogo abre na frente na fila do processador) e Prioridade de rede (os pacotes do jogo saem marcados como urgentes).";
            string care = defender
                ? "Se um vírus entrar nessa pasta, o Defender não vai ver. Só use com jogos de lojas oficiais (Steam, Epic, Riot). Leia antes."
                : "Prioridade de rede só funciona se o seu roteador respeitar a marcação (muitos roteadores de casa ignoram). A prioridade alta o Modo Jogo já faz automaticamente.";
            var careBox = new Border { Background = B(Cor.Inner), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 10, 12, 10), Child = Labeled("Atenção:  ", care, Cor.Yellow) };
            Add(Card(defender ? "Exclusões do Defender" : "Seus jogos", desc, defender ? Cor.Yellow : Cor.Accent, null, add, careBox,
                     defender ? Badge(Recs.Leia, Cor.Yellow) : Badge(Recs.Opc, Cor.Blue)));

            string[] kinds = defender ? new[] { "def" } : new[] { "gpu", "prio", "net" };
            string[] names = defender ? new[] { "Fora do Defender" } : new[] { "GPU dedicada", "Prioridade alta", "Prioridade de rede" };
            foreach (var g in PerGame.List())
            {
                string exe = g;
                var row = new WrapPanel();
                for (int i = 0; i < kinds.Length; i++)
                {
                    string kind = kinds[i], label = names[i];
                    var cb = new CheckBox { Style = (Style)Window.FindResource("Check"), Content = label, IsChecked = PerGame.Get(exe, kind) };
                    cb.Click += (s, e) =>
                    {
                        bool on = cb.IsChecked == true;
                        if (on && kind == "def" &&
                            MessageBox.Show("Tirar a pasta deste jogo da verificação do Defender?\n\n" + System.IO.Path.GetDirectoryName(exe) + "\n\nSe um vírus entrar nela, o Defender não vai ver.", AppInfo.Nome,
                                            MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) { Refresh(); return; }
                        try
                        {
                            Window.Cursor = Cursors.Wait;
                            PerGame.Set(exe, kind, on);
                            Status(System.IO.Path.GetFileName(exe) + ": " + label + " " + (on ? "ligado." : "desligado."));
                        }
                        catch (Exception ex) { Status("Erro: " + ex.Message, true); }
                        finally { Window.Cursor = null; }
                        Refresh();
                    };
                    row.Children.Add(cb);
                }
                var rm = Btn("Remover", () =>
                {
                    Window.Cursor = Cursors.Wait;
                    PerGame.Remove(exe);
                    Window.Cursor = null;
                    Status(System.IO.Path.GetFileName(exe) + " removido e ajustes desfeitos.");
                    Refresh();
                }, true);
                Add(Card(System.IO.Path.GetFileNameWithoutExtension(exe), exe, Cor.Accent, null, rm, row));
            }
        }

        void AddGame()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Filter = "Jogos (*.exe)|*.exe", Title = "Escolha o .exe do jogo" };
            if (dlg.ShowDialog(Window) == true)
            {
                PerGame.Add(dlg.FileName);
                Status("Jogo adicionado: " + System.IO.Path.GetFileName(dlg.FileName) + ". Agora marque o que quer ligar.");
                Refresh();
            }
        }

        async void BuildWindows()
        {
            int ver = version;
            var all = Tweaks.All.Where(x => x.Page == "Windows").ToList();
            Loading("Lendo como o Windows está configurado...");
            Dictionary<string, bool[]> st = null;
            await Task.Run(() => st = States(all));
            if (ver != version) return;
            content.Children.Clear();

            var pend = all.Where(x => x.Rec == Recs.Sim && st[x.Id][0] && !st[x.Id][1]).ToList();
            var applied = all.Where(x => st[x.Id][1]).ToList();
            var actions = new WrapPanel();
            var ap = Btn("Aplicar recomendados (" + pend.Count + ")", () => ConfirmAndApply(pend, "Aplicar recomendados"));
            ap.Margin = new Thickness(0, 0, 8, 0);
            actions.Children.Add(ap);
            actions.Children.Add(Btn("Desfazer todos (" + applied.Count + ")", () => UndoList(applied, "aba Windows"), true));
            Add(Card("Ajustes do Windows", "Antes de aplicar, o app guarda o valor original de cada ajuste para o Desfazer voltar exatamente como estava. \"Aplicar recomendados\" só liga os itens com selo Recomendado.",
                     Cor.Accent, null, null, actions));
            Legend();

            foreach (var g in Tweaks.GruposWindows)
            {
                string grupo = g;
                var items = all.Where(x => x.Grupo == grupo).ToList();
                if (items.Count == 0) continue;
                Section(grupo + "  ·  " + items.Count(x => st[x.Id][1]) + " de " + items.Count + " aplicados");
                Add(SettingsList(items, st));
            }
        }

        void ConfirmAndApply(List<Setting> list, string title)
        {
            if (list.Count == 0) { Status("Nada para aplicar: já está tudo aplicado."); return; }
            var sb = new StringBuilder("Vai aplicar:\n\n");
            foreach (var x in list) sb.Append("  - " + x.Title + "  [" + x.Rec + "]\n");
            if (list.Any(x => x.Risky)) sb.Append("\nTem itens \"Leia antes\": leia o aviso deles na tela antes de continuar.\n");
            if (list.Any(x => x.Restart)) sb.Append("\nAlguns só valem depois de reiniciar o PC.\n");
            if (!restoreDone) sb.Append("\nDica: crie um ponto de restauração antes (botão no topo).\n");
            sb.Append("\nContinuar?");
            if (MessageBox.Show(sb.ToString(), title, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            RunMany(list, true, title);
        }

        void UndoList(List<Setting> list, string what)
        {
            if (list.Count == 0) { Status("Nada para desfazer em " + what + "."); return; }
            string msg = "Desfazer " + list.Count + " ajuste(s) em " + what + "?\n\nCada um volta para o valor que estava antes de você aplicar (ou para o padrão do Windows).";
            if (MessageBox.Show(msg, "Desfazer", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            RunMany(list, false, "Desfazer");
        }

        async void RunMany(List<Setting> list, bool on, string title)
        {
            Window.Cursor = Cursors.Wait;
            statusTb.Text = title + "...";
            int ok = 0; bool restart = false; var errs = new List<string>();
            await Task.Run(() =>
            {
                foreach (var x in list)
                {
                    try { x.Set(on); ok++; if (x.Restart) restart = true; }
                    catch (Exception ex) { errs.Add(x.Title + ": " + ex.Message); }
                }
            });
            Sys.ClearCache();
            Window.Cursor = null;
            foreach (var e in errs) Log.Write("Erro: " + e);
            Status(title + ": " + ok + " ajuste(s) " + (on ? "aplicado(s)" : "desfeito(s)") + (errs.Count > 0 ? ", " + errs.Count + " com erro (veja o histórico)" : "") +
                   (restart ? ". Reinicie o PC para valer tudo." : "."), errs.Count > 0);
            Refresh();
        }

        // ---------- atualização
        async void CheckUpdate(bool silent)
        {
            if (!silent) statusTb.Text = "Procurando atualização...";
            UpdateInfo info = null; string err = null;
            await Task.Run(() => { try { info = Updater.Latest(); } catch (Exception ex) { err = ex.Message; } });
            if (Updater.IsNewer(info))
            {
                update = info;
                ((TextBlock)Window.FindName("BtnUpdateText")).Text = "Atualizar para " + info.Ver;
                ((Button)Window.FindName("BtnUpdate")).Visibility = Visibility.Visible;
                Status("Nova versão disponível: " + info.Ver + ". Clique em Atualizar no topo.");
            }
            else if (!silent)
            {
                if (err != null) Status("Não consegui verificar a atualização: " + err, true);
                else Status("Você já está na versão mais nova (" + AppInfo.Versao + ").");
            }
        }

        async void InstallUpdate()
        {
            if (update == null) return;
            string notas = string.IsNullOrWhiteSpace(update.Notas) ? "" : "\n\nO que mudou:\n" + update.Notas;
            if (notas.Length > 900) notas = notas.Substring(0, 900) + "...";
            if (MessageBox.Show("Atualizar o " + AppInfo.Nome + " da versão " + AppInfo.Versao + " para " + update.Ver + "?" + notas + "\n\nO app fecha e abre de novo sozinho.",
                                AppInfo.Nome, MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            Window.Cursor = Cursors.Wait;
            statusTb.Text = "Baixando a versão " + update.Ver + "...";
            string err = null;
            var info = update;
            await Task.Run(() => { try { Updater.Install(info); } catch (Exception ex) { err = ex.Message; } });
            Window.Cursor = null;
            if (err != null) { Status("Não consegui atualizar: " + err, true); return; }
            Log.Write("Atualizando para a versão " + info.Ver + ".");
            Application.Current.Shutdown();
        }

        void BuildAparencia()
        {
            Section("Temas");
            int cols = 4, i = 0;
            Grid row = null;
            foreach (var th in Themes.All)
            {
                if (i % cols == 0) { row = Cols(cols); Add(row); }
                var t = th;
                bool sel = t.Nome == theme.Nome;

                var preview = new Border { Height = 96, CornerRadius = new CornerRadius(16), Background = Grad(t.Bg1, t.Bg2), Padding = new Thickness(14) };
                var pv = new StackPanel();
                pv.Children.Add(new Border { Width = 70, Height = 10, CornerRadius = new CornerRadius(5), Background = Grad(t.A, t.B2), HorizontalAlignment = HorizontalAlignment.Left });
                var mock = new Border { Height = 38, CornerRadius = new CornerRadius(10), Background = B(t.Card), Margin = new Thickness(0, 12, 0, 0), Padding = new Thickness(10, 0, 10, 0) };
                var mrow = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
                var sw = new Border { Width = 34, Height = 18, CornerRadius = new CornerRadius(9), Background = Grad(t.A, t.B2) };
                DockPanel.SetDock(sw, Dock.Right); mrow.Children.Add(sw);
                mrow.Children.Add(new Border { Width = 60, Height = 6, CornerRadius = new CornerRadius(3), Background = B(t.Track), HorizontalAlignment = HorizontalAlignment.Left });
                mock.Child = mrow;
                pv.Children.Add(mock);
                preview.Child = pv;

                var sp = new StackPanel();
                sp.Children.Add(preview);
                var nameRow = new DockPanel { Margin = new Thickness(2, 12, 0, 0) };
                if (sel) { var ck = Icon("\uE73E", 14, t.Accent); DockPanel.SetDock(ck, Dock.Right); nameRow.Children.Add(ck); }
                nameRow.Children.Add(Text(t.Nome, 14, Cor.Text, true));
                sp.Children.Add(nameRow);

                var tile = Tile(B(Cor.Card), null, sp);
                tile.Padding = new Thickness(14);
                tile.Cursor = Cursors.Hand;
                if (sel) { tile.BorderBrush = Grad(t.A, t.B2); tile.BorderThickness = new Thickness(2); }
                tile.MouseLeftButtonUp += (s, e) =>
                {
                    ApplyTheme(t);
                    Themes.Save(t);
                    Status("Tema " + t.Nome + " aplicado.");
                    Refresh();
                };
                Put(row, tile, i % cols);
                i++;
            }

            Section("Sobre");
            Add(Card(AppInfo.Nome + " " + AppInfo.Versao, "Criado por " + AppInfo.Autor + ". Otimizador de jogos para Windows: mostra o estado do PC e só muda o que você escolher.",
                     Cor.Accent, "Configurações e histórico ficam em " + Log.Dir, Btn("Verificar atualização", () => CheckUpdate(false), true)));
            Add(Card("Código e versões no GitHub", "github.com/" + AppInfo.Repo + "  •  cada atualização fica registrada lá, com o que mudou.", Cor.Gray, null,
                     Btn("Abrir", () => Util.Open("https://github.com/" + AppInfo.Repo + "/releases"), true)));
        }

        void BuildTela()
        {
            Section("Monitores");
            int i = 1;
            foreach (var m in Native.ListMonitors())
            {
                bool ok = m.Hz >= m.MaxHz;
                string txt = m.W + "x" + m.H + " a " + m.Hz + " Hz  •  máximo nessa resolução: " + m.MaxHz + " Hz";
                FrameworkElement ctrl;
                if (ok) ctrl = Text("No máximo", 13, Cor.Green, true);
                else
                {
                    var mon = m;
                    ctrl = Btn("Usar " + m.MaxHz + " Hz", () =>
                    {
                        int r = Native.SetHz(mon.Device, mon.MaxHz);
                        if (r == 0) Status("Monitor " + mon.Device + ": " + mon.Hz + " Hz → " + mon.MaxHz + " Hz.");
                        else Status("O Windows recusou mudar a taxa do monitor (código " + r + ").", true);
                        Refresh();
                    });
                }
                Add(Card("Monitor " + i + "  (" + m.Device.Replace(@"\\.\", "") + ")", "Se estiver abaixo do máximo, o jogo parece travado mesmo com FPS alto.", ok ? Cor.Green : Cor.Yellow, txt, ctrl));
                i++;
            }
            Add(Card("Configurações avançadas de vídeo", "Abre a tela do Windows para conferir taxa, HDR e qual monitor é qual.", Cor.Gray, null, Btn("Abrir", () => Util.Open("ms-settings:display-advanced"), true)));

            Section("Notebook");
            string maker = "";
            var cs = Util.Wmi("SELECT Manufacturer FROM Win32_ComputerSystem");
            if (cs.Count > 0) maker = Util.S(cs[0], "Manufacturer");
            string mk = maker.ToUpperInvariant();
            string app = mk.Contains("LENOVO") ? "Lenovo Legion Space / Vantage"
                       : mk.Contains("ASUS") ? "Armoury Crate"
                       : mk.Contains("ACER") ? "NitroSense / PredatorSense"
                       : (mk.Contains("MICRO-STAR") || mk.Contains("MSI")) ? "MSI Center"
                       : (mk.Contains("DELL") || mk.Contains("ALIENWARE")) ? "Alienware Command Center"
                       : mk.Contains("HP") ? "OMEN Gaming Hub"
                       : (mk.Contains("GIGABYTE") || mk.Contains("AORUS")) ? "Gigabyte Control Center"
                       : "app do fabricante";
            Add(Card("Modo da GPU (MUX) e ventoinhas", "Isso fica no " + app + (maker.Length > 0 ? " (" + maker + ")" : "") +
                     ". Para jogar na tomada: modo GPU dedicada/discreta e perfil de desempenho. Aqui é só a dica; não mexo nisso por segurança.", Cor.Gray, null, null));
        }

        void BuildModoJogo()
        {
            var cfg = GameMode.Load();
            bool running = GameMode.IsRunning();
            string color, st;
            if (cfg.Ativo && running) { color = Cor.Green; st = "Ligado  •  rodando em segundo plano (funciona com este app fechado)"; }
            else if (cfg.Ativo) { color = Cor.Yellow; st = "Ligado, mas não está rodando agora. Desligue e ligue de novo para reiniciar."; }
            else { color = Cor.Gray; st = "Desligado"; }

            var tg = Toggle(cfg.Ativo, on =>
            {
                try
                {
                    if (on) { GameMode.Enable(); Status("Modo Jogo automático ligado."); }
                    else { GameMode.Disable(); Status("Modo Jogo automático desligado."); }
                }
                catch (Exception ex) { Status("Erro no Modo Jogo: " + ex.Message, true); }
                System.Threading.Thread.Sleep(800);
                Refresh();
            });
            Add(Card("Modo Jogo automático", "Quando um jogo da lista abre: o jogo ganha prioridade alta, o modo de energia vai para Melhor desempenho e os programas marcados abaixo fecham. Em notebook, o jogo também fica marcado para sempre usar a placa de vídeo dedicada. Quando o jogo fecha, o modo de energia volta ao que era. Inicia junto com o Windows.", color, st, tg));

            Section("Quando o jogo abrir");
            var wrap = new WrapPanel();
            foreach (var a in GameMode.Apps)
            {
                var app = a;
                var cb = new CheckBox { Style = (Style)Window.FindResource("Check"), Content = "Fechar " + app.Nome, IsChecked = cfg.Fechar.Contains(app.Id) };
                cb.Click += (s, e) =>
                {
                    var c = GameMode.Load();
                    c.Fechar.Remove(app.Id);
                    if (cb.IsChecked == true) c.Fechar.Add(app.Id);
                    GameMode.Save(c);
                    Status("Modo Jogo: fechar " + app.Nome + " " + (cb.IsChecked == true ? "marcado." : "desmarcado."));
                };
                wrap.Children.Add(cb);
            }
            Add(Card("Fechar programas para sobrar memória", "O launcher que o jogo precisa nunca é fechado (ex.: a Steam não fecha se você abrir o CS2). O Discord nunca é mexido. O que fechou volta a abrir na próxima vez que você ligar o PC.", Cor.Accent, null, null, wrap));

            Section("Jogos reconhecidos");
            var box = new StackPanel();
            box.Children.Add(Text(string.Join("   •   ", GameMode.Catalog.Select(g => g.Nome)), 12.5, Cor.Text));
            var lbl = Text("Outros jogos: nome do .exe, separados por vírgula (ex.: Warframe.x64.exe, eldenring.exe)", 12, Cor.Sub);
            lbl.Margin = new Thickness(0, 14, 0, 6);
            box.Children.Add(lbl);
            var row = new DockPanel();
            var tb = new TextBox
            {
                Text = string.Join(", ", cfg.Extras), Background = B(Cor.Inner), Foreground = B(Cor.Text), BorderBrush = B(Cor.Border), BorderThickness = new Thickness(1),
                CaretBrush = B(Cor.Text), Padding = new Thickness(10, 7, 10, 7), FontSize = 13, VerticalContentAlignment = VerticalAlignment.Center
            };
            var save = Btn("Salvar", () =>
            {
                var c = GameMode.Load();
                c.Extras = tb.Text.Split(',').Select(x => x.Trim()).Where(x => x.Length > 0).ToList();
                GameMode.Save(c);
                Status("Modo Jogo: lista de jogos extras salva (" + c.Extras.Count + ").");
            });
            save.Margin = new Thickness(10, 0, 0, 0);
            DockPanel.SetDock(save, Dock.Right);
            row.Children.Add(save);
            row.Children.Add(tb);
            box.Children.Add(row);
            Add(Card("Lista de jogos", null, Cor.Accent, null, null, box));

            var hist = Log.Last("[Modo Jogo]", 6);
            if (hist.Count > 0)
            {
                Section("Últimas vezes que o Modo Jogo agiu");
                Add(Card("Histórico", null, Cor.Gray, null, null, Text(string.Join("\n", hist.Select(h => h.Replace("  [Modo Jogo]", ""))), 12.5, Cor.Sub)));
            }
        }

        readonly HashSet<string> appSel = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        bool showSvcList;

        async void BuildInicializacao()
        {
            int ver = version;
            Loading("Lendo serviços, apps e inicialização...");
            List<StartupItem> items = null;
            HashSet<string> installed = null;
            string level = null;
            await Task.Run(() =>
            {
                items = Startup.List();
                installed = BuiltinApps.Installed();
                level = ServiceLevels.Current();
            });
            if (ver != version) return;
            content.Children.Clear();

            // ---------------- Serviços do Windows
            var head = new DockPanel { Margin = new Thickness(2, 6, 0, 12) };
            var link = new TextBlock { Text = showSvcList ? "Esconder a lista de serviços" : "Ver cada serviço", FontSize = 12.5, Foreground = B(Cor.Accent), Cursor = Cursors.Hand };
            link.MouseLeftButtonUp += (s, e) => { showSvcList = !showSvcList; Refresh(); };
            DockPanel.SetDock(link, Dock.Right); head.Children.Add(link);
            head.Children.Add(Text("Serviços do Windows", 14.5, Cor.Sub, true));
            Add(head);

            Add(LevelCard("padrao", "Como o Windows deixou", "Nada muda. Escolha este para desfazer um nível aplicado: cada serviço volta exatamente como estava antes.", null, null, null, null, level));
            foreach (var lv in ServiceLevels.Levels)
            {
                var box = new StackPanel();
                box.Children.Add(Labeled("Ganha:  ", lv.Ganha, Cor.Green));
                var pe = Labeled("Perde:  ", lv.Perde, Cor.Yellow); pe.Margin = new Thickness(0, 6, 0, 0); box.Children.Add(pe);
                var ri = Labeled("Risco:  ", lv.RiscoTxt, lv.RiscoCor == "yellow" ? Cor.Yellow : Cor.Text); ri.Margin = new Thickness(0, 6, 0, 0); box.Children.Add(ri);
                if (showSvcList)
                {
                    var sv = Labeled("Serviços:  ", string.Join("; ", lv.Servicos.Select(x => x[2] + " (" + x[0] + ", " + (x[1] == "4" ? "desativado" : "manual") + ")")), Cor.Accent);
                    sv.Margin = new Thickness(0, 6, 0, 0); box.Children.Add(sv);
                }
                string rc = lv.RiscoCor == "green" ? Cor.Green : lv.RiscoCor == "yellow" ? Cor.Yellow : Cor.Blue;
                Add(LevelCard(lv.Id, lv.Nome, lv.Desc, box, Badge(lv.Rec, RecColor(lv.Rec)), Badge(lv.Risco, rc), lv, level));
            }
            var note = Text("O ganho de desempenho de qualquer nível é pequeno: o que mais pesa no jogo são os ajustes do Input Lag. Mudou de ideia? Escolha outro nível ou \"Como o Windows deixou\": tudo volta ao que era. Vale depois de reiniciar.", 12, Cor.Sub);
            note.Margin = new Thickness(2, 0, 0, 0);
            Add(note);

            // ---------------- Apps que vêm com o Windows
            var apps = BuiltinApps.Catalog.Where(a => installed.Contains(a.Pacote)).ToList();
            appSel.RemoveWhere(x => !apps.Any(a => a.Pacote == x));
            var ah = new DockPanel { Margin = new Thickness(2, 26, 0, 12) };
            var rem = Btn("Remover selecionados (" + appSel.Count + ")", RemoveApps, appSel.Count == 0);
            rem.IsEnabled = appSel.Count > 0;
            DockPanel.SetDock(rem, Dock.Right); ah.Children.Add(rem);
            ah.Children.Add(Text("Apps que vêm com o Windows", 14.5, Cor.Sub, true));
            Add(ah);
            if (apps.Count == 0)
                Add(Card("Nenhum app da lista está instalado", "Os apps de fábrica que costumam sobrar já foram removidos.", Cor.Green, null, null));
            foreach (var ap0 in apps)
            {
                var app = ap0;
                var cb = new CheckBox { Style = (Style)Window.FindResource("Check"), IsChecked = appSel.Contains(app.Pacote), Margin = new Thickness(0) };
                cb.Click += (s, e) => { if (cb.IsChecked == true) appSel.Add(app.Pacote); else appSel.Remove(app.Pacote); Refresh(); };
                Add(Card(app.Nome, app.Desc, Cor.Gray, null, cb));
            }
            var an = Text("Remover não dá para desfazer pelo app, mas qualquer um deles volta pela Microsoft Store. Não estão na lista (de propósito): Microsoft Store, Xbox, Fotos, Calculadora e outros que o Windows ou os jogos usam.", 12, Cor.Sub);
            an.Margin = new Thickness(2, 0, 0, 0);
            Add(an);

            // ---------------- Apps que abrem com o Windows
            int on = items.Count(x => x.Enabled);
            var sh = new DockPanel { Margin = new Thickness(2, 26, 0, 12) };
            var cnt = Text(on + " de " + items.Count + " abrem sozinhos", 12, Cor.Sub); DockPanel.SetDock(cnt, Dock.Right); sh.Children.Add(cnt);
            sh.Children.Add(Text("Apps que abrem com o Windows", 14.5, Cor.Sub, true));
            Add(sh);
            Add(Card("Desligar não desinstala nada", "Só impede que o programa abra sozinho; você ainda abre ele normalmente. \"Pode desligar\" = não faz falta abrindo sozinho. \"Deixe ligado\" = segurança, áudio, touchpad, drivers ou app do fabricante. Sem selo = depende de você.",
                     Cor.Accent, null, null));
            foreach (var it in items.OrderBy(x => x.Classe == "desligar" ? 0 : x.Classe == null ? 1 : 2).ThenBy(x => x.Name))
            {
                var item = it;
                var tg = Toggle(it.Enabled, v =>
                {
                    if (!v && item.Classe == "manter" &&
                        MessageBox.Show(item.Name + " é de segurança, áudio, touchpad, driver ou do fabricante. Desligar pode fazer algo parar de funcionar.\n\nDesligar mesmo assim?", AppInfo.Nome,
                                        MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes) { Refresh(); return; }
                    try { Startup.SetEnabled(item, v); Status("Inicialização, " + item.Name + ": " + (v ? "ativado." : "desativado.")); }
                    catch (Exception ex) { Status("Erro: " + ex.Message, true); }
                    Refresh();
                });
                string name = it.Name.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) ? it.Name.Substring(0, it.Name.Length - 4) : it.Name;
                var parts = new List<string>();
                if (!string.IsNullOrEmpty(it.Descricao) && it.Descricao != name) parts.Add(it.Descricao);
                if (!string.IsNullOrEmpty(it.Empresa)) parts.Add(it.Empresa);
                parts.Add(it.Origem);
                Border badge = it.Classe == "desligar" ? Badge("Pode desligar", Cor.Green) : it.Classe == "manter" ? Badge("Deixe ligado", Cor.Text) : null;
                Add(Card(name, string.Join("  •  ", parts), it.Enabled ? Cor.Accent : Cor.Gray, it.Enabled ? "Abre com o Windows" : "Desativado", tg, null, badge));
            }
        }

        Border LevelCard(string id, string nome, string desc, FrameworkElement box, Border rec, Border risco, SvcLevel lv, string current)
        {
            bool atual = current == id;
            Border badge = rec;
            if (rec != null && risco != null)
            {
                // os dois selos lado a lado
                var both = new StackPanel { Orientation = Orientation.Horizontal };
                rec.Margin = new Thickness(0, 0, 6, 0);
                both.Children.Add(rec); both.Children.Add(risco);
                badge = new Border { Child = both };
            }
            FrameworkElement ctrl;
            if (atual) ctrl = Badge("Atual", Cor.Green);
            else ctrl = Btn(id == "padrao" ? "Voltar ao padrão" : "Escolher", async () =>
            {
                string msg = lv == null
                    ? "Voltar todos os serviços para como estavam antes?"
                    : "Aplicar o nível " + nome + "?\n\nVocê perde: " + lv.Perde + "\n\nVale depois de reiniciar. Dá para voltar a qualquer momento.";
                if (MessageBox.Show(msg, AppInfo.Nome, MessageBoxButton.YesNo, lv != null && lv.Rec == Recs.Leia ? MessageBoxImage.Warning : MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                Window.Cursor = Cursors.Wait;
                string res = null;
                await Task.Run(() =>
                {
                    try
                    {
                        if (lv == null) { ServiceLevels.RestoreAll(); res = "Serviços voltaram para como estavam. Reinicie o PC."; }
                        else res = "Nível " + nome + " aplicado (" + ServiceLevels.Apply(lv) + " serviços). Reinicie o PC para valer.";
                    }
                    catch (Exception ex) { res = "Erro: " + ex.Message; }
                });
                Window.Cursor = null;
                Status(res, res.StartsWith("Erro"));
                Refresh();
            }, id == "padrao");
            string color = atual ? Cor.Green : Cor.Gray;
            return Card(nome, desc, color, null, ctrl, box == null ? null : new Border { Background = B(Cor.Inner), CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 10, 12, 10), Child = box }, badge);
        }

        async void RemoveApps()
        {
            var sel = BuiltinApps.Catalog.Where(a => appSel.Contains(a.Pacote)).ToList();
            if (sel.Count == 0) return;
            if (MessageBox.Show("Remover estes apps?\n\n" + string.Join("\n", sel.Select(a => "  - " + a.Nome)) + "\n\nDá para reinstalar pela Microsoft Store.", AppInfo.Nome,
                                MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            Window.Cursor = Cursors.Wait;
            statusTb.Text = "Removendo apps...";
            await Task.Run(() => BuiltinApps.Remove(sel));
            Window.Cursor = null;
            appSel.Clear();
            Status("Apps removidos: " + string.Join(", ", sel.Select(a => a.Nome)) + ".");
            Refresh();
        }

        async void BuildLimpeza()
        {
            int v = version;
            var pending = Cleaner.Targets.Where(t => t.Size < 0).ToList();
            if (pending.Count > 0)
            {
                Loading("Calculando o tamanho de cada item...");
                await Task.Run(() => { foreach (var t in pending) t.Size = Cleaner.SizeOf(t); });
                if (v != version) return;
                content.Children.Clear();
            }

            long total = Cleaner.Targets.Where(t => t.Sel).Sum(t => Math.Max(0, t.Size));
            var btns = new StackPanel { Orientation = Orientation.Horizontal };
            var b1 = Btn("Recalcular", () => { foreach (var t in Cleaner.Targets) t.Size = -1; Refresh(); }, true);
            b1.Margin = new Thickness(0, 0, 8, 0);
            btns.Children.Add(b1);
            btns.Children.Add(Btn("Limpar selecionados", Clean));
            Add(Card("Selecionado: " + Util.Fmt(total), "Marque o que quer apagar e clique em Limpar. Você confirma antes de qualquer coisa ser apagada.", Cor.Accent, null, btns));

            Section("O que limpar");
            foreach (var t in Cleaner.Targets)
            {
                var target = t;
                var tg = Toggle(t.Sel, on => { target.Sel = on; Refresh(); });
                Add(Card(t.Nome, t.Desc, t.Warn ? Cor.Yellow : Cor.Green, Util.Fmt(Math.Max(0, t.Size)), tg));
            }

            Section("Limpeza profunda");
            Add(Card("Limpar componentes antigos do Windows (DISM)", "Apaga versões antigas de arquivos do sistema que ficaram depois das atualizações. Costuma liberar de 1 a 5 GB.", Cor.Accent,
                     "Pode levar de 5 a 20 minutos. Depois disso, não dá para desinstalar as atualizações que já estão instaladas.",
                     Btn("Executar", async () =>
                     {
                         if (MessageBox.Show("Limpar componentes antigos do Windows agora?\n\nPode levar de 5 a 20 minutos. Você pode continuar usando o PC.", AppInfo.Nome,
                                             MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
                         statusTb.Text = "Limpando componentes do Windows (DISM)... pode demorar.";
                         int rc = await Task.Run(() => Fixes.DismCleanup());
                         Status(rc == 0 ? "Limpeza do DISM concluída." : "O DISM terminou com o código " + rc + ".", rc != 0);
                     }, true), null, Badge(Recs.Opc, Cor.Blue)));
        }

        async void Clean()
        {
            var sel = Cleaner.Targets.Where(t => t.Sel).ToList();
            if (sel.Count == 0) { Status("Nada selecionado para limpar."); return; }
            string msg = "Vou apagar:\n\n" + string.Join("\n", sel.Select(t => "  - " + t.Nome)) + "\n\nContinuar?";
            if (MessageBox.Show(msg, "Confirmar limpeza", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            Window.Cursor = Cursors.Wait;
            statusTb.Text = "Limpando...";
            long freed = 0;
            await Task.Run(() => { foreach (var t in sel) freed += Cleaner.Clean(t); });
            Window.Cursor = null;
            Status("Limpeza concluída: " + Util.Fmt(freed) + " liberados (arquivos em uso foram pulados).");
            if (current == "Limpeza") Refresh();
        }

        async void BuildHardware()
        {
            int v = version;
            Loading("Lendo o hardware...");
            List<ManagementObject> cpu = null, gpu = null, ram = null;
            await Task.Run(() =>
            {
                cpu = Util.Wmi("SELECT Name, NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor");
                gpu = Util.Wmi("SELECT Name, DriverVersion, DriverDate FROM Win32_VideoController");
                ram = Util.Wmi("SELECT Capacity, Speed, ConfiguredClockSpeed FROM Win32_PhysicalMemory");
            });
            if (v != version) return;
            content.Children.Clear();

            Section("Processador");
            foreach (var c in cpu.Take(1))
                Add(Card(Util.S(c, "Name"), Util.L(c, "NumberOfCores") + " núcleos  •  " + Util.L(c, "NumberOfLogicalProcessors") + " threads", Cor.Green, null, null));

            Section("Placa de vídeo");
            foreach (var g in gpu)
            {
                string name = Util.S(g, "Name"), ver = Util.S(g, "DriverVersion");
                DateTime? date = null;
                try { string ds = Util.S(g, "DriverDate"); if (ds.Length > 0) date = ManagementDateTimeConverter.ToDateTime(ds); } catch { }
                int age = date.HasValue ? (int)(DateTime.Now - date.Value).TotalDays : 0;
                bool nvidia = name.ToUpperInvariant().Contains("NVIDIA");
                if (nvidia)
                {
                    string d = ver.Replace(".", "");
                    if (d.Length >= 5) { string n = d.Substring(d.Length - 5); ver = n.Substring(0, 3) + "." + n.Substring(3); }
                }
                string txt = "Driver " + ver + (date.HasValue ? "  •  de " + date.Value.ToString("dd/MM/yyyy") + " (" + age + " dias)" : "") + (age > 120 ? "  •  vale atualizar" : "");
                Add(Card(name, null, age > 120 ? Cor.Yellow : Cor.Green, txt, nvidia ? Btn("Baixar driver", () => Util.Open("https://www.nvidia.com/pt-br/drivers/"), true) : null));
            }

            Section("Memória RAM");
            if (ram.Count > 0)
            {
                long tot = ram.Sum(r => Util.L(r, "Capacity"));
                long cfgSpeed = Util.L(ram[0], "ConfiguredClockSpeed"), nom = Util.L(ram[0], "Speed");
                string color = Cor.Green;
                string txt = ram.Count + " módulo(s)  •  rodando a " + cfgSpeed + " MT/s (nominal " + nom + " MT/s)";
                if (ram.Count < 2) { color = Cor.Yellow; txt += "  •  um módulo só costuma ser single channel; dois iguais rendem mais em jogos"; }
                if (cfgSpeed > 0 && nom > 0 && cfgSpeed < nom) { color = Cor.Yellow; txt += "  •  abaixo da velocidade nominal (veja XMP/EXPO na BIOS, se o notebook permitir)"; }
                Add(Card(Util.Fmt(tot) + " instalados", null, color, txt, null));
            }

            Section("Discos");
            foreach (var d in System.IO.DriveInfo.GetDrives().Where(x => x.DriveType == System.IO.DriveType.Fixed && x.IsReady))
            {
                int pct = (int)Math.Round(d.TotalFreeSpace * 100.0 / d.TotalSize);
                string color = pct < 10 ? Cor.Red : pct < 20 ? Cor.Yellow : Cor.Green;
                Add(Card("Disco " + d.Name.TrimEnd('\\') + "  " + d.VolumeLabel, null, color, Util.Fmt(d.TotalFreeSpace) + " livres de " + Util.Fmt(d.TotalSize) + " (" + pct + "%)", null));
            }
        }

        async void CreateRestorePoint()
        {
            if (MessageBox.Show("Criar um ponto de restauração agora?\nPode levar até 1 minuto.", "Ponto de restauração", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes) return;
            Window.Cursor = Cursors.Wait;
            statusTb.Text = "Criando ponto de restauração...";
            string err = null;
            await Task.Run(() => { try { Restore.Create(); } catch (Exception ex) { err = ex.Message; } });
            Window.Cursor = null;
            if (err == null) { restoreDone = true; Status("Ponto de restauração criado."); }
            else Status("Não consegui criar o ponto de restauração: " + err, true);
            if (current == "Visao") Refresh();
        }
    }
}
