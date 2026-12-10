#!/usr/bin/env python3
"""列出 NSIS 安装包里的文件，确认有程序、说明和 data。"""
import subprocess
import sys

setup = sys.argv[1]
listing = subprocess.check_output(["7z", "l", setup], text=True, errors="replace")
print(listing)
needed = ["XuanfuTodo.exe", "AGENT.md", "README.txt", "todos.json", "settings.json"]
missing = [name for name in needed if name not in listing]
if missing:
    raise SystemExit("安装包里缺少: " + ", ".join(missing))
print("setup ok", setup)
