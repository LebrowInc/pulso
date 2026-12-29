// Contas sobre os quadros. Não fala com o Windows: recebe horários e devolve números, por isso dá para testar sozinho.
using System;
using System.Collections.Generic;

namespace Pulso
{
    public enum Origem { Nucleo = 1, D3D9 = 2, Dxgi = 3 }

    public struct ResumoFps
    {
        public bool Tem;
        public double Fps;        // último segundo
        public double TempoMs;    // tempo médio de quadro no último segundo
        public double Baixo1;     // média dos 1% quadros mais lentos, em FPS
        public double Baixo01;    // o mesmo para 0,1%
        public int Amostras;
    }

    // Uma sequência de quadros de um mesmo lugar (um processo, uma cadeia de troca).
    sealed class Fila
    {
        const int Cabe = 16384;
        readonly double[] quando = new double[Cabe];
        int proximo, total;
        public Origem Origem;
        public double Ultimo;

        public void Soma(double t)
        {
            quando[proximo] = t; proximo = (proximo + 1) % Cabe; if (total < Cabe) total++;
            Ultimo = t;
        }

        // i = 0 é o mais novo
        public double Atras(int i) { return quando[(proximo - 1 - i + Cabe + Cabe) % Cabe]; }
        public int Total { get { return total; } }

        public int ContaDesde(double desde)
        {
            int n = 0; while (n < total && Atras(n) >= desde) n++;
            return n;
        }
    }

    public sealed class Quadros
    {
        // Um intervalo maior que isto é o jogo parado (carregando, minimizado), não um quadro lento.
        public const double PausaS = 1.0;

        readonly Dictionary<long, Fila> filas = new Dictionary<long, Fila>();
        readonly Dictionary<int, List<long>> porProcesso = new Dictionary<int, List<long>>();
        readonly object trava = new object();

        // Avisa cada quadro novo da fila que vale para o processo: (processo, horário, tempo do quadro em ms).
        public event Action<int, double, double> Quadro;

        public void Chegou(int pid, ulong cadeia, Origem origem, double t)
        {
            double ms = 0; bool vale = false;
            lock (trava)
            {
                long chave = ((long)pid << 32) ^ (long)(cadeia * 2654435761UL & 0xFFFFFFFFUL) ^ ((long)origem << 56);
                Fila f;
                if (!filas.TryGetValue(chave, out f))
                {
                    f = new Fila { Origem = origem };
                    filas[chave] = f;
                    List<long> l;
                    if (!porProcesso.TryGetValue(pid, out l)) porProcesso[pid] = l = new List<long>();
                    l.Add(chave);
                }
                if (f.Total > 0)
                {
                    ms = (t - f.Ultimo) * 1000.0;
                    // Os blocos do Windows podem chegar fora de ordem; um quadro atrasado é descartado.
                    if (ms <= 0) return;
                }
                f.Soma(t);
                if (Quadro != null && ms > 0 && ms < PausaS * 1000) vale = Escolhida(pid, t) == f;
            }
            if (vale) Quadro(pid, t, ms);
        }

        // A fila que representa o processo: a origem mais fiel que ainda está viva e, entre elas, a mais ativa.
        Fila Escolhida(int pid, double agora)
        {
            List<long> l;
            if (!porProcesso.TryGetValue(pid, out l)) return null;
            Fila melhor = null; int melhorN = 0;
            foreach (long c in l)
            {
                Fila f = filas[c];
                if (agora - f.Ultimo > 2.0) continue;
                int n = f.ContaDesde(agora - 1.0);
                if (melhor == null || f.Origem > melhor.Origem || (f.Origem == melhor.Origem && n > melhorN)) { melhor = f; melhorN = n; }
            }
            return melhor;
        }

        public ResumoFps Resumo(int pid, double agora, double janelaBaixosS)
        {
            var r = new ResumoFps();
            double[] tempos; int n = 0;
            lock (trava)
            {
                Fila f = Escolhida(pid, agora);
                if (f == null || f.Total < 2) return r;

                // FPS do último segundo, medido entre o primeiro e o último quadro da janela.
                int c = f.ContaDesde(f.Ultimo - 1.0);
                if (c < 2) c = 2;
                double vao = f.Atras(0) - f.Atras(c - 1);
                if (vao <= 0) return r;
                r.Fps = (c - 1) / vao;
                r.TempoMs = vao * 1000.0 / (c - 1);
                if (agora - f.Ultimo > 1.0) { r.Fps = 0; r.TempoMs = 0; }

                int d = f.ContaDesde(agora - janelaBaixosS);
                tempos = new double[Math.Max(0, d - 1)];
                for (int i = 0; i + 1 < d; i++)
                {
                    double ms = (f.Atras(i) - f.Atras(i + 1)) * 1000.0;
                    if (ms < PausaS * 1000) tempos[n++] = ms;
                }
            }
            r.Tem = true;
            r.Amostras = n;
            if (n > 0)
            {
                Array.Sort(tempos, 0, n);
                r.Baixo1 = FpsDosPiores(tempos, n, 0.01);
                r.Baixo01 = FpsDosPiores(tempos, n, 0.001);
            }
            return r;
        }

        // Recebe os tempos em ordem crescente e devolve o FPS correspondente à média da fatia mais lenta.
        public static double FpsDosPiores(double[] emOrdem, int n, double fatia)
        {
            if (n <= 0) return 0;
            int k = Math.Max(1, (int)Math.Round(n * fatia));
            double s = 0; for (int i = n - k; i < n; i++) s += emOrdem[i];
            return s > 0 ? 1000.0 * k / s : 0;
        }

        // Os últimos tempos de quadro, do mais antigo para o mais novo. Devolve quantos preencheu.
        public int Ultimos(int pid, double agora, double[] destino)
        {
            lock (trava)
            {
                Fila f = Escolhida(pid, agora);
                if (f == null) return 0;
                int n = Math.Min(destino.Length, f.Total - 1);
                for (int i = 0; i < n; i++) destino[n - 1 - i] = Math.Min(PausaS * 1000, (f.Atras(i) - f.Atras(i + 1)) * 1000.0);
                return Math.Max(0, n);
            }
        }

        public void Limpa(double agora)
        {
            lock (trava)
            {
                var velhas = new List<long>();
                foreach (var p in filas) if (agora - p.Value.Ultimo > 15) velhas.Add(p.Key);
                foreach (long c in velhas) filas.Remove(c);
                if (velhas.Count == 0) return;
                var vazios = new List<int>();
                foreach (var p in porProcesso) { p.Value.RemoveAll(c => !filas.ContainsKey(c)); if (p.Value.Count == 0) vazios.Add(p.Key); }
                foreach (int pid in vazios) porProcesso.Remove(pid);
            }
        }
    }
}
