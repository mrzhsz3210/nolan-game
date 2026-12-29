"""直接核对离线导出的四表，不调用游戏程序。用 Python 3 运行，参数为导出目录。"""
import csv
import sys
from decimal import Decimal as D, getcontext
from pathlib import Path
getcontext().prec = 50
folder = Path(sys.argv[1])
count = 0
def check(a,b,key):
    global count
    if a != b:
        raise ValueError(f"{key}  {a} != {b}")
    count += 1
def rows(name, *keys):
    out = {}
    with (folder/(name+'.csv')).open(encoding='utf-8-sig',newline='') as f:
        for fields in csv.DictReader(f):
            key = tuple(fields[k] for k in keys)
            if key in out or None in fields or None in fields.values():
                raise ValueError(key)
            out[key] = {k:D(v) for k,v in fields.items() if k not in keys and k!='中文名'}
    return out
base = ('方案','月份')
at = (*base,'城市')
city = rows('两城逐月复算',*at)
fam = rows('家庭分组月账',*at,'分组')
shops = rows('五类商铺回单',*at,'类目')
fund = rows('专项收支与在途',*base)
plans = sorted({r[0] for r in city})
check(len(plans),17,'方案')
check((len(fund),len(city),len(fam),len(shops)),(408,816,1632,4080),'行数')
categories = ['食品','住房','取暖照明','衣物日用','生活服务']
for scenario in plans:
    last = None
    for month in range(24):
        stamp = f"{1028+month//12}-{month%12+1:02d}"
        k = (scenario,stamp)
        f = fund[k]
        p = fund[scenario,last] if last else {}
        check(f['专款期初'],p.get('专款期末',1200),k)
        check(f['专款期初']-f['拨付']-f['运费'],f['专款期末'],k)
        check(p.get('在途期末',0)+f['拨付']-f['到站'],f['在途期末'],k)
        check(p.get('待领期末',0)+f['到站']-f['家庭实领'],f['待领期末'],k)
        check(f['白榆工会期初'],p.get('白榆工会期末',3000),k)
        check(f['铎林工会期初'],p.get('铎林工会期末',15000),k)
        check(f['白榆工会期初']-f['白榆工会汇出'],f['白榆工会期末'],k)
        check(p.get('工会在途期末',0)+f['白榆工会汇出']-f['铎林到账'],f['工会在途期末'],k)
        check(f['铎林工会期初']+f['铎林到账']-f['工会家庭实领'],f['铎林工会期末'],k)
        common = D('.20') if month == 10 else D('.15') if month == 11 else D(0)
        shipped = D('81.80') if scenario == "freight" and month in (10,11) else D(0)
        check(f['白榆常路缺货比例'],common,k)
        check(f['磨坊专运份数'],shipped,k)
        check(f['运费'],shipped,k)
        check(f['磨坊组缺货比例'],common-shipped/818,k)
        removed = {12-j for j in range(int(f['原减班'])//2)}|{24-j for j in range(int(f['原减班'])//2)}
        stopped = set(range(11,11+int(f['停工'])))
        check(len(removed & stopped),f['重叠'],k)
        check(len(removed | stopped),f['净少班'],k)
        for site,n in [('白榆',818),('铎林',9450)]:
            t = (*k,site)
            u = city[t]
            prior = city[scenario,last,site] if last else {}
            check(u['临工人数'],n,t)
            check(u['减少工日'],(4*n if month==10 else 0) if site=='白榆' else n*f['净少班'],t)
            check(u['实得工资'],u['应发工资']-u['延发']+u['补发'],t)
            check(u['补发'],prior.get('延发',0),t)
            check(u['政府实领'],f['家庭实领'] if site=='白榆' else 0,t)
            check(u['互助实领'],f['工会家庭实领'] if site=='铎林' else 0,t)
            expected = prior.get('下月日用补单系数',D(1))
            if site == '铎林':
                expected = (D('.65')*expected + D('.35')).quantize(D('1e-28'))
            check(u['本月轻工订单系数'],expected,t)
            check(u['本月服务订单系数'],prior.get('下月服务补单系数',1),t)
            groups = []
            for name in ['负担较重','其他']:
                g = fam[(*t,name)]
                groups.append(g)
                before = fam[scenario,last,site,name] if last else {}
                check(g['期初欠款'],before.get('期末欠款',0),t)
                check(g['期初积蓄'],before.get('期末积蓄',0),t)
                check(g['期末欠款'],g['期初欠款']+g['新赊']-g['还旧'],t)
                check(g['成交'],g['实付']+g['新赊'],t)
                check(g['消费需要'],g['成交']+g['缺钱']+g['缺货'],t)
                check(g['期末积蓄'],g['期初积蓄']+g['实领工资']+g['救助']+g['互助']-g['实付']-g['还旧'],t)
            for a,b in zip('户数 工日 实领工资 救助 互助 成交 实付 新赊 还旧 期末欠款 期末积蓄 缺钱 缺货'.split(),
                           '临工人数 实际工日 实得工资 政府实领 互助实领 当月成交 当月实付 新赊 偿还旧欠 期末欠款 期末积蓄 缺钱 缺货'.split()):
                total = sum(g[a] for g in groups)
                if a == '工日':
                    # 10 进制原值相加后可能超出 .NET decimal 的总有效位数。仅此处工日容许末位舍入。
                    check(abs(total-u[b])<=D('1e-23'),True,(t,b,total,u[b]))
                else:
                    check(total,u[b],(t,b))
            bills = []
            for item in categories:
                b = shops[(*t,item)]
                bills.append(b)
                before = shops[scenario,last,site,item] if last else {}
                check(b['期初应收'],before.get('期末应收',0),t)
                check(b['组内成交'],b['组内现付']+b['组内新赊'],t)
                check(b['期末应收'],b['期初应收']+b['组内新赊']-b['偿旧'],t)
                check(b['全城实际回款'],b['全城成交']-b['组内新赊']+b['偿旧'],t)
            for a,b in zip('组内成交 组内现付 组内新赊 偿旧 组内缺钱 组内缺货 全城成交 期末应收'.split(),
                           '当月成交 当月实付 新赊 偿还旧欠 缺钱 缺货 全城销售 期末欠款'.split()):
                check(sum(j[a] for j in bills),u[b],(t,b))
        last=stamp
# 不靠两张汇总表相互证明，另用家庭现金和库存明细逐年闭合。
for scenario in plans:
    for year in (1028,1029):
        for place in ('白榆','铎林'):
            for group in ('负担较重','其他'):
                batch = [fam[scenario,f'{year}-{month:02d}',place,group] for month in range(1,13)]
                def year_sum(field):
                    return sum(row[field] for row in batch)
                label = (scenario,year,place,group)
                check(year_sum('实领工资') + year_sum('救助') + year_sum('互助') + batch[0]['期初积蓄'],
                      year_sum('实付') + year_sum('还旧') + batch[-1]['期末积蓄'], label)
                check(year_sum('消费需要'), year_sum('成交') + year_sum('缺钱') + year_sum('缺货'),label)
                check(year_sum('新赊') + batch[0]['期初欠款'], year_sum('还旧') + batch[-1]['期末欠款'],label)
print(f"PASS  {len(plans)} 组 × 24 月，专项收支 {len(fund)}、城市 {len(city)}、家庭 {len(fam)}、商铺 {len(shops)} 行")
print(f"PASS  {count:,} 项检查，金额、粮运范围、重叠工日、跨期结转和次月订单全部相符。")
