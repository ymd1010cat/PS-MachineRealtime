"""Find machine identifiers in the newest Probably Stolen save (ES3 JSON).

Item data lives inside escaped JSON strings (mainInvJSON / ...InvJSON), so we look
for both plain and backslash-escaped "identifier" occurrences.
"""
import json
import re
from pathlib import Path

SAVE_DIR = Path.home() / "AppData/LocalLow/Questing Goose Studio/Probably Stolen"

PLAIN = re.compile(r'"identifier":"([^"]{1,80})"')
ESCAPED = re.compile(r'\\"identifier\\":\\"([^"\\]{1,80})\\"')
MACHINE_HINT = re.compile(r"printer|furnace|evaporator|purifier|moisture|hydroponic|desequencer|dna_manipulator|chem_finisher|blender|wine_rack|fridge|auto_butcher")


def main():
    saves = sorted(SAVE_DIR.glob("save_*.es3"), key=lambda p: p.stat().st_mtime, reverse=True)
    for f in saves[:2]:
        t = f.read_text(encoding="utf-8", errors="ignore")
        print(f"# {f.name}  {f.stat().st_size} bytes")
        plain = sorted(set(PLAIN.findall(t)))
        escaped = sorted(set(ESCAPED.findall(t)))
        all_ids = sorted(set(plain) | set(escaped))
        printers = [i for i in all_ids if "printer" in i]
        machineish = [i for i in all_ids if MACHINE_HINT.search(i)]
        print("  total identifiers:", len(all_ids))
        print("  printer identifiers:", printers)
        print("  machine-ish identifiers:", machineish[:60])
        for pat, tag in ((PLAIN, "plain"), (ESCAPED, "escaped")):
            for m in list(pat.finditer(t))[:0]:
                pass
        # 打印 printer 前后文（含转义形式）
        for m in list(re.finditer(r'printer[^"\\]{0,30}', t))[:6]:
            s = max(0, m.start() - 120)
            print("  ---", t[s:m.start() + 200].replace("\\n", " ")[:320])
        print()


if __name__ == "__main__":
    main()
