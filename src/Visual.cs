// Shy Boost - identidade visual: logo, vidro, botão principal, gráficos e ilustração
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;

namespace OtimizadorJogos
{
    public partial class Ui
    {
        // ---------- vidro (glassmorphism)
        static Brush GlassBorder()
        {
            return new LinearGradientBrush(Color.FromArgb(0x38, 255, 255, 255), Color.FromArgb(0x08, 255, 255, 255), new Point(0, 0), new Point(1, 1));
        }

        Border Glass(UIElement child, double pad = 18, double radius = 18)
        {
            return new Border
            {
                Background = B(Cor.Card), BorderBrush = GlassBorder(), BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(radius), Padding = new Thickness(pad), Child = child
            };
        }

        Brush AccentGrad() { return (Brush)Window.FindResource("AccentGrad"); }

        // ---------- logo: foguete com órbita dentro de um quadrado arredondado
        static Geometry G(string d) { return Geometry.Parse(d); }

        Canvas RocketArt(bool withOrbit)
        {
            var c = new Canvas { Width = 100, Height = 100 };
            var rocket = new Canvas { Width = 100, Height = 100, RenderTransform = new RotateTransform(45, 50, 50) };
            var white = new LinearGradientBrush(Colors.White, C("#E3D9FF"), new Point(0, 0), new Point(1, 1));
            rocket.Children.Add(new Path { Data = G("M42,67 L50,86 L58,67 Z"), Fill = Grad("#FF8BD8", theme.A) });
            rocket.Children.Add(new Path { Data = G("M35,50 L24,63 L24,73 L35,66 Z"), Fill = Grad(theme.B2, theme.A) });
            rocket.Children.Add(new Path { Data = G("M65,50 L76,63 L76,73 L65,66 Z"), Fill = Grad(theme.B2, theme.A) });
            rocket.Children.Add(new Path { Data = G("M50,12 C61,22 65,38 65,52 L65,66 L35,66 L35,52 C35,38 39,22 50,12 Z"), Fill = white });
            var win = new Ellipse { Width = 14, Height = 14, Fill = Grad(theme.A, theme.B2), Stroke = Brushes.White, StrokeThickness = 2 };
            Canvas.SetLeft(win, 43); Canvas.SetTop(win, 33);
            rocket.Children.Add(win);
            if (withOrbit)
            {
                var back = new Path { Data = G("M14,72 C30,98 86,90 92,38"), Stroke = Grad(theme.A, theme.B2), StrokeThickness = 5.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Opacity = 0.95 };
                back.Effect = new DropShadowEffect { Color = C(theme.Accent), BlurRadius = 12, ShadowDepth = 0, Opacity = 0.9 };
                c.Children.Add(back);
            }
            c.Children.Add(rocket);
            c.Children.Add(Sparkle(26, 27, 7, Colors.White));
            c.Children.Add(Sparkle(80, 80, 3.5, C("#E6DAFF")));
            return c;
        }

        static Path Sparkle(double x, double y, double r, Color col)
        {
            double k = r * 0.28;
            string d = string.Format(System.Globalization.CultureInfo.InvariantCulture,
                "M{0},{1} L{2},{3} L{4},{5} L{2},{6} L{0},{7} L{8},{6} L{9},{5} L{8},{3} Z",
                x, y - r, x + k, y - k, x + r, y, y + k, y + r, x - k, x - r);
            return new Path { Data = G(d), Fill = new SolidColorBrush(col) };
        }

        FrameworkElement LogoMark(double size)
        {
            var box = new Border
            {
                Width = size, Height = size, CornerRadius = new CornerRadius(size * 0.27),
                Background = new RadialGradientBrush(C("#3B1F7A"), C("#140E30")) { GradientOrigin = new Point(0.35, 0.3), Center = new Point(0.4, 0.35), RadiusX = 0.9, RadiusY = 0.9 },
                BorderBrush = AccentGrad(), BorderThickness = new Thickness(Math.Max(1, size / 36)),
                Effect = new DropShadowEffect { Color = C(theme.Accent), BlurRadius = size / 2.2, ShadowDepth = 0, Opacity = 0.65 },
                Child = new Viewbox { Child = RocketArt(true), Margin = new Thickness(size * 0.08) }
            };
            return box;
        }

