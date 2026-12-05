"""Static wiring checks. Actual C# path and disk tests are in Program.cs."""
from pathlib import Path
import unittest

ROOT = Path(__file__).resolve().parents[1]
def read(name):
    return (ROOT / name).read_text(encoding='utf-8')

class PortableStorageTests(unittest.TestCase):
    def test_settings_are_portable_and_atomic(self):
        settings=read('src/PlayerSettings.cs'); paths=read('src/PortablePaths.cs')
        self.assertIn('PathName=>PortablePaths.SettingsFile',settings)
        self.assertIn('Path.Combine(root,"config","settings.json")',paths)
        self.assertIn('File.Move(temp,path,true)',settings)
        self.assertIn('Volume {get;set;}=70',settings)
        self.assertNotIn('LocalApplicationData',settings)
    def test_root_is_executable_relative(self):
        paths=read('src/PortablePaths.cs')
        for token in ('ResolveRoot(AppContext.BaseDirectory)','Start.bat','Build_and_Start.bat','return parent.FullName','return directory.FullName'):
            self.assertIn(token,paths)
        self.assertNotIn('CurrentDirectory',paths)
    def test_session_owns_cache_and_cleanup(self):
        paths=read('src/PortablePaths.cs'); main=read('src/MainForm.cs'); program=read('src/Program.cs')
        self.assertIn('Path.Combine(Root,"cache","temp")',paths)
        self.assertIn('Path.Combine(TempRoot,Guid.NewGuid()',paths)
        self.assertIn('cache=PortablePaths.SessionTemp',main)
        self.assertIn('Directory.Delete(SessionTemp,true)',paths)
        self.assertIn('finally { PortablePaths.CleanupSession(); }',program)
        self.assertNotIn('Directory.Delete(TempRoot',paths)
    def test_startup_write_check_no_global_environment_change(self):
        paths=read('src/PortablePaths.cs'); program=read('src/Program.cs')
        self.assertIn('CheckWritable(Path.GetDirectoryName(SettingsFile)!)',paths)
        self.assertIn('CheckWritable(SessionTemp)',paths)
        self.assertIn('FileOptions.DeleteOnClose',paths)
        self.assertIn('EnvironmentVariableTarget.Process',paths)
        self.assertNotIn('EnvironmentVariableTarget.User',paths)
        self.assertNotIn('EnvironmentVariableTarget.Machine',paths)
        self.assertLess(program.index('PortablePaths.Initialize()'),program.index('Application.Run('))
        self.assertIn('MessageBoxIcon.Error',program)
    def test_build_and_test_environment_is_local(self):
        helper=read('tools/PortableBuildEnv.bat')
        for token in ('DOTNET_CLI_HOME=%PORTABLE_ROOT%.dotnet','NUGET_PACKAGES=%PORTABLE_ROOT%.nuget','NUGET_HTTP_CACHE_PATH=%PORTABLE_ROOT%.nuget','NUGET_PLUGINS_CACHE_PATH=%PORTABLE_ROOT%.nuget','NUGET_SCRATCH=%PORTABLE_ROOT%.nuget','TEMP=%PORTABLE_ROOT%cache','TMP=%TEMP%','PYTHONDONTWRITEBYTECODE=1'):
            self.assertIn(token,helper)
        for file in ('Build_and_Start.bat','Run_Index_Tests.bat','Run_SelfTest.bat'):
            script=read(file); self.assertIn('setlocal',script);self.assertIn('call "%~dp0tools\\PortableBuildEnv.bat"',script)
        build=read('Build_and_Start.bat');self.assertLess(build.index('PortableBuildEnv.bat'),build.index('dotnet --list-sdks'))
        self.assertNotIn('setx ',helper.lower())
    def test_no_explicit_system_paths_in_active_csharp(self):
        for p in (ROOT/'src').glob('*.cs'):
            source=p.read_text(encoding='utf-8')
            for token in ('Path.GetTempPath()', 'SpecialFolder.LocalApplicationData','SpecialFolder.ApplicationData','Microsoft.Win32.Registry'):
                self.assertNotIn(token,source,p.name)

if __name__ == '__main__': unittest.main()
