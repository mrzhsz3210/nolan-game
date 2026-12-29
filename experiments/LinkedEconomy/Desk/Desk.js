"use strict";
const $ = id => document.getElementById(id);
const tabs = ["本月总览","家庭账本","工场与市库","商铺回单","五人来报"];
const cities = ["白榆","铎林"], sectors=["磨坊","机械制造业"], roles=["","奥斯温","伊蕾娜","卡拉","温特","没药"];
const methods=["不发冬赈","按全组均分","依核实组发放","晚一月送达","到站未领"];
const ref = id => library.choices.find(p=>p.id===id);
const copy = obj => JSON.parse(JSON.stringify(obj));
const initial = () => ({a:copy(ref("regular").scenario),b:copy(ref("late").scenario),
    month:11,city:0,tab:0,pair:"timing",role:1,permit:false,person:0,measure:"unmet",group:0});
let s=initial(), revision=0, popup, busy=false;
const pages=new Map();
const metricNames={unmet:"生活缺口",cashPay:"实领工资",newSales:"实际消费",owed:"月末赊欠",savings:"月末积蓄",real:"全城实际增加值",localRevenue:"市库实收"};
const num=(x,digits=2)=>Number(x).toLocaleString("zh-CN",{minimumFractionDigits:digits,maximumFractionDigits:digits});
const delta=(x,digits=2)=> Math.abs(x)<.5*10**(-digits)?"持平":(x>0?"+":"−")+num(Math.abs(x),digits);
const escapeText=x=>String(x).replaceAll("&","&amp;").replaceAll("<","&lt;").replaceAll(">","&gt;").replaceAll('"',"&quot;").replaceAll("'","&#39;");
const date=t=> (1028+Math.floor((t-1)/12))+" 年 "+((t-1)%12+1)+" 月";
const monthName=t=>["一","二","三","四","五","六","七","八","九","十","十一","十二"][(t-1)%12]+"月";
const next=t=>t===24?"下期":date(t+1);
const signature=experiment=>JSON.stringify(experiment);
const lookup=ex=>library.choices.find(p=>signature(p.scenario)===signature(ex));
const title=ex=>lookup(ex)?.label??"自选条件";
const pill=(text,type="")=>'<span class="pill '+type+'">'+text+'</span>';
const btn=(a,t,cl="",hint="")=>'<button type="button" data-act="'+a+'" class="'+cl+'"'+(hint?' title="'+escapeText(hint)+'"':'')+'>'+t+'</button>';
const opt=(choices,current)=>choices.map(([v,t])=>'<option value="'+v+'" '+(String(v)===String(current)?'selected':'')+'>'+t+'</option>').join("");
const route=(p,q)=>p===q?"":p<q?"decrease":"increase";
const diff=(v,b,d=2)=>'<span class="diff '+route(v,b)+'">'+delta(v-b,d)+'</span>';
const badge=(label,text)=>'<span class="key '+label+'">'+text+'</span>';
const caption=(t,u="")=>'<div class="sectionTitle"><h2>'+t+'</h2><span>'+u+'</span></div>';
const card=(html,cl="")=>'<section class="card '+cl+'">'+html+'</section>';
const cell=(label,val,cls="")=>'<div class="cell '+cls+'"><span>'+label+'</span><strong>'+val+'</strong></div>';
const strip=items=>'<div class="strip">'+items.map(row=>cell(...row)).join("")+'</div>';
function table(labels,rows,cls="") {
    return '<div class="tablewrap" tabindex="0"><table class="'+cls+'"><thead><tr>'+labels.map(x=>'<th scope="col">'+x+'</th>').join("")+'</tr></thead><tbody>'+
    rows.map(r=>'<tr>'+r.map((x,i)=>i?'<td>'+x+'</td>':'<th scope="row">'+x+'</th>').join("")+'</tr>').join("")+'</tbody></table></div>';
}
function toast(text) { clearTimeout(popup);$("toast").textContent=text;$("toast").className="show";popup=setTimeout(()=>$("toast").className="",4000); }
async function post(where,data) {
    const r=await fetch(where,{method:"POST",headers:{"Content-Type":"application/json"},body:JSON.stringify(data)});
    if(!r.ok) throw Error("未能完成本机试算。请确认程序仍在运行，或重选一组方案。");
    return r.json();
}
async function getBook(ex) {
    if(library.offline) return library.offline[lookup(ex).id].records;
    const key=signature(ex);
    if(!pages.has(key)){
        if(pages.size>=18)pages.delete(pages.keys().next().value);
        pages.set(key,await post("book",ex));
    }
    return pages.get(key);
}
function filterVoice() {
    const {month,role,permit}=s;
    if(!library.offline)return post("voice",{scenario:s.a,month,role,evidence:permit});
    const notes=library.offline[lookup(s.a).id];
    return permit&&role===4&&month>=11&&month<=13?notes.permitted[month-11]:notes.notes[month-1][role-1];
}
function skyline(isMill) {
   const field=isMill?'<g fill="#9aa898"><path d="M0 114l56-31 69 12 67-39 59 8 81-25 65 20 61-14 74 52v60H0Z"/></g><path fill="#748d7e" d="M0 144L82 85l80 29 103-28 69 20 63-23 126 23v55H0z"/>':
   '<g fill="#b4a58e"><path d="M0 135L126 59l37 9 50-22 54 24 24-10 49 17 62-40 124 69v60H0z"/></g><path fill="#967f69" d="M0 154L47 89l78 47 99-43 45-2 99 20 67-40 90 35v55H0z"/>';
   const windows=(x,y,w,h,count)=>Array.from({length:count},(_,i)=>'<path fill="#e9d9b7" d="M'+(x+i*11)+' '+y+'h'+w+'v'+h+'h-'+w+'Z"/>').join("");
   const shape=isMill?
    '<path d="M23 122h43V97l24-15 21 15v21l33-22 30 6v-21l30-18 23 17v32h13v-21l22-10 21 12v15h57V96l28-21 35 18v15h98v38H23Z" fill="#43675f"/>'+
    '<path d="M106 130H77v-27h28zM173 125h-52v-17l25-14 27 14zM229 123h-56V80l30-18 26 18zM350 127h-88v-21l46-20 42 19zM430 123h-75V89l34-17 41 17z" fill="#244849"/>'+
    '<path d="M170 81l32-23 31 23M351 91l38-24 43 24M118 109l28-19 29 18" fill="none" stroke="#203b40" stroke-width="4"/>'+
    windows(180,89,5,12,4)+windows(269,110,6,6,7)+windows(364,94,5,10,6)+
    '<path d="M448 123l-9-64-16-20-17 20-9 64z" fill="#1b3b3e"/><path d="M400 59l23-24 22 24Z" fill="#933f30"/><g transform="translate(422 66) rotate(26)">'+
    [0,90,180,270].map(a=>'<path d="M0 0V-44H9V-9H0" transform="rotate('+a+')" fill="#f1e4ca" stroke="#2d4b48" stroke-width="2"/>').join("")+'</g>'+
    '<path fill="#e8dac0" d="M10 133q115-9 256-3l-48 4q114 2 159-9-14 11-94 15l102 10h-84l-63-11-74-1z"/>':
    '<g opacity=".7" fill="#8e7969"><path d="M214 44q-41-11-75-21Q103 12 53 18q22-11 78-8 18 2 30 8 43 3 53 26M335 32q-5-14-26-18-31-6-72-3 29 4 45 12 31 2 53 9"/></g>'+
    '<path d="M51 141V112l37-20v14l34-19v15l34-22v17l32-14h12l4-39h11l4 41h30V57h10l5 35h41V58h11l5 32h36l21-21 39 22v34h42v18z" fill="#594d42"/>'+
    '<path d="M140 146v-36l40-20 45 20V98h20V60h13l3 33h52l7-61h17l3 62 43-15v16l45-18v19l37-12v55Z" fill="#283f3d"/>'+
    '<path d="M318 31h20M202 43h15M244 59h16" stroke="#743628" stroke-width="5"/>'+
    windows(154,112,6,12,6)+windows(253,105,6,8,7)+windows(352,105,5,8,9)+
    '<g fill="none" stroke="#162e31" stroke-width="3"><path d="M78 128h199l45 8h157m-298-1H35m303-14h129"/></g>';
   return '<svg viewBox="0 0 510 150" preserveAspectRatio="xMaxYMax meet" class="view" role="img" aria-label="'+(isMill?'白榆的粮仓与风车':'铎林的机械工场')+'"><circle cx="302" cy="58" r="43" fill="#c68c52" opacity=".75"/>'+field+shape+
    '<path fill="#1d3a3b" d="M0 142l108-16 53 12 73-9 74 12 201-21v30H0Z"/><path d="M79 55l9-2 7 5 6-4 8 2m-62 13 7-3 6 4 7-3 9 2" fill="none" stroke="#345550" stroke-width="2"/></svg>';
}
function hero(){
    const t=s.month;
    const focus=cities[s.city]+" · "+sectors[s.city];
    const citySwitch='<div class="seg cityswitch">'+cities.map((name,i)=>btn("city:"+i,name+"　"+(i?"机械":"磨坊"),s.city===i?"on":"")).join("")+'</div>';
    $("hero").innerHTML=skyline(!s.city)+'<div class="headline"><div class="eyebrow">'+
        (s.tab===4?"来报日期　/　"+roles[s.role]:"研究账册　/　"+focus)+'</div><div class="monthline">'+
        btn("prev","‹","navdate","上一个月")+'<h1>'+date(t)+'</h1>'+btn("next","›","navdate","下一个月")+'</div></div>'+
        (s.tab!==4?citySwitch:'<span class="voiceLabel">只读已送达的材料</span>');
    $('hero').querySelector('[data-act="prev"]').disabled=t===1;
    $('hero').querySelector('[data-act="next"]').disabled=t===24;
    $('nav').innerHTML=tabs.map((x,i)=>btn("tab:"+i,x,i===s.tab?"on":"")).join("");
    let timeline="";
    for(let year of [0,1]){
        timeline+='<div class="year"><span>'+(1028+year)+'</span>';
        for(let j=1;j<=12;j++){
            const index=12*year+j;
            const key=[11,12,20,21].includes(index)&&s.tab!==4;
            timeline+=btn("go:"+index,j,"tick"+(key?" event":"")+(index===t?" active":""),date(index)+(key?(index<20?" · 白榆冬赈":" · 铎林工场"):""));
        }
        timeline+='</div>';
    }
    $("calendar").innerHTML=timeline;
}

