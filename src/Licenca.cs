// Shy Boost - ativação por chave presa ao PC, com lista de bloqueio e liga/desliga no GitHub
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Net;
using System.Security.Cryptography;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;

namespace OtimizadorJogos
{
    public class LicInfo { public string Id, Nome, Pc; public DateTime? Ate; }

    public static class Licenca
    {
        // chave pública: confere as chaves. A privada (que cria chaves) fica só com o Shy.
        const string Pub = "<RSAKeyValue><Modulus>0ldUvrbnMqywNfxh+hIQuze+QOE+vPubpPVMiubXwLzT4yEhcNry+9vg0AHDtyFwRIu7/BXdLBwsTH7kuJqUAi3ic+JLFSshMbCs2/2XEU2ykLxtzc7cnl2sfVwZOzDKLEwZyeTyUjgdJWj+HszsVg2mSDxQL392g0J+Xel8p1E=</Modulus><Exponent>AQAB</Exponent></RSAKeyValue>";
        const string Alpha = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
        const string Prefix = "SHY1-";
        public const int DiasOffline = 7;

        static string LicFile { get { return Path.Combine(Log.Dir, "licenca.txt"); } }
        static string StateFile { get { return Path.Combine(Log.Dir, "licenca-estado.txt"); } }
        public static string GenFile { get { return Path.Combine(Log.Dir, "gerador.txt"); } }

        // ---------- código do PC (placa-mãe + BIOS; não muda ao formatar)
        static string pc;
        static readonly string[] Generic = { "", "DEFAULT STRING", "TO BE FILLED BY O.E.M.", "NONE", "0", "SYSTEM SERIAL NUMBER", "0123456789", "NOT APPLICABLE", "N/A", "123456789", "SERIAL", "BASE BOARD SERIAL NUMBER" };

        static string Wmi(string cls, string prop)
        {
            try
            {
                using (var q = new ManagementObjectSearcher("SELECT " + prop + " FROM " + cls))
                    foreach (ManagementBaseObject o in q.Get())
                    {
                        var v = o[prop] == null ? "" : o[prop].ToString().Trim().ToUpperInvariant();
                        if (!Generic.Contains(v)) return v;
                    }
            }
            catch { }
            return null;
        }

        public static string PcCode()
        {
            if (pc != null) return pc;
            var parts = new List<string> { Wmi("Win32_BaseBoard", "SerialNumber"), Wmi("Win32_BIOS", "SerialNumber"), Wmi("Win32_ComputerSystemProduct", "UUID") };
            parts = parts.Where(x => x != null).ToList();
            if (parts.Count == 0)
            {
                try
                {
                    using (var k = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry64).OpenSubKey(@"SOFTWARE\Microsoft\Cryptography"))
                        parts.Add(k.GetValue("MachineGuid") as string ?? "SEM-ID");
                }
                catch { parts.Add("SEM-ID"); }
            }
            byte[] h;
            using (var sha = SHA256.Create()) h = sha.ComputeHash(Encoding.UTF8.GetBytes(string.Join("|", parts)));
            var c = B32(h, 16);
            pc = c.Substring(0, 4) + "-" + c.Substring(4, 4) + "-" + c.Substring(8, 4) + "-" + c.Substring(12, 4);
            return pc;
        }

        static string B32(byte[] b, int chars)
        {
            var sb = new StringBuilder();
            int bits = 0, val = 0;
            foreach (var x in b)
            {
                val = (val << 8) | x; bits += 8;
                while (bits >= 5 && sb.Length < chars) { sb.Append(Alpha[(val >> (bits - 5)) & 31]); bits -= 5; }
                if (sb.Length >= chars) break;
            }
            return sb.ToString();
        }

        static string B64u(byte[] b) { return Convert.ToBase64String(b).TrimEnd('=').Replace('+', '-').Replace('/', '_'); }
        static byte[] FromB64u(string s)
        {
            s = s.Replace('-', '+').Replace('_', '/');
            while (s.Length % 4 != 0) s += "=";
            return Convert.FromBase64String(s);
        }

