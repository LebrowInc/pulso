// O painel que vai por cima do jogo. O mesmo desenho serve para o jogo e para a prévia na tela.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace Pulso
{
    public sealed class Cena
    {
        public Leituras Leituras = new Leituras();
        public ResumoFps Fps;
        public double[] Tempos = new double[180];
        public int Quantos;
        public double MedindoS = -1;   // menor que zero: não está medindo
        public int TelaHz;             // zero: não se sabe
        public bool Exemplo;           // prévia: o FPS é inventado, então não se diz o que está limitando
    }

    public static class Letras
    {
        public static string Raiz = "pack://application:,,,/";
        static FontFamily texto, titulo;
        static readonly string esquema = System.IO.Packaging.PackUriHelper.UriSchemePack;
        static FontFamily Familia(string nome) { if (esquema == null) return null; return new FontFamily(new Uri(Raiz), "./fontes/#" + nome); }
        public static FontFamily Texto { get { return texto ?? (texto = Familia("Archivo")); } }
        public static FontFamily Titulo { get { return titulo ?? (titulo = Familia("Archivo Expanded")); } }
    }

    public static class Desenho
    {
        static SolidColorBrush Cor(byte a, byte r, byte g, byte b) { var p = new SolidColorBrush(Color.FromArgb(a, r, g, b)); p.Freeze(); return p; }
        public static readonly SolidColorBrush Branco = Cor(255, 255, 255, 255), Apagado = Cor(255, 176, 180, 190), Sombra = Cor(190, 0, 0, 0),
            Destaque = Cor(255, 255, 92, 110), Ambar = Cor(255, 255, 181, 71), Vermelho = Cor(255, 255, 90, 95), Verde = Cor(255, 92, 226, 150),
            Linha = Cor(34, 255, 255, 255);

        // As linhas da lista, na ordem em que aparecem: número da medida e como ela se chama no jogo.
        public static readonly string[][][] Blocos =
        {
            new[] { new[] { "gpu.uso", "GPU uso" }, new[] { "gpu.temp", "GPU temperatura" }, new[] { "gpu.ponto", "GPU junção" }, new[] { "gpu.watts", "GPU consumo" },
                    new[] { "gpu.clock", "GPU relógio" }, new[] { "gpu.volts", "GPU tensão" }, new[] { "gpu.fan", "GPU ventoinha" }, new[] { "vram.uso", "VRAM" } },
            new[] { new[] { "cpu.uso", "CPU uso" }, new[] { "cpu.temp", "CPU temperatura" }, new[] { "cpu.watts", "CPU consumo" },
                    new[] { "cpu.clock", "CPU relógio" }, new[] { "cpu.volts", "CPU tensão" }, new[] { "cpu.fan", "CPU ventoinha" } },
            new[] { new[] { "ram.uso", "RAM" }, new[] { "ram.clock", "RAM frequência" }, new[] { "ram.tempos", "RAM latências" }, new[] { "placa.12v", "Fonte 12 V" } },
            new[] { new[] { "disco.uso", "Disco uso" }, new[] { "disco.le", "Disco leitura" }, new[] { "disco.grava", "Disco gravação" }, new[] { "disco.temp", "Disco temperatura" } },
            new[] { new[] { "rede.desce", "Download" }, new[] { "rede.sobe", "Upload" } },
        };

        static Typeface Face(FontFamily f, FontWeight peso) { return new Typeface(f, FontStyles.Normal, peso, FontStretches.Normal); }

        // Montar texto é o que mais gasta; a maioria dos textos se repete de um desenho para o outro.
        static readonly Dictionary<string, FormattedText> prontos = new Dictionary<string, FormattedText>();

        static FormattedText T(string s, double tam, Brush cor, FontWeight peso, bool titulo = false)
        {
            string chave = s + "|" + tam.ToString("0.#") + "|" + cor.GetHashCode() + "|" + peso.ToOpenTypeWeight() + (titulo ? "t" : "");
            FormattedText pronto;
            if (prontos.TryGetValue(chave, out pronto)) return pronto;
            if (prontos.Count > 800) prontos.Clear();
#pragma warning disable 618
            var t = new FormattedText(s, Medidas.Br, FlowDirection.LeftToRight,
                titulo ? Face(Letras.Titulo, FontWeights.Black) : Face(Letras.Texto, peso), tam, cor, null, TextFormattingMode.Ideal);
#pragma warning restore 618
            prontos[chave] = t;
            return t;
        }

        // Escreve com uma sombra curta, para ler também sobre cena clara. Com dc nulo, não faz nada.
        static void Escreve(DrawingContext dc, string s, double tam, Brush cor, FontWeight peso, double x, double y, bool titulo = false)
        {
            if (dc == null) return;
            dc.DrawText(T(s, tam, Sombra, peso, titulo), new Point(x + 1, y + 1));
            dc.DrawText(T(s, tam, cor, peso, titulo), new Point(x, y));
        }

        static double Larg(string s, double tam, FontWeight peso, bool titulo = false) { return T(s, tam, Branco, peso, titulo).WidthIncludingTrailingWhitespace; }

        static void AteADireita(DrawingContext dc, string s, double tam, Brush cor, FontWeight peso, double fim, double y)
        {
            Escreve(dc, s, tam, cor, peso, fim - Larg(s, tam, peso), y);
        }

        static Brush CorDe(Alerta a) { return a == Alerta.Critico ? Vermelho : a == Alerta.Atencao ? Ambar : Branco; }

        static Brush CorDoFps(Cena c) { return c.Fps.Tem && c.Fps.Fps > 0 ? Branco : Apagado; }
        static string NumeroFps(Cena c) { return c.Fps.Tem && c.Fps.Fps > 0 ? Math.Round(c.Fps.Fps).ToString("0", Medidas.Br) : "–"; }

        struct Valor { public string Texto; public Brush Cor; }

        static List<Valor> Valores(Cena c, Config cfg, string grupo)
        {
            var l = new List<Valor>();
            foreach (var m in Medidas.Todas)
            {
                if (m.Grupo != grupo || !cfg.Mostra(m.Id)) continue;
                string s = m.Texto(c.Leituras);
                if (s != null) l.Add(new Valor { Texto = s, Cor = CorDe(m.Alerta(c.Leituras)) });
            }
            return l;
        }

        // O que está mandando no FPS agora. Só afirma o que os números sustentam; sem base, devolve null.
        public static string Aviso(Cena c, out Brush cor)
        {
            var l = c.Leituras;
            cor = Apagado;
            if (c.Exemplo) return "Aqui aparece o que está limitando";
            cor = Vermelho;
            if (l.GpuTemp >= 90) return "Vídeo muito quente";
            if (l.CpuTemp >= 90) return "Processador muito quente";
            if (!c.Fps.Tem || c.Fps.Fps <= 0) return null;
            cor = Ambar;
            if (l.GpuUso >= 95) return "Limite agora: placa de vídeo";
            cor = Verde;
            if (c.TelaHz > 0 && c.Fps.Fps >= c.TelaHz * 0.97) return "No máximo da tela";
            if (float.IsNaN(l.GpuUso)) return null;
            cor = Ambar;
            if (l.GpuUso < 85) return "Limite: processador ou jogo";
            cor = Verde;
            return "Tudo normal";
        }

        // dc nulo: só mede. Devolve o tamanho em pontos independentes da tela.
        public static Size Pinta(DrawingContext dc, Cena c, Config cfg)
        {
            if (cfg.Estilo == Estilo.SoFps) return SoFps(dc, c, cfg);
            if (cfg.Estilo == Estilo.Faixa) return Faixa(dc, c, cfg);
            return Lista(dc, c, cfg);
        }

        static void Fundo(DrawingContext dc, Size s, Config cfg)
        {
            if (dc == null) return;
            var f = new SolidColorBrush(Color.FromArgb((byte)(cfg.Fundo * 255), 0, 0, 0));
            dc.DrawRectangle(f, null, new Rect(s));
        }

        static void Medindo(DrawingContext dc, Cena c, double x, double y)
        {
            var t = TimeSpan.FromSeconds(c.MedindoS);
            if (dc == null) return;
            dc.DrawEllipse(Vermelho, null, new Point(x + 4, y + 8), 4, 4);
            Escreve(dc, "Medindo " + ((int)t.TotalMinutes).ToString("00") + ":" + t.Seconds.ToString("00"), 12, Branco, FontWeights.SemiBold, x + 14, y);
        }

        static Size SoFps(DrawingContext dc, Cena c, Config cfg)
        {
            string n = NumeroFps(c);
            double ln = Math.Max(Larg(n, 30, FontWeights.Black, true), Larg("000", 30, FontWeights.Black, true));
            double lf = Larg("FPS", 11, FontWeights.Bold);
            var s = new Size(12 + ln + 6 + lf + 12, c.MedindoS >= 0 ? 68 : 48);
            Fundo(dc, s, cfg);
            Escreve(dc, n, 30, CorDoFps(c), FontWeights.Black, 12 + ln - Larg(n, 30, FontWeights.Black, true), 6, true);
            Escreve(dc, "FPS", 11, Destaque, FontWeights.Bold, 12 + ln + 6, 23);
            if (c.MedindoS >= 0) Medindo(dc, c, 12, 46);
            return s;
        }

        static void Grafico(DrawingContext dc, Cena c, Rect r)
        {
            if (dc == null) return;
            dc.DrawLine(new Pen(Linha, 1), new Point(r.Left, r.Bottom + 0.5), new Point(r.Right, r.Bottom + 0.5));
            if (c.Quantos < 2) return;
            double media = c.Fps.TempoMs > 0 ? c.Fps.TempoMs : 16.7;
            double teto = Math.Max(media * 2.4, 8);
            int n = Math.Min(c.Quantos, c.Tempos.Length);
            double passo = r.Width / (c.Tempos.Length - 1);
            var g = new StreamGeometry(); var area = new StreamGeometry();
            var picos = new List<Point>();
            using (var p = g.Open())
            using (var q = area.Open())
            {
                q.BeginFigure(new Point(r.Right - (n - 1) * passo, r.Bottom), true, true);
                for (int i = 0; i < n; i++)
                {
                    double v = c.Tempos[c.Quantos - n + i];
                    var ponto = new Point(r.Right - (n - 1 - i) * passo, r.Bottom - Math.Min(1, v / teto) * r.Height);
                    if (i == 0) p.BeginFigure(ponto, false, false); else p.LineTo(ponto, true, false);
                    q.LineTo(ponto, false, false);
                    if (v > media * 2 && v > media + 6) picos.Add(ponto); // engasgo
                }
                q.LineTo(new Point(r.Right, r.Bottom), false, false);
            }
            g.Freeze(); area.Freeze();
            dc.DrawGeometry(new LinearGradientBrush(Color.FromArgb(110, 255, 62, 82), Color.FromArgb(0, 255, 62, 82), 90), null, area);
            dc.DrawGeometry(null, new Pen(Branco, 1.3) { LineJoin = PenLineJoin.Round }, g);
            foreach (var p in picos) dc.DrawEllipse(Ambar, null, p, 2.2, 2.2);
        }

        const double LargLista = 216, Margem = 12;

        // "97%" vira "97 %"; o que o nome da linha já diz (lê, grava, junção) sai do número.
        static string NaLista(string s)
        {
            foreach (string sobra in new[] { "lê ", "grava ", "↓ ", "↑ ", " junção" }) s = s.Replace(sobra, "");
            foreach (string u in new[] { "%", "°C" }) if (s.EndsWith(u)) return s.Substring(0, s.Length - u.Length) + " " + u;
            return s;
        }

        static Size Lista(DrawingContext dc, Cena c, Config cfg)
        {
            var s = new Size(LargLista, Math.Max(36, CorpoDaLista(null, c, cfg)));
            Fundo(dc, s, cfg);
            if (dc != null) CorpoDaLista(dc, c, cfg);
            return s;
        }

        // Nome de um lado, número do outro. Devolve a altura; com dc nulo, só mede.
        static double CorpoDaLista(DrawingContext dc, Cena c, Config cfg)
        {
            const double m = Margem, fim = LargLista - Margem;
            bool fps = cfg.Mostra("fps"), grafico = cfg.Mostra("fps.grafico"), baixos = cfg.Mostra("fps.baixos");
            double y = 4;
            if (fps)
            {
                string n = NumeroFps(c);
                Escreve(dc, n, 42, CorDoFps(c), FontWeights.Black, m - 2, y - 4, true);
                double x = m + Larg(n, 42, FontWeights.Black, true) + 5;
                Escreve(dc, "FPS", 13, Destaque, FontWeights.Bold, x, y + 10);
                if (c.Fps.Tem && c.Fps.TempoMs > 0) Escreve(dc, c.Fps.TempoMs.ToString("0.0", Medidas.Br) + " ms", 11.5, Apagado, FontWeights.Medium, x, y + 26);
                y += 50;
            }
            if (grafico) { y += 2; Grafico(dc, c, new Rect(m, y, fim - m, 24)); y += 30; }
            if (baixos)
            {
                bool tem = c.Fps.Tem && c.Fps.Baixo1 > 0;
                Escreve(dc, "1% " + (tem ? c.Fps.Baixo1.ToString("0", Medidas.Br) : "–"), 12, Branco, FontWeights.Bold, m, y);
                AteADireita(dc, "0,1% " + (tem ? c.Fps.Baixo01.ToString("0", Medidas.Br) : "–"), 12, Branco, FontWeights.Bold, fim, y);
                y += 22;
            }

            bool algoEmCima = fps || grafico || baixos, primeiro = true;
            foreach (var bloco in Blocos)
            {
                bool comecou = false;
                foreach (var linha in bloco)
                {
                    var medida = Medidas.Por(linha[0]);
                    if (!cfg.Mostra(medida.Id)) continue;
                    string v = medida.Texto(c.Leituras);
                    if (v == null) continue;                    // o que o computador não informa não ocupa lugar
                    if (!comecou)
                    {
                        // um traço separa os blocos; entre o topo e o primeiro bloco também
                        if (!primeiro || (algoEmCima && !baixos)) { if (dc != null) dc.DrawRectangle(Linha, null, new Rect(m, y + 3, fim - m, 1)); y += 9; }
                        comecou = true; primeiro = false;
                    }
                    Brush cor = CorDe(medida.Alerta(c.Leituras));
                    if (cor == Branco && ((medida.Id == "gpu.uso" && c.Leituras.GpuUso >= 95) || (medida.Id == "cpu.uso" && c.Leituras.CpuUso >= 95))) cor = Ambar;
                    Escreve(dc, linha[1], 12, Destaque, FontWeights.SemiBold, m, y);
                    AteADireita(dc, NaLista(v), 12.5, cor, FontWeights.Bold, fim, y - 0.5);
                    y += 17;
                }
            }

            if (cfg.Mostra("aviso"))
            {
                Brush cor; string aviso = Aviso(c, out cor);
                if (aviso != null) { y += 6; Escreve(dc, aviso, 11, cor, FontWeights.Bold, m, y); y += 15; }
            }
            if (c.MedindoS >= 0) { y += 5; Medindo(dc, c, m, y); y += 16; }
            return y + 7;
        }

        static Size Faixa(DrawingContext dc, Cena c, Config cfg)
        {
            const double m = 14, alto = 36, entre = 10;
            // Na faixa cabe o essencial de cada grupo, na ordem do catálogo.
            var blocos = new List<KeyValuePair<string, List<Valor>>>();
            foreach (string g in new[] { "CPU", "GPU", "VRAM", "RAM", "DISCO", "REDE" })
            {
                var vs = Valores(c, cfg, g);
                if (vs.Count > 0) blocos.Add(new KeyValuePair<string, List<Valor>>(g, vs.GetRange(0, Math.Min(g == "GPU" || g == "CPU" ? 3 : g == "DISCO" || g == "REDE" ? 2 : 1, vs.Count))));
            }
            // A frequência ocupa muito e diz pouco numa linha só: sai quando há temperatura para mostrar.
            foreach (string g in new[] { "CPU", "GPU" })
            {
                int i = blocos.FindIndex(b => b.Key == g); if (i < 0) continue;
                var todos = Valores(c, cfg, g);
                if (todos.Count > 3) { var semClock = todos.FindAll(v => !v.Texto.EndsWith(" MHz")); blocos[i] = new KeyValuePair<string, List<Valor>>(g, semClock.GetRange(0, Math.Min(3, semClock.Count))); }
            }

            string n = NumeroFps(c);
            double x = m;
            var passos = new List<Action>();
            if (cfg.Mostra("fps"))
            {
                double ln = Math.Max(Larg(n, 19, FontWeights.Black, true), Larg("000", 19, FontWeights.Black, true));
                double xn = x + ln - Larg(n, 19, FontWeights.Black, true);
                passos.Add(() => Escreve(dc, n, 19, CorDoFps(c), FontWeights.Black, xn, 6, true));
                x += ln + 5;
                double xf = x; passos.Add(() => Escreve(dc, "FPS", 10, Destaque, FontWeights.Bold, xf, 15));
                x += Larg("FPS", 10, FontWeights.Bold) + entre * 2;
            }
            foreach (var b in blocos)
            {
                double xr = x; string nome = b.Key; passos.Add(() => Escreve(dc, nome, 10, Destaque, FontWeights.Bold, xr, 13));
                x += Larg(nome, 10, FontWeights.Bold) + 7;
                foreach (var v in b.Value)
                {
                    double xv = x; var val = v; passos.Add(() => Escreve(dc, val.Texto, 13, val.Cor, FontWeights.SemiBold, xv, 10));
                    x += Larg(v.Texto, 13, FontWeights.SemiBold) + entre;
                }
                x += entre;
            }
            if (c.MedindoS >= 0) { double xm = x; passos.Add(() => Medindo(dc, c, xm, 10)); x += 112; }
            var s = new Size(Math.Max(80, x - entre + m - 6), alto);
            Fundo(dc, s, cfg);
            if (dc != null) foreach (var p in passos) p();
            return s;
        }
    }
}