let mainLog=null, otherLog=null;
function rail(){
    const selected=library.pairs.find(x=>x.id===s.pair);
    const plan=s.a.policy;
    const compare=s.b.policy;
    const changes=[
        ["relief","冬赈"],["freight","运粮"],["credit","赊购"],["priority","付款次序"],
        ["cut","减班"],["strike","停工"],["mutual","本地互助"],["transfer","跨城汇款"],["pact","班价"],["delay","延薪"]
    ].filter(([k])=>plan[k]!==compare[k]).map(row=>row[1]);
    if(s.a.tradeFromOpening!==s.b.tradeFromOpening)changes.push("交易起始月");
    const presets=opt(library.choices.map(t=>[t.id,t.label]),lookup(s.a)?.id??"");
    const setup=(value,txt)=>'<div class="param"><span>'+txt+'</span><b>'+value+'</b></div>';
    $('rail').innerHTML='<div class="railHead"><span class="eyebrow">实验设置</span>'+btn("reset","还原","quiet")+'</div>'+
        '<label class="selectlabel">选择要追踪的变化<select id="pairs">'+(selected?'':'<option selected value="">自选对照</option>')+opt(library.pairs.map(p=>[p.id,p.label]),s.pair)+'</select></label>'+
        '<p class="hint">'+(selected?selected.comment:"改变试算条件，比较两个独立重演的两年。")+'</p>'+
        '<div class="variants"><label>'+badge("a","甲")+'<select aria-label="甲方案" id="planA">'+(lookup(s.a)?'':'<option selected value="">自选条件</option>')+presets+'</select></label>'+
        '<label>'+badge("b","乙")+'<select aria-label="乙方案" id="planB">'+(lookup(s.b)?'':'<option selected value="">自选条件</option>')+
        opt(library.choices.map(t=>[t.id,t.label]),lookup(s.b)?.id??"")+'</select></label></div>'+
        '<div class="buttons">'+btn('edit',library.offline?'改选预设':'调整甲方案','primary')+btn('swap','互换','neutral','甲乙互换')+'</div>'+
        '<div class="contrast">'+(changes.length?"甲乙差在"+changes.join("、"):"两份条件相同，可以改甲对照")+'</div>'+
        '<div class="terse"><b>甲方案的条件</b><button class="quiet" data-act="pin">存为乙作对照</button></div>'+
        '<button class="linkrow" data-act="winter">白榆冬赈 <span>1028 年 11 月 ↗</span></button>'+
        setup(methods[plan.relief],"冬赈")+setup(plan.freight?"启用备用粮路":"按常路供粮","调运")+
        '<button class="linkrow" data-act="strike">铎林停工 <span>1029 年 8 月 ↗</span></button>'+
        setup(plan.cut+" 班 / "+plan.strike+" 班","减班 / 停工")+setup(["无","低档","高档"][plan.mutual]+(plan.transfer?" · 可汇款":" · 未拨外援"),"工会")+
        setup((plan.delay?"延发 25%":"当月付清")+(plan.pact?" · 有新约":" · 原班价"),"计薪")+
        '<div class="linkshelf">家庭与商铺</div>'+setup(plan.credit?"每户限 4 洛朗":"只收现钱","准赊")+setup(plan.priority===1?"先付修补费":"先付日用品","次序")+
        setup(s.a.tradeFromOpening?"从开局":"两地各自冲击月","开始采用")+
        '<p class="fine">'+(library.offline?"此页内置 17 份可切换的实算结果。任意组合请运行 TwoCities.exe。":"修改条件会另算整段历史。保存时记录方案和阅读位置。")+'</p>';
}
function metrics(a,b){
    let values=[
        ["实发工资",a.cashPay,b.cashPay,"含补发，扣除延发"],
        ["家庭实领救助",a.received,b.received,s.city?"两地工会互助":"政府冬赈"],
        ["新消费",a.newSales,b.newSales,"实付与新赊合计"],
        ["生活缺口",a.unmet,b.unmet,"缺钱与缺货合计"]
    ];
    return '<div class="metrics">'+values.map(([label,x,y,help],i)=>'<div class="metric '+(i===3?"warn":"")+'"><div>'+label+'</div><strong>'+num(x)+'</strong><div>'+diff(x,y)+'<small>'+help+'</small></div></div>').join("")+'</div>';
}
function header(a){
    return '<div class="intro"><div><b>'+cities[s.city]+sectors[s.city]+'临工</b><span class="light">　'+num(a.workers,0)+' 人 · 一人代表一户</span></div><div class="keyline">'+badge("a","甲")+' 当前　'+badge("b","乙")+' 对照　<span>差额为甲减乙 · 洛朗</span></div></div>';
}
function chart(){
    let key=s.measure, val=t=>t[key]??t.market[key];
    const lines=[mainLog,otherLog].map(log=>log.map(r=>val(r.towns[s.city])));
    const low=Math.min(...lines.flat()),hi=Math.max(...lines.flat()),spread=hi-low;
    let min=spread===0?Math.min(low,0):Math.max(0,low-spread*.14),max=spread===0?Math.max(hi*1.1,1):hi+spread*.14;
    let step=660/23,x=i=>90+step*i,y=v=>167-145*(v-min)/(max-min);
    let svg='<svg viewBox="0 0 780 204" class="spark" role="img" aria-label="按月对照趋势。可点选任一月份">';
    for(let n=0;n<=3;n++){
        let value=min+(max-min)*n/3,h=y(value);
        svg+='<path d="M88 '+h+'H756" class="grid"/><text x="77" y="'+(h+4)+'" text-anchor="end">'+num(value,spread!==0&&spread<5?2:0)+'</text>';
    }
    const cursor=x(s.month-1);
    svg+='<rect x="'+(cursor-step/2)+'" y="11" width="'+step+'" height="160" class="highlight"/><path d="M'+x(11.5)+' 9V173" class="divide"/>';
    for(let k of [1,0]){
        const points=lines[k].map((v,i)=>x(i)+','+y(v)).join(" ");
        svg+='<polyline fill="none" points="'+points+'" class="plot p'+k+'"/>';
        svg+=lines[k].map((v,i)=>'<circle class="dot p'+k+'" cx="'+x(i)+'" cy="'+y(v)+'" r="'+(s.month===i+1?(k===0?4.6:7):2.2)+'"/>').join("");
    }
    const marks=[0,2,5,8,10,12,14,17,19,21,23];
    svg+=marks.map(i=>'<text x="'+x(i)+'" y="194" text-anchor="middle">'+(i===0||i===12?date(i+1).slice(0,4):i%12+1+"月")+'</text>').join("");
    svg+=lines[0].map((v,i)=>'<rect data-act="go:'+(i+1)+'" x="'+(x(i)-step/2)+'" y="10" width="'+step+'" height="174" fill="transparent" cursor="pointer"><title>'+date(i+1)+'　甲 '+num(v)+'　乙 '+num(lines[1][i])+'</title></rect>').join("");
    const info=(who,k)=>badge(who,k===0?"甲":"乙")+' '+title(k===0?s.a:s.b)+' <b>'+num(lines[k][s.month-1])+'</b>';
    return card(caption("两年走势",'<select id="measure" aria-label="走势指标">'+opt(Object.entries(metricNames),s.measure)+'</select>')+
        '<div class="legend">'+info("a",0)+'<i></i>'+info("b",1)+'</div>'+ '<div class="graphScroll">'+svg+'</svg></div>'+
        '<p class="fine">点选折线所在月份可翻账。实线为甲，虚线为乙。两线重合表示该项结果相同。</p>',"graph");
}
function finding(t,base){
    const c=mainLog[s.month-1].civic,plan=s.a.policy;
    const who=s.city?"铎林":"白榆";
    let h="",txt="",tail="";
    if(s.city===0&&s.month===11){
        h="钱到哪一步，才算救到了人？";
        if (s.pair==="order" || s.a.policy.priority!==s.b.policy.priority) {
            h="两家商铺，谁先收到这笔钱？";
            const v=t.shops[4].cash-base.shops[4].cash;
            txt="甲方案里，修补等生活服务收到现款 "+num(t.shops[4].cash)+" 洛朗，较乙"+(v===0?"没有改变":(v>0?"多":"少")+num(Math.abs(v))+" 洛朗")+"。日用品柜台收了 "+num(t.shops[3].cash)+" 洛朗。";
            tail="下个月，甲方案轻工业临工合计工资 "+num(mainLog[11].towns[0].industries[2].temporaryPay)+"，生活服务业 "+num(mainLog[11].towns[0].industries[3].temporaryPay)+" 洛朗。";
        } else {
            txt="冬赈获批 "+num(c.approved)+"，实际到户 "+num(t.relief)+" 洛朗。"+(c.end.aidTransit>0?"拨出的款还在路上。":c.end.unclaimed>0?"现金到站了，家庭还没来领。":c.approved===0?"这个月没有新增拨款。":"当月到账的部分能用于买东西。");
            tail=(t.moneyGap>0?"现钱和赊购用尽后，还差 "+num(t.moneyGap)+" 洛朗。":"家庭手头的钱和赊购额度足以买下现有的货。")+"供货还差 "+num(t.shortStock)+" 洛朗的食物。"+(c.freightCost>0?"用专款付运费 "+num(c.freightCost)+" 洛朗，只为这批磨坊家庭多运一成口粮。":"");
        }
    } else if(s.city===0&&s.month===12){
        h="清偿旧账不会多卖一件货";
        txt="十二月另有 "+num(t.relief)+" 洛朗冬赈实领。当月新买 "+num(t.newSales)+"，其中赊购 "+num(t.newCredit)+"。另外偿旧 "+num(t.recovered)+" 洛朗。";
        tail="商铺从这批临工共收回 "+num(t.entries)+" 洛朗。月底尚欠 "+num(t.owed)+"，会按柜台逐项结转到明年。";
    } else if(s.city===1&&s.month===20){
        h="停工和撤班，重合的只扣一次";
        txt="原定每人 24 班，减掉 "+plan.cut+" 班、停工 "+plan.strike+" 班，重合 "+c.overlapDays+" 班。合计每人少做 "+t.off+" 班。这批临工少做 "+num(t.lostWorkdays,0)+" 个工日。";
        tail="企业本月应付 "+num(t.earned)+"，延付 "+num(t.deferred)+" 洛朗。铎林工会另发 "+num(t.mutual)+"，白榆工会另汇 "+num(c.unionSent)+"，未到款不得使用。";
    } else if(s.city===1&&s.month===21){
        h="新工钱、旧欠与外地来的钱";
        txt="九月按原班价的 "+num(t.wageFactor*100,0)+"% 计薪。"+
            (t.arrearsPaid>0?"企业实发包含旧欠 "+num(t.arrearsPaid)+" 洛朗。":"上月工钱已付清，本月无须补发。")+
            (c.unionArrived>0?"白榆的援款 "+num(c.unionArrived)+" 洛朗已经到账，另外转给家庭。":"本月没有白榆的援款到达。");
        tail="家庭实还旧赊 "+num(t.recovered)+" 洛朗。补发工钱不增加工日，互助也没有抵扣企业应付。";
    } else if(s.city===0&&s.month===20){
        h="援助从哪座城出发？";
        txt="白榆工会"+(c.unionSent>0?"从自己的储备汇出 "+num(c.unionSent)+" 洛朗，这笔款本月仍在路上。":"没有汇款。地方工会可以保留自己的储备。");
        tail="白榆工会月末尚余 "+num(c.end.elmFund)+" 洛朗。政府冬赈款与工会的互助经费分别核算。";
    } else {
        h=who+"的这个月";
        txt="每名临工平均做了 "+num(t.perWorker)+" 个工日。负担较重的一组还有 "+num(t.groups[0].gap+t.groups[0].missing)+" 洛朗基本需要没能满足。";
        tail="同一行业的其他家庭月末存有 "+num(t.groups[1].savings)+" 洛朗。不能用他们的积蓄填平另一组没买到的东西。";
    }
    return card('<div class="eyebrow">本月解读　/　'+date(s.month)+'</div><h2>'+h+'</h2><p>'+txt+'</p><p>'+tail+'</p>'+
        '<div class="buttons flow">'+btn("tab:1","核对家庭账 →","under")+btn("tab:3","追到商铺 →","under")+
        (s.month<24?btn("next","看下个月 →","under"):"")+'</div>',"finding");
}
function overview(a,b){
    return header(a)+metrics(a,b)+finding(a,b)+chart()+
    card(caption("甲乙对照","临工组当月 · 洛朗")+
        table(["这笔钱的去向","甲方案","乙方案","甲减乙"],
        [["实发工资","cashPay"],["实际领到救助","received"],["购物实付","paid"],["本月新赊","newCredit"],["偿还旧赊","recovered"],["当月商铺实收","entries"],["缺钱没买","moneyGap"],["缺货没买","shortStock"],["期末积蓄","savings"],["期末总欠款","owed"]].map(([name,k])=>[name,num(a[k]),num(b[k]),diff(a[k],b[k])])));
}

