namespace SCSPMusicPlayer;

// Resolve relative to the executable, never to the caller's working directory.
internal static class PortablePaths {
    public static string Root {get;} = ResolveRoot(AppContext.BaseDirectory);
    public static string SettingsFile => SettingsFileFor(Root);
    public static string TempRoot => Path.Combine(Root,"cache","temp");
    public static string SessionTemp {get;} = Path.Combine(TempRoot,Guid.NewGuid().ToString("N"));

    internal static string ResolveRoot(string baseDirectory) {
        var directory = new DirectoryInfo(Path.TrimEndingDirectorySeparator(Path.GetFullPath(baseDirectory)));
        var parent = directory.Parent;
        // The source distribution publishes to root/app. A standalone published
        // directory instead owns its own config/cache, even if named app.
        if (directory.Name.Equals("app",StringComparison.OrdinalIgnoreCase) && parent != null &&
            File.Exists(Path.Combine(parent.FullName,"Start.bat")) &&
            File.Exists(Path.Combine(parent.FullName,"Build_and_Start.bat")))
            return parent.FullName;
        return directory.FullName;
    }

    internal static string SettingsFileFor(string root) => Path.Combine(root,"config","settings.json");

    static void CheckWritable(string directory) {
        Directory.CreateDirectory(directory);
        var probe=Path.Combine(directory,".write-test-"+Guid.NewGuid().ToString("N"));
        using var stream=new FileStream(probe,FileMode.CreateNew,FileAccess.Write,FileShare.None,1,FileOptions.DeleteOnClose);
        stream.WriteByte(0);
    }

    public static void Initialize() {
        CheckWritable(Path.GetDirectoryName(SettingsFile)!);
        CheckWritable(SessionTemp);
        // Only this process and its children (Python/optional decoder) inherit these.
        // No user or machine environment variables are changed.
        foreach(var name in new[]{"TEMP","TMP","TMPDIR"})
            Environment.SetEnvironmentVariable(name,SessionTemp,EnvironmentVariableTarget.Process);
        Environment.SetEnvironmentVariable("PYTHONDONTWRITEBYTECODE","1",EnvironmentVariableTarget.Process);
    }

    public static void CleanupSession() {
        // Only the unique directory owned by this instance, never another session.
        try { if(Directory.Exists(SessionTemp))Directory.Delete(SessionTemp,true); } catch { }
    }
}
