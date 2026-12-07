// Shy Boost - jogos: detecção, arquivos de configuração de vídeo e perfis prontos
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;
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
        public string[] Alt = new string[0];                  // launcher/cliente (ex.: cliente do LoL antes da partida)
        public string[] Keys = new string[0];                 // nomes como aparecem em "Aplicativos instalados"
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

        static bool AnyRunning(params string[] names)
        {
            foreach (var n in names) { var ps = Process.GetProcessesByName(n); if (ps.Length > 0) return true; }
            return false;
        }

        static GameEntry E(string id, string nome, string proc, string[] alt, params string[] keys)
        {
            var g = new GameEntry { Id = id, Nome = nome, Proc = proc, Alt = alt ?? new string[0], Keys = keys.Length > 0 ? keys : new[] { nome } };
            g.Running = () => AnyRunning(new[] { g.Proc }.Concat(g.Alt).ToArray());
            return g;
        }

        static string[] A(params string[] x) { return x; }

        public static readonly List<GameEntry> All = Build();

        static List<GameEntry> Build()
        {
            var fn = E("fortnite", "Fortnite", "FortniteClient-Win64-Shipping", A("FortniteLauncher"));
            fn.Video = Fortnite;
            var mc = new GameEntry { Id = "minecraft", Nome = "Minecraft", Proc = "javaw", Video = Minecraft, Glyph = "\uE81E", Keys = new string[0],
                                     Running = () => Process.GetProcessesByName("javaw").Any(p => { try { return p.MainWindowTitle.StartsWith("Minecraft"); } catch { return false; } }) };
            return new List<GameEntry>
            {
                fn, mc,
                E("valorant", "Valorant", "VALORANT-Win64-Shipping", A("VALORANT"), "VALORANT"),
                E("lol", "League of Legends", "League of Legends", A("LeagueClient", "LeagueClientUx"), "League of Legends"),
                E("cs2", "CS2", "cs2", null, "Counter-Strike"),
                E("roblox", "Roblox", "RobloxPlayerBeta", null, "Roblox Player"),
                E("gta", "GTA V", "GTA5", A("PlayGTAV", "GTA5_Enhanced"), "Grand Theft Auto V"),
                E("apex", "Apex Legends", "r5apex", A("r5apex_dx12"), "Apex Legends"),
                E("r6", "Rainbow Six Siege", "RainbowSix", A("RainbowSix_Vulkan", "RainbowSix_DX11"), "Rainbow Six"),
                E("cod", "Call of Duty / Warzone", "cod", null, "Call of Duty"),
                E("pubg", "PUBG", "TslGame", null, "PUBG", "PLAYERUNKNOWN"),
                E("rivals", "Marvel Rivals", "Marvel-Win64-Shipping", null, "Marvel Rivals"),
                E("rl", "Rocket League", "RocketLeague", null, "Rocket League"),
                E("rust", "Rust", "RustClient", null, "Rust"),
                E("ow", "Overwatch 2", "Overwatch", null, "Overwatch"),
                E("warframe", "Warframe", "Warframe.x64", null, "Warframe")
            };
        }

        // ================================================================ PROCURAR JOGOS INSTALADOS
        static Dictionary<string, string> found;                 // id -> caminho do .exe
        static readonly object foundLock = new object();
        public static bool Scanning, ScannedNow;
        static string FoundFile { get { return IOPath.Combine(Log.Dir, "encontrados.txt"); } }

        static Dictionary<string, string> Found()
        {
            lock (foundLock)
            {
                if (found == null)
                {
                    found = new Dictionary<string, string>();
                    try
                    {
                        foreach (var l in File.ReadAllLines(FoundFile))
                        {
                            int i = l.IndexOf('|');
                            if (i > 0 && File.Exists(l.Substring(i + 1))) found[l.Substring(0, i)] = l.Substring(i + 1);
                        }
                    }
                    catch { }
                }
                return found;
            }
        }

        static void Remember(string id, string exe)
        {
            lock (foundLock)
            {
                var f = Found();
                string old;
                if (f.TryGetValue(id, out old) && old.Equals(exe, StringComparison.OrdinalIgnoreCase)) return;
                f[id] = exe;
                try { Directory.CreateDirectory(Log.Dir); File.WriteAllLines(FoundFile, f.Select(kv => kv.Key + "|" + kv.Value).ToArray()); } catch { }
            }
        }

        static string Unescape(string s) { return s.Replace("\\\\", "\\").Replace("\\/", "/").Replace('/', '\\'); }

        // pastas onde os jogos costumam estar (lojas, registro e pastas padrão)
        static List<string> Roots()
        {
            var r = new List<string>();
            string pd = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);

            // Epic Games
            try
            {
                foreach (var f in Directory.GetFiles(IOPath.Combine(pd, @"Epic\EpicGamesLauncher\Data\Manifests"), "*.item"))
                {
                    var m = Regex.Match(File.ReadAllText(f), "\"InstallLocation\"\\s*:\\s*\"(.*?)\"");
                    if (m.Success) r.Add(Unescape(m.Groups[1].Value));
                }
            }
            catch { }

            // Steam (todas as bibliotecas)
            try
            {
                string steam = null;
                using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) if (k != null) steam = k.GetValue("SteamPath") as string;
                if (steam != null)
                {
                    var libs = new List<string> { steam.Replace('/', '\\') };
                    var vdf = IOPath.Combine(steam, @"steamapps\libraryfolders.vdf");
                    if (File.Exists(vdf))
                        foreach (Match m in Regex.Matches(File.ReadAllText(vdf), "\"path\"\\s*\"(.*?)\"")) libs.Add(Unescape(m.Groups[1].Value));
                    foreach (var lib in libs.Distinct(StringComparer.OrdinalIgnoreCase))
                    {
                        var common = IOPath.Combine(lib, @"steamapps\common");
                        if (Directory.Exists(common)) r.AddRange(Directory.GetDirectories(common));
                    }
                }
            }
            catch { }

            // Riot (LoL e Valorant)
            try
            {
                var meta = IOPath.Combine(pd, @"Riot Games\Metadata");
                if (Directory.Exists(meta))
                    foreach (var f in Directory.GetFiles(meta, "*.product_settings.yaml", SearchOption.AllDirectories))
                    {
                        var m = Regex.Match(File.ReadAllText(f), "product_install_full_path:\\s*\"?([^\"\\r\\n]+)");
                        if (m.Success) r.Add(m.Groups[1].Value.Trim().Replace('/', '\\'));
                    }
            }
            catch { }

            // "Aplicativos instalados" do Windows (Battle.net, EA, Ubisoft, Riot...)
            var keys = All.SelectMany(g => g.Keys).ToList();
            foreach (var hive in new[] { Registry.LocalMachine, Registry.CurrentUser })
                foreach (var path in new[] { @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall", @"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall" })
                {
                    try
                    {
                        using (var u = hive.OpenSubKey(path))
                        {
                            if (u == null) continue;
                            foreach (var sub in u.GetSubKeyNames())
                            {
                                try
                                {
                                    using (var k = u.OpenSubKey(sub))
                                    {
                                        var name = k.GetValue("DisplayName") as string;
                                        var loc = k.GetValue("InstallLocation") as string;
                                        if (name == null || string.IsNullOrWhiteSpace(loc)) continue;
                                        if (keys.Any(x => name.IndexOf(x, StringComparison.OrdinalIgnoreCase) >= 0)) r.Add(loc.Trim('"', ' '));
                                    }
                                }
                                catch { }
                            }
                        }
                    }
                    catch { }
                }

            // pastas padrão
            foreach (var d in DriveInfo.GetDrives())
            {
                try
                {
                    if (d.DriveType != DriveType.Fixed || !d.IsReady) continue;
                    r.Add(IOPath.Combine(d.RootDirectory.FullName, "Riot Games"));
                    foreach (var n in new[] { "Games", "Jogos", @"Program Files\Epic Games", "SteamLibrary\\steamapps\\common", "XboxGames" })
                    {
                        var dir = IOPath.Combine(d.RootDirectory.FullName, n);
                        if (Directory.Exists(dir)) r.AddRange(Directory.GetDirectories(dir));
                    }
                }
                catch { }
            }
            foreach (var n in new[] { "Overwatch", "Call of Duty", "Battle.net", @"Ubisoft\Ubisoft Game Launcher\games", "EA Games", "Steam\\steamapps\\common" })
            {
                r.Add(IOPath.Combine(pf86, n)); r.Add(IOPath.Combine(pf, n));
            }
            r.Add(IOPath.Combine(Local, @"Roblox\Versions"));
            r.Add(IOPath.Combine(pf86, @"Roblox\Versions"));

            return r.Where(x => { try { return Directory.Exists(x); } catch { return false; } }).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
        }

        // procura os .exe dos jogos dentro de uma pasta (até 6 níveis)
        static void SearchIn(string root, List<GameEntry> missing)
        {
            var queue = new Queue<KeyValuePair<string, int>>();
            queue.Enqueue(new KeyValuePair<string, int>(root, 0));
            int visited = 0;
            while (queue.Count > 0 && missing.Count > 0 && visited < 4000)
            {
                var cur = queue.Dequeue(); visited++;
                foreach (var g in missing.ToList())
                {
                    var exe = IOPath.Combine(cur.Key, g.Proc + ".exe");
                    if (File.Exists(exe)) { Remember(g.Id, exe); missing.Remove(g); }
                }
                if (cur.Value >= 6) continue;
                try
                {
                    foreach (var d in Directory.GetDirectories(cur.Key))
                    {
                        var n = IOPath.GetFileName(d);
                        if (n.StartsWith(".") || n.Equals("__pycache__") || n.Equals("Content", StringComparison.OrdinalIgnoreCase) || n.Equals("Paks", StringComparison.OrdinalIgnoreCase)) continue;
                        queue.Enqueue(new KeyValuePair<string, int>(d, cur.Value + 1));
                    }
                }
                catch { }
            }
        }

        public static void Scan()
        {
            Scanning = true;
            try
            {
                // jogos abertos agora (inclusive o cliente/launcher): o caminho vem do próprio processo
                foreach (var g in All.Where(x => x.Id != "minecraft"))
                {
                    foreach (var name in new[] { g.Proc }.Concat(g.Alt))
                        foreach (var p in Process.GetProcessesByName(name))
                        {
                            try
                            {
                                var file = p.MainModule.FileName;
                                if (name == g.Proc) Remember(g.Id, file);
                                else SearchIn(IOPath.GetDirectoryName(file), new List<GameEntry> { g });
                            }
                            catch { }
                        }
                }
                var missing = All.Where(g => g.Id != "minecraft" && ExeOf(g) == null).ToList();
                foreach (var root in Roots())
                {
                    if (missing.Count == 0) break;
                    SearchIn(root, missing);
                }
                Log.Write("Jogos: busca concluída, " + Found().Count + " jogo(s) encontrado(s).");
            }
            catch (Exception ex) { Log.Write("Jogos: erro na busca: " + ex.Message); }
            finally { Scanning = false; ScannedNow = true; }
        }

        // caminho do .exe, se o Modo Jogo ou você já anotou
        public static string ExeOf(GameEntry g)
        {
            var mine = PerGame.List().FirstOrDefault(p => IOPath.GetFileNameWithoutExtension(p).Equals(g.Proc, StringComparison.OrdinalIgnoreCase));
            if (mine != null) return mine;
            string f;
            return Found().TryGetValue(g.Id, out f) ? f : null;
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
