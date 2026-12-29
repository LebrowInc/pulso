// Placa de vídeo pelas bibliotecas que o próprio driver instala (AMD: atiadlxx.dll, NVIDIA: nvml.dll).
// Não precisa de administrador nem de outro programa aberto.
using System;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Pulso
{
    public sealed class PlacaDeVideo : IDisposable
    {
        delegate IntPtr Reserva(int tam);
        static readonly Reserva reserva = t => Marshal.AllocCoTaskMem(t);

        [DllImport("atiadlxx.dll")] static extern int ADL2_Main_Control_Create(Reserva r, int soLigadas, out IntPtr ctx);
        [DllImport("atiadlxx.dll")] static extern int ADL2_Main_Control_Destroy(IntPtr ctx);
        [DllImport("atiadlxx.dll")] static extern int ADL2_Adapter_NumberOfAdapters_Get(IntPtr ctx, out int n);
        [DllImport("atiadlxx.dll")] static extern int ADL2_New_QueryPMLogData_Get(IntPtr ctx, int adaptador, IntPtr saida);

        [DllImport("nvml.dll")] static extern int nvmlInit_v2();
        [DllImport("nvml.dll")] static extern int nvmlShutdown();
        [DllImport("nvml.dll")] static extern int nvmlDeviceGetHandleByIndex_v2(uint i, out IntPtr d);
        [DllImport("nvml.dll")] static extern int nvmlDeviceGetTemperature(IntPtr d, int sensor, out uint t);
        [DllImport("nvml.dll")] static extern int nvmlDeviceGetUtilizationRates(IntPtr d, out Uso u);
        [DllImport("nvml.dll")] static extern int nvmlDeviceGetMemoryInfo(IntPtr d, out Mem m);
        [DllImport("nvml.dll")] static extern int nvmlDeviceGetPowerUsage(IntPtr d, out uint mw);
        [DllImport("nvml.dll")] static extern int nvmlDeviceGetFanSpeed(IntPtr d, out uint pct);
        [DllImport("nvml.dll")] static extern int nvmlDeviceGetClockInfo(IntPtr d, int tipo, out uint mhz);
        [StructLayout(LayoutKind.Sequential)] struct Uso { public uint Gpu, Memoria; }
        [StructLayout(LayoutKind.Sequential)] struct Mem { public ulong Total, Livre, Usada; }

        const int Sensores = 256;
        IntPtr adl, saida, nv;
        int adaptador = -1;
        public string Nome = "Placa de vídeo";
        public string Caminho = "Windows";
        float vramTotal = float.NaN;

        public PlacaDeVideo()
        {
            LeNomeEMemoria();
            try { LigaAmd(); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
            if (adaptador < 0) try { LigaNvidia(); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
        }

        // A placa com mais memória própria é a que roda os jogos.
        void LeNomeEMemoria()
        {
            try
            {
                using (var classe = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}"))
                {
                    long maior = -1;
                    foreach (string s in classe.GetSubKeyNames())
                    {
                        if (s.Length != 4) continue;
                        using (var k = classe.OpenSubKey(s))
                        {
                            object m = k.GetValue("HardwareInformation.qwMemorySize");
                            object n = k.GetValue("DriverDesc");
                            long bytes = m is long ? (long)m : 0;
                            if (n != null && bytes > maior) { maior = bytes; Nome = Pulso.Sensores.LimpaNome((string)n); if (bytes > 0) vramTotal = bytes / 1048576f; }
                        }
                    }
                }
            }
            catch { }
        }

        void LigaAmd()
        {
            if (ADL2_Main_Control_Create(reserva, 1, out adl) != 0) { adl = IntPtr.Zero; return; }
            int n;
            if (ADL2_Adapter_NumberOfAdapters_Get(adl, out n) != 0) return;
            saida = Marshal.AllocHGlobal(4 + Sensores * 8);
            for (int i = 0; i < n; i++)
            {
                int v;
                if (Consulta(i) && (Sensor(8, out v) || Sensor(27, out v)) && Sensor(19, out v)) { adaptador = i; Caminho = "driver AMD"; return; }
            }
        }

        void LigaNvidia()
        {
            if (nvmlInit_v2() != 0) return;
            if (nvmlDeviceGetHandleByIndex_v2(0, out nv) != 0) { nv = IntPtr.Zero; return; }
            Caminho = "driver NVIDIA";
        }

        bool Consulta(int i)
        {
            for (int b = 0; b < 4 + Sensores * 8; b += 4) Marshal.WriteInt32(saida, b, 0);
            Marshal.WriteInt32(saida, 0, 4 + Sensores * 8);
            return ADL2_New_QueryPMLogData_Get(adl, i, saida) == 0;
        }

        bool Sensor(int i, out int valor)
        {
            valor = Marshal.ReadInt32(saida, 4 + i * 8 + 4);
            return Marshal.ReadInt32(saida, 4 + i * 8) != 0;
        }

        float Amd(int i, float escala)
        {
            int v; return Sensor(i, out v) ? v * escala : float.NaN;
        }

        public void Le(Leituras l)
        {
            l.VramTotalMb = vramTotal;
            if (adaptador >= 0 && Consulta(adaptador))
            {
                l.GpuMhz = Amd(1, 1);
                l.GpuTemp = Amd(8, 1);
                l.GpuFan = Amd(14, 1);
                l.GpuUso = Amd(19, 1);
                l.GpuVolts = Amd(21, 0.001f);
                if (l.GpuVolts <= 0) l.GpuVolts = float.NaN; // placa em repouso não informa a tensão
                l.GpuWatts = Amd(23, 1);
                l.GpuPonto = Amd(27, 1);
            }
            else if (nv != IntPtr.Zero)
            {
                uint v; Uso u; Mem m;
                if (nvmlDeviceGetUtilizationRates(nv, out u) == 0) l.GpuUso = u.Gpu;
                if (nvmlDeviceGetTemperature(nv, 0, out v) == 0) l.GpuTemp = v;
                if (nvmlDeviceGetClockInfo(nv, 0, out v) == 0) l.GpuMhz = v;
                if (nvmlDeviceGetPowerUsage(nv, out v) == 0) l.GpuWatts = v / 1000f;
                if (nvmlDeviceGetMemoryInfo(nv, out m) == 0) { l.VramMb = m.Usada / 1048576f; l.VramTotalMb = m.Total / 1048576f; }
                // A NVIDIA informa a ventoinha em porcentagem, não em giros; por isso vem do Windows, abaixo.
            }

            // Placas Intel, e o que o driver não tiver respondido, saem do próprio Windows.
            if (float.IsNaN(l.GpuTemp) || float.IsNaN(l.GpuFan))
            {
                float t, g;
                if (PlacaPeloWindows.Le(out t, out g))
                {
                    if (float.IsNaN(l.GpuTemp)) l.GpuTemp = t;
                    if (float.IsNaN(l.GpuFan) && !float.IsNaN(g)) l.GpuFan = g;
                }
            }
        }

        public void Dispose()
        {
            if (adl != IntPtr.Zero) { ADL2_Main_Control_Destroy(adl); adl = IntPtr.Zero; }
            if (saida != IntPtr.Zero) { Marshal.FreeHGlobal(saida); saida = IntPtr.Zero; }
            if (nv != IntPtr.Zero) { nvmlShutdown(); nv = IntPtr.Zero; }
        }
    }
}
