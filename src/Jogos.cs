// Que janela é um jogo, e com que nome ele aparece.
using System;
using System.Collections.Generic;

namespace Pulso
{
    public static class Jogos
    {
        // Programas que enchem a tela e entregam quadros, mas não são jogos.
        static readonly HashSet<string> nunca = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
            "explorer", "dwm", "searchhost", "searchapp", "startmenuexperiencehost", "shellexperiencehost", "lockapp", "pulso", "applicationframehost", "textinputhost",
            "chrome", "msedge", "firefox", "opera", "brave", "vivaldi", "helium", "iexplore", "vlc", "mpv", "mpc-hc64", "potplayer", "potplayermini64", "wmplayer", "video.ui",
            "discord", "spotify", "steam", "steamwebhelper", "epicgameslauncher", "obs64", "klipa editor", "klipa recorder", "capcut", "zoom", "teams", "ms-teams",
            "whatsapp", "whatsapp.root", "telegram", "claude", "powerpnt", "winword", "excel", "code", "devenv", "windowsterminal", "blender", "photos" };

        static readonly Dictionary<string, string> conhecidos = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) {
            { "TslGame", "PUBG" }, { "cs2", "Counter-Strike 2" }, { "VALORANT-Win64-Shipping", "VALORANT" }, { "GTA5", "GTA V" }, { "GTA5_Enhanced", "GTA V" }, { "RDR2", "Red Dead Redemption 2" },
            { "FortniteClient-Win64-Shipping", "Fortnite" }, { "r5apex", "Apex Legends" }, { "r5apex_dx12", "Apex Legends" }, { "League of Legends", "League of Legends" }, { "Overwatch", "Overwatch 2" },
            { "RocketLeague", "Rocket League" }, { "Cyberpunk2077", "Cyberpunk 2077" }, { "eldenring", "Elden Ring" }, { "cod", "Call of Duty" }, { "RainbowSix", "Rainbow Six Siege" },
            { "javaw", "Minecraft" }, { "RobloxPlayerBeta", "Roblox" }, { "dota2", "Dota 2" } };

        public static bool NuncaEh(string processo) { return processo == null || processo == "?" || nunca.Contains(processo); }

        // O nome conhecido; senão o título da janela; senão o nome do arquivo.
        public static string Nome(string processo, string titulo)
        {
            string n;
            if (conhecidos.TryGetValue(processo, out n)) return n;
            if (processo.StartsWith("FiveM", StringComparison.OrdinalIgnoreCase)) return "FiveM";
            if (titulo != null)
            {
                titulo = titulo.Replace("®", "").Replace("™", "").Trim();
                if (titulo.Length >= 2 && titulo.Length <= 40) return titulo;
            }
            return processo;
        }
    }
}
