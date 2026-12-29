// Uma foto do computador: processador, memória e placa de vídeo. NaN quer dizer "não há como ler aqui".
using System;
using System.Collections.Generic;
using System.Management;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Pulso
{
    public sealed class Leituras
    {
        public float CpuUso = float.NaN, CpuMhz = float.NaN, CpuTemp = float.NaN, CpuWatts = float.NaN, CpuVolts = float.NaN, CpuFan = float.NaN;
        public float GpuUso = float.NaN, GpuMhz = float.NaN, GpuTemp = float.NaN, GpuPonto = float.NaN, GpuWatts = float.NaN, GpuVolts = float.NaN, GpuFan = float.NaN;
        public float VramMb = float.NaN, VramTotalMb = float.NaN;
        public float RamMb = float.NaN, RamTotalMb = float.NaN, RamMhz = float.NaN;
        public float Fonte12V = float.NaN;
        public float DiscoUso = float.NaN, DiscoLe = float.NaN, DiscoGrava = float.NaN, DiscoTemp = float.NaN; // velocidades em MB/s
        public float RedeDesce = float.NaN, RedeSobe = float.NaN; // Mbps
        public string FonteCpuTemp = "HWiNFO", FonteCpuWatts = "HWiNFO";
        public string Tempos; // latências da memória, como 16-18-18-36
        public string Cpu = "", Gpu = "";
        public bool PeloHwinfo;
        public string CaminhoGpu = "Windows", FonteUsoGpu = "Windows";
    }

    // Contadores de desempenho do Windows, pelos nomes em inglês para valerem em qualquer idioma.
    sealed class Contadores : IDisposable
    {
        [DllImport("pdh.dll")] static extern int PdhOpenQueryW(IntPtr fonte, IntPtr dado, out IntPtr consulta);
        [DllImport("pdh.dll", CharSet = CharSet.Unicode)] static extern int PdhAddEnglishCounterW(IntPtr consulta, string caminho, IntPtr dado, out IntPtr contador);
        [DllImport("pdh.dll")] static extern int PdhCollectQueryData(IntPtr consulta);
        [DllImport("pdh.dll")] static extern int PdhGetFormattedCounterValue(IntPtr contador, uint formato, IntPtr tipo, out Valor valor);
        [DllImport("pdh.dll")] static extern int PdhGetFormattedCounterArrayW(IntPtr contador, uint formato, ref int bytes, out int itens, IntPtr destino);
        [DllImport("pdh.dll")] static extern int PdhCloseQuery(IntPtr consulta);

        [StructLayout(LayoutKind.Sequential)] struct Valor { public int Estado; public double Numero; }
        const uint Real = 0x00000200, SemTeto = 0x00008000;

        readonly IntPtr consulta;
        public Contadores() { PdhOpenQueryW(IntPtr.Zero, IntPtr.Zero, out consulta); }

        public IntPtr Novo(string caminho)
        {
            IntPtr c;
            return PdhAddEnglishCounterW(consulta, caminho, IntPtr.Zero, out c) == 0 ? c : IntPtr.Zero;
        }

        public void Coleta() { PdhCollectQueryData(consulta); }

        public float Um(IntPtr c)
        {
            if (c == IntPtr.Zero) return float.NaN;
            Valor v;
            if (PdhGetFormattedCounterValue(c, Real | SemTeto, IntPtr.Zero, out v) != 0 || v.Estado != 0 && v.Estado != 1) return float.NaN;
            return (float)v.Numero;
        }

        // Todos os itens de um contador com asterisco: (nome, valor).
        public void Varios(IntPtr c, Action<string, double> ve)
        {
            if (c == IntPtr.Zero) return;
            int bytes = 0, n;
            PdhGetFormattedCounterArrayW(c, Real, ref bytes, out n, IntPtr.Zero);
            if (bytes <= 0) return;
            IntPtr p = Marshal.AllocHGlobal(bytes);
            try
            {
                if (PdhGetFormattedCounterArrayW(c, Real, ref bytes, out n, p) != 0) return;
                for (int i = 0; i < n; i++)
                {
                    IntPtr item = IntPtr.Add(p, i * 24);
                    int estado = Marshal.ReadInt32(item, 8);
                    if (estado != 0 && estado != 1) continue;
                    ve(Marshal.PtrToStringUni(Marshal.ReadIntPtr(item)), BitConverter.Int64BitsToDouble(Marshal.ReadInt64(item, 16)));
                }
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        public void Dispose() { PdhCloseQuery(consulta); }
    }

    public sealed class Sensores : IDisposable
    {
        [StructLayout(LayoutKind.Sequential)]
        struct Memoria { public uint Tam, Carga; public ulong Total, Livre, PaginaTotal, PaginaLivre, VirtualTotal, VirtualLivre, Extra; }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx(ref Memoria m);

        readonly Contadores contadores = new Contadores();
        readonly IntPtr uso, desempenho, motores, vram;
        readonly float mhzBase;
        readonly PlacaDeVideo placa;
        readonly Hwinfo hwinfo = new Hwinfo();
        readonly SemDriver semDriver;
        float ramMhz = float.NaN, vramGuardada = float.NaN;
        int vezes;
        string cpu = "Processador";

        public string Placa { get { return placa.Nome; } }
        public string Caminho { get { return placa.Caminho; } }

        public Sensores()
        {
            uso = contadores.Novo(@"\Processor Information(_Total)\% Processor Utility");
            // O Windows 7 não tem o contador acima.
            if (uso == IntPtr.Zero) uso = contadores.Novo(@"\Processor(_Total)\% Processor Time");
            desempenho = contadores.Novo(@"\Processor Information(_Total)\% Processor Performance");
            motores = contadores.Novo(@"\GPU Engine(*)\Utilization Percentage");
            vram = contadores.Novo(@"\GPU Adapter Memory(*)\Dedicated Usage");
            semDriver = new SemDriver(contadores);
            contadores.Coleta();

            using (var k = Registry.LocalMachine.OpenSubKey(@"HARDWARE\DESCRIPTION\System\CentralProcessor\0"))
            {
                if (k != null)
                {
                    cpu = LimpaNome(Convert.ToString(k.GetValue("ProcessorNameString")));
                    mhzBase = Convert.ToSingle(k.GetValue("~MHz", 0));
                }
            }
            placa = new PlacaDeVideo();
            try
            {
                using (var s = new ManagementObjectSearcher("SELECT ConfiguredClockSpeed FROM Win32_PhysicalMemory"))
                    foreach (ManagementObject m in s.Get())
                        if (m["ConfiguredClockSpeed"] != null) ramMhz = Convert.ToSingle(m["ConfiguredClockSpeed"]);
            }
            catch { }
        }

        public static string LimpaNome(string n)
        {
            if (n == null) return "";
            foreach (string lixo in new[] { "(R)", "(TM)", "(tm)", "with Radeon Graphics", "Processor", "CPU", "AMD ", "Intel ", "NVIDIA " }) n = n.Replace(lixo, "");
            int at = n.IndexOf('@'); if (at > 0) n = n.Substring(0, at);
            var p = new List<string>();
            foreach (string s in n.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) if (!s.EndsWith("-Core")) p.Add(s);
            return string.Join(" ", p.ToArray());
        }

        public Leituras Le()
        {
            var l = new Leituras { Cpu = cpu, Gpu = placa.Nome, RamMhz = ramMhz };
            contadores.Coleta();

            float u = contadores.Um(uso);
            if (!float.IsNaN(u)) l.CpuUso = Math.Max(0, Math.Min(100, u));
            float d = contadores.Um(desempenho);
            if (!float.IsNaN(d) && mhzBase > 0) l.CpuMhz = mhzBase * d / 100f;

            var m = new Memoria { Tam = (uint)Marshal.SizeOf(typeof(Memoria)) };
            if (GlobalMemoryStatusEx(ref m))
            {
                l.RamTotalMb = m.Total / 1048576f;
                l.RamMb = (m.Total - m.Livre) / 1048576f;
            }

            placa.Le(l);
            l.CaminhoGpu = placa.Caminho;
            if (!float.IsNaN(l.GpuUso)) l.FonteUsoGpu = placa.Caminho;

            // Sem resposta do driver da placa, vale o que o Gerenciador de Tarefas usa.
            if (float.IsNaN(l.GpuUso))
            {
                var porMotor = new Dictionary<string, double>();
                contadores.Varios(motores, (nome, v) =>
                {
                    int i = nome.IndexOf("_luid_"); if (i < 0) return;
                    string k = nome.Substring(i); double s; porMotor.TryGetValue(k, out s); porMotor[k] = s + v;
                });
                double maior = 0; foreach (double v in porMotor.Values) maior = Math.Max(maior, v);
                if (porMotor.Count > 0) l.GpuUso = (float)Math.Min(100, maior);
            }
            if (float.IsNaN(l.VramMb))
            {
                if (vezes++ % 4 == 0)
                {
                    double maior = -1;
                    contadores.Varios(vram, (nome, v) => maior = Math.Max(maior, v));
                    vramGuardada = maior >= 0 ? (float)(maior / 1048576.0) : float.NaN;
                }
                l.VramMb = vramGuardada;
            }

            hwinfo.Completa(l);
            semDriver.Completa(l);
            return l;
        }

        public void Dispose() { contadores.Dispose(); placa.Dispose(); }
    }
}
