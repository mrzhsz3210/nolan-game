'use strict';
// 只在已结的月表中定位。图上的每个折点都对应一条实际月记录。
const $=q=>document.querySelector(q);
const $$=q=>[...document.querySelectorAll(q)];
const esc=v=>String(v).replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'})[c]);
const icon=id=>`<svg class="icon" aria-hidden="true"><use href="#${id}"/></svg>`;
const clamp=(n,a,b)=>Math.max(a,Math.min(b,n));
const yr=t=>1028+Math.floor((t-1)/12), mo=t=>(t-1)%12+1;
const date=t=>yr(t)+' 年 '+mo(t)+' 月';
const mini=t=>yr(t)+'.'+String(mo(t)).padStart(2,'0');
const formats=Array.from({length:9},(_,d)=>new Intl.NumberFormat('zh-CN',{minimumFractionDigits:d,maximumFractionDigits:d}));
const num=(n,d=2)=>Number.isFinite(n)?formats[d].format(Math.abs(n)<.5*10**-d?0:n):'—';
const signed=(n,d=2)=>!Number.isFinite(n)?'—':(n>=.5*10**-d?'+':'')+num(n,d);
const diff=(b,a)=>Number.isFinite(a)&&Number.isFinite(b)?Math.round((b-a)*1e8)/1e8:null;
const scaleOf=n=>Math.abs(n)>=1e8?[1e8,'亿']:Math.abs(n)>=1e4?[1e4,'万']:[1,''];
function compact(n,sgn=false) {
    if (!Number.isFinite(n)) return '—';
    const [s,u]=scaleOf(n);
    return (sgn?signed:num)(n/s,s===1&&Number.isInteger(n)?0:2)+u;
}
const metrics={
    real:['实际增加值','基期洛朗'], nominal:['名义增加值'], output:['毛产出','基期洛朗'],
    orders:['下期订单','基期洛朗'], stock:['月末库存','基期洛朗'], sales:['销售实收'],
    jobs:['月末在岗','人',0], days:['实际工日','人日'], strikeDays:['停工少做','人日'], strikePaid:['停工互助实领'], wages:['实发工资'], due:['当月应发'],
    old:['其中补旧欠'], arrears:['仍欠工资'], licensed:['持证者','人',0], trainees:['在训人员','人',0],
    equipment:['设备存量','基准量',4], magic:['施法工日','人日'], fatigue:['月末疲劳','比值',5],
    openingJobs:['排班名册','人',0],repaired:['完成复校','基准量',4],stored:['收班储魔','基准量',4],
    eligible:['排班可用','人',0], qualified:['考核通过','人',0], pending:['待认资格','人',0],
    mentors:['带教师傅','人',0],operators:['机手','人',0],fitters:['修配工','人',0],
    load:['当班负荷','倍',4],mana:['下工魔力','%'],focus:['下工心力','%'],
    nextMana:['恢复后魔力','%'],nextFocus:['恢复后心力','%'],
    locked:['待校准设备','基准量',4],running:['实际开机','基准量',4],calibration:['校准工作','基准量',4],
    unfilled:['购机未满足'],quote:['新约报价','%',2],tools:['购机实付'],trainingPaid:['实训费用'],charge:['补充耗材'],
    boost:['生产倍率','倍',5], cost:['施法开支'], request:['企业申贷'], limit:['核准额度'],
    payout:['实际放款'], loan:['企业贷款余额'], interest:['企业付息'], principal:['企业还本'], firmCash:['企业现金'],
    residents:['居民','人',0],idle:['待业','人',0],movedIn:['迁入','人',0],movedOut:['迁出','人',0],
    imports:['跨城调入货款'],exports:['跨城调出货款'],consumption:['消费成交'],cashSpent:['购物实付'],
    tradeDebt:['居民赊欠'],moneyGap:['缺钱未购'],stockGap:['缺货未购'],homeCash:['家庭现金'],
    deposit:['居民存款'],saved:['本月存入'],withdrawn:['本月提取'],depositInterest:['存款利息实付'],
    localCash:['市库现金'],localDebt:['地方债务'],localLimit:['地方债限'],localRevenue:['地方实收'],
    remitted:['上缴中央'],localBuy:['地方采购'],localAid:['家庭实领救济'],localBorrowed:['地方新借'],
    localInterest:['地方付息'],localPrincipal:['地方还本'],
    bankIn:['银行收进'],bankOut:['银行付出'],treasuryIn:['国库收进'],treasuryOut:['国库付出'],
    waiting:['待付提款'],operations:['银行经营支出'],reserve:['现金留存要求'],
    bankCash:['银行现金'],rate:['政策年利率','%',2],governmentLoans:['持有政府债权'],
    assets:['账面资产总额'],loss:['预计损失'],overdue:['逾期本金'],defaults:['首次逾期'],
    saverDue:['欠储户利息'],capital:['银行净资产'],treasury:['国库现金'],restricted:['其中民生用途受限'],otherCash:['其余现金'],publicDebt:['中央债务'],
    publicLimit:['中央债限'],revenue:['中央实收'],external:['外部收入'],buy:['中央采购'],
    centralAid:['中央救济实付'],townAid:['地方救济实付'],aid:['两级救济实付'],borrowed:['中央新借'],borrowNeed:['中央申请'],principalPaid:['中央还本'],interestPaid:['中央付息']
};
const label=k=>metrics[k][0], unit=k=>metrics[k][1]??'洛朗', digits=k=>metrics[k][2]??2;
const exact=(k,v,delta=false)=>!Number.isFinite(v)?'—':
    v!==0&&Math.abs(v)<.5*10**-digits(k)?(v<0?'−':delta?'+':'')+'<'+num(10**-digits(k),digits(k)):(delta?signed:num)(v,digits(k));