        public static string NormalizePc(string s)
        {
            var c = new string((s ?? "").ToUpperInvariant().Where(ch => Alpha.IndexOf(ch) >= 0).ToArray());
            if (c.Length != 16) return null;
            return c.Substring(0, 4) + "-" + c.Substring(4, 4) + "-" + c.Substring(8, 4) + "-" + c.Substring(12, 4);
        }

        // ---------- ler / conferir uma chave
        public static LicInfo Parse(string key, out string err)
        {
            err = null;
            key = new string((key ?? "").Where(ch => !char.IsWhiteSpace(ch)).ToArray());
            int dot = key.IndexOf('.');
            if (!key.StartsWith(Prefix) || dot < 0) { err = "Essa chave não está no formato certo. Copie ela inteira."; return null; }
            try
            {
                var payload = FromB64u(key.Substring(Prefix.Length, dot - Prefix.Length));
                var sig = FromB64u(key.Substring(dot + 1));
                using (var rsa = new RSACryptoServiceProvider())
                {
                    rsa.PersistKeyInCsp = false;
                    rsa.FromXmlString(Pub);
                    if (!rsa.VerifyData(payload, new SHA1CryptoServiceProvider(), sig)) { err = "Chave inválida."; return null; }
                }
                var f = Encoding.UTF8.GetString(payload).Split('|');
                if (f.Length < 4) { err = "Chave inválida."; return null; }
                var info = new LicInfo { Id = f[0], Nome = f[1], Pc = f[2] };
                DateTime d;
                if (f[3] != "0" && DateTime.TryParseExact(f[3], "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out d)) info.Ate = d;
                return info;
            }
            catch { err = "Chave inválida. Copie ela inteira, sem cortar."; return null; }
        }

        public static LicInfo Installed()
        {
            try
            {
                if (!File.Exists(LicFile)) return null;
                string e;
                var i = Parse(File.ReadAllText(LicFile), out e);
                return i != null && i.Pc == PcCode() ? i : null;
            }
            catch { return null; }
        }

        // ---------- criar chave (só com a chave privada)
        public static string Sign(string privXml, string nome, string pcCode, int dias, out string id)
        {
            var rnd = new byte[5];
            using (var r = RandomNumberGenerator.Create()) r.GetBytes(rnd);
            id = B32(rnd, 6);
            nome = (nome ?? "").Replace("|", " ").Trim();
            string ate = dias <= 0 ? "0" : DateTime.Today.AddDays(dias).ToString("yyyyMMdd");
            var payload = Encoding.UTF8.GetBytes(id + "|" + nome + "|" + pcCode + "|" + ate);
            using (var rsa = new RSACryptoServiceProvider())
            {
                rsa.PersistKeyInCsp = false;
                rsa.FromXmlString(privXml);
                return Prefix + B64u(payload) + "." + B64u(rsa.SignData(payload, new SHA1CryptoServiceProvider()));
            }
        }

        // ---------- liga/desliga e lista de bloqueio (arquivo público no GitHub)
        class Estado { public bool Conhecido, Ligada; public DateTime Verificado = DateTime.MinValue; public HashSet<string> Bloqueadas = new HashSet<string>(); }

        static Estado Load()
        {
            var e = new Estado();
            try
            {
                foreach (var l in File.ReadAllLines(StateFile))
                {
                    int i = l.IndexOf('='); if (i < 0) continue;
                    string k = l.Substring(0, i).Trim(), v = l.Substring(i + 1).Trim();
                    if (k == "ativacao") { e.Conhecido = true; e.Ligada = v == "ligada"; }
                    else if (k == "verificado") DateTime.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out e.Verificado);
                    else if (k == "bloqueadas") foreach (var b in v.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries)) e.Bloqueadas.Add(b.ToUpperInvariant());
                }
            }
            catch { }
            return e;
        }