        TextBlock Wordmark(double size)
        {
            var t = new TextBlock { FontSize = size, FontWeight = FontWeights.Black, FontStyle = FontStyles.Italic, FontFamily = new FontFamily("Segoe UI") };
            t.Inlines.Add(new System.Windows.Documents.Run("Shy ") { Foreground = Brushes.White });
            t.Inlines.Add(new System.Windows.Documents.Run("Boost") { Foreground = Grad(theme.B2, theme.A) });
            return t;
        }

        // ---------- ilustração do Início: foguete grande com órbitas e brilho
        FrameworkElement HeroArt()
        {
            var g = new Grid { Width = 300, Height = 230, IsHitTestVisible = false };
            g.Children.Add(new Ellipse
            {
                Width = 260, Height = 200,
                Fill = new RadialGradientBrush(Color.FromArgb(0x70, C(theme.A).R, C(theme.A).G, C(theme.A).B), Colors.Transparent),
                Effect = new BlurEffect { Radius = 30 }
            });
            var orbit1 = new Ellipse { Width = 290, Height = 90, Stroke = Grad(theme.A, theme.B2), StrokeThickness = 3, Opacity = 0.55, RenderTransform = new RotateTransform(-18, 145, 45) };
            orbit1.Effect = new DropShadowEffect { Color = C(theme.Accent), BlurRadius = 16, ShadowDepth = 0, Opacity = 0.9 };
            orbit1.Margin = new Thickness(0, 90, 0, 0);
            g.Children.Add(orbit1);
            var orbit2 = new Ellipse { Width = 230, Height = 64, Stroke = Grad(theme.B2, "#FFFFFF"), StrokeThickness = 1.5, Opacity = 0.35, RenderTransform = new RotateTransform(-18, 115, 32) };
            orbit2.Margin = new Thickness(0, 100, 0, 0);
            g.Children.Add(orbit2);
            var art = new Viewbox { Width = 190, Height = 190, Child = RocketArt(false) };
            art.Effect = new DropShadowEffect { Color = C(theme.Accent), BlurRadius = 40, ShadowDepth = 0, Opacity = 0.8 };
            // flutuar devagar
            var tt = new TranslateTransform();
            art.RenderTransform = tt;
            if (Settings.Animacoes)
            {
                var a = new DoubleAnimation(-6, 6, TimeSpan.FromSeconds(2.6)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever, EasingFunction = new SineEase { EasingMode = EasingMode.EaseInOut } };
                tt.BeginAnimation(TranslateTransform.YProperty, a);
            }
            g.Children.Add(art);
            var sp = new Canvas { Width = 300, Height = 230 };
            sp.Children.Add(Sparkle(30, 40, 6, Colors.White));
            sp.Children.Add(Sparkle(262, 30, 4, C("#E6DAFF")));
            sp.Children.Add(Sparkle(250, 190, 5, Colors.White));
            sp.Children.Add(Sparkle(60, 200, 3, C("#E6DAFF")));
            g.Children.Add(sp);
            return g;
        }