const suffix=(k,delta=false)=>unit(k)==='%'&&delta?'个百分点':unit(k);
const weighted=new Set(['mana','focus','nextMana','nextFocus','fatigue']);
function metricAt(book,t,k,i=0) {
    const m=book?.frames[t-1];
    if (!m || k==='quote'&&!m.request[i] || (k==='boost'||k==='load')&&!m.magic[i] || weighted.has(k)&&!m.eligible[i] || ['equipment','locked','running','calibration','stored','repaired'].includes(k)&&i<catalog.firstCell&&!m.eligible[i]) return null;
    return m[k]?.[i]??null;
}
function pair(t,k,i=0) {
    const a=metricAt(A,t,k,i),b=metricAt(B,t,k,i);
    return [a,b,diff(b,a)];
}
function chip(k,n) {
    const c=n>0?'plus':n<0?'minus':'flat';
    return `<span class="delta ${c}" title="${exact(k,n,true)} ${suffix(k,true)}">${n===0?'持平':n==null?'无读数':unit(k)==='%'?signed(n)+' 个百分点':Math.abs(n)<.01?exact(k,n,true):compact(n,true)}</span>`;
}
function metricTable(title,keys,i=0,foot='',t=state.t) {
    return `<section class="panel ledger"><h3>${title}</h3><div class="scroll"><table>
        <thead><tr><th>项目</th><th>甲 · 对照</th><th>乙 · 试验</th><th>乙减甲</th></tr></thead>
        <tbody>${keys.map(k=>{
            const [a,b,d]=pair(t,k,i);
            return `<tr><th>${label(k)}<small>${unit(k)==='洛朗'?'':unit(k)}</small></th><td>${exact(k,a)}</td><td>${exact(k,b)}</td><td class="${d>0?'plus':d<0?'minus':''}">${exact(k,d,true)}</td></tr>`;
        }).join('')}</tbody></table></div><p class="note">金额为洛朗。 ${foot}</p></section>`;
}
function graph(keys,i,sub) {
    const k=keys.includes(state.graph)?state.graph:keys[0];
    return `<section class="panel plot">
        <div class="line"><h3>${sub}</h3>
        <select id="metric" aria-label="趋势指标">${keys.map(v=>option(v,label(v),k)).join('')}</select></div>
        <div class="plotbar">
           <div class="legend">${state.delta?'<span>乙减甲</span>':'<span class="a">甲 · 对照</span><span>乙 · 试验</span>'}<small>${suffix(k,state.delta)}</small></div>
           <div class="segments">${[['zoom','24 个月',state.zoom],['all','二十年',!state.zoom],['delta','差额',state.delta]].map(([a,s,on])=>`<button data-do="${a}" aria-pressed="${on}">${s}</button>`).join('')}</div>
        </div>
        <div id="chart" data-index="${i}" data-k="${k}" tabindex="0" role="slider" aria-label="查阅${label(k)}，左右键切月" aria-valuemin="1" aria-valuemax="${catalog.months}" aria-valuenow="${state.t}" aria-valuetext="${date(state.t)}"></div>
        <div id="readout"></div></section>`;
}
function plot() {
    const host=$('#chart');
    if (!host || !B) return;
    const k=host.dataset.k, i=+host.dataset.index;
    const W=host.clientWidth,H=host.clientHeight;
    if(!W||!H)return;
    const start=state.zoom?clamp(state.t-11,1,catalog.months-23):1;
    const len=state.zoom?24:catalog.months;
    const data=Array.from({length:len},(_,j)=>pair(start+j,k,i));
    const series=state.delta?[2]:[0,1];
    const values=series.flatMap(n=>data.map(r=>r[n])).filter(Number.isFinite);
    const legend=t=>{
        const [a,b,d]=data[t-start];
        $('#readout').innerHTML=`<b>${mini(t)}</b><span>甲　${exact(k,a)}</span><span>乙　${exact(k,b)}</span><span>差　${exact(k,d,true)} ${suffix(k,true)}</span>`;
    };
    legend(state.t);
    if(!values.length){host.innerHTML='<div class="empty">这段时间内没有有效样本。请换一个行业或指标。</div>';return;}
    let lo=Math.min(...values),hi=Math.max(...values);
    if(state.delta){lo=Math.min(0,lo);hi=Math.max(0,hi)}
    const span=hi-lo||Math.max(.01,Math.abs(lo)*.15,10**-digits(k));
    const pad=hi===lo ? .5 : .09;
    lo-=span*pad;hi+=span*pad;
    const [scale,suffixUnit]=scaleOf(Math.max(Math.abs(lo),Math.abs(hi)));
    const dec=clamp(Math.ceil(-Math.log10((hi-lo)/scale/4)) + 1,0,7);
    const tick=n=>num(n/scale,dec)+suffixUnit;
    const L=Math.max(49,Math.max(tick(hi).length,tick(lo).length)*7.6+14), R=W-18,T=14,D=H-29;
    const step=(R-L)/(len-1), x=t=>L+(t-start)*step, y=n=>D-(n-lo)*(D-T)/(hi-lo);
    let lines='';
    for(let n=0;n<=4;n++){
        const v=lo+(hi-lo)*n/4;
        lines+=`<path class="grid" d="M${L} ${y(v)}H${R}"/><text x="${L-9}" y="${y(v)+4}" text-anchor="end">${tick(v)}</text>`;
    }
    if(lo<0&&hi>0) lines+=`<path d="M${L} ${y(0)}H${R}" stroke="#a59279"/>`;
    const a=Math.max(L,x(B.policy.start)-step/2);
    const b=Math.min(R,x(B.policy.start+B.policy.duration)-step/2);
    if(b>a) lines+=`<rect x="${a}" y="${T}" width="${b-a}" height="${D-T}" fill="#bc924d" opacity=".14"/>`;
    const count=Math.max(2,Math.floor((R-L)/(state.zoom?88:77)));
    for(let j=0;j<=count;j++){
        const t=start+Math.round((len-1)*j/count);
        lines+=`<text x="${x(t)}" y="${H-6}" text-anchor="${j===count?'end':j===0?'start':'middle'}">${mini(t)}</text>`;
    }
    function path(s) {
        let d='',pen=false;
        for(let j=0;j<len;j++){
            const v=data[j][s];
            if(v===null){pen=false;continue;}
            d+=(pen?'L':'M')+x(start+j).toFixed(2)+' '+y(v).toFixed(2);
            if(!pen&&data[j+1]?.[s]==null)d+='h.1';
            pen=true;
        }
        return d;
    }
    const solid=path(state.delta?2:1);
    const area=!state.delta&&data.every(r=>r[1]!=null)?`<path d="${solid}L${R} ${D}H${L}Z" fill="url(#ink)"/>`:'';
    host.innerHTML=`<svg width="${W}" height="${H}" aria-hidden="true">
       <defs><linearGradient id="ink" x1="0" y1="0" x2="0" y2="1"><stop stop-color="#9b3647" stop-opacity=".19"/><stop offset="1" stop-color="#9b3647" stop-opacity=".015"/></linearGradient></defs>
       ${lines}${area}<path class="inkB" d="${solid}"/>${state.delta?'':`<path class="inkA" d="${path(0)}"/>`}
       <g id="cursor"></g></svg>`;
    function mark(t){
        const pos=x(t);
        $('#cursor').innerHTML=`<path stroke="#835734" stroke-dasharray="3 3" d="M${pos} ${T}V${D}"/>`+
            series.map(s=>data[t-start][s]===null?'':`<circle cx="${pos}" cy="${y(data[t-start][s])}" fill="${s===0?'#36677a':'#851a30'}" stroke="white" stroke-width="1.4" r="4.7"/>`).join('');
        legend(t);
    }
    mark(state.t);
    const pointer=e=>clamp(start+Math.round((e.clientX-host.getBoundingClientRect().left-L)/step),start,start+len-1);
    host.onpointermove=e=>mark(pointer(e));
    host.onpointerleave=()=>mark(state.t);
    host.onclick=e=>jump(pointer(e));
    host.onkeydown=e=>{
        if(!['ArrowLeft','ArrowRight'].includes(e.key))return;
        e.preventDefault();jump(state.t+(e.key==='ArrowLeft'?-1:1));$('#chart').focus({preventScroll:true});
    };
}
window.addEventListener('resize',plot);
