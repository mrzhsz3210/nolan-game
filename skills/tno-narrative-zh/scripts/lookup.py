"""按文体、模组出处或作者批注检索本技能。仅使用 Python 标准库，不写文件。"""
from pathlib import Path
import argparse
import json
import re
import sys

R = Path(__file__).resolve().parents[1] / "references"
PACKS = {"本体简中": ("2243912940", "2438003901"),
         "LAR": ("3256452254", "3256452254"), "STL": ("3532278099", "3532278099"),
         "电台": ("3709887865", "3709887865")}


def load(path):
    return json.loads(path.read_text(encoding="utf-8-sig"))


def types():
    text = (R / "types.md").read_text(encoding="utf-8-sig")
    pat = r"^### (\d\d)　([^\n]+)\n(.*?)(?=^#{2,3} |\Z)"
    return {int(i): (name, body.strip()) for i, name, body in
            re.findall(pat, text, flags=re.M | re.S)}


def show_anchors(rows, base):
    """仅校验快照行与本机键名。脚本位置可能是整个定义的首行。"""
    ok = True
    cache = {}
    for c in rows:
        cn, other = PACKS[c["root"]]
        print("\n{:03}　{}　{}　{}".format(c["num"], c["root"], c["title"] or c["area"], c["key"]))
        print("　".join(c["places"]))
        if c["note"]:
            print(c["note"])
        if c["conflict"]:
            print("同包多处异文，须核对加载组合。")
        refs = [("简中", cn + "/localisation/simp_chinese/", x) for x in c["cn"]]
        if c["en"]:
            refs.append(("英文", other + "/localisation/english/", c["en"]))
        if c["script"]:
            s = c["script"]
            refs.append(("脚本", ("2243912940" if s.startswith("简中包/") else other) + "/",
                         s.removeprefix("简中包/")))
        for label, sub, pair in refs:
            file, line = pair.rsplit("  ·  ", 1)
            path = Path(sub) / file
            status = ""
            if base is not None:
                path = (base / path).resolve()
                if not path.is_relative_to(base):
                    raise ValueError("路径超出指定的创意工坊目录。")
                if not path.is_file():
                    ok = False
                    status = "文件未找到"
                else:
                    if path not in cache:
                        cache[path] = path.read_text("utf-8-sig", errors="replace").splitlines()
                    lines = cache[path]
                    n = int(line) - 1
                    if not (0 <= n < len(lines)):
                        ok = False
                        status = "行号已变"
                    elif label == "脚本":
                        status = "定义或引用位置存在，触发条件另核"
                    elif lines[n].lstrip().startswith(c["key"] + ":"):
                        status = "键名与行号相符"
                    else:
                        ok = False
                        status = "键名未匹配，按键重查"
            print(f"{label}　{path}　第 {line} 行　{status}".rstrip())
    return 0 if ok else 1


def show_notes(file):
    if file.stat().st_size > 16 * 1024 * 1024:
        raise ValueError("请选择本手册导出的批改进度。")
    data = load(file)
    if (not isinstance(data, dict) or data.get("format") != "nolan-draft-notes-1"
            or data.get("set") != "2026-12-26-A" or not isinstance(data.get("records"), list)):
        raise ValueError("无法识别批改进度版本。请使用对应版本的手册，或直接读作者批注 Markdown。")
    labels = {"location":"位置", "raw":"原句", "pick":"取舍", "keep":"保留",
              "change":"改为", "reason":"缘故", "scope":"范围", "unless":"例外"}
    src = (R / "proofs.md").read_text(encoding="utf-8-sig")
    samples = {k: t.strip().split("**读完再看**")[0].strip() for k, t in
               re.findall(r"^## (校\d\d)　(.*?)(?=^## |\Z)", src, re.M | re.S)}
    seen = 0
    for index, x in enumerate(data["records"], 1):
        expected = f"校{index:02}" if index <= 12 else f"补{index-12:02}"
        if not isinstance(x, dict) or x.get("id") != expected or not all(
                isinstance(x.get(k), str) for k in labels):
            raise ValueError(f"批注第 {index} 条格式不完整。")
        if all(not x[k].strip() or (k == "scope" and x[k] == "尚未指定") for k in labels):
            continue
        seen += 1
        print("\n" + expected + "　" + samples.get(expected, "补充校样"))
        for k, desc in labels.items():
            if x[k].strip():
                print(desc + "　" + x[k].strip())
    print(f"\n共 {seen} 条。适用范围未指定时只处理本处。")
    return 0


def main():
    p = argparse.ArgumentParser(description=__doc__)
    g = p.add_mutually_exclusive_group(required=True)
    g.add_argument("--type", type=int, metavar="01-72", help="读一张写法卡")
    g.add_argument("--find", metavar="词语", help="搜索写法卡的题名、正文、校对和参考键")
    g.add_argument("--case", metavar="键名或篇名", help="查参考键或索引编号，例如 003")
    g.add_argument("--feedback", type=Path, metavar="JSON", help="读取手册导出的批改进度")
    p.add_argument("--local", type=Path, metavar="394360目录", help="用本机文本核对 --case 的行号")
    a = p.parse_args()
    if a.local is not None and (a.case is None or not a.local.is_dir()):
        p.error("请将 --local 与 --case 合用，指定存在的 394360 目录。")
    if a.feedback is not None:
        return show_notes(a.feedback)
    if a.case is not None:
        c = a.case.strip().casefold()
        if not c:
            p.error("请填写篇名或键名。")
        rows = load(R / "anchors.json")
        exact = [r for r in rows if c in (r["key"].casefold(), r["id"].casefold(),
                                          f"{r['num']:03}", str(r["num"]))]
        found = exact or [r for r in rows if all(s in " ".join(
            [r["title"], r["key"], r["id"], r["root"], r["type"], r["area"],
             r["note"], *r["places"]]).casefold() for s in c.split())]
        if not found:
            p.error("选篇中未找到，完整目录请查本机文本索引。")
        return show_anchors(found, a.local.resolve() if a.local else None)
    book = types()
    if a.type is not None:
        if a.type not in book:
            p.error("写法编号是 01 至 72。")
        name, text = book[a.type]
        print(f"写法 {a.type:02}　{name}\n\n{text}")
    else:
        words = a.find.strip().casefold().split()
        result = [(n,t) for n,(t,b) in book.items()
                  if all(z in (t + " " + b).casefold() for z in words)]
        if not result:
            p.error("未找到相应写法，请换一个短词。")
        for n, t in result:
            print(f"{n:02}　{t}")
    return 0


if __name__ == "__main__":
    if hasattr(sys.stdout, "reconfigure"):
        sys.stdout.reconfigure(encoding="utf-8")
    try:
        sys.exit(main())
    except (OSError, ValueError, KeyError) as exc:
        print(f"无法读取材料　{exc}", file=sys.stderr)
        sys.exit(2)
