// Shy Boost - tutorial em passos: o que ativar e o que não ativar
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace OtimizadorJogos
{
    public class TutStep
    {
        public string Titulo, Glyph, Cor, Texto, Ir, IrTexto;
        public List<string[]> Itens = new List<string[]>();     // { tipo, texto }  tipo: s = ative, n = não ative, l = leia antes, i = dica
    }

    public partial class Ui
    {
        int tutStep;

        static TutStep TS(string titulo, string glyph, string cor, string texto, string ir, string irTexto, params string[] itens)
        {
            var s = new TutStep { Titulo = titulo, Glyph = glyph, Cor = cor, Texto = texto, Ir = ir, IrTexto = irTexto };
            foreach (var it in itens) s.Itens.Add(new[] { it.Substring(0, 1), it.Substring(2) });
            return s;
        }

        static readonly List<TutStep> Tut = new List<TutStep>
        {
            TS("Bem-vindo ao " + AppInfo.Nome, "", Cor.Accent,
              "Em poucos passos você vê o que vale a pena ativar e o que é melhor deixar quieto. Cada ajuste no app tem um selo que já diz isso:", null, null,
              "s Recomendado (verde): pode ativar sem medo.",
              "i Opcional (azul): ajuda em alguns casos, não faz mal.",
              "l Leia antes (amarelo): só ative se entender o aviso que aparece ao abrir o item.",
              "n Não recomendado (vermelho): deixe desligado, a não ser que saiba muito bem o que está fazendo.",
              "i Tudo que o app muda pode ser desfeito depois."),

            TS("1. Crie um ponto de restauração", "", Cor.Blue,
              "É uma \"foto\" do Windows de agora. Se algo der muito errado, você volta o PC para como estava. Leva uns segundos.", "restore", "Criar agora",
              "s Faça isso antes de mudar qualquer coisa pela primeira vez.",
              "i Depois, sempre que for ativar algo com selo amarelo, vale criar outro."),

            TS("2. Use o OTIMIZAR AGORA", "", Cor.Green,
              "No Início, o botão OTIMIZAR AGORA aplica de uma vez só os ajustes com selo verde (Recomendado). É o jeito mais seguro de começar.", "Visao", "Ir para o Início",
              "s Escolha \"Otimizar com ponto de restauração\".",
              "s Reinicie o PC quando terminar.",
              "i Ele nunca ativa itens amarelos ou vermelhos sozinho."),

            TS("3. Input Lag e Windows: o que ativar", "", Cor.Green,
              "Nessas abas você ativa um por um. Abra cada item para ler o que ele faz antes de ligar.", "InputLag", "Ir para Input Lag",
              "s Tudo com selo verde que o OTIMIZAR AGORA não ativou.",
              "i Os azuis (Opcional) são seguros; ative se a explicação servir para você.",
              "l Leia antes de ativar: Interrupções MSI, Desligar o dynamic tick, MPO desligado, Integridade de Memória (HVCI) desligada, Plataforma de Máquina Virtual desligada, Serviços agrupados, Hibernação desligada, Localização desligada, OneDrive desligado.",
              "i Plataforma de Máquina Virtual: se desligar, emuladores de Android e o WSL param de funcionar."),

            TS("4. Input Lag e Windows: o que NÃO ativar", "", Cor.Red,
              "Estes dão pouco ou nenhum FPS e trazem risco: PC mais quente, menos seguro ou sem atualizações. Deixe desligados.", "Windows", "Ir para Windows",
              "n Idle desligado e C-states limitados a C1 (o processador nunca descansa: esquenta e gasta mais energia).",
              "n Mitigações de CPU desligadas (deixa o PC vulnerável a ataques).",
              "n Afinidade de interrupção da placa de vídeo e Driver de energia da GPU desligado.",
              "n Prefetch desligado e Manutenção automática desligada.",
              "n Controle de Conta de Usuário (UAC) desligado.",
              "n Atualizações automáticas desligadas (você perde correções de segurança)."),

            TS("5. Serviços e apps", "", Cor.Yellow,
              "Aqui você desliga serviços do Windows e programas que abrem junto com o PC.", "Servicos", "Ir para Serviços e apps",
              "s Nível de serviços Mínimo: seguro para qualquer PC.",
              "i Nível Médio: desliga mais coisas. Leia a lista antes.",
              "l Nível Extremo: só se souber o que cada serviço faz. Pode desligar coisas que você usa (impressora, Bluetooth, Xbox...).",
              "s Inicialização: desligue os programas marcados \"Pode desligar\".",
              "n Não desligue os marcados \"Deixe ligado\" (drivers de áudio, vídeo, touchpad, antivírus).",
              "i Apps do Windows: remova só os que você tem certeza que não usa."),

            TS("6. Jogos", "", Cor.Accent,
              "A aba Jogos deixa cada jogo no ponto.", "Jogos", "Ir para Jogos",
              "s Ligue o Modo Jogo: quando um jogo abre, ele põe o PC no máximo e volta tudo ao fechar.",
              "s Escolha os apps para fechar durante o jogo (navegador, launchers). Deixe o Discord se você usa chamada.",
              "s Fortnite e Minecraft: perfil Competitivo para o máximo de FPS, Equilibrado para o dia a dia. Feche o jogo antes de salvar.",
              "s Na página de cada jogo, ligue GPU dedicada (importante em notebook).",
              "i Confira se o monitor está na taxa máxima (144 Hz, 165 Hz...), no fim da aba Jogos."),

            TS("7. Manutenção", "", Cor.Blue,
              "Coisas para fazer de vez em quando.", "Limpeza", "Ir para Limpeza",
              "s Limpeza: apague os arquivos temporários. A limpeza automática semanal é opcional.",
              "n Não limpe o cache de shaders sem motivo: os jogos engasgam até recriar. Só limpe se tiver bug gráfico.",
              "s Drivers: atualize o driver de vídeo pelo NVIDIA app ou pelo site do fabricante.",
              "n Não use programas \"atualizadores de driver\".",
              "i Rede: faça o teste. Cabo é melhor que Wi-Fi. Trocar o DNS é opcional."),

            TS("8. Se algo der errado", "", Cor.Yellow,
              "Nada aqui é permanente.", "Config", "Ir para Configurações",
              "s Cada ajuste tem o botão Desfazer, que volta exatamente o valor de antes.",
              "s Configurações → Desfazer tudo volta todos os ajustes e serviços de uma vez.",
              "i O histórico (botão no topo) mostra tudo que o app mudou e quando.",
              "i Último recurso: o ponto de restauração do Windows que você criou no passo 1.")
        };

        public void ShowTutorial(int start = 0)
        {
            if (dialogOpen) return;
            tutStep = Math.Max(0, Math.Min(Tut.Count - 1, start));
            var card = DialogCard(560);
            var host = new ContentControl();
            card.Child = host;
            Action close = null;
            Action render = null;
            close = () =>
            {
                CloseOverlay();
                if (!Settings.TutorialVisto) { Settings.TutorialVisto = true; Settings.Save(); }
            };
            render = () =>
            {
                var st = Tut[tutStep];
                var root = new DockPanel();

                // rodapé
                var foot = new DockPanel { Margin = new Thickness(0, 18, 0, 0) };
                DockPanel.SetDock(foot, Dock.Bottom);
                var dots = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                for (int i = 0; i < Tut.Count; i++)
                {
                    int idx = i;
                    var d = new Border { Width = i == tutStep ? 18 : 7, Height = 7, CornerRadius = new CornerRadius(4), Margin = new Thickness(0, 0, 5, 0), Cursor = System.Windows.Input.Cursors.Hand,
                                         Background = i == tutStep ? AccentGrad() : B(i < tutStep ? "#66FFFFFF" : "#26FFFFFF") };
                    d.MouseLeftButtonUp += (s, e) => { tutStep = idx; render(); };
                    dots.Children.Add(d);
                }
                foot.Children.Add(dots);
                var btns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                bool last = tutStep == Tut.Count - 1;
                if (tutStep > 0)
                {
                    var back = Btn("Anterior", () => { tutStep--; render(); }, true);
                    back.Margin = new Thickness(0, 0, 8, 0);
                    btns.Children.Add(back);
                }
                btns.Children.Add(Btn(last ? "Concluir" : tutStep == 0 ? "Começar" : "Próximo", () => { if (last) close(); else { tutStep++; render(); } }));
                DockPanel.SetDock(btns, Dock.Right);
                foot.Children.Add(btns);
                root.Children.Add(foot);

                // conteúdo
                var sp = new StackPanel();
                var top = new DockPanel();
                var skip = Text(last ? "" : "Fechar", 11.5, Cor.Sub);
                skip.Cursor = System.Windows.Input.Cursors.Hand; skip.VerticalAlignment = VerticalAlignment.Top;
                skip.MouseLeftButtonUp += (s, e) => close();
                DockPanel.SetDock(skip, Dock.Right);
                top.Children.Add(skip);
                top.Children.Add(Text(tutStep == 0 ? "Tutorial" : "Passo " + tutStep + " de " + (Tut.Count - 1), 11.5, Cor.Sub, true));
                sp.Children.Add(top);
                var head = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
                head.Children.Add(IconSquare(st.Glyph, st.Cor, 40));
                var ht = Text(st.Titulo, 18, Cor.Text, true); ht.VerticalAlignment = VerticalAlignment.Center; ht.Margin = new Thickness(14, 0, 0, 0);
                head.Children.Add(ht);
                sp.Children.Add(head);
                var tx = Text(st.Texto, 12.5, "#CFCAE6"); tx.Margin = new Thickness(0, 14, 0, 6);
                sp.Children.Add(tx);
                foreach (var it in st.Itens)
                {
                    string g = it[0] == "s" ? "" : it[0] == "n" ? "" : it[0] == "l" ? "" : "";
                    string c = it[0] == "s" ? Cor.Green : it[0] == "n" ? Cor.Red : it[0] == "l" ? Cor.Yellow : Cor.Blue;
                    var row = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
                    var ic = Icon(g, 11, c); ic.Margin = new Thickness(2, 3, 10, 0); ic.VerticalAlignment = VerticalAlignment.Top;
                    DockPanel.SetDock(ic, Dock.Left);
                    row.Children.Add(ic);
                    row.Children.Add(Text(it[1], 12.5, Cor.Text));
                    sp.Children.Add(row);
                }
                if (st.Ir != null)
                {
                    string ir = st.Ir;
                    var go = Btn(st.IrTexto, () =>
                    {
                        if (ir == "restore") { close(); CreateRestorePoint(); return; }
                        close();
                        if (ir == "Servicos") GoOpt("Servicos"); else Go(ir);
                        Status("Para continuar o tutorial: Configurações → Ver tutorial.");
                    }, true);
                    go.HorizontalAlignment = HorizontalAlignment.Left; go.Margin = new Thickness(0, 16, 0, 0);
                    sp.Children.Add(go);
                }
                root.Children.Add(new ScrollViewer { Content = sp, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
                host.Content = root;
            };
            render();
            OpenOverlay(card);
        }
    }
}
