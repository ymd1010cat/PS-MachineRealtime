"""Print the tags of the 'printer' machine item found in the newest save."""
import re
from pathlib import Path

SAVE_DIR = Path.home() / "AppData/LocalLow/Questing Goose Studio/Probably Stolen"


def main():
    f = max(SAVE_DIR.glob("save_*.es3"), key=lambda p: p.stat().st_mtime)
    t = f.read_text(encoding="utf-8", errors="ignore")
    print(f"# {f.name} {f.stat().st_size} bytes")
    needle = '"identifier":"printer"'
    i = t.find(needle)
    if i < 0:
        # escaped form: \"identifier\":\"printer\"
        needle = '\\"identifier\\":\\"printer\\"'
        i = t.find(needle)
    if i < 0:
        print("printer item not found")
        return
    block = t[i:i + 3000]
    print("=== raw block (first 2000 chars) ===")
    print(block[:2000].replace("\\", ""))
    m = re.search(r"_keys\\?\"?:\[(.*?)\]", block)
    if m:
        keys = re.findall(r'\\?"([A-Z0-9_]+)\\?"', m.group(1))
        print("\n=== tag keys ===")
        print(keys)
    print("\n=== has progress tags? ===")
    for k in ("PROGRESS_TYPE_MACHINE_TAG", "MACHINE_STATE_TAG", "MACHINE_PROGRESS_CURRENT_TAG",
              "PRINTER_TAG", "IS_PROCESSING_TYPE_MACHINE"):
        print(" ", k, "->", k in block)


if __name__ == "__main__":
    main()
