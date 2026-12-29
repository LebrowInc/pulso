// Contar quadros exige administrador ou o grupo do Windows "Usuários de log de desempenho".
// Em PC onde a pessoa não está no grupo, um único pedido de administrador coloca.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Windows.Forms;

namespace Pulso
{
    static class Permissao
    {
        public const string Argumento = "--liberar-fps";

        [StructLayout(LayoutKind.Sequential)] struct Membro { public IntPtr Sid; }
        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)] static extern int NetLocalGroupAddMembers(string servidor, string grupo, int nivel, ref Membro m, int quantos);

        public static void Pede()
        {
            try
            {
                string sid = WindowsIdentity.GetCurrent().User.Value;
                using (var p = Process.Start(new ProcessStartInfo(Application.ExecutablePath, Argumento + " " + sid) { Verb = "runas", UseShellExecute = true }))
                {
                    p.WaitForExit();
                    MessageBox.Show(p.ExitCode == 0 ? "Pronto. Saia da sua conta do Windows e entre de novo para o FPS aparecer." : "O Windows não deixou liberar (código " + p.ExitCode + ").", "Pulso");
                }
            }
            catch (Win32Exception) { } // a pessoa disse não ao pedido de administrador
        }

        // Roda já como administrador. Recebe o SID de quem pediu, que pode não ser o administrador.
        public static int Aplica(string sid)
        {
            if (sid == null) return 87;
            try
            {
                var grupo = (NTAccount)new SecurityIdentifier("S-1-5-32-559").Translate(typeof(NTAccount));
                string nome = grupo.Value.Substring(grupo.Value.IndexOf('\\') + 1);
                var alvo = new SecurityIdentifier(sid);
                var bytes = new byte[alvo.BinaryLength]; alvo.GetBinaryForm(bytes, 0);
                IntPtr p = Marshal.AllocHGlobal(bytes.Length); Marshal.Copy(bytes, 0, p, bytes.Length);
                var m = new Membro { Sid = p };
                int r = NetLocalGroupAddMembers(null, nome, 0, ref m, 1);
                Marshal.FreeHGlobal(p);
                return r == 1378 ? 0 : r; // 1378: já estava no grupo
            }
            catch (ArgumentException) { return 87; }
            catch (IdentityNotMappedException) { return 1376; }
        }
    }
}
