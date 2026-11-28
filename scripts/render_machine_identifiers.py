"""Render docs/recon/machine-identifiers.md from the Cecil-extracted TSV.

Source TSV (scripts/dump_machine_identifiers.ps1):
    <type>\t<method>\t<comma-separated lowercase literal candidates>

Curation: for every Machine* / Vending* type, derive the expected identifier from the
type name (MachineWineRack -> wine_rack) and pick the literal from that type that best
matches it. Everything is still a *candidate*; the runtime dump from the mod wins.
"""
import re
from pathlib import Path

ROOT = Path(__file__).resolve().parent.parent
TSV = ROOT / "docs/recon/raw/machine-identifier-candidates.tsv"
OUT = ROOT / "docs/recon/machine-identifiers.md"

TYPE_PREFIXES = ("Machine", "Vending")
SKIP_LITERAL_PREFIXES = ("mech_", "item_", "module_", "sound", "ui_", "text_", "tooltip", "mech")
# 精灵/贴图变体与 UI 字段后缀，通常不是机器 item identifier
SKIP_LITERAL_SUFFIXES = (
    "_on", "_off", "_b", "_r", "_g", "_o", "_w", "_top", "_base", "_name", "_desc",
    "_flavor", "_short", "_empty", "_insert", "_remove", "_full", "_working",
)


def snake(name: str) -> str:
    name = re.sub(r"(?<=[a-z0-9])([A-Z])", r"_\1", name)
    name = re.sub(r"(?<=[A-Z])([A-Z][a-z])", r"_\1", name)
    return name.lower()


def norm(s: str) -> str:
    return re.sub(r"[^a-z0-9]", "", s.lower())


def load_rows():
    rows = []
    for line in TSV.read_text(encoding="utf-8").splitlines():
        if not line.strip():
            continue
        parts = line.split("\t")
        if len(parts) < 3:
            continue
        rows.append((parts[0], parts[1], [x for x in parts[2].split(",") if x]))
    return rows


def best_match(type_name: str, literals):
    expected = type_name
    for p in TYPE_PREFIXES:
        if expected.startswith(p):
            expected = expected[len(p):]
            break
    expected_snake = snake(expected)
    exp = norm(expected_snake)
    best, best_score = None, 0
    for lit in literals:
        if lit.startswith(SKIP_LITERAL_PREFIXES):
            continue
        if lit.endswith(SKIP_LITERAL_SUFFIXES):
            continue
        n = norm(lit)
        if not n:
            continue
        if n == exp:
            score = 100
        elif n.startswith(exp) or exp.startswith(n):
            score = 80
        elif exp in n or n in exp:
            score = 60
        else:
            continue
        if score > best_score or (score == best_score and best and len(lit) < len(best)):
            best, best_score = lit, score
    return expected_snake, best, best_score


def main() -> int:
    rows = load_rows()
    by_type = {}
    all_literals = set()
    for t, m, lits in rows:
        all_literals.update(lits)
        by_type.setdefault(t, []).append((m, lits))

    matched, ambiguous, unmatched = [], [], []
    for t in sorted(by_type):
        if not t.startswith(TYPE_PREFIXES):
            continue
        literals = [x for _, lits in by_type[t] for x in lits]
        expected, best, score = best_match(t, literals)
        if best and score >= 100:
            matched.append((t, expected, best, score))
        elif best and score >= 60:
            ambiguous.append((t, expected, best, score))
        else:
            unmatched.append((t, expected))

    lines = []
    lines.append("# 机器 identifier 清单（静态提取，候选）")
    lines.append("")
    lines.append("> **权威清单在运行时**：Mod M1 载入存档后会写出")
    lines.append("> `%LocalLow%\\Questing Goose Studio\\Probably Stolen\\ModData\\machine_realtime\\machine-dump.txt`，")
    lines.append("> 其中 §A 就是游戏里真实存在的机器 identifier 清单。")
    lines.append(">")
    lines.append("> 本文件是**不进游戏也能看**的静态候选：扫描 `Assembly-CSharp.dll` 里 `Machine*` / `Vending*` /")
    lines.append("> `ShipHelper` 类型方法体的 `ldstr` 字面量，再按“类型名 → snake_case”做匹配打分。")
    lines.append("> 脚本：`scripts/dump_machine_identifiers.ps1`（提取）+ `scripts/render_machine_identifiers.py`（渲染）。")
    lines.append("")
    lines.append(f"## A. 高置信度：类名与字面量完全对应（{len(matched)} 条）")
    lines.append("")
    lines.append("| 机器类 | 期望 identifier | 字面量证据 |")
    lines.append("|---|---|---|")
    for t, expected, best, score in sorted(matched):
        lines.append(f"| `{t}` | `{expected}` | `{best}` |")
    lines.append("")
    lines.append("### 高置信度去重清单")
    lines.append("")
    uniq = sorted({b for _, _, b, _ in matched})
    lines.append("```")
    for i in range(0, len(uniq), 6):
        lines.append("  ".join(uniq[i:i + 6]))
    lines.append("```")
    lines.append("")

    if ambiguous:
        lines.append(f"## B. 疑似但未证实（{len(ambiguous)} 条，必须靠运行时 dump 确认）")
        lines.append("")
        lines.append("| 机器类 | 期望 identifier | 候选字面量（可能只是贴图/模块 id） |")
        lines.append("|---|---|---|")
        for t, expected, best, score in sorted(ambiguous):
            lines.append(f"| `{t}` | `{expected}` | `{best}` |")
        lines.append("")

    if unmatched:
        lines.append(f"## C. 静态扫描未命中（{len(unmatched)} 条，必须靠运行时 dump）")
        lines.append("")
        for t, expected in unmatched:
            lines.append(f"- `{t}`（期望 `{expected}`）")
        lines.append("")

    lines.append(f"## D. 原始字面量全集（{len(all_literals)} 个，含标签 / UI key，仅供检索）")
    lines.append("")
    lines.append("<details><summary>展开</summary>")
    lines.append("")
    al = sorted(all_literals)
    lines.append("```")
    for i in range(0, len(al), 8):
        lines.append("  ".join(al[i:i + 8]))
    lines.append("```")
    lines.append("")
    lines.append("</details>")
    lines.append("")
    lines.append("## D. 逐方法明细（提取原始数据）")
    lines.append("")
    lines.append("| 类型 | 方法 | 候选字面量 |")
    lines.append("|---|---|---|")
    for t, m, lits in rows:
        lines.append(f"| `{t}` | `{m}` | `{', '.join(lits)}` |")
    lines.append("")

    OUT.write_text("\n".join(lines) + "\n", encoding="utf-8-sig")
    print(f"wrote {OUT}: {len(matched)} matched machine classes, {len(unmatched)} unmatched, {len(all_literals)} literals")
    return 0


if __name__ == "__main__":
    raise SystemExit(main())
