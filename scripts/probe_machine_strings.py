import json,re
from pathlib import Path
p=Path.home()/"AppData/LocalLow/Questing Goose Studio/Probably Stolen/save_2.es3"
raw=p.read_text(encoding="utf-8-sig")
print("occurrences of 'machine':", len(re.findall(r'machine', raw, re.I)))
for m in list(re.finditer(r'.{60}machine.{80}', raw, re.I))[:12]:
    print("...", m.group(0).replace("\n"," "))
print()
print("identifiers containing 'hypertech':", sorted(set(re.findall(r'hypertech__[a-z0-9_]+', raw)))[:40])
