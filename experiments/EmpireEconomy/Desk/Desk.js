'use strict';
let A,B,catalog,busy=false,request,toastTimer,letterEpoch=0;
const state={t:1,city:1,trade:6,graph:'real',annual:'real',scope:'cell',zoom:false,delta:false,rank:'real',person:0,copy:'b',expanded:false};
const pages=['overview','regions','labor','finance','voices'];
const titles=['二十城经济总览','城市与行业','施法劳动与恢复','银行与财政','五人来报'];
const roles=['奥斯温','伊蕾娜','卡拉','温特','没药'];
const names={base:'自动托管', orders:'机械扩单',overload:'透支加班',equipment:'高负荷下购新机',training:'高负荷下培养术师',
    tight:'收紧信贷',loose:'放宽信贷',rateUp:'上调利率',rateDown:'下调利率',blockade:'运力受阻',crisis:'银行承压',strike:'机械业停工',aid:'救济优先'};
const topics={
    overview:['real','nominal','wages','days','jobs','idle','consumption','moneyGap','stockGap','bankCash','treasury','capital','imports'],
    regions:['real','nominal','output','stock','sales','orders','days','strikeDays','strikePaid','jobs','wages','due','old','arrears','loan','payout','firmCash'],
    labor:['nextFocus','nextMana','equipment','running','cost','stored','repaired','tools','trainingPaid','focus','mana','fatigue','licensed','eligible','trainees','qualified','magic','load','boost','locked','calibration','real','wages'],
    finance:['rate','request','limit','payout','interest','principal','loan','bankCash','capital','deposit','saverDue','overdue','loss','waiting','operations','treasury','restricted','otherCash','publicDebt','revenue','remitted','localCash','localDebt','aid']
};
const page=()=>pages.includes(location.hash.slice(1))?location.hash.slice(1):'overview';
const option=(v,txt,sel)=>`<option value="${esc(v)}"${String(v)===String(sel)?' selected':''}>${esc(txt)}</option>`;
const list=(items,sel)=>items.map((txt,i)=>option(i,txt,sel)).join('');
const cell=(c,k)=>catalog.firstCell+c*catalog.trades.length+k;
const presetName=p=>names[Object.keys(names).find(key=>catalog.presets[key]&&Object.keys(fields).every(k=>catalog.presets[key][k]===p[k]))]||'自拟条件';
const fields={
    demand:['机械订单意愿',.6,1.6,'×'],labor:['施法强度',.75,1.5,'×'],equipment:['购机力度',0,3,'×'],training:['培养力度',0,3,'×'],
    freight:['进出运力',0,1,'%'],strike:['机械停工比',0,.5,'%'],rateBps:['政策利率偏移',-200,500,'个百分点'],
    credit:['放贷意愿',0,2,'×'],panic:['银行压力',0,1,'%'],aid:['救济优先度',0,2,'×']
};
const showValue=(k,v)=>k==='rateBps'?signed(v/100)+' 个百分点':fields[k][3]==='%'?num(v*100,0)+'%':num(v)+' 倍';
function setup(){
    $('#year').innerHTML=Array.from({length:20},(_,j)=>option(1028+j,(1028+j)+' 年',1028)).join('');
    $('#month').innerHTML=Array.from({length:12},(_,j)=>option(1+j,(1+j)+' 月',1)).join('');
    $('.years').innerHTML=[1028,1032,1036,1040,1044,1047].map(y=>'<span>'+y+'</span>').join('');
    $('#time').oninput=e=>jump(+e.target.value);
    $('#year').onchange=$('#month').onchange=()=>jump((+$('#year').value-1028)*12 + +$('#month').value);
    window.addEventListener('hashchange',()=>{
        state.graph=topics[page()]?.[0]||'real';
        state.delta=false;state.expanded=false;
        render(); window.scrollTo(0,0);
    });
    document.addEventListener('click',event=>{
        const btn=event.target.closest('button[data-do]');
        if(btn&&!btn.disabled&&!busy)action(btn.dataset.do,btn);
    });
    $('#content').onchange=event=>{
        const el=event.target;
        if(el.id==='city'||el.id==='trade')state[el.id]=+el.value;
        else if(el.id==='rank'||el.id==='copy'||el.id==='scope'||el.id==='annual')state[el.id]=el.value;
        else if(el.id==='metric')state.graph=el.value;
        else return;
        render(); $('#'+el.id)?.focus({preventScroll:true});
    };
}
function jump(t){
    if(!B||busy)return;
    state.t=clamp(t,1,catalog.months);
    render();
}
function action(act,btn){
    switch(act){
        case 'policy': return edit();
        case 'export': return exportsDialog();
        case 'csv': return saveCsv();
        case 'html': return saveHtml();
        case 'dismiss':return $('#modal').close();
        case 'prev':return jump(state.t-1);
        case 'next':return jump(state.t+1);
        case 'focus':return jump(B.policy.start);
        case 'last':return jump(catalog.months);
        case 'goto':return jump(+btn.dataset.month);
        case 'yearEnd':
            jump(+btn.dataset.month);
            $('.yearbars button[aria-pressed=true]')?.focus({preventScroll:true});
            return;
        case 'zoom':state.zoom=true;break;
        case 'all':state.zoom=false;break;
        case 'delta':state.delta=!state.delta;break;
        case 'select':state.graph=btn.dataset.key;break;
        case 'more':state.expanded=!state.expanded;break;
        case 'person':state.person=+btn.dataset.person;break;
        case 'rankPick':
            state[btn.dataset.type]=+btn.dataset.i;
            state.scope=page()==='overview'?btn.dataset.type:'cell';
            if(page()==='overview') {location.hash='regions';return;}
            window.scrollTo(0,0);
            break;
        case 'target':state.scope='cell';state.city=B.policy.target;state.trade=6;break;
        case 'preset':return edit(btn.dataset.preset);
        default:return;
    }
    render();
}
function toast(s){
    clearTimeout(toastTimer);
    $('#toast').textContent=s;$('#toast').hidden=false;
    toastTimer=setTimeout(()=>$('#toast').hidden=true,5000);
}
const targetName=()=>catalog.cities[B.policy.target];
const focusName=()=>catalog.cities[state.city]+' · '+catalog.trades[state.trade];
function comparison(){
    const a=A.policy,b=B.policy;
    const differences=Object.keys(fields).filter(k=>a[k]!==b[k]);
    return `<div class="auditline"><span class="legend"><span class="a">甲　${presetName(a)}</span><span>乙　${presetName(b)}</span></span>
        <span>同种子 ${b.seed}</span><span>${targetName()}　${mini(b.start)} — ${mini(Math.min(b.start+b.duration-1,catalog.months))+(b.start+b.duration-1>catalog.months?'（截至终点）':'')}</span>
        <span>${differences.length?differences.map(k=>fields[k][0]+' '+showValue(k,a[k])+' → '+showValue(k,b[k])).join('　'):'两局条件相同'}</span></div>`;
}
function heading(pg){
    const ix=pages.indexOf(pg);
    const {start,duration}=B.policy;
    const status=presetName(A.policy)==='自动托管'&&presetName(B.policy)==='自动托管'?'常态对照':state.t<start?'尚未施策':state.t>=start+duration?'施策结束':'施策中';
    const phase=state.t>118?'纯研究期':'研究者视角';
    const badge=pg==='voices'?'阅读边界':phase+'　·　'+status;
    return `<section class="spread">
        <svg aria-hidden="true" class="etch"><use href="#etch"/></svg>
        <div class="imprint">第 ${'一二三四五'[ix]} 篇　　<span>◆</span>　　${badge}</div>
        <h1>${titles[ix]}</h1>
        <p>${pg==='voices'?'按阅读月份核对可见材料。单独打开的阅件只含一人一月。':'查阅第 '+state.t+' / '+catalog.months+' 月　·　两局均已推演至 '+date(catalog.months)}</p></section>`;
}
function cards(keys,i){
    return `<div class="cards">${keys.map(k=>{
        const [a,b,d]=pair(state.t,k,i);
        const val=short(k,b);
        return `<button data-do="select" data-key="${k}" aria-pressed="${k===state.graph}" title="查看${label(k)}趋势，试验值 ${exact(k,b)} ${unit(k)}">
        <span>乙 · ${label(k)}<small>${unit(k)}</small></span><strong>${val}</strong>
        <span class="base" title="甲 ${exact(k,a)} ${unit(k)}">甲　${short(k,a)} ${chip(k,d)}</span></button>`;
    }).join('')}</div>`;
}
// 不从政策名称预设结果。定位首个显示精度内可分辨的月差，或绝对差最大的月份。
function contrast(k,i){
    let first=0,peak=0,size=0;
    for(let t=1;t<=catalog.months;t++){
        const d=pair(t,k,i)[2];
        if(d===null||Math.abs(d)<.5*10**-digits(k))continue;
        if(!first)first=t;
        if(Math.abs(d)>size){size=Math.abs(d);peak=t;}
    }
    const link=(t,title)=>`<button class="text" data-do="goto" data-month="${t}">${title}　${mini(t)} ↗</button>`;
    return first?`<div class="jumps">${link(first,'首次有差')}${link(peak,'差距最大')}</div>`:
        '<p class="note">可比较的月份中，按表内精度未见差额。</p>';
}
function adjacent(k,i){
    const t=state.t;
    const [,,d]=pair(t,k,i);
    const [,,later]=pair(t+1,k,i);
    const s=suffix(k,true);
    const phrase=x=>x===null?'缺少有效读数':x===0?'两局相同':'乙比甲'+(x<0?'少 ':'多 ')+exact(k,Math.abs(x))+' '+s;
    const h=state.t===catalog.months?'本月已是研究终点。没有下一月结果。':
        (later===null?'次月无有效读数。':'次月，'+phrase(later)+'。');
    const when=[t-1,t,t+1].filter(m=>m>0&&m<=catalog.months);
    return `<section class="panel aside">
        <div class="line"><h3>从本月到下月</h3><span class="seal">对读</span></div>
        <p class="explain">${label(k)}，${phrase(d)}。${h}</p>
        <div class="compare"><span>结账月</span><span>甲</span><span>乙</span><span>乙减甲</span></div>
        ${when.map(m=>{
            const [x,y,z]=pair(m,k,i);
            return `<button class="compare" data-do="goto" data-month="${m}" aria-current="${m===t}">
                <span>${mini(m)}</span><span title="${exact(k,x)}">${short(k,x)}</span><span title="${exact(k,y)}">${short(k,y)}</span>
                <span title="${exact(k,z,true)}">${short(k,z,true)}</span></button>`;
        }).join('')}
        <p class="note">上表按${unit(k)}计。${unit(k)==='%'?'差值为百分点。':''}淡金色区间为施策期。点击曲线或表中月份定位。</p>
        ${contrast(k,i)}
        </section>`;
}
function short(k,n,sgn=false){
    if(n===null)return '—';
    if(Math.abs(n)<1 || digits(k)>2 || unit(k)==='%')return exact(k,n,sgn);
    return compact(n,sgn);
}
function analysis(pg,keys,i=0,scopeName=''){
    const options=topics[pg];
    if(!options.includes(state.graph))state.graph=options[0];
    const sub=pg==='overview'?'全国月度走势':pg==='finance'?'全国收付与余额':focusName();
    return cards(keys,i)+`<div class="analysis">${graph(options,i,scopeName||sub)}${adjacent(state.graph,i)}</div>`;
}
function pickers(){
    return `<div class="pickers">
        <label>城市 <select id="city">${list(catalog.cities,state.city)}</select></label>
        <label>行业 <select id="trade">${list(catalog.trades,state.trade)}</select></label>
        ${page()==='regions'?`<label>趋势范围<select id="scope">${option('cell','城内行业',state.scope)}${option('city','本城全部行业',state.scope)}${option('trade','全国该行业',state.scope)}</select></label>`:''}
        <button class="text" data-do="target">回到${targetName()}机械业　↗</button>
    </div>`;
}
function ranking(type,pg){
    const city=type==='city', k=state.rank;
    const options=city?catalog.cities:catalog.trades;
    const data=options.map((text,j)=>{
        const index=pg==='overview'?(city?1+j:catalog.firstTrade+j):
            (city?cell(j,state.trade):cell(state.city,j));
        const [a,b,d]=pair(state.t,k,index);
        return {text,j,a,b,d};
    }).filter(o=>o.b!==null).sort((l,r)=>r.b-l.b);
    const top=Math.max(.001,...data.flatMap(o=>[o.a,o.b]).map(Math.abs));
    const caption=city?(pg==='overview'?'二十城合计对比':catalog.trades[state.trade]+' · 各城'):(pg==='overview'?'十六行业对比':catalog.cities[state.city]+' · 各行业');
    return `<section class="panel ranking"><h3>${caption}</h3>
        <div class="barrow"><span>${city?'城市':'行业'}</span><span>甲与乙 · ${unit(k)}</span><span>乙</span><span>差额</span></div>
        ${data.slice(0,state.expanded?data.length:5).map(({text,j,a,b,d})=>
        `<button class="barrow" data-do="rankPick" data-type="${type}" data-i="${j}" title="${esc(text)}　甲 ${exact(k,a)}　乙 ${exact(k,b)}　差 ${exact(k,d,true)}">
            <span>${text}</span><span class="bars"><i style="width:${100*Math.abs(a)/top}%"></i><i style="width:${100*Math.abs(b)/top}%"></i></span>
            <span>${short(k,b)}</span><span>${short(k,d,true)}</span></button>`).join('')||'<p>当月没有相应读数。</p>'}</section>`;
}
function ranks(pg){
    const keys=['real','wages','days','jobs','sales','payout','stock','licensed','magic'];
    return `<div class="sub"><h2>横向比较</h2>
        <select id="rank" aria-label="排名指标">${keys.map(k=>option(k,label(k),state.rank)).join('')}</select>
        <button class="text" data-do="more">${state.expanded?'只看前五':'展开全部'}</button></div>
        <div class="two">${ranking('city',pg)}${ranking('trade',pg)}</div>
        <p class="note">按乙局从高到低排列。蓝线为甲，酒红为乙，每栏独立定标。选择一行可查城内行业。</p>`;
}
function studies(){
    return `<div class="sub"><h2>换个条件再试</h2><small>选一组可直接比较的条件，确认后另跑两局。</small></div>
       <div class="experiments">${[['equipment','购新机','同样的高负荷，机器多了能否开起来？'],['training','培养校准术师','从送训到取得资格，隔了多少个月？'],['overload','透支加班','扩单后多排施法，次月还剩多少余力？'],
       ['rateUp','上调利率','只改利率，看看新借款和旧约付息。'],['tight','收紧信贷','不动利率，企业实际借到多少？']].map(([key,title,text])=>
       `<button data-do="preset" data-preset="${key}"><b>${title}　↗</b>${text}</button>`).join('')}</div>`;
}
const yearMetrics={
    real:'实际增加值',wages:'实发工资',consumption:'家庭消费',moneyGap:'缺钱未购',
    stockGap:'缺货未购',payout:'企业新贷',interest:'企业实付利息',aid:'救济实领',
    jobs:'在岗人数',arrears:'积欠工资',loan:'在贷本金',deposit:'居民存款',treasury:'中央现金'
};
const endStocks=new Set(['jobs','arrears','loan','deposit','treasury']);
function annualAmount(book,k,y){
    if(endStocks.has(k))return metricAt(book,(y+1)*12,k);
    let cents=0;
    for(let m=1;m<=12;m++) cents+=Math.round(metricAt(book,12*y+m,k)*100);
    return cents/100;
}
function annualComparison(){
    const k=state.annual;
    const at=Math.floor((state.t-1)/12),p=endStocks.has(k)?'年末':'全年';
    const rows=Array.from({length:20},(_,j)=>[annualAmount(A,k,j),annualAmount(B,k,j)]);
    const cap=Math.max(1,...rows.flat());
    const [a,b]=rows[at], d=diff(b,a);
    const hint=endStocks.has(k)?'每年取 12 月末的余额或人数。':'每年取 12 个月的合计，便于排除农时带来的起伏。';
    const change=at===0||rows[at-1][1]===0?'':fmtChange(b,rows[at-1][1]);
    function fmtChange(now,old) {
        return '乙较上年 '+signed(100*(now/old-1))+'%';
    }
    const legend=(idx,key,v)=>'<span class="'+idx+'">'+key+'　<strong>'+exact(k,v)+'</strong></span>';
    const cells=rows.map(([l,r],j)=>{
        const year=1028+j, text=year+' 年　甲 '+exact(k,l)+'　乙 '+exact(k,r)+'　'+unit(k);
        return '<button type="button" data-do="yearEnd" data-month="'+(j+1)*12+'" aria-label="查看 '+text+'" aria-pressed="'+(at===j)+'" title="'+text+'">'+
            '<span class="histogram"><i style="height:'+100*l/cap+'%"></i><i style="height:'+100*r/cap+'%"></i></span><span>'+year+'</span></button>';
    }).join('');
    const options=Object.entries(yearMetrics).map(([v,t])=>option(v,t,k)).join('');
    return '<div class="sub"><h2>二十年纵览</h2><select aria-label="年度指标" id="annual">'+options+'</select></div>'+
        '<section class="panel yearbook"><div class="line"><h3>'+yr(state.t)+' 年 · '+p+yearMetrics[k]+' <small>'+unit(k)+'</small></h3><span class="note">'+change+'</span></div>'+
        '<div class="legend">'+legend('a','甲',a)+legend('b','乙',b)+'<b>乙减甲　'+exact(k,d,true)+'</b></div>'+
        '<div class="yearbars">'+cells+'</div><p class="note">'+hint+'两组柱子共用零点。点击年份可查该年 12 月的月账。</p></section>';
}
function overview(){
    return analysis('overview',['real','wages','moneyGap','bankCash'])+studies()+annualComparison()+ranks('overview')+
        `<div class="two">${metricTable('全国生产与用工',['real','nominal','jobs','idle','days','wages','arrears'])}
        ${metricTable('居民收支',['homeCash','deposit','consumption','cashSpent','tradeDebt','moneyGap','stockGap'])}</div>`;
}