function households(a,b){
    const idx=s.group,g=a.groups[idx],other=b.groups[idx];
    const groupSwitch='<div class="seg">'+btn("group:0","负担较重",idx===0?"on":"")+btn("group:1","其余家庭",idx===1?"on":"")+'</div>';
    const report=(x,name)=>[name,num(x.count,0),num(x.cashPay),num(x.relief+x.mutual),num(x.cash),num(x.credit),num(x.gap),num(x.missing),num(x.savings)];
    const year=s.month<=12?0:1;
    const series=mainLog.slice(year*12,year*12+12).map(m=>m.towns[s.city].groups[idx]);
    const sum=k=>series.reduce((acc,x)=>acc+x[k],0);
    const row=(x,j)=>[btn("go:"+(j+1+year*12),monthName(j+1),s.month===j+1+year*12?"under":"quiet"),...["cashPay","relief","mutual","cash","credit","returned","gap","missing","savings","owed"].map(k=>num(x[k]))];
    const flow=[
        ["月初积蓄","start"],["本月实发工资","cashPay"],["领到冬赈","relief"],["领到工会互助","mutual"],["购物实付","cash"],["偿还旧赊","returned"],["月末积蓄","savings"],["月初欠款","previous"],["本月新赊","credit"],["月末欠款","owed"]
    ];
    return header(a)+card(caption("同工种，两种负担","甲方案全组")+
        table(["组别","户数","实发工资","实领补助","购物实付","新赊","缺钱","缺货","积蓄"],[report(a.groups[0],"负担较重"),report(a.groups[1],"其余家庭")])+
        '<p class="fine">临工一人代表一户。约两成家庭的基本需要为全组均值的 1.2 倍，其余家庭分担剩余需要。按既有工班分工资，两组不互相垫钱。分组与负担系数为研究假设。</p>')+
        card(caption("这组家庭的钱",groupSwitch)+
            strip([["户数",num(g.count,0)],["户均工资",num(g.cashPay/g.count)],["户均缺口",num((g.gap+g.missing)/g.count)],["户均欠款",num(g.owed/g.count)]])+
            '<p class="fine">以下为 '+g.count+' 户合计。组内户均数仅供比较，不作某户的私人收据。</p>'+
            table(["资金项目","甲","乙","差额"],flow.map(([name,k])=>[name,num(g[k]),num(other[k]),diff(g[k],other[k])]))+
            '<div class="equation">期初加实收 <b>'+num(g.start+g.cashPay+g.relief+g.mutual)+'</b> = 实付 '+num(g.cash)+' ＋ 偿旧 '+num(g.returned)+' ＋ 期末积蓄 '+num(g.savings)+'</div>')+
        card(caption("五张购物小票","甲方案 · 所选家庭组")+
            table(["柜台","需要","实付","赊购","缺钱","缺货","还旧","月末欠款"],g.lines.map(v=>[v.name,...["need","cash","tab","gap","missing","paidBack","balance"].map(k=>num(v[k]))]))+
            '<p class="fine">先付房租，再付食品、取暖，最后在日用品与修补间选择次序。房租不赊，旧账占用赊账额度。新赊当月不还。</p>')+
        card(caption((1028+year)+" 年逐月核对","甲方案 · 所选家庭组")+
            table(["月份","工资","冬赈","互助","现付","赊购","还旧","缺钱","缺货","积蓄","欠款"],[
                ...series.map(row),["全年 / 期末",...["cashPay","relief","mutual","cash","credit","returned","gap","missing"].map(k=>num(sum(k))),num(series[11].savings),num(series[11].owed)]],"dense")+
            '<p class="fine">全年实收 '+num(sum("cashPay")+sum("relief")+sum("mutual"))+' 洛朗。即使年末有积蓄，过去没买到的必需品仍列在当月。</p>');
}
function firms(a,b) {
    const row=mainLog[s.month-1],c=row.civic,o=row.opening,x=a.market,z=b.market,p=s.a.policy;
    const settle=(where,arr)=>card(caption(where,"甲方案 · 洛朗")+strip(arr.map(([k,v])=>[k,num(v)])));
    const official=s.city===0?
        settle("冬赈专账",[["期初专款",o.publicCash],["批准",c.approved],["拨出",c.aidSent],["备用运费",c.freightCost],["磨坊专运（份）",a.extraFoodShare*a.workers],["常路缺货（%）",100*a.commonFoodLoss],["磨坊组缺货（%）",100*a.foodLoss],
            ["到站",c.aidArrived],["仍在途",c.end.aidTransit],["到站待领",c.end.unclaimed],["家庭实领",c.elm.relief.total],
            ["月末专款",c.end.publicCash]]) :
        settle("两地工会互助账",[["白榆期初",o.elmFund],["白榆汇出",c.unionSent],["白榆月末",c.end.elmFund],["两地在途",c.end.unionTransit],
            ["铎林期初",o.forgeFund],["铎林到账",c.unionArrived],["发到家庭",c.forge.mutual.total],["铎林月末",c.end.forgeFund]]);
    return header(a)+card(caption("工场班簿","甲为本局 · 乙为对照")+
        table(["临工工资与生产","甲","乙","差额"],[["人均实际工日","perWorker"],["实际工日合计","workdays"],["少做工日","lostWorkdays"],["少产的实际增加值","lostOutput"],["本月应付","earned"],["本月延发","deferred"],["补发以前工钱","arrearsPaid"],["本月实发","cashPay"],["月末应付未付","payable"]].map(([l,k])=>[l,num(a[k]),num(b[k]),diff(a[k],b[k])]))+
        '<div class="equation">'+(s.city===1&&s.month===20?'少做 '+p.cut+' ＋ '+p.strike+' − '+c.overlapDays+' = <b>'+a.off+'</b> 班 / 人。':'')+'实发 '+num(a.cashPay)+' = 应付 '+num(a.earned)+' − 延发 '+num(a.deferred)+' ＋ 补发 '+num(a.arrearsPaid)+'</div>')+official+
        card(caption("全城五个相关行业","甲方案 · 全部工人")+
            table(["行业","订单系数","工日","实际增加值","工资总额","其中临工","扣薪后名义增加值"],a.industries.map(x=>[x.name,num(x.orders,7),...["days","value","payroll","temporaryPay","laborMargin"].map(k=>num(x[k]))]))+
            '<p class="fine">班价调整从生效月起由企业承担。扣薪后名义增加值尚未扣除折旧等费用。应发与实发的差额单列为企业欠薪。其余行业照常结算。</p>')+
        card(caption("市库与全城生产","全城 · 洛朗")+
            table(["项目","甲","乙","差额"],[["实际增加值","real"],["名义增加值","nominal"],["居民实得收入（另计援助）","income"],["全城销售","retail"],["全城商铺实际回款","actual"],["全城新增积蓄","netSaved"],["当月地方实收","localRevenue"],["当年累计实收","revenueYear"],["按旧法核定全年应缴","taxYear"],["本月实际缴付","taxesPaid"],["市库结余","cash"]].map(([l,k])=>[l,num(x[k]),num(z[k]),diff(x[k],z[k])]))+
            '<p class="fine">财政年份在 1 月切换。按旧制核定和分期缴付。两城单独核对本地市库，中央对应收款、信贷和银行清算留待后续。</p>');
}
function shops(a,b){
    const due=s.month<24;
    const afterA=due?mainLog[s.month].towns[s.city]:null,afterB=due?otherLog[s.month].towns[s.city]:null;
    const columns=["sales","cash","creditSales","repaid","debt","cashGap","missingGoods"];
    const lines=a.shops.map((x,i)=>[x.name,...columns.map(k=>num(x[k]))]);
    const effects=table(["行业","甲订单","乙订单","甲临工工资","乙临工工资","工资变化"],
        due?[0,2,3,4].map(i=>{
            const u=afterA.industries[i],v=afterB.industries[i];
            return [u.name,num(u.orders,8),num(v.orders,8),num(u.temporaryPay),num(v.temporaryPay),diff(u.temporaryPay,v.temporaryPay)];
        }):[]);
    return header(a)+card(caption("临工组的五张回单","甲方案 · 当期洛朗")+
        table(["柜台","成交","现付","新赊","收旧账","期末应收","缺钱","缺货"],[...lines,["合计",a.newSales,a.paid,a.newCredit,a.recovered,a.owed,a.moneyGap,a.shortStock].map((v,i)=>i?num(v):v)])+
        '<div class="equation">月初欠款 '+num(a.openingDebt)+' ＋ 本月新赊 '+num(a.newCredit)+' − 偿旧 '+num(a.recovered)+' = 月末应收 <b>'+num(a.owed)+'</b></div>')+
        card(caption("全城商户能拿出多少货款","已含两组临工")+
        table(["柜台","价格指数","甲回款","乙回款","回款变化","甲实销量","甲可负担补单"],a.shops.map((x,i)=>[x.name,num(x.priceIndex,4),num(x.collected),num(b.shops[i].collected),diff(x.collected,b.shops[i].collected),num(x.realSales),num(x.funded)]))+
        '<div class="equation">其余居民销售 '+num(a.market.otherSales)+' ＋ 该组销售 '+num(a.newSales)+' = 全城销售 <b>'+num(a.market.retail)+'</b></div>'+
        '<p class="fine">期初该组已从全城估算里扣除。价格以 100 为基期。回款含偿旧，实销量和可负担补单按基期洛朗折算。商户全额预付，无额外周转金，缺货另记寻货。</p>')+
        card(caption(due?"回款传到"+next(s.month):"这份账记到十二月","全城对应行业")+
        (due?effects+'<p class="fine">现金有限时，先收钱的柜台更有能力补单。订货系数按全城分项需求计算。铎林轻工业的订单中，65% 受本地补单影响，35% 取洛维恩的常态订单。</p>'+btn("next","翻到下月 →","under"):
        '<p>期末采购信号已经留存。未推演 1030 年，不把尚未发生的工资列进今年。</p>'))+
        chart();
}
function dispatch(v){
    const allowed=s.role===4&&s.month>=11&&s.month<=13;
    $("content").innerHTML='<div class="roleNav">'+roles.map((r,i)=>i?btn("role:"+i,r,i===s.role?"active":""):"").join("")+'</div>'+
    '<article class="letter"><div class="letterTop"><span>'+v.office+'</span><span>'+v.stamp+'</span></div><p class="eyebrow">'+v.source+'</p><h2>'+v.heading+'</h2>'+
    v.paragraphs.map(x=>'<p>'+x+'</p>').join("")+'<div class="postscript">'+v.next+'</div><div class="stampmark">'+v.person+'</div></article>';
    $("rail").innerHTML='<div class="eyebrow">查阅范围</div><h3>'+roles[s.role]+'能知道什么？</h3><p>'+v.boundary+'</p>'+
        '<p class="fine">人物页只读甲方案，材料按当月可见范围生成。右侧的说明供研究者核对。收件时差和查访均为演示试设。</p>'+
        (s.role===4?'<div class="policyBlock">'+(allowed?'<label class="check"><input type="checkbox" id="permit" '+(s.permit?'checked':'')+'/>模拟来访者自愿出示班条</label>':'<p>在 1028 年 11 月至次年 1 月可切换私人材料的授权条件。</p>')+'</div>':'')+
        '<h4>翻到另一封来报</h4><div class="jumps">'+[11,12,20,21].map(t=>btn("go:"+t,date(t),t===s.month?"neutral":"under")).join("")+'</div>'+
        btn("tab:0","返回研究总账","primary wide");
}

