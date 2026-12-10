# 悬浮待办：给 AI Agent 的数据说明

程序正在运行时，可以直接改它旁边的 JSON。改完保存后，面板大约在一秒内刷新。不需要重启，也不需要调用额外接口。

数据在**程序所在文件夹**的 `data` 目录里，不在 `%APPDATA%`。

```
悬浮待办\
  XuanfuTodo.exe
  AGENT.md
  README.txt
  data\
    todos.json       待办。改这个文件就能增删改完成状态。
    settings.json    开关、窗口位置、自定义分类。
    .instance.lock   程序打开时占用的单实例锁。不要删，不要占着不放。
```

路径例子：如果 exe 在 `D:\桌面\悬浮待办\XuanfuTodo.exe`，待办文件就是 `D:\桌面\悬浮待办\data\todos.json`。

## todos.json

根是一个对象。编码用 UTF-8，不要带 BOM。程序自己保存时用两个空格缩进，中文原样写出，不写成 `\uXXXX`。

```json
{
  "version": 1,
  "revision": 3,
  "items": [
    {
      "id": "8f3c1b0e4a2d4f6a9c0b112233445566",
      "content": "买牛奶",
      "completed": false,
      "createdAt": "2026-12-10T08:30:00+08:00",
      "dueAt": "2026-12-10T00:00:00+08:00",
      "categoryId": null
    }
  ]
}
```

| 字段 | 含义 |
| --- | --- |
| version | 现在是 `1`。不认识的字段会原样保留，不要删掉你不认识的字段。 |
| revision | 整数。程序每次自己保存都会加 1。你改文件时也请加 1。忘了加也没关系，内容变了程序仍会重新加载。 |
| items | 待办数组。要清空列表就写成 `[]`，不要把整个文件删掉。 |
| id | 字符串，列表里不要重复。建议用 32 位十六进制。省略时，程序只在内存里补一个，下次它自己保存才会写回文件。 |
| content | 待办文字。不能是空字符串。前后空格会被去掉。 |
| completed | `true` 或 `false`。不要写成 `"false"` 这种字符串。 |
| createdAt | 创建时间。ISO 8601。省略或早于 2000 年时，程序用当前时间补上。 |
| dueAt | 截止时间，可以是 `null`。只有日期时写 `2026-12-31` 也可以，按本机时区的那一天理解。 |
| categoryId | 自定义分类的 id，或 `null`。`null` 表示按截止时间自动归类。指向一个已经删掉的分类时，同样按时间归类。 |

根上或某一条上面多出来的字段会保留。例如你给某一条加了 `"pin": true`，程序下次保存不会丢掉它。不要把注释写进文件：程序读得懂注释，但下次保存会把注释去掉。

只写一个数组也可以读：

```json
[
  { "content": "买牛奶", "completed": false }
]
```

程序下次保存会改成上面的对象格式。

## 时间分类

没有 `categoryId`（或那个分类已经不存在）时，按**本机日历日**归类，不按几点几分。一周从周一开始，到周日结束。「今天」单独一组，不算进「本周」。

| 分组 | 条件 |
| --- | --- |
| 已过期 | 截止日早于今天 |
| 今天 | 截止日就是今天。就算时刻已经过了，只要还是今天，也放这里 |
| 本周 | 明天到本周日 |
| 以后 | 比本周日更晚，或者没有截止时间 |

今天如果是周日，「本周」就是空的，之后的日期进「以后」。

`categoryId` 指向 `settings.json` 里还在的自定义分类时，这条待办进那个分类，不再按时间分。

## 怎么改一条

改之前先把文件整份读出来，改内存里的对象，再整份写回。不要只改半截。

### 新增

在 `items` 末尾加一个对象。`id` 用新的、不重复的值。`completed` 设为 `false`。`createdAt` 写成现在的时间。不需要截止时间就把 `dueAt` 设为 `null`。然后把 `revision` 加 1。

### 修改内容、截止时间或分类

按 `id` 找到那条，改 `content`、`dueAt` 或 `categoryId`。不要改掉 `id`，除非你确实想把它当成另一条。

### 标记完成 / 未完成

把 `completed` 改成 `true` 或 `false`。已完成的事项不再转霓虹边框。设置里如果选了「直接隐藏」，完成后界面上会看不到，但文件里还在。

### 删除

从 `items` 里去掉那个对象。不要留一个内容为空的占位。

## settings.json

一般不用为了改待办去动它。需要改外观或分类时再用。

| 字段 | 含义 |
| --- | --- |
| neonEnabled | `true` / `false`。未完成事项的霓虹旋转边框。 |
| categoriesVisible | `true` / `false`。是否按「今天 / 本周 / …」分组显示。 |
| completedMode | `grayStrike`（变灰并加删除线）、`moveToBottom`（移到列表底部）、`hide`（直接隐藏）。也接受 `变灰删除线`、`移到底部`、`隐藏`。程序保存时写成前面的英文。 |
| launchAtStartup | 开机自启。真正写注册表只在 Windows 上运行 `XuanfuTodo.exe` 时发生。 |
| left, top | 窗口左上角，物理像素。`null` 表示下次打开时靠到主屏右侧。 |
| width, height | 窗口宽高，逻辑像素。大约 280–900 宽，360–1200 高。 |
| customCategories | `{ "id": "...", "name": "工作" }` 的数组。删除一个分类不会删除待办，那些待办的 `categoryId` 会在你下次用界面删除分类时被清空；如果你只改这个文件，请自己把对应待办的 `categoryId` 改成 `null`。 |

## 怎么安全地写入

程序写文件时，是先写 `todos.json.tmp`，再替换 `todos.json`。请用同样的办法，避免和程序各写一半，把文件写坏。

Python 示例（在 `data` 的上一级，也就是 exe 所在目录执行）：

```python
import json
from pathlib import Path

path = Path("data") / "todos.json"
data = json.loads(path.read_text(encoding="utf-8"))
data["revision"] = int(data.get("revision") or 0) + 1
data["items"].append({
    "id": "c0ffee00112233445566778899aabbcc",
    "content": "买牛奶",
    "completed": False,
    "createdAt": "2026-12-10T09:00:00+08:00",
    "dueAt": None,
    "categoryId": None,
})
tmp = path.with_suffix(".json.tmp")
tmp.write_text(json.dumps(data, ensure_ascii=False, indent=2) + "\n", encoding="utf-8")
tmp.replace(path)
```

`encoding="utf-8"` 不要写成 `utf-8-sig`，那会带上 BOM。程序读得懂 BOM，但请不要写。

PowerShell 可以用 .NET 的 `File.WriteAllText` 写到 `todos.json.tmp`，再用 `File.Move(tmp, dest, $true)` 替换。写的时候用 `UTF8Encoding($false)`。

## 写坏了会怎样

整个文件必须是合法 JSON。解析失败时，程序**保留内存里的旧数据，也不会用空列表覆盖你的文件**。把文件改好再保存一次，它会重新加载。

程序自己保存时会重写整份文件。如果你和用户同时改，后保存的那份会留下。最好在用户没有正在输入时改。

不要删除 `data\.instance.lock`。那个文件被程序占着时，表示已经有一个实例。再开一个 exe 会直接退出。

如果目录不能写（例如放在 Program Files），程序会提示，并且不会假装已经保存。请让用户把整个文件夹挪到桌面或文档。
