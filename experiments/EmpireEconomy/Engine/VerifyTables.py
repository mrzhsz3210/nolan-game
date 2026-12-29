"""不加载 .NET 或任何游戏库。参数为 --export 生成的目录，按原始十进制值复算。"""
import csv
from collections import defaultdict
from decimal import Decimal as D, getcontext
import json
from pathlib import Path
import sys

getcontext().prec = 50
folder = Path(sys.argv[1])
seed = json.loads((folder / "opening.json").read_text(encoding="utf-8"), parse_float=D)
policy = json.loads((folder / "policy.json").read_text(encoding="utf-8"), parse_float=D)
checks = 0
period = 0


def check(value, expected, name):
    global checks
    if value != expected:
        raise ValueError(f"Month {period} · {name} · {value} != {expected}")
    checks += 1


def data(label):
    with (folder / (label + ".csv")).open(encoding="utf-8-sig", newline="") as stream:
        for row in csv.DictReader(stream):
            if None in row or None in row.values():
                raise ValueError(label + " 列数不符")
            yield row


def by_month(label):
    # 按月分组，只保留一月的交易，避免为 240 期创建逐户数据库。
    iterator = iter(data(label))
    line = next(iterator, None)
    for month in range(1, 241):
        batch = []
        while line and int(line["月序"]) == month:
            if (int(line["年"]), int(line["月"])) != (1028 + (month-1)//12, (month-1)%12+1):
                raise ValueError("月份与日历不符")
            batch.append(line)
            line = next(iterator, None)
        yield batch
    if line:
        raise ValueError("超过推演期限")


def total(rows, key):
    return sum((D(row[key]) for row in rows), D(0))


base = seed["cities"]
check(len(base), 20, "二十城")
check(sum(t["residents"] for t in base), 4040000, "人口")
check(sum(f["annual"] for t in base for f in t["firms"]), 404000000, "基期增加值")
check(sum(t["baseRevenue"] for t in base), 37310000, "地方基期收入")
check(seed['cash']['central'], 900000, "国库")
check(seed['state']['publicDebt'], 2000000, "中央债务")
names = {t["name"]: t["id"] for t in base}
check(len(names), 20, "无重名城市")
initial = sum(seed["cash"].values())
bank = seed["cash"]["bank"]
overseas = seed["cash"]["outside"]
debt = seed["state"]["publicDebt"]
prior = {t["id"]:(t["residents"], t["tradeDebt"], t["deposit"], t["localDebt"]) for t in base}
opening = {(t["id"], f["k"]):(f["stock"], f["arrears"], f["loan"]) for t in base for f in t["firms"]}
places = by_month("城市月账")
branches = by_month("行业月账")
routes = by_month("跨城交货")
foreign = by_month("境外入料")
legs = 0
for period, country in enumerate(data("全国月账"), 1):
    check(int(country['月序']), period, "月序")
    check((int(country["年"]), int(country["月"])), (1028+(period-1)//12, (period-1)%12+1), "年月")
    x = {k:D(v) for k,v in country.items()}
    active = policy['start'] <= period < policy['start'] + policy['duration']
    check(x['试验中'], int(active), '对照期')
    towns, firms, trade = next(places), next(branches), next(routes)
    check(len(towns), 20, '每城一行')
    check(len(firms), 320, '每行业一行')
    seen = set()
    bins = defaultdict(list)
    inbound, outbound = defaultdict(D), defaultdict(D)
    imports = next(foreign)
    check(total(imports,"实付"),x["境外流出"],"合同与补购进口")
    check(total((row for row in imports if row["货物归类"]=="补购品目"),"实付"),x["补购进口款"],"补购进口")
    legs += len(trade)
    for g in trade:
        a, z, k = names[g['发货城市']], names[g['收货城市']], int(g['行业下标'])
        cash = D(g["实付"])
        if a == z or not 0 <= k < 16 or cash <= 0 or D(g['基期量']) <= 0:
            raise ValueError("不合规的跨城交货")
        if active and policy["freight"] == 0:
            check(policy["target"] in (a,z), False, "完全断运")
        if (a,z,k) in seen:
            raise ValueError("同一城市对和行业重复汇总")
        seen.add((a,z,k))
        inbound[z,k] += cash
        outbound[a,k] += cash
    check(sum(outbound.values()), x["跨城实收"], "全国仅按一侧合计")
    cells = set()
    for f in firms:
        c, k = int(f["城市下标"]), int(f["行业下标"])
        if (c,k) in cells:
            raise ValueError("多计行业")
        cells.add((c,k))
        check(names[f["城市"]],c,"行业归属")
        bins[c].append(f)
        stock, due, principal = opening[c,k]
        check(D(f['月初库存']), stock, '上期库存')
        check(D(f['月初本金']), principal, '上期企业本金')
        check(stock+D(f["完工量"])-D(f["售出量"])-D(f["报损量"]), D(f["月末库存"]), "供销存")
        check(due+D(f["应计工资"])-D(f["实付工资"]), D(f["月末欠薪"]), "按月发薪")
        check(principal+D(f['实际借入'])-D(f['实际还本'])-D(f['本月冲销']),D(f['未还本金']),"贷款本金")
        check(D(f['实际借入']) <= min(D(f['借款需求']),D(f['实放前额度'])), True, "授信与实放")
        check(D(f["调入额"]),inbound[c,k],"分行业调入")
        check(D(f["调出额"]),outbound[c,k],"分行业调出")
        check(int(f['持证']) + int(f['在训']) <= int(f['期末就业']), True, "资格人数")
        opening[c,k] = D(f['月末库存']),D(f['月末欠薪']),D(f['未还本金'])
    check(set(opening),cells,"完整行业矩阵")
    check({t["城市"] for t in towns},set(names),"所有城市")
    for t in towns:
        c = names[t['城市']]
        check(c,int(t['城市下标']),"城市下标")
        pop, old, save, loan = prior[c]
        check(pop+int(t['迁入'])-int(t['迁出']),int(t["人口"]),"人口迁移")
        check(old+D(t['新赊'])-D(t['偿旧']),D(t['积欠货款']),"旧账")
        check(save+D(t['存入'])-D(t['提取']),D(t['存款']),"储户本金")
        check(loan+D(t['借入'])-D(t['还本']),D(t['地方债务']),"地方本金")
        check(D(t["需要"]),D(t["消费"])+D(t["缺钱"])+D(t["缺货"]),"需要")
        check(D(t["消费"]),D(t["实付"])+D(t["新赊"]),"新消费")
        for header, name in zip("期末就业 实际增加值 名义增加值 实付工资 调入额 调出额".split(),
                                "期末就业 实际增加值 名义增加值 工资实发 跨城调入额 跨城调出额".split()):
            check(total(bins[c],header),D(t[name]),name)
        prior[c] = int(t["人口"]),D(t['积欠货款']),D(t['存款']),D(t['地方债务'])
    check(total(towns,"人口"),4040000,"全国人口")
    check(total(towns,"迁入"),total(towns,"迁出"),"迁入迁出")
    check(x['就业']+x['待业'],1939200,"全国劳动力")
    for header,name in zip("期末就业 待业 实际增加值 名义增加值 工资实发 需要 消费 缺货 缺钱 跨城调入额 跨城调出额 地方债务 存款 现金 市库现金".split(),
                           "就业 待业 实际增加值 名义增加值 工资实发 居民需要 实际消费 缺货 缺钱 跨城实收 跨城实收 地方债务 家庭存款 家庭现金 地方现金".split()):
        check(total(towns,header),x[name],name)
    for header,name in zip("实付工资 月末欠薪 实际工日 现金 实际借入 实际还本 实际付息 未还本金 持证 在训 投资".split(),
                           "工资实发 积欠工资 工日 企业现金 企业实放 企业还本 银行收企业息 企业在贷 持证 在训 投资".split()):
        check(total(firms,header),x[name],name)
    debt += x["中央借入"]-x["中央还本"]
    check(debt,x['中央债务'],"中央未偿本金")
    check(x["中央实收"],total(towns,'缴中央')+x['中央邮运及其他'],"中央实收")
    check(x["银行存取净额"],total(towns,'存入')-total(towns,'提取'),"存取")
    net = total(firms,'实际付息') + total(towns,'付息') + x['中央付息'] - total(towns,'存息')
    check(net,x["实收净息"],"利息")
    bank += (net + x['银行存取净额'] - x['银行经营实付'] + x['企业还本'] - x['企业实放'] +
             x['中央还本'] - x['中央借入'] + total(towns,'还本') - total(towns,'借入'))
    check(bank,x["银行现金"],"银行现金")
    check(bank+x['企业在贷']+debt+x['地方债务']-x['贷款损失准备']-x['家庭存款']-x['未付存息'],
          x['银行资本'],"银行净资产")
    overseas += x['境外流出']-x['境外流入']
    check(overseas,x['外部账户'],"境外结算")
    check(sum(x[k] for k in "中央现金 地方现金 企业现金 家庭现金 银行现金 商铺周转 工会储备 外部账户".split()),
          initial,"现金只加一次")
    check(x['总现款'],initial,"现金不重置")
if period == 0:
    raise ValueError("没有月账")
for sequence in [places,branches,routes,foreign]:
    if any(sequence):
        raise ValueError("末期之后仍有流水")
print(f"PASS {period:,} 月 · {20*period:,} 城市行 · {320*period:,} 行业行 · {legs:,} 跨城汇总行")
print(f"PASS {checks:,} 项独立核对，现金、货物、人员、工资、存贷、财政与跨期余额相符。")
