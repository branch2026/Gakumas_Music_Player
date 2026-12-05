namespace SCSPMusicPlayer;
internal static class Program
{
    [STAThread] static void Main() {
        ApplicationConfiguration.Initialize();
        try {
            try { PortablePaths.Initialize(); }
            catch(Exception ex) {
                MessageBox.Show("无法在软件目录中创建或写入配置/缓存。请将软件移至有写入权限的目录后重试。\n\n"+PortablePaths.Root+"\n"+ex.Message,
                    "Gakumas Music Player",MessageBoxButtons.OK,MessageBoxIcon.Error);
                return;
            }
            Application.Run(new MainForm());
        } finally { PortablePaths.CleanupSession(); }
    }
}
