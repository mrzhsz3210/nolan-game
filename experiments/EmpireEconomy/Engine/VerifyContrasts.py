"""复核 --batch 生成的完整二十年对照。表内各组应使用同一随机种子。"""
from decimal import Decimal as D
from collections import defaultdict
from pathlib import Path
import csv
import sys

with Path(sys.argv[1], "条件对照.csv").open(encoding="utf-8-sig",newline="") as fp:
    groups = defaultdict(list)
    for row in csv.DictReader(fp):
        name = row.pop("方案")
        groups[name].append({k:D(v) for k,v in row.items()})

def check(test,name):
    if not test:
        raise ValueError(name)

keys = "base orders overload equipment training loose tight blockade crisis strike aid rateUp rateDown".split()
check(set(groups)==set(keys),"缺方案或重复")
source = {"training":"overload","equipment":"overload","overload":"orders"}
stamp = groups["base"][0]["种子"]
for name in keys:
    history=groups[name]
    parent=groups[source.get(name,"base")]
    check(len(history)==240 and all(x["月序"]==m and x["种子"]==stamp for m,x in enumerate(history,1)),name+" 月份或种子")
    check(history[:36]==parent[:36],name+" 入口前已有差异")
    for i,x in enumerate(history,1):
        on = 37<=i<=54
        check(x["政策利率"] == ({"rateUp":D(".055"),"rateDown":D(".015")}.get(name,D(".03")) if on else D(".03")),name+" 报价窗口")
        check(x["实际停工比"]==(D(".25") if name=="strike" and on else 0),name+" 停工月份")
        check(0<=x["全国期末就业"]<=1939200 and min(x[k] for k in
              "目标地持证 目标地学员 银行现金 中央现金 家庭存款 企业未还本金 中央债务 企业欠薪".split())>=0,name+" 存量或人员")
    if name=="base":
        continue
    first=next((i for i,(x,y) in enumerate(zip(history,parent),1) if x!=y),None)
    check(first is not None and 37<=first<=54,name+" 活动期未形成可观测差异")
    def delta(key):
        return sum(x[key]-y[key] for x,y in zip(history[36:54],parent[36:54]))
    print(name, "vs",source.get(name,"base"), "首次差异",first,
          "活动期全国实际增加值差",delta("实际增加值"),"目标地机械产出差",delta("目标地机械产出"),
          "放款差",delta("贷款实放"),"实际工日差",delta("机械工日"))
for name in keys:
    check(groups[name][-1]['月序']==240,name+" 缺期末")
print(f"PASS {len(groups)} 条独立历史，共 {sum(len(rows) for rows in groups.values()):,} 月。"
      "检查共同前史、当期差异、活动期后利率与停工恢复、各期存量。")