        // ---------- botão principal (OTIMIZAR AGORA) com brilho pulsando
        FrameworkElement HeroButton(string text, string glyph, Action click)
        {
            var glow = new DropShadowEffect { Color = C(theme.Accent), BlurRadius = 26, ShadowDepth = 0, Opacity = 0.55 };
            var b = new Border
            {
                Height = 50, MinWidth = 240, CornerRadius = new CornerRadius(25), Background = AccentGrad(), Cursor = Cursors.Hand,
                BorderBrush = new SolidColorBrush(Color.FromArgb(0x55, 255, 255, 255)), BorderThickness = new Thickness(1),
                Effect = glow, HorizontalAlignment = HorizontalAlignment.Left, Padding = new Thickness(26, 0, 26, 0),
                RenderTransformOrigin = new Point(0.5, 0.5)
            };
            var st = new ScaleTransform(1, 1);
            b.RenderTransform = st;
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            var ic = Icon(glyph, 17, "#FFFFFF"); ic.Margin = new Thickness(0, 0, 12, 0);
            row.Children.Add(ic);
            row.Children.Add(new TextBlock { Text = text, FontSize = 15, FontWeight = FontWeights.Bold, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
            var arrow = Icon("", 13, "#FFFFFF"); arrow.Margin = new Thickness(12, 0, 0, 0);
            row.Children.Add(arrow);
            b.Child = row;
            if (Settings.Animacoes)
            {
                var pulse = new DoubleAnimation(0.35, 0.8, TimeSpan.FromSeconds(1.4)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
                glow.BeginAnimation(DropShadowEffect.OpacityProperty, pulse);
            }
            b.MouseEnter += (s, e) => { st.BeginAnimation(ScaleTransform.ScaleXProperty, Anim(1.04)); st.BeginAnimation(ScaleTransform.ScaleYProperty, Anim(1.04)); };
            b.MouseLeave += (s, e) => { st.BeginAnimation(ScaleTransform.ScaleXProperty, Anim(1)); st.BeginAnimation(ScaleTransform.ScaleYProperty, Anim(1)); };
            b.MouseLeftButtonDown += (s, e) => b.Opacity = 0.85;
            b.MouseLeftButtonUp += (s, e) => { b.Opacity = 1; click(); };
            return b;
        }

        // ---------- anel de pontuação
        FrameworkElement ScoreRing(double pct, double size, string center, string sub)
        {
            var g = new Grid { Width = size, Height = size };
            double th = size / 11, r = size / 2 - th / 2;
            var c = new Canvas { Width = size, Height = size };
            var track = new Ellipse { Width = r * 2, Height = r * 2, Stroke = B(Cor.Track), StrokeThickness = th };
            Canvas.SetLeft(track, size / 2 - r); Canvas.SetTop(track, size / 2 - r);
            c.Children.Add(track);
            if (pct > 0)
            {
                var arc = Arc(size / 2, size / 2, r, pct, AccentGrad(), th);
                ((UIElement)arc).Effect = new DropShadowEffect { Color = C(theme.Accent), BlurRadius = 14, ShadowDepth = 0, Opacity = 0.7 };
                c.Children.Add(arc);
            }
            g.Children.Add(c);
            var sp = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            sp.Children.Add(new TextBlock { Text = center, FontSize = size / 4.4, FontWeight = FontWeights.Bold, Foreground = Brushes.White, HorizontalAlignment = HorizontalAlignment.Center });
            if (sub != null) sp.Children.Add(new TextBlock { Text = sub, FontSize = 10.5, Foreground = B(Cor.Sub), HorizontalAlignment = HorizontalAlignment.Center });
            g.Children.Add(sp);
            return g;
        }

        // ---------- gráfico de linha com área
        Canvas LineChart(double[] data, double w, double h, string colorA, string colorB, double max = 100)
        {
            var c = new Canvas { Width = w, Height = h, ClipToBounds = true };
            if (data == null || data.Length < 2) return c;
            var pts = new PointCollection();
            for (int i = 0; i < data.Length; i++)
                pts.Add(new Point(i * w / (data.Length - 1), h - 2 - Math.Max(0, Math.Min(max, data[i])) / max * (h - 4)));
            var area = new PointCollection(pts) { new Point(w, h), new Point(0, h) };
            var ca = C(colorA);
            c.Children.Add(new Polygon
            {
                Points = area,
                Fill = new LinearGradientBrush(Color.FromArgb(0x55, ca.R, ca.G, ca.B), Color.FromArgb(0x00, ca.R, ca.G, ca.B), 90)
            });
            var line = new Polyline { Points = pts, Stroke = new LinearGradientBrush(C(colorA), C(colorB), 0), StrokeThickness = 2, StrokeLineJoin = PenLineJoin.Round };
            line.Effect = new DropShadowEffect { Color = ca, BlurRadius = 8, ShadowDepth = 0, Opacity = 0.6 };
            c.Children.Add(line);
            return c;
        }
    }
}
