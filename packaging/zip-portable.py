#!/usr/bin/env python3
"""把 artifacts/stage 打成带 UTF-8 文件名的 zip。"""
import os
import zipfile

root = os.path.abspath(os.path.join(os.path.dirname(__file__), ".."))
stage = os.path.join(root, "artifacts", "stage")
out = os.path.join(root, "artifacts", "XuanfuTodo-v0.1.1-x64.zip")
os.makedirs(os.path.dirname(out), exist_ok=True)
if os.path.exists(out):
    os.remove(out)

needed = [
    "悬浮待办/XuanfuTodo.exe",
    "悬浮待办/AGENT.md",
    "悬浮待办/README.txt",
    "悬浮待办/data/todos.json",
    "悬浮待办/data/settings.json",
]

with zipfile.ZipFile(out, "w", compression=zipfile.ZIP_DEFLATED) as archive:
    for dirpath, _, files in os.walk(stage):
        for name in files:
            full = os.path.join(dirpath, name)
            rel = os.path.relpath(full, stage).replace(os.sep, "/")
            info = zipfile.ZipInfo(rel)
            info.flag_bits |= 0x800
            info.compress_type = zipfile.ZIP_DEFLATED
            info.external_attr = 0o644 << 16
            with open(full, "rb") as handle:
                archive.writestr(info, handle.read(), compresslevel=9)

with zipfile.ZipFile(out) as archive:
    names = set(archive.namelist())
    missing = [item for item in needed if item not in names]
    if missing:
        raise SystemExit("zip 缺少: " + ", ".join(missing))
    bad = [info.filename for info in archive.infolist() if not (info.flag_bits & 0x800)]
    if bad:
        raise SystemExit("这些条目没有 UTF-8 标志: " + ", ".join(bad))

size = os.path.getsize(out)
print(f"{out} {size} bytes")
