"""Static source regression checks; not WinForms runtime tests."""
from pathlib import Path
import re
import unittest

ROOT = Path(__file__).resolve().parents[1]
FORM = (ROOT / 'src/DownloadForm.cs').read_text(encoding='utf-8')
MAIN = (ROOT / 'src/MainForm.cs').read_text(encoding='utf-8')


class DownloadPathInitializationTests(unittest.TestCase):
    def test_fresh_dialog_does_not_accept_previous_paths(self):
        self.assertRegex(FORM, r'public DownloadForm\(\)\s*\{')
        self.assertEqual(re.findall(r'new DownloadForm\([^)]*\)', MAIN), ['new DownloadForm()'])
        self.assertIn('index.Text=local.Text=dest.Text=string.Empty;', FORM)
        self.assertNotIn('SpecialFolder.MyDocuments', FORM)

    def test_required_paths_and_optional_game_directory(self):
        self.assertIn('if(!File.Exists(IndexPath))', FORM)
        self.assertIn('if(Destination.Length==0)', FORM)
        self.assertIn('if(LocalPath.Length>0&&!Directory.Exists(LocalPath))', FORM)
        self.assertIn('if(LocalPath.Length>0)a.AddRange(new[]{"--local",LocalPath})', FORM)

    def test_main_window_memory_and_post_download_sync_preserved(self):
        for token in ('lastIndex=saved.IndexPath', 'extraRoot=saved.ExtraRoot',
                      'IndexPath=lastIndex,ExtraRoot=extraRoot', 'if(!d.DownloadAttempted)return;',
                      'lastIndex=d.UsedIndex', 'extraRoot=d.UsedDestination',
                      'root.Text=d.UsedLocal', 'await LoadIndex(lastIndex)'):
            self.assertIn(token, MAIN)


if __name__ == '__main__':
    unittest.main()
