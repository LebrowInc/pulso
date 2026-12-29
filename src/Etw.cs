// Escuta os avisos que o próprio Windows emite quando um programa entrega um quadro (o mesmo caminho do PresentMon).
// Nada é colocado dentro do jogo.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;

namespace Pulso
{
    public sealed class EscutaDeQuadros : IDisposable
    {
        const string Sessao = "Pulso-Quadros";
        const int TamanhoProps = 120;

        static readonly Guid Dxgi = new Guid("CA11C036-0102-4A2D-A6AD-F03CFED5D3C9");
        static readonly Guid D3d9 = new Guid("783ACA0A-790E-4D7F-8451-AA850511C6B9");
        static readonly Guid Nucleo = new Guid("802EC45A-1E99-4B83-9920-87C98277BA9D");

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        delegate void AoEvento(IntPtr registro);

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int StartTraceW(out ulong h, string nome, IntPtr props);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] static extern int ControlTraceW(ulong h, string nome, IntPtr props, uint codigo);
        [DllImport("advapi32.dll")] static extern int EnableTraceEx2(ulong h, ref Guid fonte, uint codigo, byte nivel, ulong algum, ulong todos, uint espera, IntPtr parametros);
        [DllImport("advapi32.dll", SetLastError = true)] static extern ulong OpenTraceW(IntPtr arquivo);
        [DllImport("advapi32.dll")] static extern int ProcessTrace([In] ulong[] h, uint n, IntPtr de, IntPtr ate);
        [DllImport("advapi32.dll")] static extern int CloseTrace(ulong h);

        readonly Quadros quadros;
        ulong sessao, leitura;
        Thread fio;
        AoEvento ao;
        IntPtr arquivo, nome, propsDescarga;

        public long Eventos;
        public string Erro;
        public bool Ligada { get { return fio != null && fio.IsAlive; } }

        public EscutaDeQuadros(Quadros q) { quadros = q; }

        static IntPtr NovasProps()
        {
            int total = TamanhoProps + 2048;
            IntPtr p = Marshal.AllocHGlobal(total);
            for (int i = 0; i < total; i++) Marshal.WriteByte(p, i, 0);
            Marshal.WriteInt32(p, 0, total);
            Marshal.WriteInt32(p, 40, 1);            // relógio de alta precisão (QPC)
            Marshal.WriteInt32(p, 44, 0x00020000);   // WNODE_FLAG_TRACED_GUID
            Marshal.WriteInt32(p, 48, 64);           // KB por bloco
            Marshal.WriteInt32(p, 52, 8);            // blocos no mínimo
            Marshal.WriteInt32(p, 56, 64);           // blocos no máximo
            Marshal.WriteInt32(p, 64, 0x00000100);   // tempo real
            Marshal.WriteInt32(p, 68, 1);            // descarrega a cada 1 s, no pior caso
            Marshal.WriteInt32(p, 116, TamanhoProps);
            return p;
        }

        public bool Liga()
        {
            Erro = null;
            IntPtr props = NovasProps();
            try
            {
                int r = StartTraceW(out sessao, Sessao, props);
                if (r == 183) // sobrou de um fechamento anterior
                {
                    IntPtr velha = NovasProps();
                    ControlTraceW(0, Sessao, velha, 1);
                    Marshal.FreeHGlobal(velha);
                    Marshal.FreeHGlobal(props); props = NovasProps();
                    r = StartTraceW(out sessao, Sessao, props);
                }
                if (r != 0) { Erro = r == 5 ? "sem-permissao" : "StartTrace " + r; return false; }
            }
            finally { Marshal.FreeHGlobal(props); }

            int e1 = Habilita(Dxgi, new ushort[] { 42, 55 });
            int e2 = Habilita(D3d9, new ushort[] { 1 });
            int e3 = Habilita(Nucleo, new ushort[] { 184 }, 0x8000000);
            if (e1 != 0 && e2 != 0 && e3 != 0) { Erro = "EnableTrace " + e1; Desliga(); return false; }

            ao = Recebe;
            nome = Marshal.StringToHGlobalUni(Sessao);
            arquivo = Marshal.AllocHGlobal(448);
            for (int i = 0; i < 448; i++) Marshal.WriteByte(arquivo, i, 0);
            Marshal.WriteIntPtr(arquivo, 8, nome);
            Marshal.WriteInt32(arquivo, 28, unchecked((int)(0x00000100u | 0x10000000u | 0x00001000u))); // tempo real, registro novo, horário cru
            Marshal.WriteIntPtr(arquivo, 424, Marshal.GetFunctionPointerForDelegate(ao));
            leitura = OpenTraceW(arquivo);
            if (leitura == ulong.MaxValue) { Erro = "OpenTrace " + Marshal.GetLastWin32Error(); Desliga(); return false; }

            propsDescarga = NovasProps();
            fio = new Thread(() => ProcessTrace(new[] { leitura }, 1, IntPtr.Zero, IntPtr.Zero));
            fio.IsBackground = true; fio.Name = "quadros"; fio.Priority = ThreadPriority.AboveNormal;
            fio.Start();
            return true;
        }

