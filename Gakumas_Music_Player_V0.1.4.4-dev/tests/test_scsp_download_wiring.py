"""Static WinForms wiring checks; not a compiled C# or GUI test."""
import unittest
from pathlib import Path
ROOT=Path(__file__).resolve().parents[1]
FORM=(ROOT/'src/DownloadForm.cs').read_text(encoding='utf-8')
ENGINE=(ROOT/'src/IndexEngine.cs').read_text(encoding='utf-8')
class Wiring(unittest.TestCase):
    def test_scsp_selection_and_auto_transport(self):
        for text in ('new object[]{1,2,4}','workers.SelectedIndex=2','ComboBoxStyle.DropDownList','--workers'):
            self.assertIn(text,FORM)
        self.assertNotIn('HTTP 连接复用',FORM)
        self.assertNotIn('--no-reuse',FORM)
    def test_shared_progress(self):
        for text in ('line.StartsWith("DOWNLOAD ")','GetProperty("speed")','GetProperty("average")','GetProperty("eta")','GetProperty("elapsed")','GetProperty("active")'):
            self.assertIn(text,FORM)
    def test_portable_cooperative_cancel(self):
        for text in ('Path.Combine(PortablePaths.SessionTemp','--cancel-file','TimeSpan.FromSeconds(25)','File.Delete(cancelFile)','p.Kill(true)'):
            self.assertIn(text,ENGINE)
        self.assertNotIn('Path.GetTempPath()',ENGINE)
if __name__=='__main__':unittest.main()
