// Shy Boost - jogos: detecção, arquivos de configuração de vídeo e perfis prontos
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using IOPath = System.IO.Path;

namespace OtimizadorJogos
{
    // ---------- arquivo de texto que preserva a codificação original (Unreal às vezes usa UTF-16)
    public class ConfigText
    {
        public List<string> Lines = new List<string>();
        Encoding enc = new UTF8Encoding(false);
        string path;

        public static ConfigText Load(string path)
        {
            var c = new ConfigText { path = path };
            var bytes = File.ReadAllBytes(path);
            if (bytes.Length >= 2 && bytes[0] == 0xFF && bytes[1] == 0xFE) c.enc = Encoding.Unicode;
            else if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF) c.enc = new UTF8Encoding(true);
            string text = c.enc.GetString(bytes);
            if (text.Length > 0 && text[0] == '﻿') text = text.Substring(1);
            c.Lines = text.Replace("\r\n", "\n").Split('\n').ToList();
            if (c.Lines.Count > 0 && c.Lines[c.Lines.Count - 1] == "") c.Lines.RemoveAt(c.Lines.Count - 1);
            return c;
        }

        public void Save()
        {
            var attr = File.GetAttributes(path);
            bool ro = (attr & FileAttributes.ReadOnly) != 0;
            if (ro) File.SetAttributes(path, attr & ~FileAttributes.ReadOnly);
            File.WriteAllText(path, string.Join("\r\n", Lines) + "\r\n", enc);
            if (ro) File.SetAttributes(path, File.GetAttributes(path) | FileAttributes.ReadOnly);
        }

        // ---- INI (seções [nome] e linhas chave=valor)
        int SectionStart(string section)
        {
            for (int i = 0; i < Lines.Count; i++) if (Lines[i].Trim().Equals("[" + section + "]", StringComparison.OrdinalIgnoreCase)) return i;
            return -1;
        }

        int SectionEnd(int start)
        {
            int i = start + 1;
            while (i < Lines.Count && !Lines[i].TrimStart().StartsWith("[")) i++;
            return i;
        }

        public string IniGet(string section, string key)
        {
            int s = SectionStart(section); if (s < 0) return null;
            int e = SectionEnd(s);
            for (int i = s + 1; i < e; i++)
            {
                int k = Lines[i].IndexOf('=');
                if (k > 0 && Lines[i].Substring(0, k).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) return Lines[i].Substring(k + 1).Trim();
            }
            return null;
        }

        public void IniSet(string section, string key, string value)
        {
            int s = SectionStart(section);
            if (s < 0)
            {
                if (Lines.Count > 0 && Lines[Lines.Count - 1].Trim() != "") Lines.Add("");
                Lines.Add("[" + section + "]");
                Lines.Add(key + "=" + value);
                return;
            }
            int e = SectionEnd(s);
            for (int i = s + 1; i < e; i++)
            {
                int k = Lines[i].IndexOf('=');
                if (k > 0 && Lines[i].Substring(0, k).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) { Lines[i] = key + "=" + value; return; }
            }
            int at = e;
            while (at > s + 1 && Lines[at - 1].Trim() == "") at--;
            Lines.Insert(at, key + "=" + value);
        }

        public void IniRemove(string section, string key)
        {
            int s = SectionStart(section); if (s < 0) return;
            int e = SectionEnd(s);
            for (int i = s + 1; i < e; i++)
            {
                int k = Lines[i].IndexOf('=');
                if (k > 0 && Lines[i].Substring(0, k).Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) { Lines.RemoveAt(i); return; }
            }
        }

        // ---- options.txt do Minecraft (linhas chave:valor)
        public string KvGet(string key)
        {
            foreach (var l in Lines)
                if (l.StartsWith(key + ":", StringComparison.Ordinal)) return l.Substring(key.Length + 1).Trim();
            return null;
        }

