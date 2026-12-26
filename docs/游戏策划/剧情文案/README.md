# 中文文案技能与批改手册

[游戏设计总纲](../00-游戏设计总纲.md) · [技能说明](../../../skills/tno-narrative-zh/SKILL.md) · [写作提示词](道阻且长-写作提示词.txt)

**2026 年 12 月 26 日 · 第一轮整理，待作者批改。** 这一份保留研究、候选例句和十二组校样，未代作者作出取舍。玩法与结局查当期总纲，各篇试写只供比较声音和写法。

## 从上次停下的地方继续

1. 下载[离线剧情文案手册](道阻且长-剧情文案手册.html)，在本机浏览器打开。进入「作者批改」可从校 01、校 04 或校 08 开始，也可以在正文中圈选一句批注。
2. 离开页面前导出进度。JSON 可重新导入继续改，Markdown 供阅读和讨论。该副本不包含私人批注。
3. 直接对照[十二处校样](../../../skills/tno-narrative-zh/references/proofs.md)时，标明校样编号、甲乙稿、原句、想保留或修改的地方，以及这条意见的适用范围。

## 带走或查阅技能

- [可携带的技能 ZIP](../../../skills/tno-narrative-zh.zip)完整保留了作者本机的第一轮技能包。解开后进入 `tno-narrative-zh` 即可看到入口。仓库中的[解包目录](../../../skills/tno-narrative-zh/)便于阅读与比对，文本换行按仓库格式保存。
- [72 种写法](../../../skills/tno-narrative-zh/references/types.md)、[五人声音](../../../skills/tno-narrative-zh/references/voices.md)、[持续状态](../../../skills/tno-narrative-zh/references/ideas.md)和[改稿工单](../../../skills/tno-narrative-zh/references/editing.md)可分别查阅。300 条选篇记录保存定位与阅读意见，核对原文仍需本机的对应资料。
- 手册中的路径以项目或 Steam 库为起点。查阅世界观时参照[本机取材索引](../本机取材索引.md)。私人路径、本机全文索引、盘点清单与第三方模组文件不随仓库分发。

用 Python 3.9 或更高版本，从仓库根目录可以按文体、关键词或选篇编号查询。

```sh
python skills/tno-narrative-zh/scripts/lookup.py --type 09
python skills/tno-narrative-zh/scripts/lookup.py --find 小传
python skills/tno-narrative-zh/scripts/lookup.py --case 003
```

## 同日的策划更新

技能包的[取材说明](../../../skills/tno-narrative-zh/references/nolan.md)早于本轮总纲同步。其中的「真结局有额外条件」按[最新通关规则](../00-游戏设计总纲.md#从国界选择人生)理解。各篇任意结局均可点亮国界，五人各自完成隐藏主线即可解锁全游戏真结局，不再加设其他跨篇历史条件。
