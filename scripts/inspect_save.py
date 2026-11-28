"""Inspect Probably Stolen Easy Save 3 (*.es3) save files.

Recon helper: prints top-level structure and anything whose key matches
machine/progress/power/battery/nightly related words, so we can see what the
vanilla game persists per machine (save-compatibility analysis).
"""
import json
import re
import sys
from pathlib import Path

SAVE_DIR = Path.home() / "AppData/LocalLow/Questing Goose Studio/Probably Stolen"
KEY_RE = re.compile(r"machin|progress|batter|power|nightly|work|recipe|day|time", re.I)
MAX_STR = 160


def short(v, depth=0):
    if isinstance(v, str):
        return v if len(v) <= MAX_STR else v[:MAX_STR] + f"...<len {len(v)}>"
    if isinstance(v, (int, float, bool)) or v is None:
        return v
    if isinstance(v, list):
        return f"[list len={len(v)}]"
    if isinstance(v, dict):
        return f"{{dict keys={list(v.keys())[:12]}}}"
    return repr(v)


def walk(node, path, out, depth=0):
    if depth > 8:
        return
    if isinstance(node, dict):
        for k, v in node.items():
            p = path + [str(k)]
            if KEY_RE.search(str(k)):
                out.append((p, v))
            walk(v, p, out, depth + 1)
    elif isinstance(node, list):
        for i, v in enumerate(node[:50]):
            walk(v, path + [f"[{i}]"], out, depth + 1)


def main():
    name = sys.argv[1] if len(sys.argv) > 1 else "save_2.es3"
    path = SAVE_DIR / name
    print(f"# {path}  ({path.stat().st_size} bytes)")
    text = path.read_text(encoding="utf-8-sig")
    # ES3 writes Dictionary<int, T> keys unquoted (e.g. `{8376:{...}}`), which is
    # not valid JSON; quote bare integer keys so the stdlib parser accepts it.
    text = re.sub(r'\\(?![\\"/bfnrtu])', '', text)  # ES3 "escapes" CJK quotes as \“ (invalid JSON)
    text = re.sub(r'(?<=[{,])(-?\d+(?:\.\d+)?)(?=\s*:)', r'"\1"', text)
    data = json.loads(text)

    print("\n## top-level keys")
    for k, v in data.items():
        print(f"  {k}: {type(v).__name__} {short(v)}")

    out = []
    walk(data, [], out)
    print(f"\n## matched paths ({len(out)})")
    seen = set()
    for p, v in out:
        key = ".".join(p)
        if key in seen:
            continue
        seen.add(key)
        head = {"__type": v.get("__type")} if isinstance(v, dict) and "__type" in v else None
        print(f"  {key} :: {short(v)}" + (f"  type={head['__type']}" if head else ""))


if __name__ == "__main__":
    main()