        static bool Refresh()
        {
            try
            {
                ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
                var req = (HttpWebRequest)WebRequest.Create("https://raw.githubusercontent.com/" + AppInfo.Versoes + "/main/ativacao.txt?t=" + DateTime.UtcNow.Ticks);
                req.UserAgent = AppInfo.Id; req.Timeout = 4000; req.ReadWriteTimeout = 4000;
                string text;
                using (var resp = (HttpWebResponse)req.GetResponse())
                using (var rd = new StreamReader(resp.GetResponseStream(), Encoding.UTF8)) text = rd.ReadToEnd();
                string ativ = null; var bl = new List<string>();
                foreach (var raw in text.Split('\n'))
                {
                    var l = raw.Trim();
                    if (l.StartsWith("#")) continue;
                    int i = l.IndexOf('='); if (i < 0) continue;
                    string k = l.Substring(0, i).Trim().ToLowerInvariant(), v = l.Substring(i + 1).Trim().ToLowerInvariant();
                    if (k == "ativacao") ativ = v.StartsWith("lig") ? "ligada" : "desligada";
                    else if (k == "bloqueadas") bl.AddRange(v.Split(new[] { ',', ' ', ';' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.ToUpperInvariant()));
                }
                if (ativ == null) return false;
                Directory.CreateDirectory(Log.Dir);
                File.WriteAllText(StateFile, "ativacao=" + ativ + "\r\nverificado=" + DateTime.Now.ToString("o", CultureInfo.InvariantCulture) + "\r\nbloqueadas=" + string.Join(",", bl) + "\r\n");
                return true;
            }
            catch { return false; }
        }

        public enum Result { Ok, PrecisaChave, Bloqueada, Expirada, OutroPc, PrecisaInternet }

        public static Result Check(bool online)
        {
            if (online) Refresh();
            var st = Load();
            if (!st.Conhecido || !st.Ligada) return Result.Ok;        // ativação desligada (ou nunca conferida)
            string err;
            LicInfo lic = null;
            try { if (File.Exists(LicFile)) lic = Parse(File.ReadAllText(LicFile), out err); } catch { }
            if (lic == null) return Result.PrecisaChave;
            if (lic.Pc != PcCode()) return Result.OutroPc;
            if (st.Bloqueadas.Contains(lic.Id.ToUpperInvariant())) { try { File.Delete(LicFile); } catch { } return Result.Bloqueada; }
            if (lic.Ate.HasValue && lic.Ate.Value < DateTime.Today) return Result.Expirada;
            if ((DateTime.Now - st.Verificado).TotalDays > DiasOffline) return Result.PrecisaInternet;
            return Result.Ok;
        }

        // tenta ativar com a chave colada; null = deu certo, senão o motivo
        public static string Activate(string key)
        {
            string err;
            var lic = Parse(key, out err);
            if (lic == null) return err;
            if (lic.Pc != PcCode()) return "Essa chave é de outro PC. Mande o código deste PC para o " + AppInfo.Autor + ".";
            if (lic.Ate.HasValue && lic.Ate.Value < DateTime.Today) return "Essa chave venceu em " + lic.Ate.Value.ToString("dd/MM/yyyy") + ".";
            var st = Load();
            if (st.Bloqueadas.Contains(lic.Id.ToUpperInvariant())) return "Essa chave foi cancelada.";
            Directory.CreateDirectory(Log.Dir);
            File.WriteAllText(LicFile, new string(key.Where(ch => !char.IsWhiteSpace(ch)).ToArray()));
            Log.Write("Ativado para " + lic.Nome + (lic.Ate.HasValue ? " até " + lic.Ate.Value.ToString("dd/MM/yyyy") : " (vitalícia)") + ".");
            return null;
        }

        public static string Describe()
        {
            var st = Load();
            var lic = Installed();
            if (lic == null) return st.Conhecido && st.Ligada ? "Sem chave" : "Ativação desligada pelo " + AppInfo.Autor;
            return "Licenciado para " + lic.Nome + "  •  " + (lic.Ate.HasValue ? "até " + lic.Ate.Value.ToString("dd/MM/yyyy") : "vitalícia") + "  •  chave " + lic.Id;
        }
    }

    // ================================================================ telas (ativação e gerador)
    public static class LicUi
    {
        static Brush Br(string c) { return (Brush)new BrushConverter().ConvertFromString(c); }
        const string Accent = "#A26BFA";

