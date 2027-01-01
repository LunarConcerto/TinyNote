"""Validate translation PRs using only the Python standard library."""
import json
import re
import sys
from pathlib import Path

folder = Path(__file__).resolve().parent


def unique(pairs):
    result = {}
    for key, value in pairs:
        if key in result:
            raise ValueError(f"duplicate key: {key}")
        if not isinstance(value, str) or not value.strip():
            raise ValueError(f"{key}: expected a nonempty string")
        value.encode("utf-8")
        result[key] = value
    return result


def read(path):
    if not re.fullmatch(r"[a-z]{2,3}(?:-[A-Za-z0-9]{2,8})*", path.stem):
        raise ValueError("use a language tag such as en-US or fr")
    if path.stat().st_size > 1024 * 1024:
        raise ValueError("file exceeds 1 MiB")
    pack = json.loads(path.read_text(encoding="utf-8-sig"), object_pairs_hook=unique)
    if not isinstance(pack, dict) or "_name" not in pack:
        raise ValueError("expected a JSON object with _name")
    return pack


def tokens(value):
    return sorted(re.findall(r"\{[0-9]+\}|[{}]", value))


def check(path, base):
    data = read(path)
    missing, extra = base.keys() - data.keys(), data.keys() - base.keys()
    if missing or extra:
        raise ValueError(f"missing {sorted(missing)}, unknown {sorted(extra)}")
    for key, text in data.items():
        if tokens(text) != tokens(base[key]) or any(t in "{}" for t in tokens(text)):
            raise ValueError(f"{key}: keep placeholders {tokens(base[key])}")
    if len(data["tray.tip"].encode("utf-16-le")) > 254:
        raise ValueError("tray.tip exceeds 127 UTF-16 units")
    print(f"{path.name}: {len(data) - 1} translations OK")


if __name__ == "__main__":
    base = read(folder / "en-US.json")
    sources = "\n".join(p.read_text(encoding="utf-8-sig")
                        for p in (folder.parent / "TinyNote").glob("*.cs"))
    used = set(re.findall(r'\bTr\("([^"]+)"', sources))
    nav = (folder.parent / "TinyNote" / "SettingsWindow.xaml").read_text(encoding="utf-8-sig")
    used.update(re.findall(r'Content="(nav\.[^"]+)"', nav))
    if used != base.keys() - {"_name"}:
        sys.exit(f"English keys and app differ: {sorted(used ^ (base.keys() - {'_name'}))}")
    paths = sorted(folder.glob("*.json"))
    if not (folder / "zh-CN.json").exists() or len(set(p.stem.lower() for p in paths)) != len(paths):
        sys.exit("Missing zh-CN.json or duplicate language tag")
    failed = False
    for path in paths:
        try:
            check(path, base)
        except ValueError as exc:
            print(f"{path.name}: {exc}", file=sys.stderr)
            failed = True
    sys.exit(int(failed))