        // Pede ao Windows que entregue já o que está guardado, para o gráfico não andar aos saltos.
        public void Descarrega()
        {
            if (propsDescarga != IntPtr.Zero && sessao != 0) ControlTraceW(sessao, null, propsDescarga, 3);
        }

        // Pede só os avisos de quadro; o resto nem chega a ser gerado para nós.
        int Habilita(Guid fonte, ushort[] ids, ulong assuntoNoAntigo = 0)
        {
            // Antes do Windows 8.1 não existe filtro por número: liga o assunto inteiro e separa aqui.
            if (Environment.OSVersion.Version < new Version(6, 3)) return EnableTraceEx2(sessao, ref fonte, 1, 5, assuntoNoAntigo, 0, 0, IntPtr.Zero);
            int tamFiltro = 4 + ids.Length * 2;
            IntPtr filtro = Marshal.AllocHGlobal(tamFiltro), desc = Marshal.AllocHGlobal(16), par = Marshal.AllocHGlobal(48);
            try
            {
                Marshal.WriteByte(filtro, 0, 1); Marshal.WriteByte(filtro, 1, 0);
                Marshal.WriteInt16(filtro, 2, (short)ids.Length);
                for (int i = 0; i < ids.Length; i++) Marshal.WriteInt16(filtro, 4 + i * 2, (short)ids[i]);
                Marshal.WriteInt64(desc, 0, filtro.ToInt64());
                Marshal.WriteInt32(desc, 8, tamFiltro);
                Marshal.WriteInt32(desc, 12, unchecked((int)0x80000200)); // filtro por número do aviso
                for (int i = 0; i < 48; i++) Marshal.WriteByte(par, i, 0);
                Marshal.WriteInt32(par, 0, 2);
                Marshal.WriteIntPtr(par, 32, desc);
                Marshal.WriteInt32(par, 40, 1);
                return EnableTraceEx2(sessao, ref fonte, 1, 5, 0, 0, 0, par);
            }
            finally { Marshal.FreeHGlobal(filtro); Marshal.FreeHGlobal(desc); Marshal.FreeHGlobal(par); }
        }

        void Recebe(IntPtr r)
        {
            try
            {
                int id = (ushort)Marshal.ReadInt16(r, 40);
                int pid = Marshal.ReadInt32(r, 12);
                double t = (double)Marshal.ReadInt64(r, 16) / Stopwatch.Frequency;
                // O primeiro número do GUID da fonte já basta para saber quem avisou.
                uint fonte = (uint)Marshal.ReadInt32(r, 24);
                int tam = (ushort)Marshal.ReadInt16(r, 86);
                IntPtr dados = Marshal.ReadIntPtr(r, 96);
                if (pid <= 4) return;

                if (fonte == 0xCA11C036u)
                {
                    if (id != 42 && id != 55) return;
                    if (tam >= 12 && id == 42 && (Marshal.ReadInt32(dados, 8) & 1) != 0) return; // só um teste, sem quadro
                    ulong cadeia = tam >= 8 ? (ulong)Marshal.ReadInt64(dados, 0) : 0;
                    Eventos++; quadros.Chegou(pid, cadeia, Origem.Dxgi, t);
                }
                else if (fonte == 0x783ACA0Au)
                {
                    if (id != 1) return;
                    ulong cadeia = tam >= 8 ? (ulong)Marshal.ReadInt64(dados, 0) : 0;
                    Eventos++; quadros.Chegou(pid, cadeia, Origem.D3D9, t);
                }
                else if (fonte == 0x802EC45Au)
                {
                    if (id != 184) return;
                    Eventos++; quadros.Chegou(pid, 0, Origem.Nucleo, t);
                }
            }
            catch { /* uma exceção aqui derrubaria o programa dentro do código do Windows */ }
        }

        public void Desliga()
        {
            if (leitura != 0 && leitura != ulong.MaxValue) { CloseTrace(leitura); leitura = 0; }
            if (sessao != 0) { IntPtr p = NovasProps(); ControlTraceW(sessao, null, p, 1); Marshal.FreeHGlobal(p); sessao = 0; }
            if (fio != null) { fio.Join(3000); fio = null; }
            if (arquivo != IntPtr.Zero) { Marshal.FreeHGlobal(arquivo); arquivo = IntPtr.Zero; }
            if (nome != IntPtr.Zero) { Marshal.FreeHGlobal(nome); nome = IntPtr.Zero; }
            if (propsDescarga != IntPtr.Zero) { Marshal.FreeHGlobal(propsDescarga); propsDescarga = IntPtr.Zero; }
        }

        public void Dispose() { Desliga(); }
    }
}
