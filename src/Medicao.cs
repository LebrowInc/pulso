// Uma medição: guarda cada quadro e as leituras enquanto a pessoa joga e, no fim, faz o relatório.
// A "partida" é a medição que o Pulso faz sozinho; a manual é a do atalho, que leva também todos os quadros.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;

namespace Pulso
{
    public sealed class Relatorio
    {
        public string Jogo = "Jogo", Arquivo;
        public DateTime Quando;
        public bool Manual;
        public double DuracaoS, FpsMedio, Baixo1, Baixo01, FpsMinimo, FpsMaximo;
        public int Quadros, Engasgos;
        public float CpuUso = float.NaN, CpuTempMax = float.NaN, CpuWatts = float.NaN, GpuUso = float.NaN, GpuTempMax = float.NaN, GpuPontoMax = float.NaN, GpuWatts = float.NaN;
        public float[] Serie = new float[0]; // FPS ao longo do tempo, no máximo 600 pontos

        static string N(double v) { return v.ToString("0.###", CultureInfo.InvariantCulture); }

        public string[] Dados()
        {
            var s = new string[Serie.Length];
            for (int i = 0; i < s.Length; i++) s[i] = N(Serie[i]);
            return new[] {
                "jogo=" + Jogo, "quando=" + Quando.ToString("s"), "manual=" + Manual, "duracao=" + N(DuracaoS), "quadros=" + Quadros,
                "medio=" + N(FpsMedio), "baixo1=" + N(Baixo1), "baixo01=" + N(Baixo01), "minimo=" + N(FpsMinimo), "maximo=" + N(FpsMaximo), "engasgos=" + Engasgos,
                "cpu-uso=" + N(CpuUso), "cpu-temp=" + N(CpuTempMax), "cpu-watts=" + N(CpuWatts), "gpu-uso=" + N(GpuUso), "gpu-temp=" + N(GpuTempMax),
                "gpu-ponto=" + N(GpuPontoMax), "gpu-watts=" + N(GpuWatts), "serie=" + string.Join(";", s)
            };
        }