async function show(top=false){
    const rev=++revision;
    busy=true;
    try{
        document.body.classList.toggle('reading',s.tab===4);
        hero();
        if(s.tab===4){
            $("content").innerHTML='<p class="loading">核对来报……</p>';$("rail").replaceChildren();
            const note=await filterVoice();
            if(rev===revision)dispatch(note);
        } else{
            const [a,b]=await Promise.all([getBook(s.a),getBook(s.b)]);
            if(rev!==revision)return;
            mainLog=a;otherLog=b;
            const now=a[s.month-1].towns[s.city],alt=b[s.month-1].towns[s.city];
            $("content").innerHTML=[overview,households,firms,shops][s.tab](now,alt);
            rail();
        }
        if(top&&rev===revision)window.scrollTo(0,0);
    }catch(e){
        if(rev===revision){
            $("content").innerHTML=card('<h2>暂时无法读取这份月账</h2><p>'+escapeText(e.message)+'</p>'+btn("reset","重读初始方案","primary"));
            $("rail").replaceChildren();
        }
    }finally{if(rev===revision)busy=false;}
}
function modal(title,html,buttons){
    const d=$('dialog');
    d.innerHTML='<div class="modalHead"><h2>'+title+'</h2>'+btn("close","×","circle","关闭")+'</div><div class="modalBody">'+html+'</div><div class="modalFoot">'+buttons+'</div>';
    d.showModal();d.scrollTop=0;d.querySelector('.modalBody').scrollTop=0;
}
function options(){
    const p=s.a.policy;
    const row=(label,id,values,current)=>'<label class="field">'+label+'<select id="'+id+'">'+opt(values,current)+'</select></label>';
    const check=(title,id,on)=>'<label class="check"><input type="checkbox" id="'+id+'" '+(on?'checked':'')+'>'+title+'</label>';
    if(library.offline) {
        modal("切换甲方案",'<p>离线对照内置 17 份经过程序计算的两年月账。任意组合请双击同版 Windows 程序 TwoCities.exe。</p>'+
            row("甲方案","offlinePlan",library.choices.map(x=>[x.id,x.label]),lookup(s.a).id),btn("close","取消","neutral")+btn("apply","应用方案","primary"));
        return;
    }
    modal("调整甲方案",'<p class="hint">改动后从同一初始状态另算两年，乙方案保持不动。下列输入代表各方实际作出的决定与处境，由研究者设置。</p>'+
        '<div class="formBlock"><h3>白榆 · 1028 年 11 月</h3>'+
        row("冬赈现金","relief",methods.map((m,i)=>[i,m]),p.relief)+
        check("11 月和 12 月为磨坊临工组另运粮食","freight",p.freight)+
        '<small>专项期初 1,200 洛朗。发放时总额 656 洛朗，每月另付运费 81.80 洛朗，为 818 户补一成口粮。其余居民按常路供应。未领的款项仍留在地方。</small></div>'+
        '<div class="formBlock"><h3>铎林 · 1029 年 8 月</h3><div class="triple">'+
        row("原定减班","cut",[[0,"不减班"],[2,"2 班"],[4,"4 班"]],p.cut)+
        row("实际停工","strike",[[0,"无停工"],[4,"4 班"],[8,"8 班"]],p.strike)+
        row("本地互助","mutual",[[0,"无"],[1,"低档"],[2,"高档"]],p.mutual)+'</div>'+
        check("白榆工会已批准跨城汇款，9 月到账","transfer",p.transfer)+
        check("企业延发 25% 工资，9 月补清","delay",p.delay)+
        check("已签新约，9 月起班价提高 5%","pact",p.pact)+
        '<small>两地工会按新增停工负担与实际储备出资。没有实际停工就没有这笔互助。停工与原减班重叠只扣一次。</small></div>'+
        '<div class="formBlock"><h3>商铺与家庭</h3>'+
        row("付款次序","priority",[[0,"日用品优先"],[1,"修补服务优先"]],p.priority)+
        check("允许赊购，未清欠款每户最多 4 洛朗","credit",p.credit)+
        check("两城从首月起采用以上交易安排","early",s.a.tradeFromOpening)+
        '<small>未勾选首月时，白榆从冬赈月、铎林从停工月起采用这些安排。此前只用现钱，先付日用品。</small></div>',
        btn("close","取消","neutral")+btn("apply","重算两年","primary"));
}
function apply(){
    const v=id=>Number($(id).value),y=id=>$(id).checked;
    const a=library.offline?copy(ref($('offlinePlan').value).scenario):
        {policy:{relief:v("relief"),freight:y("freight"),credit:y("credit"),priority:v("priority"),cut:v("cut"),strike:v("strike"),
        mutual:v("mutual"),transfer:y("transfer"),pact:y("pact"),delay:y("delay")},tradeFromOpening:y("early")};
    const prior=s.a.policy;const p=a.policy;
    if(p.cut!==prior.cut||p.strike!==prior.strike||p.mutual!==prior.mutual||p.delay!==prior.delay||p.transfer!==prior.transfer||p.pact!==prior.pact){
        s.city=1;s.month=p.pact!==prior.pact||p.transfer!==prior.transfer?21:20;
    } else if(p.relief!==prior.relief||p.freight!==prior.freight){s.city=0;s.month=11;}
    s.a=a;s.pair="";$("dialog").close();show();toast("已从期初生成甲方案，乙方案未变。");
}
function about(){
    modal("怎样读这两年的账",'<h3>先试这三步</h3><ol><li>看 1028 年 11 月白榆的冬赈，翻到 12 月找补单与实领。</li><li>选择「日用和修补先付哪笔」，打开商铺回单，比较下月两个行业的工资。</li><li>翻到 1029 年 8 月铎林，对照 9 月的企业补发和工会实领，再看同月五个人分别收到什么。</li></ol>'+
    '<h3>甲、乙与两份历史</h3><p>甲为当前观察的方案，乙为参照。金额默认洛朗，正负数为甲减乙，只表示差异。日历可前后翻阅，不会重复扣费。把甲存为乙后，可再改甲做单项比较。</p>'+
    '<h3>范围与假设</h3><p>以原宏观模型的城市、16 行业和有效价格开局。每城只换算一个完整临工组，原消费和存量先扣回。临工一人代表一户，全组按家庭负担拆成两类。其他 31 组按原模型汇总。外地维持参照订单。白榆工会向铎林的转款在两座城分别入账。</p>'+
    '<p>日用与服务的采购反应在次月出现。家庭实付、赊购、还旧账、工资实领、延发与补发分开。旧制市库收入按地方税源计算，年度在 1 月切换。积蓄、欠款只向银行提供观察值，不办理存贷款。</p>'+
    '<p>白榆试设两月粮运受阻。铎林按每月 24 班试排，月内两段各撤末尾若干班，第 11 班起模拟停工。互助来自工会已有储备，不替工会作表决，也不模拟整场谈判。试算日期、班价、工期、群体与收费均不改变正式剧本。</p>'+
    '<p>五人来报只提供研究用的叙事对照。温特的材料需要独立授权，没药的试买不写回全城。正文的跨篇继承另行判断。两年没有接入正式存档、整棵国策树或银行业务。</p>'+
    '<h3>保存与读取</h3><p>保存的是方案和翻阅位置，读取时根据输入重新生成账面。离线网页仅支持 17 份预设，Windows 版还可以自由搭配。研究数据版本 1。</p>',
    btn("close","回到账册","primary"));
}
function preset(id){
    const info=library.pairs.find(q=>q.id===id);
    if(!info)return;
    s={...s,pair:id,a:copy(ref(info.a).scenario),b:copy(ref(info.b).scenario),month:info.month,city:info.city,
        tab:id==="order"?3:id==="agreement"||id==="mutual"?2:0,measure:"unmet"};
    show(true);
}
function save(){
    const blob=new Blob([JSON.stringify({format:"Nolan.TwoCities.1",...s},null,2)],{type:"application/json"});
    const a=document.createElement("a");a.download="白榆与铎林-"+date(s.month).replaceAll(" ","")+".json";
    const uri=URL.createObjectURL(blob);a.href=uri;a.click();setTimeout(()=>URL.revokeObjectURL(uri),2000);toast("方案和位置已导出。");
}
function decoded(x){
    const p=x?.policy;
    if(!p||![0,1,2,3,4].includes(p.relief)||![0,1].includes(p.priority)||![0,2,4].includes(p.cut)||
        ![0,4,8].includes(p.strike)||![0,1,2].includes(p.mutual)||
        ![p.freight,p.credit,p.transfer,p.pact,p.delay,x.tradeFromOpening].every(b=>typeof b==="boolean"))throw Error("方案的参数不符合本版范围。");
    const clean={policy:{relief:p.relief,freight:p.freight,credit:p.credit,priority:p.priority,cut:p.cut,strike:p.strike,
        mutual:p.mutual,transfer:p.transfer,pact:p.pact,delay:p.delay},tradeFromOpening:x.tradeFromOpening};
    if(library.offline&&!lookup(clean))throw Error("这是一份自选方案。请在 Windows 联调版内读取。");
    return clean;
}
async function restore(f){
    if(!f)return;
    try{
        if(f.size>12288)throw Error("方案文件过大。");
        const v=JSON.parse(await f.text());
        const valid=(n,max,min=0)=>Number.isInteger(n)&&n>=min&&n<=max;
        if(v.format!=="Nolan.TwoCities.1"||!valid(v.month,24,1)||!valid(v.city,1)||!valid(v.tab,4)||!valid(v.group,1)||!valid(v.role,5,1))throw Error("请选用本演示导出的方案。");
        const a=decoded(v.a),b=decoded(v.b),p=library.pairs.find(x=>x.id===v.pair);
        s={...initial(),a,b,month:v.month,city:v.city,tab:v.tab,group:v.group,role:v.role,permit:v.permit===true,
            measure:Object.hasOwn(metricNames,v.measure)?String(v.measure):"unmet",
            pair:p&&lookup(a)?.id===p.a&&lookup(b)?.id===p.b?p.id:""};
        await show(true);toast("已恢复方案与阅读位置。");
    }catch(e){toast(e instanceof SyntaxError?"文件格式不正确。":e.message)}
}
document.addEventListener("click",e=>{
    const target=e.target.closest("[data-act]");
    if(!target||target.disabled)return;
    const [act,param]=target.dataset.act.split(":");
    switch(act){
        case "edit":options();return;
        case "apply":apply();return;
        case "about":about();return;
        case "close":$("dialog").close();return;
        case "prev":s.month=Math.max(s.month-1,1);break;
        case "next":s.month=Math.min(s.month+1,24);break;
        case "city":s.city=Number(param);break;
        case "group":s.group=Number(param);break;
        case "go":s.month=Number(param);break;
        case "tab":s.tab=Number(param);break;
        case "role":s.role=Number(param);break;
        case "reset":s=initial();break;
        case "winter":s.city=0;s.month=11;break;
        case "strike":s.city=1;s.month=20;break;
        case "swap":[s.a,s.b]=[s.b,s.a];s.pair="";break;
        case "pin":s.b=copy(s.a);s.pair="";toast("乙已留底。可另调甲方案。");break;
        case "save":save();return;
        case "open":$("loadFile").click();return;
        default:return;
    }
    show(["tab","reset","winter","strike"].includes(act));
});
document.addEventListener("change",e=>{
    let v=e.target.value;
    switch(e.target.id){
        case "pairs":preset(v);return;
        case "planA":if(!v)return;s.a=copy(ref(v).scenario);s.pair="";break;
        case "planB":if(!v)return;s.b=copy(ref(v).scenario);s.pair="";break;
        case "measure":s.measure=v;break;
        case "permit":s.permit=e.target.checked;break;
        case "loadFile":restore(e.target.files?.[0]);e.target.value="";return;
        default:return;
    }
    show();
});
document.addEventListener("keydown",e=>{
    if($("dialog").open||/SELECT|INPUT|TEXTAREA|BUTTON/.test(e.target.tagName)||e.altKey||e.ctrlKey||e.metaKey)return;
    if(e.key==="ArrowLeft"||e.key==="ArrowRight"){
        s.month=Math.max(1,Math.min(24,s.month+(e.key==="ArrowRight"?1:-1)));show();
    }
});
$("mode").textContent=library.offline?"离线对照 · 17 组预设":"本机联合演算 · 可自选条件";
show();