        public void KvSet(string key, string value)
        {
            for (int i = 0; i < Lines.Count; i++)
                if (Lines[i].StartsWith(key + ":", StringComparison.Ordinal)) { Lines[i] = key + ":" + value; return; }
            Lines.Add(key + ":" + value);
        }
    }

    // ---------- opções e perfis de vídeo
    public class GameOption
    {
        public string Key, Label, Desc, Section, Glyph;
        public bool Toggle;                                   // true = liga/desliga ("1"/"0")
        public List<KeyValuePair<string, string>> Choices;    // valor, texto do botão
        public Func<ConfigText, string> Read;
        public Action<ConfigText, string> Write;
    }

    public class VideoProfile
    {
        public string Arquivo;                                // caminho do arquivo de configuração
        public string Aviso;                                  // observação mostrada na página
        public List<GameOption> Options = new List<GameOption>();
        public Dictionary<string, Dictionary<string, string>> Presets = new Dictionary<string, Dictionary<string, string>>();
        public Func<ConfigText, bool> Write;                  // ajustes extras ao salvar (opcional)
    }

    public class GameEntry
    {
        public string Id, Nome, Proc, Glyph = "";
        public Func<VideoProfile> Video;                      // null = sem perfil de vídeo (configura dentro do jogo)
        public Func<bool> Running;
    }

    public static class Games
    {
        static string Local { get { return Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData); } }
        static string Roaming { get { return Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); } }
        public static string BackupDir { get { return IOPath.Combine(Log.Dir, "backups"); } }

        static KeyValuePair<string, string> P(string v, string t) { return new KeyValuePair<string, string>(v, t); }

        static int MaxHz()
        {
            try { var l = Native.ListMonitors(); return l.Count > 0 ? l.Max(m => m.MaxHz) : 60; } catch { return 60; }
        }

        static List<KeyValuePair<string, string>> FpsChoices(params int[] values)
        {
            var hz = MaxHz();
            var list = values.Concat(new[] { hz }).Distinct().OrderBy(v => v).Select(v => P(v.ToString(), v + " FPS" + (v == hz ? " (monitor)" : ""))).ToList();
            return list;
        }

        static List<KeyValuePair<string, string>> ResChoices()
        {
            var l = new List<KeyValuePair<string, string>>();
            try
            {
                var all = Native.Resolutions();
                for (int i = 0; i < all.Count && l.Count < 8; i++) l.Add(P(all[i], all[i].Replace("x", " × ") + (i == 0 ? " (nativa)" : "")));
            }
            catch { }
            if (l.Count == 0) l.Add(P("1920x1080", "1920 × 1080"));
            return l;
        }

        // ================================================================ FORTNITE
        const string FN = "/Script/FortniteGame.FortGameUserSettings";
        static readonly string[] FnQuality = { "sg.ViewDistanceQuality", "sg.AntiAliasingQuality", "sg.ShadowQuality", "sg.GlobalIlluminationQuality", "sg.ReflectionQuality",
                                               "sg.PostProcessQuality", "sg.TextureQuality", "sg.EffectsQuality", "sg.FoliageQuality", "sg.ShadingQuality" };

        static string Bool(string v) { return v == "1" ? "True" : "False"; }
        static string FromBool(string v) { return v != null && v.Equals("True", StringComparison.OrdinalIgnoreCase) ? "1" : "0"; }

        static VideoProfile Fortnite()
        {
            var v = new VideoProfile
            {
                Arquivo = IOPath.Combine(Local, @"FortniteGame\Saved\Config\WindowsClient\GameUserSettings.ini"),
                Aviso = "NVIDIA Reflex e o brilho ficam nas configurações dentro do jogo. Feche o Fortnite antes de salvar: ele regrava o arquivo ao sair."
            };
            v.Options.Add(new GameOption
            {
                Key = "res", Section = "Tela", Glyph = "", Label = "Resolução", Desc = "A nativa deixa a imagem mais nítida. Resoluções menores dão mais FPS, mas a imagem fica pior.",
                Choices = ResChoices(),
                Read = c => { var x = c.IniGet(FN, "ResolutionSizeX"); var y = c.IniGet(FN, "ResolutionSizeY"); return x != null && y != null ? x + "x" + y : null; },
                Write = (c, val) =>
                {
                    var p = val.Split('x');
                    foreach (var k in new[] { "ResolutionSizeX", "LastUserConfirmedResolutionSizeX" }) c.IniSet(FN, k, p[0]);
                    foreach (var k in new[] { "ResolutionSizeY", "LastUserConfirmedResolutionSizeY" }) c.IniSet(FN, k, p[1]);
                }
            });
            v.Options.Add(new GameOption
            {
                Key = "janela", Section = "Tela", Glyph = "", Label = "Modo de janela", Desc = "Tela cheia tem o menor atraso. Sem bordas facilita trocar de janela (Alt+Tab).",
                Choices = new List<KeyValuePair<string, string>> { P("0", "Tela cheia"), P("1", "Sem bordas"), P("2", "Janela") },
                Read = c => c.IniGet(FN, "FullscreenMode"),
                Write = (c, val) => { foreach (var k in new[] { "FullscreenMode", "LastConfirmedFullscreenMode", "PreferredFullscreenMode" }) c.IniSet(FN, k, val); }
            });
            var fps = FpsChoices(60, 120, 144, 240, 360);
            fps.Add(P("0", "Ilimitado"));
            v.Options.Add(new GameOption
            {
                Key = "fps", Section = "Tela", Glyph = "", Label = "Limite de FPS", Desc = "Limitar perto da taxa do monitor deixa o jogo mais estável e frio. Ilimitado dá o menor atraso possível.",
                Choices = fps,
                Read = c =>
                {
                    double d;
                    var s = c.IniGet(FN, "FrameRateLimit");
                    return s != null && double.TryParse(s, NumberStyles.Any, CultureInfo.InvariantCulture, out d) ? ((int)Math.Round(d)).ToString() : null;
                },
                Write = (c, val) => c.IniSet(FN, "FrameRateLimit", val + ".000000")
            });
            v.Options.Add(new GameOption
            {
                Key = "render", Section = "Desempenho", Glyph = "", Label = "Modo de renderização", Desc = "Desempenho é o mais leve e dá mais FPS (gráfico mais simples). DirectX 12 tem os gráficos completos.",
                Choices = new List<KeyValuePair<string, string>> { P("perf", "Desempenho"), P("dx11", "DirectX 11"), P("dx12", "DirectX 12") },
                Read = c =>
                {
                    var fl = c.IniGet("D3DRHIPreference", "PreferredFeatureLevel");
                    if (fl != null && fl.Equals("es31", StringComparison.OrdinalIgnoreCase)) return "perf";
                    var r = c.IniGet("D3DRHIPreference", "PreferredRHI");
                    return r == null ? null : r.ToLowerInvariant();
                },
                Write = (c, val) =>
                {
                    if (val == "perf") { c.IniSet("D3DRHIPreference", "PreferredRHI", "dx11"); c.IniSet("D3DRHIPreference", "PreferredFeatureLevel", "es31"); }
                    else { c.IniSet("D3DRHIPreference", "PreferredRHI", val); c.IniRemove("D3DRHIPreference", "PreferredFeatureLevel"); }
                }
            });
            v.Options.Add(new GameOption
            {
                Key = "qualidade", Section = "Desempenho", Glyph = "", Label = "Qualidade gráfica", Desc = "Sombras, efeitos, folhagem, reflexos e pós-processamento. Baixo dá mais FPS e deixa os inimigos mais fáceis de ver.",
                Choices = new List<KeyValuePair<string, string>> { P("0", "Baixo"), P("1", "Médio"), P("2", "Alto"), P("3", "Épico") },
                Read = c => c.IniGet("ScalabilityGroups", "sg.ShadowQuality"),
                Write = (c, val) => { foreach (var k in FnQuality) c.IniSet("ScalabilityGroups", k, val); c.IniSet("ScalabilityGroups", "sg.ResolutionQuality", "100"); }
            });
            v.Options.Add(new GameOption
            {
                Key = "vsync", Section = "Desempenho", Glyph = "", Label = "Sincronização vertical (VSync)", Desc = "Desligada tira o atraso que o VSync coloca na mira.", Toggle = true,
                Read = c => FromBool(c.IniGet(FN, "bUseVSync")), Write = (c, val) => c.IniSet(FN, "bUseVSync", Bool(val))
            });
            v.Options.Add(new GameOption
            {
                Key = "blur", Section = "Desempenho", Glyph = "", Label = "Desfoque de movimento", Desc = "Desligado deixa a imagem nítida ao virar a câmera.", Toggle = true,
                Read = c => FromBool(c.IniGet(FN, "bMotionBlur")), Write = (c, val) => c.IniSet(FN, "bMotionBlur", Bool(val))
            });
            v.Options.Add(new GameOption
            {
                Key = "showfps", Section = "Desempenho", Glyph = "", Label = "Mostrar FPS na tela", Desc = "Mostra o contador de FPS no canto da tela.", Toggle = true,
                Read = c => FromBool(c.IniGet(FN, "bShowFPS")), Write = (c, val) => c.IniSet(FN, "bShowFPS", Bool(val))
            });
            string hz = MaxHz().ToString();
            v.Presets["Competitivo"] = new Dictionary<string, string> { { "janela", "0" }, { "fps", "0" }, { "render", "perf" }, { "qualidade", "0" }, { "vsync", "0" }, { "blur", "0" }, { "showfps", "1" } };
            v.Presets["Equilibrado"] = new Dictionary<string, string> { { "janela", "0" }, { "fps", hz }, { "render", "dx12" }, { "qualidade", "1" }, { "vsync", "0" }, { "blur", "0" }, { "showfps", "1" } };
            v.Presets["Qualidade"] = new Dictionary<string, string> { { "janela", "1" }, { "fps", hz }, { "render", "dx12" }, { "qualidade", "3" }, { "vsync", "0" }, { "blur", "0" }, { "showfps", "0" } };
            return v;
        }

        // ================================================================ MINECRAFT (Java)
        static string TF(string v) { return v == "1" ? "true" : "false"; }
        static string FromTF(string v) { return v != null && v.Equals("true", StringComparison.OrdinalIgnoreCase) ? "1" : "0"; }

        static VideoProfile Minecraft()
        {
            var v = new VideoProfile
            {
                Arquivo = IOPath.Combine(Roaming, @".minecraft\options.txt"),
                Aviso = "Vale para o Minecraft Java do launcher oficial. Feche o jogo antes de salvar: ele regrava o arquivo ao sair."
            };
            Func<string, string, string, string, List<KeyValuePair<string, string>>, GameOption> choice = (key, glyph, label, desc, ch) => new GameOption
            {
                Key = key, Section = "Vídeo", Glyph = glyph, Label = label, Desc = desc, Choices = ch, Read = c => c.KvGet(key), Write = (c, val) => c.KvSet(key, val)
            };
            Func<string, string, string, string, GameOption> toggle = (key, glyph, label, desc) => new GameOption
            {
                Key = key, Section = "Vídeo", Glyph = glyph, Label = label, Desc = desc, Toggle = true, Read = c => FromTF(c.KvGet(key)), Write = (c, val) => c.KvSet(key, TF(val))
            };
            v.Options.Add(choice("renderDistance", "", "Distância de renderização", "Quantos chunks aparecem ao seu redor. É o que mais pesa no FPS.",
                new List<KeyValuePair<string, string>> { P("6", "6"), P("8", "8"), P("10", "10"), P("12", "12"), P("16", "16"), P("20", "20"), P("32", "32") }));
            v.Options.Add(choice("simulationDistance", "", "Distância de simulação", "Até onde mobs, plantações e redstone continuam funcionando. Menor alivia o processador.",
                new List<KeyValuePair<string, string>> { P("5", "5"), P("8", "8"), P("10", "10"), P("12", "12") }));
            v.Options.Add(choice("graphicsMode", "", "Gráficos", "Rápido dá mais FPS. Fabuloso é o mais bonito e o mais pesado.",
                new List<KeyValuePair<string, string>> { P("0", "Rápido"), P("1", "Bonito"), P("2", "Fabuloso") }));
            var fps = FpsChoices(60, 120, 144, 240);
            fps.Add(P("260", "Ilimitado"));
            v.Options.Add(choice("maxFps", "", "Limite de FPS", "Perto da taxa do monitor fica estável; ilimitado dá o menor atraso.", fps));
            v.Options.Add(choice("particles", "", "Partículas", "Menos partículas = mais FPS em explosões e chuva.",
                new List<KeyValuePair<string, string>> { P("0", "Todas"), P("1", "Reduzidas"), P("2", "Mínimas") }));
            v.Options.Add(choice("biomeBlendRadius", "", "Transição de biomas", "Suaviza as cores entre biomas. 0 é o mais leve.",
                new List<KeyValuePair<string, string>> { P("0", "Desligada"), P("2", "Média"), P("5", "Alta") }));
            v.Options.Add(toggle("enableVsync", "", "VSync", "Desligado tira o atraso do VSync."));
            v.Options.Add(toggle("entityShadows", "", "Sombras das entidades", "Sombras embaixo de mobs e jogadores. Desligar dá um pouco de FPS."));
            v.Options.Add(toggle("ao", "", "Iluminação suave", "Deixa a luz mais bonita; desligar dá um pouco de FPS."));
            string hz = MaxHz().ToString();
            v.Presets["Competitivo"] = new Dictionary<string, string> { { "renderDistance", "8" }, { "simulationDistance", "5" }, { "graphicsMode", "0" }, { "maxFps", "260" }, { "particles", "2" }, { "biomeBlendRadius", "0" }, { "enableVsync", "0" }, { "entityShadows", "0" }, { "ao", "0" } };
            v.Presets["Equilibrado"] = new Dictionary<string, string> { { "renderDistance", "12" }, { "simulationDistance", "8" }, { "graphicsMode", "1" }, { "maxFps", hz }, { "particles", "1" }, { "biomeBlendRadius", "2" }, { "enableVsync", "0" }, { "entityShadows", "1" }, { "ao", "1" } };
            v.Presets["Qualidade"] = new Dictionary<string, string> { { "renderDistance", "16" }, { "simulationDistance", "10" }, { "graphicsMode", "1" }, { "maxFps", hz }, { "particles", "0" }, { "biomeBlendRadius", "5" }, { "enableVsync", "0" }, { "entityShadows", "1" }, { "ao", "1" } };
            return v;
        }

        static Func<bool> Proc(string name) { return () => Process.GetProcessesByName(name).Length > 0; }

        public static readonly List<GameEntry> All = new List<GameEntry>
        {
            new GameEntry { Id = "fortnite", Nome = "Fortnite", Proc = "FortniteClient-Win64-Shipping", Video = Fortnite, Running = Proc("FortniteClient-Win64-Shipping") },
            new GameEntry { Id = "minecraft", Nome = "Minecraft", Proc = "javaw", Video = Minecraft, Glyph = "",
                            Running = () => Process.GetProcessesByName("javaw").Any(p => { try { return p.MainWindowTitle.StartsWith("Minecraft"); } catch { return false; } }) },
            new GameEntry { Id = "valorant", Nome = "Valorant", Proc = "VALORANT-Win64-Shipping", Running = Proc("VALORANT-Win64-Shipping") },
            new GameEntry { Id = "cs2", Nome = "CS2", Proc = "cs2", Running = Proc("cs2") },
            new GameEntry { Id = "roblox", Nome = "Roblox", Proc = "RobloxPlayerBeta", Running = Proc("RobloxPlayerBeta") },
            new GameEntry { Id = "lol", Nome = "League of Legends", Proc = "League of Legends", Running = Proc("League of Legends") },
            new GameEntry { Id = "gta", Nome = "GTA V", Proc = "GTA5", Running = Proc("GTA5") },
            new GameEntry { Id = "apex", Nome = "Apex Legends", Proc = "r5apex", Running = Proc("r5apex") },
            new GameEntry { Id = "r6", Nome = "Rainbow Six Siege", Proc = "RainbowSix", Running = Proc("RainbowSix") },
            new GameEntry { Id = "cod", Nome = "Call of Duty / Warzone", Proc = "cod", Running = Proc("cod") },
            new GameEntry { Id = "pubg", Nome = "PUBG", Proc = "TslGame", Running = Proc("TslGame") },
            new GameEntry { Id = "rivals", Nome = "Marvel Rivals", Proc = "Marvel-Win64-Shipping", Running = Proc("Marvel-Win64-Shipping") },
            new GameEntry { Id = "rl", Nome = "Rocket League", Proc = "RocketLeague", Running = Proc("RocketLeague") },
            new GameEntry { Id = "rust", Nome = "Rust", Proc = "RustClient", Running = Proc("RustClient") },
            new GameEntry { Id = "ow", Nome = "Overwatch 2", Proc = "Overwatch", Running = Proc("Overwatch") },
            new GameEntry { Id = "warframe", Nome = "Warframe", Proc = "Warframe.x64", Running = Proc("Warframe.x64") }
        };

        // caminho do .exe, se o Modo Jogo ou você já anotou
        public static string ExeOf(GameEntry g)
        {
            return PerGame.List().FirstOrDefault(p => IOPath.GetFileNameWithoutExtension(p).Equals(g.Proc, StringComparison.OrdinalIgnoreCase));
        }

        public static bool Detected(GameEntry g)
        {
            try
            {
                if (g.Video != null && File.Exists(g.Video().Arquivo)) return true;
                if (ExeOf(g) != null) return true;
                return g.Running();
            }
            catch { return false; }
        }

        // ---------- ler e salvar
        public static Dictionary<string, string> Read(VideoProfile v)
        {
            var c = ConfigText.Load(v.Arquivo);
            var d = new Dictionary<string, string>();
            foreach (var o in v.Options) { string val = null; try { val = o.Read(c); } catch { } if (val != null) d[o.Key] = val; }
            return d;
        }

        public static string BackupPath(GameEntry g, VideoProfile v)
        {
            return IOPath.Combine(BackupDir, g.Id + "_original" + IOPath.GetExtension(v.Arquivo));
        }

        public static void Save(GameEntry g, VideoProfile v, Dictionary<string, string> values)
        {
            Directory.CreateDirectory(BackupDir);
            string bk = BackupPath(g, v);
            if (!File.Exists(bk)) File.Copy(v.Arquivo, bk);          // guarda o original só na primeira vez
            var c = ConfigText.Load(v.Arquivo);
            foreach (var o in v.Options)
            {
                string val;
                if (values.TryGetValue(o.Key, out val) && val != null) o.Write(c, val);
            }
            c.Save();
            Log.Write("Jogos: configuração do " + g.Nome + " salva.");
        }

        public static void RestoreOriginal(GameEntry g, VideoProfile v)
        {
            string bk = BackupPath(g, v);
            if (!File.Exists(bk)) throw new Exception("não tem cópia original guardada.");
            var attr = File.GetAttributes(v.Arquivo);
            if ((attr & FileAttributes.ReadOnly) != 0) File.SetAttributes(v.Arquivo, attr & ~FileAttributes.ReadOnly);
            File.Copy(bk, v.Arquivo, true);
            Log.Write("Jogos: configuração original do " + g.Nome + " restaurada.");
        }
    }
}