        // Devolve null quando o arquivo não é um relatório.
        public static Relatorio Le(IEnumerable<string> linhas)
        {
            var d = new Dictionary<string, string>();
            foreach (string l in linhas) { int i = l.IndexOf('='); if (i > 0) d[l.Substring(0, i)] = l.Substring(i + 1); }
            var r = new Relatorio();
            string v;
            if (!d.ContainsKey("medio") || !d.TryGetValue("quando", out v) || !DateTime.TryParse(v, CultureInfo.InvariantCulture, DateTimeStyles.None, out r.Quando)) return null;
            Func<string, double> num = k => { string t; double x; return d.TryGetValue(k, out t) && double.TryParse(t, NumberStyles.Float, CultureInfo.InvariantCulture, out x) ? x : double.NaN; };
            if (d.TryGetValue("jogo", out v)) r.Jogo = v;
            r.Manual = d.TryGetValue("manual", out v) && v == "True";
            r.DuracaoS = num("duracao"); r.FpsMedio = num("medio"); r.Baixo1 = num("baixo1"); r.Baixo01 = num("baixo01"); r.FpsMinimo = num("minimo"); r.FpsMaximo = num("maximo");
            double q = num("quadros"), e = num("engasgos");
            r.Quadros = double.IsNaN(q) ? 0 : (int)q; r.Engasgos = double.IsNaN(e) ? 0 : (int)e;
            r.CpuUso = (float)num("cpu-uso"); r.CpuTempMax = (float)num("cpu-temp"); r.CpuWatts = (float)num("cpu-watts"); r.GpuUso = (float)num("gpu-uso");
            r.GpuTempMax = (float)num("gpu-temp"); r.GpuPontoMax = (float)num("gpu-ponto"); r.GpuWatts = (float)num("gpu-watts");
            if (d.TryGetValue("serie", out v))
            {
                var l = new List<float>();
                foreach (string p in v.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
                { float x; if (float.TryParse(p, NumberStyles.Float, CultureInfo.InvariantCulture, out x)) l.Add(x); }
                r.Serie = l.ToArray();
            }
            return r;
        }

        // Da mais nova para a mais antiga.
        public static List<Relatorio> Todos(string pasta)
        {
            var l = new List<Relatorio>();
            if (!Directory.Exists(pasta)) return l;
            foreach (string f in Directory.GetFiles(pasta, "*.pulso"))
            {
                try { var r = Le(File.ReadAllLines(f, Encoding.UTF8)); if (r != null) { r.Arquivo = f; l.Add(r); } }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            l.Sort((a, b) => b.Quando.CompareTo(a.Quando));
            return l;
        }
    }

    public sealed class Acumulado
    {
        double soma; int n; public float Maior = float.NaN;
        public void Soma(float v)
        {
            if (float.IsNaN(v)) return;
            soma += v; n++; if (float.IsNaN(Maior) || v > Maior) Maior = v;
        }
        public float Media { get { return n == 0 ? float.NaN : (float)(soma / n); } }
    }

    public sealed class Medicao
    {
        public const int Limite = 4000000; // mais de duas horas a 500 FPS

        readonly List<float> tempos = new List<float>(1 << 16);
        readonly object trava = new object();
        public readonly int Pid;
        public readonly string Jogo;
        public readonly bool Manual;
        public readonly DateTime Inicio = DateTime.Now;
        readonly Acumulado cpuUso = new Acumulado(), cpuTemp = new Acumulado(), cpuWatts = new Acumulado(), gpuUso = new Acumulado(), gpuTemp = new Acumulado(), gpuPonto = new Acumulado(), gpuWatts = new Acumulado();

        public Medicao(int pid, string jogo, bool manual = true) { Pid = pid; Jogo = jogo; Manual = manual; }

        public void Quadro(double ms) { lock (trava) if (tempos.Count < Limite) tempos.Add((float)ms); }

        public void Amostra(Leituras l)
        {
            lock (trava)
            {
                cpuUso.Soma(l.CpuUso); cpuTemp.Soma(l.CpuTemp); cpuWatts.Soma(l.CpuWatts);
                gpuUso.Soma(l.GpuUso); gpuTemp.Soma(l.GpuTemp); gpuPonto.Soma(l.GpuPonto); gpuWatts.Soma(l.GpuWatts);
            }
        }

        public static Relatorio Conta(IList<float> ms)
        {
            var r = new Relatorio { Quadros = ms.Count };
            if (ms.Count == 0) return r;
            var em = new double[ms.Count]; double soma = 0;
            for (int i = 0; i < em.Length; i++) { em[i] = ms[i]; soma += ms[i]; }
            Array.Sort(em);
            r.DuracaoS = soma / 1000.0;
            r.FpsMedio = 1000.0 * em.Length / soma;
            r.Baixo1 = Pulso.Quadros.FpsDosPiores(em, em.Length, 0.01);
            r.Baixo01 = Pulso.Quadros.FpsDosPiores(em, em.Length, 0.001);
            r.FpsMinimo = 1000.0 / em[em.Length - 1];
            r.FpsMaximo = 1000.0 / em[0];
            double mediana = em[em.Length / 2];
            foreach (double t in em) if (t > mediana * 2 && t > mediana + 6) r.Engasgos++;
            r.Serie = Serie(ms, r.DuracaoS);
            return r;
        }

        // FPS em fatias iguais de tempo (pelo menos 1 segundo cada).
        static float[] Serie(IList<float> ms, double duracaoS)
        {
            double fatia = Math.Max(1.0, duracaoS / 600.0) * 1000.0, soma = 0;
            var l = new List<float>(); int n = 0;
            foreach (float t in ms)
            {
                soma += t; n++;
                if (soma >= fatia) { l.Add((float)(1000.0 * n / soma)); soma = 0; n = 0; }
            }
            if (soma >= fatia / 2 || (l.Count == 0 && n > 0)) l.Add((float)(1000.0 * n / soma));
            return l.ToArray();
        }

        public Relatorio Termina()
        {
            float[] copia; lock (trava) copia = tempos.ToArray();
            var r = Conta(copia);
            r.Jogo = Jogo; r.Quando = Inicio; r.Manual = Manual;
            lock (trava)
            {
                r.CpuUso = cpuUso.Media; r.CpuTempMax = cpuTemp.Maior; r.CpuWatts = cpuWatts.Media; r.GpuUso = gpuUso.Media;
                r.GpuTempMax = gpuTemp.Maior; r.GpuPontoMax = gpuPonto.Maior; r.GpuWatts = gpuWatts.Media;
            }
            return r;
        }

        static string NomeDeArquivo(string s)
        {
            foreach (char c in Path.GetInvalidFileNameChars()) s = s.Replace(c.ToString(), "");
            s = s.Trim();
            if (s.Length > 60) s = s.Substring(0, 60).Trim();
            return s.Length == 0 ? "Jogo" : s;
        }

        public static string PastaPadrao { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), @"Pulso\Medições"); } }