function routeTable(){
    const c=state.city, n=catalog.cities.length;
    const road=(run,j,h)=>run.frames[state.t-1].routes[j*n+h];
    const lines=catalog.cities.map((name,j)=>({name,j,arrive:road(B,j,c),send:road(B,c,j)}))
        .filter(r=>r.j!==c).sort((l,r)=>r.arrive+r.send-l.arrive-l.send);
    return `<section class="panel ledger"><h3>${catalog.cities[c]} · 城际往来</h3>
       <p class="note">货物的方向以${catalog.cities[c]}为准。按乙局两向货款合计排序，金额为洛朗。每笔只算一次。</p>
       <div class="scroll"><table><thead><tr><th>往来城市</th><th>甲调入</th><th>乙调入</th><th>甲调出</th><th>乙调出</th></tr></thead><tbody>
       ${lines.map(({name,j,arrive,send})=>`<tr><th><button class="text" data-do="rankPick" data-type="city" data-i="${j}">${name} ↗</button></th>
       <td>${num(road(A,j,c))}</td><td>${num(arrive)}</td><td>${num(road(A,c,j))}</td><td>${num(send)}</td></tr>`).join('')}</tbody></table></div></section>`;
}
function regions(){
    const c=state.city, i=cell(c,state.trade), town=catalog.cities[c];
    const all=state.scope==='city', branch=state.scope==='trade';
    const caption=all?town+' · 全部行业':branch?'全国 · '+catalog.trades[state.trade]:focusName();
    return pickers()+analysis('regions',['real','days','wages','orders'],all?c+1:branch?catalog.firstTrade+state.trade:i,caption)+
        `<div class="sub"><h2>城内行业明细</h2><a href="#labor">查本行业的施法班组 →</a></div>
        <div class="two">${metricTable(focusName(),['real','nominal','output','orders','stock','sales','firmCash','payout','loan'],i,'订单与库存按基期价格折算。')}
        ${metricTable('用工与工钱',['jobs','days','strikeDays','strikePaid','due','wages','old','arrears','licensed','trainees','magic'],i,'工资含补发，施法工日计入实际工日。停工少做只算本月停工额外压掉的工日。互助由本城工会支付，另计。')}</div>
        <div class="sub"><h2>${town}全城</h2></div>
        <div class="two">${metricTable('居民与消费',['residents','idle','movedIn','movedOut','homeCash','deposit','consumption','tradeDebt','moneyGap','stockGap'],c+1)}
        ${metricTable('市库与调运',['localCash','localRevenue','remitted','localDebt','localLimit','localBorrowed','localBuy','localAid','imports','exports'],c+1,'实领救济包括中央和地方的实际给付。')}</div>`+
        ranks('regions')+routeTable();
}
function energy(i){
    const t=state.t;
    function meter(run,k){
        const v=metricAt(run,t,k,i);
        return v==null?'<span>无样本</span>':`<span><i><b style="width:${clamp(v,0,100)}%"></b></i>${num(v)}%</span>`;
    }
    return `<section class="panel power"><h3>一个班组的恢复</h3>
         <div class="powerline"><span>局别</span><span>下工时</span><span>恢复后 · 下期起点</span></div>
         ${['mana','focus'].map((key,j)=>[A,B].map((run,l)=>`<div class="powerline ${l?'wine':'blue'}">
            <b>${l?'乙':'甲'} · ${j?'心力':'魔力'}</b>${meter(run,key)}${meter(run,j?'nextFocus':'nextMana')}</div>`).join('')).join('')}
         <p class="note">以满额为 100%。这里是匿名班组的读数。恢复值来自本期收班，不预写下个月实际出勤。</p></section>`;
}
function shopNote(i){
    const t=state.t;
    const b=k=>metricAt(B,t,k,i);
    const [,,tools]=pair(t,'tools',i);
    const q=b('qualified');
    const training= B.policy.training!==A.policy.training;
    const buying=B.policy.equipment!==A.policy.equipment;
    const detail=training?
        `在训 ${b('trainees')} 人，考核通过 ${q} 人。${q?'新资格从下期起才可排班。':'送训不等于本月多出持证者。'}`:
        buying?`乙局购机实付 ${num(b('tools'))} 洛朗，${tools===0?'与甲相同':'比甲'+(tools>0?'多 ':'少 ')+num(Math.abs(tools))+' 洛朗'}。当月收班后入账的设备下月才可用。`:
        `本月考核通过 ${q} 人。施法工日已包含在工场工日中，不能再加一次。`;
    return `乙局排班可用 ${num(b('eligible'),0)} 人。${detail}`;
}
function labor(){
    const i=cell(state.city,state.trade),r=catalog.processes[i-catalog.firstCell];
    if(r.element==='无') return pickers()+`<section class="panel blank"><h2>${focusName()}</h2>
         <p>本行业在这座城没有专门施法工序。普通岗位仍按企业账核算。</p>
         <button data-do="target">查看${targetName()}机械业</button></section>`+studies();
    return pickers()+`<div class="work"><b>${r.element}系　/　${r.use}</b>
        <span>${shopNote(i)}</span></div>`+
        analysis('labor',['eligible','magic','nextMana','nextFocus'],i)+
        `<div class="two">${energy(i)}
        ${metricTable('当班强度与恢复',['load','boost','fatigue','mana','focus','nextMana','nextFocus'],i,'负荷与倍率只看实际施法的班次。无可用人员时不填余力均值。百分数之差按百分点。')}</div>
        <div class="two">${metricTable('资格与岗位',['openingJobs','jobs','licensed','pending','eligible','mentors','trainees','qualified','operators','fitters'],i,'持证、待认与带教人手有重叠。排班看当月，考核通过和持证存量看月末。')}
        ${metricTable('设备与校准',['equipment','locked','running','stored','calibration','repaired','tools','unfilled','trainingPaid','charge','cost'],i,'设备和校准按该工序的基准班组折算，非台数。新购设备在收班时计入，开机另受可用人手和储备限制。')}</div>
        <div class="two">${metricTable('全国施法劳动',['licensed','eligible','trainees','magic','load','boost','nextMana','nextFocus'],0,'负荷与生产倍率按施法工日加权。恢复按当月排班可用人数加权，零权重不入均值。')}
        ${metricTable('核对实际生产',['days','magic','real','output','sales','wages','orders'],i,'增效还要看实际开工、供料和订单，倍率改变不保证实收同比例变化。')}</div>`+studies();
}
function bankReading(){
    const {t}=state;
    const diffRate=pair(t,'rate')[2];
    const diffInterest=pair(t,'interest')[2];
    const diffPayout=pair(t,'payout')[2];
    if(diffRate!==0 && diffInterest===0)
        return '两局政策利率已有差别，当月企业付息相同。新报价不会改写旧约。';
    if(diffPayout!==0 && diffRate===0)
        return '政策利率相同，实际放款不同。先查企业申请和核准额度，再看银行能动用的现金。';
    return '已批额度要实际拨出，才增加企业的可用现金和负债。';
}
function finance(){
    const i=cell(state.city,state.trade);
    const {t}=state;
    const m=k=>metricAt(B,t,k);
    const shortfall=m('request')-m('payout');
    const cashNote='国库现金已含民生用途受限余额。扣除该项后的其余现金仍可能用于偿债等已承诺事项。';
    return analysis('finance',['rate','payout','bankCash','treasury'])+
        `<div class="work"><b>乙局 · 国库现金</b><span>民生用途受限 ${num(m('restricted'))} 洛朗，扣除后其余现金 ${num(m('otherCash'))} 洛朗，仍可能用于偿债等已承诺事项。</span></div>
        <div class="work"><b>乙局 · 企业融资</b><span>本月申请 ${num(m('request'))}，核准 ${num(m('limit'))}，到账 ${num(m('payout'))} 洛朗。${shortfall>.005?'缺口 '+num(shortfall)+' 洛朗。':'本月没有未满足的申请。'}${bankReading()}</span></div>
        <div class="two">${metricTable('银行资产与负债',['bankCash','reserve','loan','governmentLoans','assets','loss','deposit','saverDue','capital'],0,'现金留存要求是门槛。净资产＝账面资产总额－预计损失－居民存款－欠储户利息。')}
        ${metricTable('国库现金与债务',['treasury','restricted','otherCash','revenue','remitted','external','publicDebt','publicLimit','borrowNeed','borrowed'],0,cashNote+'中央实收已含地方上缴和外部收入。')}</div>
        <div class="two">${metricTable('银行本月收付',['bankIn','bankOut','operations','saved','withdrawn','waiting','depositInterest','principal','interest','payout','defaults','overdue'],0,'收进与付出为现金流水总数，经营支出已含在付出内。首次逾期看当期，逾期本金看余额。')}
        ${metricTable('财政本月支用',['treasuryIn','treasuryOut','principalPaid','interestPaid','buy','localBuy','centralAid','townAid','aid','localDebt'],0,'国库收进包括实际新借。两级救济已含中央和地方给付。地方债务为二十城市库月末未还合计。')}</div>
        ${pickers()}<div class="two">${metricTable(focusName()+' · 借款',['quote','request','limit','payout','principal','interest','loan','firmCash'],i,'企业未申请时不列新约报价。报价与旧约付息分开，利率差为百分点。')}
        ${metricTable(catalog.cities[state.city]+' · 地方财政',['localCash','localRevenue','remitted','localBuy','localBorrowed','localPrincipal','localInterest','localDebt','localLimit'],1+state.city)}</div>`;
}
function voices(){
    if(state.t>118)return `<section class="panel blank"><h2>已进入纯研究期</h2><p>1037 年 10 月以后只推演经济，不续写五人的经历。</p>
        <button data-do="goto" data-month="118">回看 1037 年 10 月</button></section>`;
    return `<div class="letters"><section class="panel people"><h3>选择阅件</h3><select id="copy" aria-label="来报局别">${option('a','甲 · '+presetName(A.policy),state.copy)}${option('b','乙 · '+presetName(B.policy),state.copy)}</select>
        ${roles.map((n,i)=>`<button data-do="person" data-person="${i}" aria-pressed="${state.person===i}">${n}${icon('next')}</button>`).join('')}
        <p class="note">研究者可切换样张。月报只摘上月已结数字，人物权限与试算假设见各自阅件。</p>
        <a id="solo" hidden target="_blank" rel="noopener noreferrer">单独打开这份阅件 ↗</a></section>
        <div id="reading" class="panel" aria-live="polite">查阅中…</div></div>`;
}
async function letter(epoch){
    try{
        const r=await post('letter',{id:(state.copy==='b'?B:A).id,month:state.t,person:state.person});
        const {path}=await r.json();
        if(epoch!==letterEpoch)return;
        const f=document.createElement('iframe');f.title=roles[state.person]+'单月样张';
        f.setAttribute('sandbox','');f.src=path;
        $('#reading').replaceChildren(f);
        $('#solo').href=path;$('#solo').hidden=false;
    }catch(e){if(epoch===letterEpoch)$('#reading').textContent=e.message;}
}
function render(){
    if(!B)return;
    const pg=page(), t=state.t;
    $$('nav a').forEach(a=>a.setAttribute('aria-current',a.hash==='#'+pg?'page':'false'));
    $('#year').value=yr(t);$('#month').value=mo(t);$('#time').value=t;
    $('#time').style.setProperty('--passed',((t-1)*100/(catalog.months-1))+'%');
    $('#time').setAttribute('aria-valuetext',date(t));
    $('[data-do=prev]').disabled=t===1;
    $('[data-do=next]').disabled=t===catalog.months;
    $('[data-do=last]').disabled=t===catalog.months;
    $('[data-do=focus]').textContent='施策月 · '+mini(B.policy.start);
    const views={overview,regions,labor,finance,voices};
    $('#content').innerHTML=heading(pg)+(pg==='voices'?'':comparison())+views[pg]();
    letterEpoch++;
    if($('#reading'))letter(letterEpoch);
    plot();
}