        static TextBlock T(string text, double size, string color, bool bold = false)
        {
            return new TextBlock { Text = text, FontSize = size, Foreground = Br(color), FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal, TextWrapping = TextWrapping.Wrap };
        }

        static Border Bt(string text, Action click, bool primary = true)
        {
            var b = new Border
            {
                CornerRadius = new CornerRadius(9), Padding = new Thickness(16, 8, 16, 9), Cursor = Cursors.Hand, HorizontalAlignment = HorizontalAlignment.Left,
                Background = primary ? (Brush)new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#7C4DFF"), (Color)ColorConverter.ConvertFromString("#C06CF0"), 0) : Br("#1FFFFFFF"),
                BorderBrush = Br("#33FFFFFF"), BorderThickness = new Thickness(primary ? 0 : 1),
                Child = T(text, 12.5, "#FFFFFF", true)
            };
            b.MouseEnter += (s, e) => b.Opacity = 0.85;
            b.MouseLeave += (s, e) => b.Opacity = 1;
            b.MouseLeftButtonUp += (s, e) => click();
            return b;
        }

        static TextBox Box(string text, bool ro = false, double height = 0)
        {
            var t = new TextBox
            {
                Text = text, IsReadOnly = ro, FontSize = 12.5, Padding = new Thickness(8, 6, 8, 6), Background = Br("#33000000"), Foreground = Br("#F1F0F7"),
                BorderBrush = Br("#33FFFFFF"), CaretBrush = Br("#FFFFFF"), TextWrapping = TextWrapping.Wrap, VerticalContentAlignment = VerticalAlignment.Center
            };
            if (height > 0) { t.Height = height; t.VerticalContentAlignment = VerticalAlignment.Top; }
            return t;
        }

        static Window Shell(string title, double w)
        {
            return new Window
            {
                Title = title, Width = w, SizeToContent = SizeToContent.Height, ResizeMode = ResizeMode.NoResize, WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Background = new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#1C1838"), (Color)ColorConverter.ConvertFromString("#100E22"), 90),
                FontFamily = new FontFamily("Segoe UI")
            };
        }

        // ---------- tela de ativação. true = pode abrir o app
        public static bool Activate(Licenca.Result why)
        {
            var w = Shell(AppInfo.Nome + " — ativação", 480);
            var sp = new StackPanel { Margin = new Thickness(26, 22, 26, 24) };
            sp.Children.Add(T(AppInfo.Nome, 24, "#FFFFFF", true));
            string msg;
            switch (why)
            {
                case Licenca.Result.Bloqueada: msg = "Sua chave foi cancelada. Fale com o " + AppInfo.Autor + "."; break;
                case Licenca.Result.Expirada: msg = "Sua chave venceu. Peça uma nova ao " + AppInfo.Autor + "."; break;
                case Licenca.Result.OutroPc: msg = "A chave salva é de outro PC. Peça uma chave para este PC."; break;
                case Licenca.Result.PrecisaInternet: msg = "Faz mais de " + Licenca.DiasOffline + " dias que o app não confere sua chave. Conecte à internet e clique em Tentar de novo."; break;
                default: msg = "Para usar, você precisa de uma chave de ativação."; break;
            }
            var m = T(msg, 13, why == Licenca.Result.PrecisaChave ? "#9A96B8" : "#FBBF24"); m.Margin = new Thickness(0, 6, 0, 18);
            sp.Children.Add(m);

            bool ok = false;
            if (why == Licenca.Result.PrecisaInternet)
            {
                var err0 = T("", 12, "#F87171"); err0.Margin = new Thickness(0, 10, 0, 0);
                sp.Children.Add(Bt("Tentar de novo", () =>
                {
                    w.Cursor = Cursors.Wait;
                    var r = Licenca.Check(true);
                    w.Cursor = null;
                    if (r == Licenca.Result.Ok) { ok = true; w.Close(); }
                    else if (r == Licenca.Result.PrecisaInternet) err0.Text = "Ainda sem conexão com o GitHub.";
                    else { w.Close(); ok = Activate(r); }
                }));
                sp.Children.Add(err0);
            }
            else
            {
                sp.Children.Add(T("1. Copie o código deste PC e mande para o " + AppInfo.Autor + ":", 12, "#F1F0F7", true));
                var row = new DockPanel { Margin = new Thickness(0, 8, 0, 16) };
                var copy = Bt("Copiar", () => { try { Clipboard.SetText(Licenca.PcCode()); } catch { } }, false);
                copy.Margin = new Thickness(8, 0, 0, 0);
                DockPanel.SetDock(copy, Dock.Right);
                row.Children.Add(copy);
                var code = Box(Licenca.PcCode(), true); code.FontSize = 16; code.FontFamily = new FontFamily("Consolas"); code.TextAlignment = TextAlignment.Center;
                row.Children.Add(code);
                sp.Children.Add(row);
                sp.Children.Add(T("2. Cole aqui a chave que você recebeu:", 12, "#F1F0F7", true));
                var key = Box("", false, 78); key.Margin = new Thickness(0, 8, 0, 12); key.FontFamily = new FontFamily("Consolas"); key.FontSize = 11;
                sp.Children.Add(key);
                var err = T("", 12, "#F87171"); err.Margin = new Thickness(0, 10, 0, 0);
                sp.Children.Add(Bt("Ativar", () =>
                {
                    var e = Licenca.Activate(key.Text);
                    if (e == null) { ok = true; w.Close(); } else err.Text = e;
                }));
                sp.Children.Add(err);
            }
            w.Content = sp;
            w.PreviewKeyDown += (s, e) =>
            {
                if (e.Key == Key.G && Keyboard.Modifiers == (ModifierKeys.Control | ModifierKeys.Shift)) { Generator(w); e.Handled = true; }
            };
            w.ShowDialog();
            return ok;
        }

