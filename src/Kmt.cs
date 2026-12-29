// O que o Windows sabe de qualquer placa (AMD, NVIDIA ou Intel), o mesmo que o Gerenciador de Tarefas mostra.
using System;
using System.Runtime.InteropServices;

namespace Pulso
{
    public sealed class PlacaPeloWindows
    {
        [StructLayout(LayoutKind.Sequential)] struct Lista { public uint Quantas; public IntPtr Placas; }
        [StructLayout(LayoutKind.Sequential)] struct Pergunta { public uint Placa; public int Tipo; public IntPtr Dados; public uint Tam; }
        [StructLayout(LayoutKind.Sequential)] struct Fecha { public uint Placa; }
        [DllImport("gdi32.dll")] static extern int D3DKMTEnumAdapters2(ref Lista l);
        [DllImport("gdi32.dll")] static extern int D3DKMTQueryAdapterInfo(ref Pergunta p);
        [DllImport("gdi32.dll")] static extern int D3DKMTCloseAdapter(ref Fecha f);

        const int DadosDeDesempenho = 62, TamInfo = 20, TamDados = 64;

        // Temperatura em graus e ventoinha em giros da primeira placa que informar. NaN se nenhuma informar.
        public static bool Le(out float temp, out float giros)
        {
            temp = float.NaN; giros = float.NaN;
            var l = new Lista();
            try
            {
                if (D3DKMTEnumAdapters2(ref l) != 0 || l.Quantas == 0) return false;
                uint cabe = l.Quantas;
                l.Placas = Marshal.AllocHGlobal((int)cabe * TamInfo);
                IntPtr dados = Marshal.AllocHGlobal(TamDados);
                try
                {
                    if (D3DKMTEnumAdapters2(ref l) != 0) return false;
                    for (int i = 0; i < l.Quantas; i++)
                    {
                        uint h = (uint)Marshal.ReadInt32(l.Placas, i * TamInfo);
                        for (int b = 0; b < TamDados; b += 4) Marshal.WriteInt32(dados, b, 0);
                        var p = new Pergunta { Placa = h, Tipo = DadosDeDesempenho, Dados = dados, Tam = TamDados };
                        if (float.IsNaN(temp) && D3DKMTQueryAdapterInfo(ref p) == 0)
                        {
                            int t = Marshal.ReadInt32(dados, 56), g = Marshal.ReadInt32(dados, 48);
                            if (t > 0 && t < 2000) { temp = t / 10f; if (g >= 0 && g < 20000) giros = g; }
                        }
                        var f = new Fecha { Placa = h };
                        D3DKMTCloseAdapter(ref f);
                    }
                }
                finally { Marshal.FreeHGlobal(l.Placas); Marshal.FreeHGlobal(dados); }
            }
            catch (EntryPointNotFoundException) { return false; }
            return !float.IsNaN(temp);
        }
    }
}