async function post(path,body,signal){
    const response=await fetch(path,{method:'POST',headers:{'Content-Type':'application/json'},body:JSON.stringify(body),signal});
    if(!response.ok) throw new Error(await response.text()||'本机服务未返回结果。');
    return response;
}
// 使用边读边解码的月表。合法的末行和完整月序同时出现才允许替换屏幕上的两卷。
async function run(p,slot,signal){
    const stream=(await post('run',p,signal)).body.getReader();
    const decode=new TextDecoder();
    let rest='',end;
    const frames=[];
    for(;;){
        const {value,done}=await stream.read();
        rest+=decode.decode(value,{stream:!done});
        const lines=rest.split('\n');rest=lines.pop();
        for(const line of lines){
            const record=JSON.parse(line);
            if(record.error)throw new Error(record.error);
            if(record.id){end=record;continue;}
            if(record.month!==frames.length+1 || end)throw new Error('月表次序不连续。');
            frames.push(record.values);
        }
        $('#progress'+slot).value=frames.length;
        $('#step'+slot).textContent=(slot?'乙':'甲')+'　'+presetName(p)+'　'+frames.length+' / '+catalog.months+' 月';
        if(done)break;
    }
    if(!end||frames.length!==catalog.months||rest.trim()||end.policy.seed!==p.seed)
        throw new Error('没有收到完整的二十年结账结果。');
    return {...end,frames};
}
async function simulate(left,right,go,metric){
    if(busy)return;
    const veil=$('#veil');
    for(const el of $$('header,.ribbon,main'))el.inert=true;
    request=new AbortController();
    busy=true;veil.hidden=false;
    veil.innerHTML=`<svg aria-hidden="true"><use href="#book"/></svg><h2>正在编印二十年年鉴</h2>
        <p>同种子 ${left.seed}　·　从 1028 年 1 月分别结算</p>
        ${[0,1].map(j=>`<div><p id="step${j}">${j?'乙':'甲'}　等待开账</p><progress id="progress${j}" value="0" max="${catalog.months}"></progress></div>`).join('')}
        ${B?'<button id="cancelRun">取消并保留原对照</button>':''}`;
    if(B)$('#cancelRun').onclick=()=>request.abort();
    try{
        const [a,b]=await Promise.all([run(left,0,request.signal),run(right,1,request.signal)]);
        A=a;B=b;
        state.scope='cell';state.city=b.policy.target;
        state.trade=6;
        state.t=b.policy.start;
        state.delta=false;
        if(go&&go!==page()) history.pushState(null,'','#'+go);
        if(metric){state.graph=metric;state.zoom=true;}
        render();window.scrollTo(0,0);veil.hidden=true;
    }catch(error){
        request.abort();
        if(!B)throw error;
        veil.hidden=true;
        toast(error.name==='AbortError'?'已取消，仍显示原来的两局。':error.message+' 原有对照已保留。');
    }finally{
        busy=false;
        for(const el of $$('header,.ribbon,main'))el.inert=false;
    }
}
function caption(text){
    return `<div class="line cap"><h2 id="dialog-title">${text}</h2><button data-do="dismiss" aria-label="关闭">${icon('close')}</button></div>`;
}
function baseline(key){
    return ['equipment','training'].includes(key)?'overload':key==='overload'?'orders':'base';
}
function edit(preset){
    const dlg=$('#modal');
    const options=Object.keys(names).filter(key=>catalog.presets[key]);
    const find=p=>options.find(key=>names[key]===presetName(p));
    const start=B.policy.start;
    const active=preset||find(B.policy)||'custom';
    const reference=preset?baseline(preset):find(A.policy)||'base';
    const pick=sel=>options.map(key=>option(key,names[key],sel)).join('');
    const row=k=>{
        const [name,min,max,unit]=fields[k], scale=unit==='%'?100:k==='rateBps'?.01:1;
        const lo=+(min*scale).toFixed(2),hi=+(max*scale).toFixed(2),step=unit==='%'?1:.01;
        return `<div class="slider">
            <label for="v-${k}">${name}</label><small id="a-${k}"></small>
            <input aria-label="${name}滑块" data-range="${k}" type="range" min="${lo}" max="${hi}" step="${step}">
            <input aria-label="${name}" required id="v-${k}" data-value="${k}" type="number" step="${step}" min="${lo}" max="${hi}">
            <span>${unit}</span></div>`;
    };
    dlg.className='policy';
    dlg.innerHTML=caption('设定两局条件')+`<form id="controls">
        <div class="scrolling">
            <div class="planlist"><label>甲 · 对照<select id="left">${pick(reference)}</select></label>
            <label>乙 · 试验<select id="right">${pick(active)}${option('custom','自拟条件',active)}</select></label></div>
            <p class="note">改选乙局预设时，购机与培养会配对高负荷，加班会配对扩单。两局沿用同一城市、起止月和种子，可手选甲局。</p>
            <div class="parameters">
            <label>目标城市<select id="target">${list(catalog.cities,B.policy.target)}</select></label>
            <label>施策起月<select id="start">${Array.from({length:catalog.months},(_,j)=>option(j+1,mini(j+1),start)).join('')}</select></label>
            <label>持续月数<input id="duration" type="number" min="1" max="240" required value="${B.policy.duration}"></label>
            <label>共同种子<input id="seed" type="number" min="-2147483648" max="2147483647" required value="${B.policy.seed}"></label>
            </div>
            <h3>目标城　<button type="button" class="text" id="toRate">直接调利率与信贷 ↓</button>　<small>左列为甲局，右侧可调乙局</small></h3>
            ${Object.keys(fields).slice(0,6).map(row).join('')}
            <h3>全国　<small>利率与放贷意愿分别调整，额度不保证到账</small></h3>
            ${Object.keys(fields).slice(6).map(row).join('')}
            <p class="note">1 倍为常态。利率偏移 +1.00 个百分点即上调 100 基点，不重写旧合同。其他拨款、采购、实放与物量由模型结算。</p>
        </div>
        <div class="actions"><span id="period"></span><button type="button" data-do="dismiss">取消</button>
        <button type="submit" class="primary">同种子推演 240 个月</button></div></form>`;
    function act(){
        const from=+$('#start').value;
        const count=+$('#duration').value;
        const end=from+count-1;
        $('#period').textContent=count<1?'请填写持续时间':mini(from)+' — '+mini(Math.min(end,catalog.months))+(end>catalog.months?'（只结至研究终点）':'　随后恢复常态');
        const lp=catalog.presets[$('#left').value];
        for(const k in fields)$('#a-'+k).textContent=showValue(k,lp[k]);
    }
    function assign(p){
        for(const [k,f] of Object.entries(fields)){
            const value=+(p[k]*(k==='rateBps'?.01:f[3]==='%'?100:1)).toFixed(2);
            $('#v-'+k).value=value;
            $(`[data-range="${k}"]`).value=value;
        }
        act();
    }
    assign(preset?catalog.presets[preset]:B.policy);
    $('#toRate').onclick=()=>{
        $('#v-rateBps').scrollIntoView({block:'center'});
        $('#v-rateBps').focus({preventScroll:true});
    };
    $('#right').onchange=e=>{
        const key=e.target.value;
        if(key!=='custom'){
            $('#left').value=baseline(key);
            assign(catalog.presets[key]);
        }
    };
    $('#controls').oninput=e=>{
        const {range,value}=e.target.dataset;
        if(range||value){
            $('#right').value='custom';
            if(range)$('#v-'+range).value=e.target.value;
            if(value)$(`[data-range="${value}"]`).value=e.target.value;
        }
        act();
    };
    $('#controls').onsubmit=e=>{
        e.preventDefault();
        const common={target:+$('#target').value,start:+$('#start').value,duration:+$('#duration').value,seed:+$('#seed').value};
        const a={...catalog.presets[$('#left').value],...common}, b={...common};
        for(const [k,f] of Object.entries(fields)){
            const n=+$('#v-'+k).value;
            b[k]=k==='rateBps'?Math.round(n*100):f[3]==='%'?n/100:n;
        }
        const key=$('#right').value;
        const onlyMoney=Object.keys(fields).every(k=>['rateBps','credit','panic','aid'].includes(k)||a[k]===b[k]);
        const go=['overload','training','equipment'].includes(key)?'labor':
            ['tight','loose','rateUp','rateDown','crisis'].includes(key)||key==='custom'&&onlyMoney?'finance':
            page()==='voices'?'overview':page();
        const focus={training:'eligible',equipment:'running',overload:'nextFocus',tight:'payout',loose:'payout',rateUp:'rate',rateDown:'rate',crisis:'bankCash'};
        const metric=focus[key]||(go==='finance'?(b.rateBps!==a.rateBps?'rate':b.aid!==a.aid?'aid':'payout'):undefined);
        dlg.close();simulate(a,b,go,metric);
    };
    dlg.showModal();
    if(['rateUp','rateDown','tight','loose','crisis'].includes(preset))$('#toRate').click();
}
async function initialize(){
    try{
        const r=await fetch('catalog');
        if(!r.ok)throw new Error('无法打开本机目录。');
        const first=!catalog;
        catalog=await r.json();
        if(first)setup();
        await simulate(catalog.presets.base,catalog.presets.equipment);
    }catch(err){
        $('#veil').innerHTML=`<h2>年鉴尚未生成</h2><p>${esc(err.message)}</p><button id="restart">重新载入</button>`;
        $('#restart').onclick=initialize;
    }
}