        // ---------- gerador de chaves (precisa do arquivo da chave privada)
        public static void Generator(Window owner)
        {
            string privPath = null;
            try { privPath = File.ReadAllText(Licenca.GenFile).Trim(); } catch { }
            if (privPath == null || !File.Exists(privPath))
            {
                var dlg = new OpenFileDialog { Filter = "Chave privada (*.xml)|*.xml", Title = "Escolha o arquivo ShyBoost-chave-privada.xml" };
                if (dlg.ShowDialog(owner) != true) return;
                privPath = dlg.FileName;
            }
            string priv;
            try { priv = File.ReadAllText(privPath); if (!priv.Contains("<D>")) throw new Exception(); }
            catch { MessageBox.Show(owner, "Esse arquivo não é a chave privada do " + AppInfo.Nome + ".", AppInfo.Nome); return; }
            try { Directory.CreateDirectory(Log.Dir); File.WriteAllText(Licenca.GenFile, privPath); } catch { }

            var w = Shell("Gerador de chaves", 500);
            if (owner != null && owner.IsVisible) { w.Owner = owner; w.WindowStartupLocation = WindowStartupLocation.CenterOwner; }
            var sp = new StackPanel { Margin = new Thickness(26, 22, 26, 24) };
            sp.Children.Add(T("Gerador de chaves", 20, "#FFFFFF", true));
            var sub = T("Só funciona com a sua chave privada. Nunca mande esse arquivo para ninguém.", 11.5, "#9A96B8"); sub.Margin = new Thickness(0, 4, 0, 16);
            sp.Children.Add(sub);

            sp.Children.Add(T("Nome da pessoa", 12, "#F1F0F7", true));
            var nome = Box(""); nome.Margin = new Thickness(0, 6, 0, 12);
            sp.Children.Add(nome);

            sp.Children.Add(T("Código do PC dela", 12, "#F1F0F7", true));
            var pcRow = new DockPanel { Margin = new Thickness(0, 6, 0, 12) };
            var pcBox = Box(""); pcBox.FontFamily = new FontFamily("Consolas");
            var mine = Bt("Este PC", () => pcBox.Text = Licenca.PcCode(), false); mine.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(mine, Dock.Right);
            pcRow.Children.Add(mine); pcRow.Children.Add(pcBox);
            sp.Children.Add(pcRow);

            sp.Children.Add(T("Validade", 12, "#F1F0F7", true));
            bool vital = true;
            var vRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 16) };
            var diasBox = Box("30"); diasBox.Width = 60; diasBox.Margin = new Thickness(8, 0, 6, 0); diasBox.IsEnabled = false;
            Border pVit = null, pDias = null;
            Action paint = () =>
            {
                pVit.Background = Br(vital ? Accent : "#1FFFFFFF");
                pDias.Background = Br(!vital ? Accent : "#1FFFFFFF");
                diasBox.IsEnabled = !vital;
            };
            pVit = Bt("Vitalícia", () => { vital = true; paint(); }, false);
            pDias = Bt("Por dias", () => { vital = false; paint(); diasBox.Focus(); diasBox.SelectAll(); }, false);
            pDias.Margin = new Thickness(8, 0, 0, 0);
            vRow.Children.Add(pVit); vRow.Children.Add(pDias); vRow.Children.Add(diasBox);
            var dl = T("dias", 12, "#9A96B8"); dl.VerticalAlignment = VerticalAlignment.Center; vRow.Children.Add(dl);
            sp.Children.Add(vRow);
            paint();

