"""Read-only schema inventory from SCSP scan; no row contents exported."""
import argparse,json,pathlib,sqlite3
p=argparse.ArgumentParser(description=__doc__);p.add_argument('report',type=pathlib.Path);p.add_argument('out',type=pathlib.Path);a=p.parse_args()
r=json.loads(a.report.read_text(encoding='utf-8-sig'));out=[]
for h in r['Scan']['Hits']:
    if h['Kind']!='SQLite':continue
    path=pathlib.Path(h['Path']);entry={'path':str(path),'tables':[]}
    try:
        with sqlite3.connect(path.resolve().as_uri()+'?mode=ro&immutable=1',uri=True) as db:
            for name,sql in db.execute("SELECT name,sql FROM sqlite_master WHERE type IN ('table','view') ORDER BY name"):
                entry['tables'].append({'name':name,'sql':sql})
    except Exception as e:entry['error']=str(e)
    out.append(entry)
a.out.write_text(json.dumps(out,ensure_ascii=False,indent=2),encoding='utf-8')
print(f'{len(out)} databases inventoried')