function exportsDialog(){
    const dlg=$('#modal');
    dlg.className='save';
    dlg.innerHTML=caption('导出研究对照')+`<div class="scrolling"><p>两局均已结至 ${date(catalog.months)}。导出为研究者资料，含全国汇总、${catalog.cities[state.city]}城账与${focusName()}，不含人物来报。</p>
        <button data-do="html"><b>离线年鉴　·　HTML</b>当前月重点账、二十年曲线和逐月简表</button>
        <button data-do="csv"><b>核账数据　·　CSV</b>两局逐月明细与完整政策参数，金额为洛朗</button>
        <p class="note">只分享单个人物材料，请到五人来报单独打开阅件。导出不会重新结账。</p></div>`;
    dlg.showModal();
}
function download(text,type,ext){
    const url=URL.createObjectURL(new Blob([text],{type:type+';charset=utf-8'}));
    const a=document.createElement('a');a.href=url;
    a.download='二十城对照-'+B.policy.seed+'-'+mini(state.t)+'-'+catalog.cities[state.city]+'.'+ext;
    a.click();setTimeout(()=>URL.revokeObjectURL(url),30000);
    $('#modal').close();
}
function saveCsv(){
    const dims=[['全国',0], [catalog.cities[state.city],state.city+1], [focusName(),cell(state.city,state.trade)]];
    const cols=dims.flatMap(([scope,i])=>Object.keys(metrics).filter(k=>B.frames[0][k]?.length>i).map(k=>[scope,k,i]));
    const header=['局别','年','月','种子','目标城','施策首月序','持续月数',
        ...Object.keys(fields).map(k=>fields[k][0]+(k==='rateBps'?'（基点）':'（系数）')),
        ...cols.map(([scope,k])=>scope+'·'+label(k)+'（'+unit(k)+'）')];
    const out=[header.join(',')];
    for(const [idx,volume] of [A,B].entries()){
        const p=volume.policy;
        volume.frames.forEach((_,j)=>{
            const t=j+1;
            out.push([idx?'乙':'甲',yr(t),mo(t),p.seed,catalog.cities[p.target],p.start,p.duration,
                ...Object.keys(fields).map(k=>p[k]),...cols.map(([,k,i])=>metricAt(volume,t,k,i)??'')].join(','));
        });
    }
    download('\uFEFF'+out.join('\r\n'),'text/csv','csv');
}
function saveHtml(){
    const i=cell(state.city,state.trade);
    const miniChart=(k,idx)=>{
        const series=[A,B].map(v=>v.frames.map((_,n)=>metricAt(v,n+1,k,idx)));
        const values=series.flat().filter(Number.isFinite);
        if(!values.length)return '';
        const high=Math.max(...values),low=Math.min(...values);
        const path=(row,col,dash)=>{
            let d='';row.forEach((n,j)=>{
                if(n==null)return;
                d+=(row[j-1]==null?'M':'L')+(16+630*j/(row.length-1)).toFixed(2)+' '+(140-116*(n-low)/(high-low||1)).toFixed(2);
            });
            return `<path d="${d}" stroke="${col}" fill="none" stroke-width="2" stroke-dasharray="${dash}"/>`;
        };
        return `<section><h3>${idx?focusName():'全国'} · ${label(k)}</h3>
            <p>${exact(k,low)} — ${exact(k,high)} ${unit(k)}</p>
            <svg viewBox="0 0 660 178" width="100%"><path d="M16 20H646M16 80H646M16 140H646" stroke="#d1c5b3"/>
            ${path(series[1],'#7b172b','none')}${path(series[0],'#336370','4 3')}
            <text x="16" y="166">1028.01</text><text x="646" y="166" text-anchor="end">1047.12</text></svg></section>`;
    };
    const columns=[['real',0],['wages',0],['rate',0],['payout',0],['bankCash',0],['treasury',0],['real',i],['eligible',i],['nextFocus',i]];
    const doc=`<!doctype html><html lang="zh-Hans"><meta charset="utf-8"><meta name="viewport" content="width=device-width,initial-scale=1">
        <meta http-equiv="Content-Security-Policy" content="default-src 'none'; style-src 'unsafe-inline'">
        <title>诺岚帝国统计年鉴 · 双局对照</title>
        <style>body{max-width:1250px;margin:3% auto;padding:0 3%;color:#2e2120;background:#fbf6eb;font:14px/1.7 'Microsoft YaHei',sans-serif}
        h1,h2,h3{font-family:'Noto Serif SC',SimSun,serif;color:#751831}.legend, .auditline>span{display:inline-flex;gap:1em;margin-right:1em}
        small{margin-left:6px}.pair{display:grid;grid-template-columns:repeat(auto-fit,minmax(min(100%,460px),1fr));gap:20px}.scroll,section{overflow:auto}
        table{font-variant-numeric:tabular-nums;border-collapse:collapse;background:#fffaf2;width:100%;white-space:nowrap}
        th,td{border-bottom:1px solid #ded8c7;text-align:right;padding:7px;font-size:13px}thead{background:#eee1cd;position:sticky;top:0}tr:nth-child(even){background:#f4ecdc}
        @media print{body{font-size:10px}th,td{font-size:8px;padding:2px}.scroll{overflow:visible}}</style>
        <h1>诺岚帝国统计年鉴　/　双局对照</h1>${comparison()}
        <p>独立推演，非正篇。蓝色虚线为甲，酒红实线为乙。金额为洛朗，实际增加值按基期价格计算，空读数记作横线。</p>
        <table><thead><tr><th>方案</th>${Object.values(fields).map(f=>'<th>'+f[0]+'</th>').join('')}</tr></thead><tbody>
        ${[A,B].map((v,j)=>'<tr><th>'+(j?'乙':'甲')+'</th>'+Object.keys(fields).map(k=>'<td>'+showValue(k,v.policy[k])+'</td>').join('')+'</tr>').join('')}</tbody></table>
        <div class="pair">${miniChart('real',0)}${miniChart('payout',0)}${miniChart('eligible',i)}${miniChart('nextFocus',i)}</div>
        <h2>${date(state.t)} · 账目摘录</h2><div class="pair">
        ${metricTable('全国银行',['bankCash','governmentLoans','loan','assets','deposit','loss','saverDue','capital'])}
        ${metricTable('中央财政',['treasury','restricted','otherCash','revenue','borrowed','publicDebt','publicLimit','buy','centralAid'],0,'其余现金仍可能用于偿债等已承诺事项。')}
        ${metricTable(catalog.cities[state.city],['localRevenue','localCash','localDebt','real','days','wages','moneyGap','stockGap'],state.city+1)}
        ${metricTable(focusName(),['real','days','licensed','eligible','qualified','trainees','mana','focus','nextMana','nextFocus'],i,'恢复数据为匿名班组样本，百分数之差为百分点。')}</div>
        <h2>逐月结果</h2><p>前六项取全国，末三项取${focusName()}。</p>
        <div class="scroll"><table><thead><tr><th>年月</th><th>局别</th>${columns.map(([k,idx])=>'<th>'+(idx?'本业':'')+label(k)+(unit(k)==='%'?' %':'')+'</th>').join('')}</tr></thead><tbody>
        ${A.frames.map((_,j)=>[A,B].map((v,q)=>'<tr><th>'+mini(j+1)+'</th><td>'+(q?'乙':'甲')+'</td>'+columns.map(([k,idx])=>'<td>'+exact(k,metricAt(v,j+1,k,idx))+'</td>').join('')+'</tr>').join('')).join('')}</tbody></table></div></html>`;
    download(doc,'text/html','html');
}
initialize();