            var outBox = Box("", true, 78); outBox.FontFamily = new FontFamily("Consolas"); outBox.FontSize = 11; outBox.Visibility = Visibility.Collapsed; outBox.Margin = new Thickness(0, 14, 0, 8);
            var info = T("", 12, "#34D399"); info.Visibility = Visibility.Collapsed;
            var copyOut = Bt("Copiar chave", () => { try { Clipboard.SetText(outBox.Text); info.Text = info.Text.Replace("  (copiada)", "") + "  (copiada)"; } catch { } }, false);
            copyOut.Visibility = Visibility.Collapsed; copyOut.Margin = new Thickness(0, 8, 0, 0);
            var err = T("", 12, "#F87171"); err.Margin = new Thickness(0, 8, 0, 0);

            sp.Children.Add(Bt("Gerar chave", () =>
            {
                err.Text = "";
                string pcc = Licenca.NormalizePc(pcBox.Text);
                if (nome.Text.Trim().Length == 0) { err.Text = "Coloque o nome da pessoa."; return; }
                if (pcc == null) { err.Text = "Código do PC inválido (são 16 letras/números, tipo ABCD-EFGH-JKLM-NPQR)."; return; }
                int dias = 0;
                if (!vital && (!int.TryParse(diasBox.Text.Trim(), out dias) || dias < 1 || dias > 3650)) { err.Text = "Coloque quantos dias (1 a 3650)."; return; }
                string id;
                var key = Licenca.Sign(priv, nome.Text.Trim(), pcc, vital ? 0 : dias, out id);
                string val = vital ? "vitalícia" : dias + " dias (até " + DateTime.Today.AddDays(dias).ToString("dd/MM/yyyy") + ")";
                outBox.Text = key; outBox.Visibility = Visibility.Visible;
                info.Text = "Chave " + id + " para " + nome.Text.Trim() + ", " + val + ". Anote o código " + id + " se um dia quiser cancelar.";
                info.Visibility = Visibility.Visible; copyOut.Visibility = Visibility.Visible;
                try
                {
                    File.AppendAllText(Path.Combine(Path.GetDirectoryName(privPath), "chaves-geradas.txt"),
                        DateTime.Now.ToString("dd/MM/yyyy HH:mm") + "  |  " + nome.Text.Trim() + "  |  chave " + id + "  |  PC " + pcc + "  |  " + val + "\r\n");
                }
                catch { }
            }));
            sp.Children.Add(err);
            sp.Children.Add(outBox);
            sp.Children.Add(info);
            sp.Children.Add(copyOut);
            var note = T("Cada chave gerada fica anotada em chaves-geradas.txt, na mesma pasta da chave privada.", 10.5, "#6B6884"); note.Margin = new Thickness(0, 14, 0, 0);
            sp.Children.Add(note);
            w.Content = sp;
            w.ShowDialog();
        }
    }
}
