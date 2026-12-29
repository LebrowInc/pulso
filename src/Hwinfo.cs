// Temperatura, consumo e tensão do processador só saem com um driver de baixo nível.
// Se o HWiNFO estiver aberto com "Shared Memory Support", o Pulso aproveita o que ele já mede.
using System;
using System.Globalization;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Text;

namespace Pulso
{
    public sealed class Hwinfo
    {
        public void Completa(Leituras l)
        {
            try
            {
                using (var m = MemoryMappedFile.OpenExisting(@"Global\HWiNFO_SENS_SM2", MemoryMappedFileRights.Read))
                using (var v = m.CreateViewAccessor(0, 0, MemoryMappedFileAccess.Read))
                {
                    if (v.ReadUInt32(0) != 0x53695748) return; // "HWiS"; quando desliga, vira "DEAD"
                    long agora = (long)(DateTime.UtcNow - new DateTime(1970, 1, 1)).TotalSeconds;
                    if (Math.Abs(agora - v.ReadInt64(12)) > 15) return; // parado, número velho engana
                    uint inicio = v.ReadUInt32(32), passo = v.ReadUInt32(36), n = v.ReadUInt32(40);
                    var nome = new byte[128];
                    var tempos = new float[4];
                    bool usou = false;
                    for (uint i = 0; i < n; i++)
                    {
                        long p = inicio + (long)i * passo;
                        v.ReadArray(p + 12, nome, 0, 128);
                        int fim = Array.IndexOf(nome, (byte)0); if (fim < 0) fim = 128;
                        string s = Encoding.Default.GetString(nome, 0, fim);
                        float x = (float)v.ReadDouble(p + 284);
                        uint tipo = v.ReadUInt32(p);
                        if (Aplica(l, s, tipo, x, tempos)) usou = true;
                    }
                    if (tempos[0] > 0 && tempos[1] > 0 && tempos[2] > 0 && tempos[3] > 0)
                        l.Tempos = string.Format(CultureInfo.InvariantCulture, "{0}-{1}-{2}-{3}", tempos[0], tempos[1], tempos[2], tempos[3]);
                    l.PeloHwinfo = usou;
                }
            }
            catch (FileNotFoundException) { }
            catch (UnauthorizedAccessException) { }
        }

        // tipo: 1 temperatura, 2 tensão, 3 ventoinha, 5 consumo, 6 relógio
        public static bool Aplica(Leituras l, string s, uint tipo, float x, float[] tempos)
        {
            if (tipo == 1 && (s == "CPU (Tctl/Tdie)" || s == "CPU Package" && float.IsNaN(l.CpuTemp))) l.CpuTemp = x;
            else if (tipo == 5 && (s == "CPU Package Power" || s == "CPU PPT" && float.IsNaN(l.CpuWatts))) l.CpuWatts = x;
            else if (tipo == 2 && (s == "CPU Core Voltage (SVI2 TFN)" || s == "Vcore" && float.IsNaN(l.CpuVolts))) l.CpuVolts = x;
            else if (tipo == 3 && (s == "CPU" || s == "CPU Fan") && float.IsNaN(l.CpuFan)) l.CpuFan = x;
            else if (tipo == 2 && s == "+12V") l.Fonte12V = x;
            else if (tipo == 6 && s == "Memory Clock") l.RamMhz = x;
            else if (s == "Tcas") tempos[0] = x;
            else if (s == "Trcd") tempos[1] = x;
            else if (s == "Trp") tempos[2] = x;
            else if (s == "Tras") tempos[3] = x;
            else return false;
            return true;
        }
    }
}
