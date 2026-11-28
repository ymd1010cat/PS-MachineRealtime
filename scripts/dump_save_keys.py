"""Dump top-level structure of a Probably Stolen ES3 save (recon helper)."""
import json
import re
import sys
from pathlib import Path

SAVE_DIR = Path.home() / "AppData/LocalLow/Questing Goose Studio/Probably Stolen"


def load(name):
    text = (SAVE_DIR / name).read_text(encoding="utf-8-sig")
    text = re.sub(r'\\(?![\\"/bfnrtu])', '', text)
    text = re.sub(r'(?<=[{,])(-?\d+(?:\.\d+)?)(?=\s*:)', r'"\1"', text)
    return json.loads(text)


def main():
    data = load(sys.argv[1] if len(sys.argv) > 1 else "save_2.es3")
    for root in data:
        v = data[root].get("value", data[root])
        print(f"=== {root} ({data[root].get('__type')}) keys={len(v)}")
        print(", ".join(map(str, v.keys())))
        print()
    ps = data["playerStore"]["value"]
    print("=== playerStore.modData ===")
    print(json.dumps(ps.get("modData", {}), ensure_ascii=False)[:1500])
    ss = data["storeStation"]["value"]
    for k in ss:
        v = ss[k]
        if isinstance(v, list) and v and isinstance(v[0], dict):
            print(f"\n=== list {k} len={len(v)} first item keys: {list(v[0].keys())}")
            print(json.dumps(v[0], ensure_ascii=False)[:600])


if __name__ == "__main__":
    main()