        // Grava o relatório (.pulso para o programa, .txt para ler) e, na manual, todos os quadros (.csv).
        public Relatorio Guarda(string pasta)
        {
            var r = Termina();
            if (r.Quadros == 0) return null;
            Directory.CreateDirectory(pasta);
            string basico = Path.Combine(pasta, Inicio.ToString("dd-MM-yyyy HH'h'mm'm'ss") + " - " + NomeDeArquivo(Jogo));
            var br = Medidas.Br;
            var s = new StringBuilder();
            s.AppendLine("Pulso — " + (Manual ? "medição" : "partida") + " de " + Jogo);
            s.AppendLine(Inicio.ToString("dd/MM/yyyy HH:mm", br) + " · " + TimeSpan.FromSeconds(r.DuracaoS).ToString(@"hh\:mm\:ss") + " · " + r.Quadros.ToString("N0", br) + " quadros");
            s.AppendLine();
            s.AppendLine("FPS médio:    " + r.FpsMedio.ToString("0.0", br));
            s.AppendLine("1% baixo:     " + r.Baixo1.ToString("0.0", br) + "   (média do 1% de quadros mais lentos)");
            s.AppendLine("0,1% baixo:   " + r.Baixo01.ToString("0.0", br));
            s.AppendLine("Pior quadro:  " + r.FpsMinimo.ToString("0.0", br));
            s.AppendLine("Engasgos:     " + r.Engasgos + "   (quadros com o dobro do tempo normal)");
            s.AppendLine();
            Action<string, float> linha = (nome, v) => { if (!float.IsNaN(v)) s.AppendLine((nome + ":").PadRight(32) + v.ToString("0", br)); };
            linha("CPU uso médio (%)", r.CpuUso); linha("CPU temperatura máxima (°C)", r.CpuTempMax); linha("CPU consumo médio (W)", r.CpuWatts);
            linha("GPU uso médio (%)", r.GpuUso); linha("GPU temperatura máxima (°C)", r.GpuTempMax); linha("GPU junção máxima (°C)", r.GpuPontoMax); linha("GPU consumo médio do chip (W)", r.GpuWatts);
            File.WriteAllText(basico + ".txt", s.ToString(), Encoding.UTF8);
            File.WriteAllLines(basico + ".pulso", r.Dados(), Encoding.UTF8);
            r.Arquivo = basico + ".pulso";

            if (Manual)
            {
                float[] copia; lock (trava) copia = tempos.ToArray();
                var csv = new StringBuilder("tempo_s;quadro_ms\r\n"); double t = 0;
                foreach (float ms in copia) { t += ms / 1000.0; csv.Append(t.ToString("0.0000", br)).Append(';').Append(ms.ToString("0.000", br)).Append("\r\n"); }
                File.WriteAllText(basico + ".csv", csv.ToString(), Encoding.UTF8);
            }
            return r;
        }
    }
}
