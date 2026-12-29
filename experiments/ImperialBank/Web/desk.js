"use strict";
const $ = selector => document.querySelector(selector);
const paper = $('#content'), dialog = $('#modal');
const modes = ['完全托管','宏观调控','全面管理'];
const choice = ['储户','工资','商户'];
const subjects = ['储户取款','工场工资','商户营业款'];
const dates = { Cover: '另起一份试演', Counter: '九月三十日 · 开门前', Receipts: '九月三十日 · 午后',
  Recovered: '十月一日 · 清算后', Resolved: '十月一日 · 午后', Aftermath: '十一月一日 · 月报送达',
  Ordinary: '九月 · 受理前', September: '九月三十日', October: '十一月一日 · 十月已结',
  November: '十二月一日 · 十一月已结', December: '次年一月一日 · 年终已结' };
const fmt = (x,d=2)=>Number(x).toLocaleString('zh-CN',{minimumFractionDigits:d,maximumFractionDigits:d}).replace('-','−');
const wan = (x,d=0)=>fmt(x/10000,d);
const pct = x => fmt(x*100,2)+'%';
const diff = (x,d=2) => (x>0?'+':'')+fmt(x,d);
const date = n => (1028+Math.floor((n-1)/12))+' 年 '+((n-1)%12+1)+' 月';
const button = (name,act,css='',extra='')=>`<button class="${css}" data-action="${act}" ${extra}>${name}</button>`;
const option = (title,key,i,desc='',css='')=>`<button class="pick ${css}" data-field="${key}" data-value="${i}" aria-pressed="${draft[key]===i}"><strong>${title}</strong>${desc?`<small>${desc}</small>`:''}</button>`;
const row = (title,n,kind='')=>`<div><span>${title}</span><b class="${kind}">${n}</b></div>`;
const card = (tag,ct,kind='')=>`<section class="sheet ${kind}"><h3>${tag}</h3>${ct}</section>`;
const metric = (label,value,note='',tint='')=>`<div class="metric"><small>${label}</small><strong class="${tint}">${value}</strong><small>${note}</small></div>`;
const matrix = (columns,rows,cls='')=>`<div class="scroll"><table class="${cls}"><thead><tr>${columns.map(c=>`<th scope="col">${c}</th>`).join('')}</tr></thead><tbody>${rows.map(rs=>`<tr>${rs.map((c,i)=>i?`<td>${c}</td>`:`<th scope="row">${c}</th>`).join('')}</tr>`).join('')}</tbody></table></div>`;
const disclosure = (summary,content,key='')=>`<details ${key?`id="${key}"`:''}><summary>${summary}</summary>${content}</details>`;
const foot = (text,action,title)=>`<div class="foot"><div>${text}</div>${button(title+'　→',action,'primary')}</div>`;
const sheetTitle = (title,intro,stamp='')=>`<div class="heading"><div><div class="eyebrow">${g.routine?'1030　/　财政部与帝国银行':'1033　/　白榆 · 御前呈件'}　　${dates[g.stage]}</div><h1>${title}</h1><p>${intro}</p></div>
  ${stamp ? `<span class="seal">${stamp}</span>`:''}</div>`;
const defaults = () => ({warrant:2,mode:2,priority:0,bankA:2,bankB:2,macro:0,alternate:0,approach:0,
  freight:2,sales:2,interest:0,ordinary:3,resolution:0,period:0,measure:0,second:0,city:0,report:0});
let draft = defaults(), data, g, tab='desk', busy=false, forecast, token=0, messageTimer;
function alertText(s) {
  clearTimeout(messageTimer); $('#alert').textContent = s;
  if(s) messageTimer = setTimeout(()=>$('#alert').textContent='',6000);
}
async function api(path,order) {
  const result = await fetch(path, order ? {method:'POST',headers:{'Content-Type':'application/json'},
    body:JSON.stringify({version:data.version,order})} : {});
  if(result.status === 409) throw Error('文书已有更新，请核对当前回单后再办。');
  if(result.status === 507) throw Error('存档目录暂不可写，指令没有生效。');
  if(!result.ok) throw Error('暂时不能办理，请核对档位和授权金额。');
  return result.json();
}
function blocked(error) { alertText(error.message || '请确认本机程序仍然开启。'); }
async function refresh(change=false) {
  if(busy || dialog.open) return;
  try {
    const latest = await api('view');
    if(change && data?.version === latest.version) return;
    if(change) alertText('新回执已送到。');
    accept(latest,change);
  } catch(e) { blocked(e); }
}
function accept(result,preserve=false) {
  const old = g?.stage;
  data=result; g=result.state;
  if(!preserve || old !== g.stage) {
    tab='desk';
    draft=defaults();
    if(g.warrant) { draft.warrant=g.warrant; draft.bankA=draft.bankB=g.warrant===15?15:2; }
    window.scrollTo(0,0);
  }
  paint();
}
async function sign(order) {
  if(busy) return;
  busy=true; ++token; alertText('');
  if(dialog.open) dialog.close();
  document.body.setAttribute('aria-busy','true');
  try {
    const next = await api('act',order);
    accept(next,order.act==='save'||order.act==='local');
    if(order.act==='save') alertText('本机手存完成。');
    if(order.act==='load') alertText('已按该时点的记录恢复。');
    if(order.act==='delegate') alertText('降档生效。预算和专业事务已按新方式办理。');
  } catch(error) {
    blocked(error);
    try { accept(await api('view'),true); } catch {}
  } finally {
    busy=false; document.body.removeAttribute('aria-busy');
  }
}
function proposal() {
  if(g.stage==='Counter') return {act:'pay',a:draft.priority,...(g.mode===2 ?
    {b:draft.bankA,c:draft.bankB}:g.mode===1?{b:draft.macro}:{})};
  if(g.stage==='Ordinary') return {act:'plan',...(g.mode===2 ?
    {a:draft.freight,b:draft.sales,c:draft.interest}:g.mode===1?{a:draft.approach,c:draft.interest}:{})};
  return null;
}
function confirmAction(title,text,action,name='确认办理') {
  dialog.innerHTML=`<div class="eyebrow">诺岚帝国银行　·　核对</div><h2 id="subject">${title}</h2><div>${text}</div>
  <div class="buttons">${button('返回核对','back')}<button class="primary" id="sign">${name}</button></div>`;
  dialog.showModal();
  $('#sign').onclick=()=>sign(action);
}
function filing(){
  const line = i=>{
    const slot=data.slots.find(x=>x.index===i);
    return `<div class="file"><div><b>${i?'手存 '+i:'最近自动记录'}</b><small>${slot ?
      (slot.stage==='Cover'?'首次选择前':(slot.warrant ? '1033 · 各批 '+slot.warrant+' 万':'1030 · 常月')+' · '+modes[slot.mode]+'<br>'+dates[slot.stage]) : '空白'}</small></div>
      <div class="buttons">${i?button('存到这里','save-'+i):''}${slot?button('读取','load-'+i):''}</div></div>`;
  };
  dialog.innerHTML=`<div class="eyebrow">本机试演　·　四个位置</div><h2 id="subject">存档与读档</h2>
    <p>每次正式受理后自动留底。读回以前的记录，按当时的档位、批文和实际付款继续。试选不入档。</p>
    ${[0,1,2,3].map(line).join('')}<div class="buttons">${button('关闭','back','primary')}</div>`;
  dialog.showModal();
}
function lower() {
  dialog.innerHTML=`<div class="eyebrow">当前办理　/　${modes[g.mode]}</div><h2 id="subject">金融与预算一起移交</h2>
    <p>本分支不能升档。已签批复、到期债务和已付各款照旧。未签的手动草案撤回，必答剧情原处继续。</p>
    <div class="buttons">${button('返回','back')}${g.mode===2?button('降为宏观调控','down-1'):''}${button('降为完全托管','down-0','primary')}</div>`;
  dialog.showModal();
}
function engraving(){
  const repeat=(n,fn)=>Array.from({length:n},(_,i)=>fn(i)).join('');
  return `<svg class="bank" viewBox="0 0 600 252" aria-hidden="true">
    <defs><pattern id="hatch" width="5" height="5" patternUnits="userSpaceOnUse" patternTransform="rotate(28)"><path d="M0 0V6" stroke="currentColor" stroke-width="1.4"/></pattern>
      <g id="pillar" stroke="currentColor" stroke-width="1.5" fill="var(--paper)">
        <path d="M-15 0h30v5h-30zm2 5h26v5h-26zm4 5h18l2 82h-22zM-13 92h26v5h-26zm-3 5h32v5h-32z"/>
        <path d="M-7 12l-1 77m5-77v77m4-77v77m4-77 1 77m1-77 1 77" stroke-width="1"/>
      </g></defs>
    <g stroke="currentColor" fill="none" opacity=".45">${repeat(12,i=>`<path d="M${27+(i*19)%50} ${59+i*6}h${90+i*6}m189 0h${156-i*4}"/>`)}<circle cx="394" cy="81" r="53"/></g>
    <g stroke="currentColor" stroke-width="1.6" fill="var(--paper)">
      <path d="M10 222v-77l84-22 53 8 14-37 25 39h258l73-20 68 29v80z"/>
      <path fill="url(#hatch)" d="M13 145l85-22 53 8-4 14zm435-8 69-24 65 29z"/>
      ${repeat(16,i=>`<path d="M${24+i*35} 217v-51q9-18 18 0v51zM${33+i*35} 163v54m-9-34h18"/>`)}
      <path d="M121 214V95L300 16l179 79v119z" fill="var(--paper)"/>
      <path d="M145 204V95h310v109z" fill="url(#hatch)"/>
      ${repeat(5,i=>`<path d="M${174+i*56} 204v-60a14 14 0 1 1 28 0v60z" fill="var(--paper)"/>
      <path d="M${188+i*56} 133v69m-14-48h28m-28 7h28"/>`)}
      ${repeat(6,i=>`<use href="#pillar" x="${160+i*56}" y="103"/>`)}
      <path d="M119 92h362v11H119zM112 86l188-79L488 86v6H112zM136 82l164-67 164 67z"/>
      <path d="M157 78l143-57 143 57z" fill="url(#hatch)"/>
      <circle cx="300" cy="57" r="19"/><circle cx="300" cy="57" r="15"/>
      <path d="M300 43l3 10 9 4-9 4-3 10-3-10-9-4 9-4z" fill="currentColor"/>
      <path d="M122 205h356v6H122zm-10 6h376v6H112zm-8 6h392v6H104zM5 225h590M28 228h535M80 233h438M175 237h247"/>
      ${repeat(28,i=>`<path d="M${129+i*12.6} 95v5"/>`)}
    </g></svg>`;
}
function cover() {
  const routine = draft.warrant===0;
  return `<section class="cover sheet"><div class="hero"><div>
    <div class="eyebrow">${routine?'1030 年　·　普通月　/　九月':'1033 年　·　必经危机　/　白榆'}</div>
    <h1>${routine?'九月的两笔账':'银行开门以前'}</h1>
    <p>${routine?'一批票据即将到期，六万机动费也到了安排用途的时候。资金先给谁，入冬后查回单。':
      '两家银行各有十万现金，门外等着取走的却各有二十五万。开门前，你得决定谁先拿到钱。'}</p>
    </div>${engraving()}</div>
    <div class="setup"><h3><i>一</i> 选择一份案卷 <span>三份独立记录，批文在开局时已确定</span></h3>
    <div class="trio">${option('危机 · 每行限 2 万','warrant',2,'钱只够付一部分，先保谁？')}
    ${option('危机 · 每行限 15 万','warrant',15,'可以付清，银行就能复业吗？')}
    ${option('普通月 · 续借与机动费','warrant',0,'从九月议到十二月结账。')}</div>
    <h3><i>二</i> 选择管理方式 <span>金融与预算一起办理，本分支只能降档</span></h3>
    <div class="trio">${option('完全托管','mode',0,'日常自动办理，重大取舍仍由你答。')}
    ${option('宏观调控','mode',1,'选融资和预算方向，由各部落实。')}
    ${option('全面管理','mode',2,'可亲定利率、机动款和各行支用额。')}</div></div>
    ${foot('金额使用洛朗。日期与合约为独立试演样例，三档都能走完。','open',routine?'查看九月案头':'呈上白榆急件')}
    </section>`;
}
function counter() {
  return sheetTitle('银行开门以前','每行今天要付 25 万。现金各有 10 万，缺口各为 15 万。请先定顺位，再签发两行的处置令。','待批')+
    `<div class="columns"><section class="sheet"><div class="tag">01　·　哪家银行还缺资本？　　万洛朗</div>
      ${matrix(['开门前','甲行','乙行'],[
        ['现金',...g.banks.map(b=>wan(b.opening.cash))],
        ['预计可收回贷款',...g.banks.map(b=>wan(b.opening.recoverable))],
        ['存款负债',...g.banks.map(b=>wan(b.opening.deposits))],
        ['净资产',...g.banks.map(b=>`<b class="${b.opening.capital<0?'danger':'good'}">${diff(b.opening.capital/10000,0)}</b>`)]])}
      <p class="annotation">甲行在等原贷款本金回流。乙行即使收回能收的钱，也比欠储户的少 15 万。借款能应付今天，不能补上旧亏。</p>
      ${disclosure('这笔钱从哪里来？',`<p>两行已有存款各 90 万，其中取款 10 万、工资 10 万、商户结算 5 万列入本次兑付。两行各有折后 15 万合格担保，批文各准 ${g.warrant} 万。帝国银行已留出 30 万过夜周转池，本案免息。借款增加同额负债，不动国库。</p>`,'source')}
    </section>
    <section class="sheet"><div class="tag">02　·　今天让谁先领？</div>
    <div class="trio tight">${choice.map((t,i)=>option('先保'+t,'priority',i)).join('')}</div>
    <p class="caption">${['储户领足后付工资，商户最后。','工资领足后轮到储户，商户最后。','先清旧营业款，再付储户、工资。'][draft.priority]}</p>
    ${g.mode===2?`<div class="tag">03　·　各行借多少？　上限各 ${g.warrant} 万</div>
      ${slider('甲行','bankA',g.warrant)}${slider('乙行','bankB',g.warrant)}
      ${g.warrant===15?`<div class="quick">${button('各借 2 万','two','link')}${button('两行用足','max','link')}</div>`:''}`:
      g.mode===1?`<div class="tag">03　·　救助方向</div><div class="pair">${option('两行都周转','macro',0,'按各自批文支用')+option('仅周转甲行','macro',1,'乙先动用自有现金')}</div>`:
      `<h3>过夜周转由帝国银行办理</h3><p>两行按现有批文各借 ${g.warrant} 万。你选定保护对象后，银行负责划付。</p>`}
    <p class="caption">商户须赶在今天截单前交预付款。工资晚到，工人今晚就少钱付房租。</p>
    </section></div><div id="preview" aria-live="polite"></div>`;
}
function slider(title,key,max,suffix=' 万',min=0) {
  return `<label class="slider"><span>${title}</span><input type="range" min="${min}" max="${max}" step="1" value="${draft[key]}" data-slider="${key}" aria-label="${title}"><output id="number-${key}">${draft[key]}${suffix}</output></label>`;
}
function projected(s) {
  const sums = [0,1,2].map(i=>s.banks.reduce((n,b)=>n+b.paid[i],0));
  const totals = [200000,200000,100000];
  const hint = sums[1]===0?'工人今晚空手回家':sums[1]<200000?'工人今晚只领到一部分工资':'工资今天领足';
  const shop = s.blockedSales?'商户有 '+wan(s.blockedSales)+' 万赶不上截单':'商户有钱按时补单';
  const deposit=sums[0]<200000?'，储户还等 '+wan(200000-sums[0])+' 万':'，储户可取足';
  return `<section class="sheet outcome"><div class="split"><h3>两行合计　·　${s.stage?'当日实付':'签发前试算'}</h3><small>单位　万洛朗</small></div>
    <div class="rail">${subjects.map((t,i)=>`<div><div class="split"><span>${t}</span><b>${wan(sums[i])} / ${wan(totals[i])}</b></div>
    <div class="meter"><span style="width:${sums[i]*100/totals[i]}%"></span></div></div>`).join('')}</div>
    <p>${hint}，${shop}${deposit}。</p></section>`;
}
function bankSummary(s) {
  return `两行现款 20 万 ＋ 临时借款 <b>${wan(s.borrowed)} 万</b>，周转池还剩 ${wan(300000-s.borrowed)} 万。可付 ${wan(500000-s.unpaid)} 万，<b class="${s.unpaid?'danger':'good'}">${s.unpaid?'余欠 '+wan(s.unpaid)+' 万':'本批可付清'}</b>。`;
}
function bankPreview(s) {
  return projected(s)+foot(bankSummary(s),'pay','核对并签发');
}
function receiptsTable(s,sign=false) {
  const entries=s.banks.map((b,i)=>[i?'乙行':'甲行',...b.paid.map(v=>wan(v)),wan(b.outstanding),wan(b.sameDay.officialLoan),wan(b.unused)]);
  return matrix(['万洛朗','储户','工资','商户','未付','已借','未用额度'],entries)+
    (sign?'':`<p class="caption">以上为九月三十日累计。各行三类实付都从原存款中扣减。商户收回的是旧营业款。</p>`);
}
function movements() {
  if(!g.banks.some(b=>b.delegated>0)) return '';
  return `<div class="notice">移交后办理了追加兑付。以下两笔只补原案余欠。</div>`+
    matrix(['万洛朗','首批借款','代办新增借款','代办新增兑付','当日累计借款'],g.banks.map((b,i)=>
      [i?'乙行':'甲行',wan(b.initialDebt),wan(b.delegated),wan(b.delegated),wan(b.sameDay.officialLoan)]));
}
function letters() {
  if(!data.links) return '';
  return `<div class="letters"><b>同一笔钱，三份回执</b><div>${[['Office','伊蕾娜的复函'],['Union','卡拉的来信'],['Household','一户人的工资袋']]
    .map(([key,n])=>`<a target="_blank" rel="noopener noreferrer" href="${data.links[key]}">${n} ↗</a>`).join('')}</div></div>`;
}
function receipt() {
  return sheetTitle('柜台前还有谁在等？',`已批先保${choice[g.priority]}。两行借了 ${wan(g.borrowed)} 万，今天累计已付 ${wan(500000-g.unpaid)} 万。`,g.unpaid?'部分兑付':'本批付清')+
    projected(g)+card('两行兑付回执',movements()+receiptsTable(g))+
    letters()+foot('每行次日各有 25 万原贷款本金到期。回款尚未入账。截单以后，补款不能挽回今晚的订单。','recover','封存今日，查次日回款');
}
function balances(when) {
  const by = fn => g.banks.map(x=>fn(x[when]));
  return matrix(['万洛朗','甲行','乙行'],[
    ['现金 / 所需准备',...by(b=>wan(b.cash)+' / '+wan(b.liquidFloor,2))],
    ['可收贷款',...by(b=>wan(b.recoverable))],
    ['存款负债',...by(b=>wan(b.deposits))],
    ['应还帝国银行',...by(b=>wan(b.officialLoan))],
    ['净资产 / 资本要求',...by(b=>`<span class="${b.capital<b.capitalFloor?'danger':'good'}">${diff(b.capital/10000,0)} / ${wan(b.capitalFloor,2)}</span>`)],
    ['复业检查',...by(b=>b.ready?'可恢复':'暂不通过')]]);
}
function collection(){
  return matrix(['万洛朗','旧贷到账','补原欠','归还周转','余现款'],g.banks.map((b,i)=>
    [i?'乙行':'甲行',wan(b.recovered),wan(b.outstanding),wan(b.sameDay.officialLoan),wan(b.morning.cash)]))+
    `<p>借款人从外行已有存款转账还本。两行都留足现金准备，帝国银行收回 ${wan(g.borrowed)} 万。本批工资已领清。${g.shops.frozen?'今早补给商户的 '+wan(g.shops.frozen)+' 万已错过昨晚截单。':'商户在昨晚截单前已收齐钱。'}</p>`;
}
function recovered() {
  return sheetTitle('钱还清了，哪家能复业？','甲行已满足现金和资本要求。乙行存款仍有 65 万，手头和以后能收回的合起来只有 50 万。','复核')+
    `<div class="columns">${card('两行复业检查',balances('morning'))}${card('十月一日 · 到账与偿还',collection()+
      disclosure('为什么借钱不能补亏？','<p>借入的每一洛朗也要偿还。现金增加的同时，负债同额增加。乙的 25 万坏账已经计提，本次冲销不会再扣一次。</p>','why'))}</div>
    <section class="sheet"><h3>乙行由谁接手？</h3><div class="pair">
      ${option('引入新股东','resolution',0,'新股东实缴 20 万，乙行保留，原股东退出。')}
      ${option('停业并由外行承接','resolution',1,'乙行退出，接收方同时接下存款、资产和亏损。')}
    </div></section>`+foot('两份协议都已取得所需授权，无需国库出钱。旧股东承担原损失，储户不能重领。','resolve','核对处置协议')+letters();
}
function successor() {
  const x=g.close;
  return card(x.taken?'乙行停业，外行接续':'乙行换股后恢复营业',`<div class="metrics">
    ${metric(x.taken?'整本承接存款':'新股东实缴',x.taken?'65 万':wan(x.investor)+' 万','万洛朗')}
    ${metric('接续后现款',wan(x.owner.cash)+' 万','所需准备 '+wan(x.owner.liquidFloor,2)+' 万')}
    ${metric('接续后存款',wan(x.owner.deposits)+' 万',x.taken?'含接收方原有存款':'原账户保留')}
    ${metric('接续后净资产',wan(x.owner.capital)+' 万','资本要求 '+wan(x.owner.capitalFloor,2)+' 万','good')}
    </div><p>${x.taken?'外行原有净资产 '+wan(x.priorBuyer.capital)+' 万，承接乙行后吸收了 15 万亏损。乙行旧账封存。':
    '新股东交足 20 万现款，其中 15 万弥补原亏。新股东取得控制，原股东退出。'} 甲行独立恢复，国库没有承担支出。</p>`);
}
function consequence() {
  const x=g.shops, later=x.report, missed=x.frozen;
  const title=later?'十月的工资单':'清算告一段落';
  return sheetTitle(title,later?'十月已经结账。核对上个月商铺的收款时间，再看这一轮用工。':'本批提款、代发工资、商户结算和周转贷款全部结清。九月的订单已经封存。',later?'月报':'结案')+
    (later?card('白榆　·　服务业临工工资合计',`<div class="metrics">
      ${metric('九月实发',fmt(x.earlierPay),'洛朗')+metric('十月实发',fmt(later.followingPay),'洛朗')+
      metric('比上月',diff(later.followingPay-x.earlierPay),'洛朗',later.followingPay<x.earlierPay?'danger':'good')+
      metric('十月服务业工日',fmt(later.followingDays,1),'白榆 · 固定工与临工合计')}</div>
      <p class="annotation">${missed?'补款晚了一夜，商铺赶不上预付。白榆少了一批服务业订单，临工的班也跟着少了。':'商铺及时拿回周转款，可以按时补单。'} 这里对照整座城的临工工资，和上次柜台代发的旧款分开记。</p>`):'')+
    card('九月三十日　·　商铺截单',`<p>九月白榆销售 ${fmt(x.sales)} 洛朗。经过两行的 100,000 洛朗营业款，当晚实收 ${fmt(100000-missed)}，次日补到 ${fmt(missed)}。补款没有新增一笔销售。</p>`+
      matrix(['旧营业款 · 洛朗','应结','赶上截单','次日补收'],[['食品',30000,0],['日用品',40000,3],['服务',30000,4]].map(([n,v,i])=>[n,fmt(v),fmt(v-x.held[i]),fmt(x.held[i])])))+
    (later?'':successor())+foot(later?'本次试演结束。可以回看总账、读档，或另起一局。':'十月的排班和工钱要等到月报送达才知道。',later?'files':'follow',later?'查阅存档':'等到十月月报')+
    letters();
}
function managedStart() {
  return sheetTitle('九月由各部照常办理','白榆仓储商号已为月底还款备好现钱。财政部在原有授权内安排运力、销路和补助。本月无需批示。','照办')+
    `<section class="sheet managed"><h3>到时看这三份来报</h3><div class="schedule">
      <div><b>九月底</b><p>仓储商号能否按期还款？核清本息，再看手里还剩多少钱周转。</p></div>
      <div><b>十月</b><p>查粮食有没有送到，工场临工排了几天班，缺钱的人家有没有领到补助。</p></div>
      <div><b>十一月至年末</b><p>买主是否按约下单？新销路能否让工人多做几天工，年末再对账。</p></div></div>
    </section>
    <div class="foot"><span>月报自动留存，完整收付款可在历史账册查阅。</span>
      <div class="inline">${button('逐月查看','managed-month')}${button('直接推进到年终　→','fast','primary')}</div></div>`;
}
function ordinary() {
  if(g.mode===0) return managedStart();
  const manual=g.mode===2;
  return sheetTitle('九月的两笔账','白榆仓储商号有 12 万洛朗票据月底到期。中央另有 6 万机动费，已经获准用于运力、销路和到户补助。')+
    `<div class="columns"><section class="sheet"><div class="tag">01　·　帝国银行　/　新合同的利率</div>
    <div class="trio tight">${(manual?['降至 2.5%','维持 3%','升至 3.5%']:['减轻利息','保持现状','稳住认购']).map((v,i)=>option(v,'interest',i-1)).join('')}</div>
    <p class="caption">商号自己借钱，认购人决定接多少。报价低，利息轻，商号也可能要掏更多现钱还本。</p>
    <div id="quote" aria-live="polite"></div></section>
    <section class="sheet"><div class="tag">02　·　财政部　/　已批机动款　6 万</div>
    ${manual?`<p>各部建议三项各 2 万。补助留到十、十一月，按实际到户数结算。</p>
      ${slider('备用运力','freight',6)}${slider('新销路','sales',6)}
      <div class="split"><span>余下留给到户补助</span><b id="aid">${6-draft.freight-draft.sales} 万</b></div>
      ${button('恢复每项 2 万','equal','link')}`:
      `<div class="pair tight">${['均衡准备','运力优先','开辟销路','补助优先'].map((v,i)=>option(v,'approach',i)).join('')}</div>`}
      <div class="annotation">运力能帮忙调粮和绕路。新买主最早十一月才下单。补助能解燃眉之急，但碰上缺货，光有钱也买不到。</div>
    </section></div>
    <div id="preview" aria-live="polite"></div>`;
}
function termsTable(n,actual=false) {
  return `<div class="rows">
    ${row('政策年率　→　新票据年率',pct(n.policy)+'　→　'+pct(n.quote))}
    ${row(actual?'认购成交':'已确认认购',fmt(n.accepted,0)+' 洛朗')}
    ${row('商号自有现金还本',fmt(n.cashPrincipal,0)+' 洛朗')}
    ${row('十月新约月息',fmt(n.newInterest)+' 洛朗')}
    ${row('旧约月息 · 年率 5.4%',fmt(n.oldInterest)+' 洛朗')}
    ${row('十月合计较维持原利率',diff(n.newInterest-550)+' 洛朗')}
    </div>`;
}
function termsBrief(n) {
  const extra=n.cashPrincipal-10000, interest=n.newInterest-550;
  return `${n.cashPrincipal===0?'商号获足额续借，本期无需另掏现钱还本。':'商号拿出 '+fmt(n.cashPrincipal,0)+' 洛朗还本。'}${extra===0?
    '按维持原政策的报价，十月两份合同合计应付 '+fmt(n.newInterest+n.oldInterest)+' 洛朗利息。':
    '与维持原政策相比，眼下'+(extra>0?'多付':'少付')+fmt(Math.abs(extra),0)+' 洛朗，十月利息'+(interest>0?'增加':'减少')+fmt(Math.abs(interest))+' 洛朗。'}`;
}
function planPreview(s) {
  $('#quote').innerHTML=g.mode===2?termsTable(s.terms):`<p class="annotation">${termsBrief(s.terms)}</p>
    ${disclosure('核对票据报价与旧合同',termsTable(s.terms),'terms')}`;
  return foot(`九月计划付 ${s.budget.freight} 万订运力、${s.budget.sales} 万拓销路，另留 ${s.budget.relief} 万供补助。<br><small>本期企业票据和中央机动款分账。新利率仅影响续借部分，从十月起计息。</small>`,
    'plan','核准九月安排');
}
function noteReceipt(){
  const n=g.terms, month=g.months.at(-1).month;
  return card('白榆仓储商号　·　公开票据回单',termsTable(n,true)+
    `<p>九月底，12 万到期票据已结清。商号原留 40,000 洛朗，九月付息 780，余款扣除现金还本和之后每月实付利息，当前余额 <b>${fmt(n.cash)} 洛朗</b>。</p>
      ${disclosure('核对旧约与每月实付',matrix(['洛朗','当期短约','旧约','合计'],Array.from({length:month-32},(_,i)=>[9+i+' 月',fmt(i?n.newInterest:600),fmt(n.oldInterest),fmt(i?n.newInterest+n.oldInterest:780)]))+
      '<p>旧约本金 40,000 洛朗，年率 5.4%，尚未到期。企业票据由承销机构办理，不计入国债。</p>','contracts')}`);
}
function budgetReceipt(){
  const b = g.budget, now=g.months.at(-1);
  return card('财政部　·　机动费去向',`<div class="rows">
    ${row('九月备用运力',fmt(b.freight*10000,0)+' 洛朗')}
    ${row('九月验证销路',fmt(b.sales*10000,0)+' 洛朗')}
    ${row('两月补助上限',fmt(b.relief*10000,0)+' 洛朗')}
    ${row('补助累计实领',fmt(now.optional-b.upFront)+' 洛朗')}
    ${row('机动款尚未支用',fmt(60000-now.optional)+' 洛朗')}
    </div><p>补助分两期核验家庭现金缺口，不足上限的留在国库。运力看实际交付，销路最早十一月见效。</p>
    ${disclosure('逐月核对国库支出',matrix(['当月','先期合约','实际到户','剩余机动费'],g.months.slice(32).map(m=>
       [m.month-24+' 月',fmt(m.month===33?b.upFront:0),fmt(m.claimed),fmt(60000-m.optional)])),'outlays')}`);
}
function smallCase(){
  const l=g.local;
  if(!l) return '';
  return `<section class="sheet">${disclosure('普通清算　·　地方周转单',l.touched||l.closed?
    `<p>九月底当日实借 ${wan(l.officialLoan)} 万，原欠 ${wan(l.outstanding)} 万。${l.closed?'次日收回 15 万本金，先补余欠，再归还借款。':'次日待收 15 万，届时再核对余欠和借款。'}</p>`:
    `<p>城内另一家机构临时需要兑付 13 万，现款 10 万。按惯例会用足 3 万周转，若少借则尾款等回款。此案独立，不动机动费。</p>
    ${slider('本次借入','ordinary',3)}
    ${button('按本次金额支用','local','primary')}`,'spot')}</section>`;
}
function monthlyBrief(now) {
  if(g.mode===2)return `<div class="columns">${noteReceipt()+budgetReceipt()}</div>`;
  const n = g.terms;
  const plan = now.month === 33 ? '补助按十月、十一月的实际缺口发放。' :
    '仓储商号如期履约。核实的家庭已累计领取 '+fmt(now.optional-g.budget.upFront)+' 洛朗。';
  const text=now.month===33?'商号已按期还款，仍有 '+fmt(n.cash)+' 洛朗可供周转。':'';
  if(g.mode===0) return card('到期的事办成了吗？',`<p>${text}${plan}</p>
    <p class="caption">逐月实收、偿付和财政支出已经归入历史账册。</p>`);
  return card('融资与民生回报',`<p>${termsBrief(n)}${plan}</p>${disclosure('查看专业回单',`<div class="columns">${noteReceipt()+budgetReceipt()}</div>`,'professional')}`);
}
function normalMonth(){
  const n=g.months.at(-1), prev=g.months.at(-2), last=n.month===36;
  const title=['九月已签，月底交割','十月的班簿','十一月的回执','十二月封账'][n.month-33];
  const caption=['商号的票据已经交割。下月再看工日、交货和到户情况。','粮食减产，部分燃料没赶上。已核实的补助按实际收讫记账。','第二期补助已经结清。新订单和实际运力一起决定开工天数。','四个月的来报已收齐。查验工人排班、缺粮和受助家庭的实际领款。'][n.month-33];
  return sheetTitle(title,caption,last?'年结':'回单')+
    `<section class="sheet metrics">
    ${metric('铎林机械业临工',fmt(n.days)+' 天','环比 '+diff(n.days-prev.days)+' 天')}
    ${metric('全国缺粮',fmt(n.unservedTons,0)+' 吨','当月未送到的实物',n.unservedTons>0?'danger':'')}
    ${metric('全国补助实领',fmt(n.claimed)+'','洛朗 · 当月')}
    ${metric('民生缺口',wan(n.gap,2)+' 万','洛朗 · 包括缺货折价')}
    </section>
    ${monthlyBrief(n)}`+smallCase()+
    foot(last?'本次试演结束。选择另一份卷宗，或从以前的档案重试。':'正常收付与续借照常执行。月报可回看，查账不会再付款。',last?'files':'month',last?'查阅存档':('去看 '+(n.month-23)+' 月回报'))+
    (!last?`<div class="quick">${button('直接推进到年终','fast','link')}</div>`:'');
}
function trend(values,labels,caption){
  const hi=Math.max(...values), lo=Math.min(...values), gap=hi-lo;
  const y=v=>gap?123-(v-lo)/gap*99:72;
  const x=i=>76+376*(i/Math.max(1,values.length-1));
  const line=values.map((v,i)=>[fmtPoint(x(i)),fmtPoint(y(v))].join(',')).join(' ');
  function fmtPoint(n){return n.toFixed(2);}
  return `<figure><svg class="chart" viewBox="0 0 474 155" role="img" aria-label="${caption}">
    ${(gap?[24,57,90,123]:[72]).map(h=>`<text x="67" y="${h+4}" text-anchor="end">${fmt(hi-gap*(h-24)/99)}</text><path d="M76 ${h}H452" class="gridline"/>`).join('')}
    <polygon points="76,123 ${line} 452,123" />
    <polyline points="${line}"/>
    ${values.map((v,i)=>`<circle cx="${x(i)}" cy="${y(v)}" r="3.2"><title>${labels[i]}　${fmt(v)}</title></circle>`).join('')}
    ${[0,Math.floor(labels.length/2),labels.length-1].map((v,i)=>`<text x="${i===0?52:i===1?265:470}" y="148" text-anchor="${['start','middle','end'][i]}">${labels[v]}</text>`).join('')}
    </svg><figcaption>最高 ${fmt(hi)}　·　最低 ${fmt(lo)}　·　${caption}</figcaption></figure>`;
}
function overview(){
  const all=g.months,m=all.at(-1),year=all.at(-13);
  const months=all.slice(draft.period?-24:-12),names=months.map(q=>date(q.month));
  const real=draft.measure===0?'real':'nominal';
  const heading=real==='real'?'实际 GDP':'名义 GDP';
  const growth=(m[real]/year[real]-1)*100,share=m.sectors.map(x=>x/m.real);
  const metrics=[['中央可支配现金','万洛朗','freeCash',10000,'月末余额，已扣专款'],['物价指数','基期 = 100','cost',1,'按居民实际消费加权'],
    ['全国工日','万日','work',10000,'本月实际工作量'],['中央债务','万洛朗','principal',10000,'月末本金，不含企业债务']];
  const [series,unit,field,scale,desc]=metrics[draft.second];
  return sheetTitle('帝国经济总览',date(m.month)+' 已结 · 二十城汇总。实物和财政分别核算。')+
    `<div class="split bars"><div class="inline">${option('近十二月','period',0)+option('近二十四月','period',1)}</div>
      <div class="inline">${option('按基期价格','measure',0)+option('按当期价格','measure',1)}</div></div>
    <section class="sheet metrics">
      ${metric('本月'+heading,wan(m[real],2)+' 万','洛朗 · 同比 '+diff(growth)+'%')}
      ${metric('物价指数',fmt(m.cost,2),'基期 1027 年 = 100')}
      ${metric('国库可支配',wan(m.freeCash,2)+' 万','洛朗 · 另有专款 '+wan(m.restricted,2)+' 万')}
      ${metric('中央欠债',wan(m.principal,2)+' 万','洛朗 · 法定上限 '+wan(m.limit)+' 万')}
    </section>
    <div class="columns">
    ${card(heading+'　·　万洛朗',trend(months.map(q=>q[real]/10000),names,'当月增加值，总额非年化')+
      disclosure('核对本图逐月读数',matrix(['月份','实际 GDP','名义 GDP','物价指数'],months.map(q=>[date(q.month),wan(q.real,2),wan(q.nominal,2),fmt(q.cost)])),'gdp'))}
    ${card(`<label>对照 <select id="second">${metrics.map(([s],i)=>`<option value="${i}" ${i===draft.second?'selected':''}>${s}</option>`).join('')}</select></label> <small>${unit}</small>`,
      trend(months.map(q=>q[field]/scale),names,desc)+
      disclosure('核对'+series+'与财政收支',matrix(['月份',series,'实收 · 万','实付 · 万'],months.map(q=>[date(q.month),fmt(q[field]/scale),wan(q.received,2),wan(q.spending,2)])),'cash'))}
    </div>
    <div class="columns">
    ${card('本月产业　·　实际增加值',`<div class="sectors">${share.map(v=>`<span style="width:${100*v}%"></span>`).join('')}</div>
    <div class="rows">${['农业','工业','服务业'].map((name,i)=>row(name+'　'+pct(share[i]),wan(m.sectors[i],2)+' 万洛朗')).join('')}</div>`)}
    ${card('财政部　·　四种约束',`<div class="rows">${row('年内尚余支出授权',wan(m.budget,2)+' 万洛朗')+row('月末可用现金',wan(m.freeCash,2)+' 万洛朗')+row('尚能新增本金',wan(m.limit-m.principal,2)+' 万洛朗')+row('签妥尚可提款',wan(m.credit,2)+' 万洛朗')}</div>
    <small>可提款仍受债限约束。授权、授信和现金不能相加。</small>`)}
    </div>`+districts();
}
function districts(){
  const c=g.cities[draft.city];
  return card('二十城　·　同月来报',`<div class="split"><label>选择辖区　
    <select id="city">${g.cities.map((x,i)=>`<option value="${i}" ${draft.city===i?'selected':''}>${x.name}</option>`).join('')}</select></label>
    <span>本月就业 ${fmt(c.jobs,0)} 人　·　求职 ${fmt(c.seeking,0)} 人</span></div>
    <div class="metrics">${metric('本地增加值',wan(c.real,2)+' 万','洛朗 · 按基期价格')+
    metric('市库现款',wan(c.cash,2)+' 万','洛朗 · 本地负债 '+wan(c.principal,2)+' 万')+
    metric('实缴中央',wan(c.taxesPaid,2)+' 万','洛朗 · 地方实收 '+wan(c.newTaxes,2)+' 万')+
    metric('薪酬合计',wan(c.sectorPay,2)+' 万','洛朗 · '+fmt(c.workingDays,0)+' 工日')}</div>
    ${disclosure('逐城比较　·　万洛朗',matrix(['辖区','实际增加值','本地实收','实缴中央','市库现金','本金','债限'],g.cities.map(r=>[r.name,...[r.real,r.newTaxes,r.taxesPaid,r.cash,r.principal,r.limit].map(v=>wan(v,2))])),'districts')}`);
}
function ledger(){
  const history=g.months, index=draft.report||history.length, m=history[index-1], prev=history[index-2];
  const pair=(name,key)=>[name,prev?fmt(prev[key]):'—',fmt(m[key]),prev?diff(m[key]-prev[key]):'—'];
  const years=[];
  for(let i=0;i+12<=history.length;i+=12) {
    const y=history.slice(i,i+12);
    const sum=k=>wan(y.reduce((a,x)=>a+x[k],0),2);
    years.push([1028+i/12+' 年',sum('real'),sum('received'),sum('spending'),wan(y.at(-1).freeCash,2),wan(y.at(-1).principal,2)]);
  }
  return sheetTitle('历史账册','月报与年报保留当时的数字。上月最后一笔交易入账后才封存，重读不会重新支付。')+
    card('政府工作月报　·　洛朗',`<div class="split bars"><label>查阅月份　<select id="report">${[...history].reverse().map(x=>
      `<option value="${x.month}" ${x.month===index?'selected':''}>${date(x.month)}</option>`).join('')}</select></label>
      <div class="inline">${button('上月','previous','',index<=1?'disabled':'')+button('下月','next','',index>=history.length?'disabled':'')}</div></div>
      ${matrix(['二十城与中央账','上月','本月','变化'],[pair('实际增加值','real'),pair('实收','received'),pair('实付','spending'),
        pair('本期利息','interest'),pair('月末可用现金','freeCash'),pair('中央债务本金','principal'),pair('专款结存','restricted'),pair('民生缺口折价','gap'),pair('白榆服务业临工工资','whiteElm')])}
      <p class="caption">收入、支出为当月流量。可用现金和债务本金是月末余额。实际增加值按 1027 年价格核算。</p>`)+
    card('年报　·　万洛朗',matrix(['年度','实际 GDP','全年实收','全年实付','年末现款','年末本金'],years))+
    (g.banks?card('白榆　·　案件回单',!g.banks?.[0].paid?'<p>尚未签发。本批试选不写入历史。</p>':
      `<h4>九月三十日　·　先保${choice[g.priority]}</h4>${movements()}${receiptsTable(g)}
      ${disclosure('当天付过钱以后，银行还剩什么？',balances('sameDay'),'day1')}
      ${g.banks[0].morning?'<h4>十月一日　·　跨行还本</h4>'+collection()+balances('morning'):''}`):'')+
    (g.close?successor():'')+(g.terms?`<div class="columns">${noteReceipt()+budgetReceipt()}</div>`:'');
}
function paint(keep=true) {
  if(!data) return;
  const prior=document.activeElement;
  const open = [...paper.querySelectorAll('details[open][id]')].map(x=>x.id);
  const start=g.stage==='Cover';
  $('#nav').innerHTML=start?'':[['desk','今日案头'],['overview','经济总览'],['ledger','历史账册']].map(([k,n])=>
    button(n,'tab-'+k,'',tab===k?'aria-current="page"':'')).join('');
  $('#controls').innerHTML=`${start?'':(g.mode?button(modes[g.mode]+' ▾','lower','mode'):`<small class="mode">${modes[g.mode]}</small>`)}
    ${button('存取档','files')}${start?'':button('新试演','reset')}`;
  paper.className=start?'titlepage':'';
  const pages={Cover:cover, Counter:counter, Receipts:receipt, Recovered:recovered, Resolved:consequence, Aftermath:consequence, Ordinary:ordinary};
  paper.innerHTML=tab==='overview'?overview():tab==='ledger'?ledger():(pages[g.stage]||normalMonth)();
  if(keep) {
    open.forEach(id=>{const el=document.getElementById(id); if(el) el.open=true;});
    if(prior?.dataset?.field) $("[data-field='"+prior.dataset.field+"'][data-value='"+prior.dataset.value+"']")?.focus({preventScroll:true});
    else if(prior?.id && ['city','report','second'].includes(prior.id)) document.getElementById(prior.id)?.focus({preventScroll:true});
  }
  ++token; forecast=null;
  if(tab==='desk' && $('#preview') && proposal()) updatePreview();
}
async function updatePreview() {
  const id=++token,command=proposal();
  forecast=null;
  const area=$('#preview');
  if(!command||!area)return;
  area.querySelector('button')?.setAttribute('disabled','');
  try {
    const result=await api('preview',command);
    if(id!==token)return;
    forecast=result;
    area.innerHTML=command.act==='pay'?bankPreview(result):planPreview(result);
  } catch(e) { if(id===token)blocked(e); }
}
async function act(action){
  if(busy) return;
  const [what,arg]=action.split('-');
  if(what==='tab') { tab=arg; paint(false); window.scrollTo(0,0);return; }
  if(what==='down') {
    const command={act:'delegate',a:+arg};
    const q=await api('preview',command);
    dialog.close();
    const delta=q.perBank.map((x,i)=>(i?'乙行':'甲行')+'新增 '+wan(x)+' 万').join('，');
    confirmAction('降为'+modes[arg]+'？',`<p>在这份记录中不能升档，预算一并移交。已确认方向不变。</p>
      ${delta?`<p>按未用额度立即补付，${delta}。两行本次共增加借款、兑付各 <b>${wan(q.extra)} 万</b>。仅补原欠。</p>`:''}`,command,'确认降档');return;
  }
  if(what==='save'||what==='load'){
    const hot=data.slots.some(x=>x.index===+arg);
    dialog.close();
    if(what==='save'&&!hot) return sign({act:what,a:+arg});
    confirmAction(what==='save'?'覆盖此份手存？':'回到此份记录？',what==='save'?'此处的旧手存会被替换。':'未存的试选不会带到旧记录中。',{act:what,a:+arg});return;
  }
  switch(action){
    case 'open':return sign({act:'open',a:draft.warrant,b:draft.mode});
    case 'back':dialog.close();return;
    case 'files':return filing();
    case 'lower':return lower();
    case 'reset':confirmAction('另起一份试演？','此局最近生效的记录仍在自动档。新局首次受理后，自动档将换成新局。',{act:'reset'},'另开新局');return;
    case 'two':case 'max':draft.bankA=draft.bankB=action==='two'?2:g.warrant;paint();return;
    case 'equal':draft.sales=draft.freight=2;paint();return;
    case 'pay':
      if(!forecast)return;
      confirmAction('签发先保'+choice[draft.priority]+'的处置令？',`<p>${bankSummary(forecast)}</p>${receiptsTable(forecast,true)}
        <p>各笔即时划付。签发后本案顺位不可再选。未付的部分留在存款中，等下一张回单。</p>`,proposal(),'签发并兑付');return;
    case 'recover':return sign({act:'recover'});
    case 'resolve':confirmAction(draft.resolution?'同意停业承接？':'同意新股东入资？',
      draft.resolution?'乙行退出。外行连同资产一起承接剩余全部存款，承担原亏。':'乙行更换股东。20 万实缴资本用于填补亏损、满足经营要求。',{act:'resolve',a:draft.resolution},'正式交割');return;
    case 'follow':case 'month':return sign({act:action});
    case 'local':return sign({act:'local',a:draft.ordinary});
    case 'plan':
      if(!forecast)return;
      const {budget:b,terms:t}=forecast;
      confirmAction('确认九月安排？',`<p>政策年率 ${pct(t.policy)}。按认购书续借 ${fmt(t.accepted,0)} 洛朗，余下由商号自有现金还本。原有固定合同不变。</p>
        <p>中央本月安排运力 ${b.freight} 万、销路 ${b.sales} 万，留给补助 ${b.relief} 万。只按实际支用记账。</p>`,proposal(),'签发并结算');return;
    case 'managed-month':return sign(proposal());
    case 'fast':
      if(g.stage==='Ordinary'&&g.mode===0) await sign(proposal());
      for(let i=0;i<3 && ['September','October','November'].includes(g.stage);i++) {
        const before=g.stage; await sign({act:'month'}); if(before===g.stage) break;
      }
      return;
    case 'previous':case 'next':draft.report=(draft.report||g.months.length)+(action==='previous'?-1:1);paint();return;
  }
}
document.addEventListener('click',e=>{
  const b=e.target.closest('button');
  if(!b||b.disabled||busy)return;
  if(b.dataset.action)act(b.dataset.action).catch(blocked);
  if(b.dataset.field) {draft[b.dataset.field]=+b.dataset.value;paint();}
});
paper.addEventListener('input',e=>{
  const key=e.target.dataset.slider;
  if(!key||busy)return;
  draft[key]=+e.target.value;
  $('#number-'+key).textContent=draft[key]+' 万';
  if(key==='freight'||key==='sales'){
    const other=key==='freight'?'sales':'freight';
    draft[other]=Math.min(draft[other],6-draft[key]);
    $('[data-slider="'+other+'"]').value=draft[other];
    $('#number-'+other).textContent=draft[other]+' 万';
    $('#aid').textContent=(6-draft.freight-draft.sales)+' 万';
  }
  if(key!=='ordinary') updatePreview();
});
paper.addEventListener('change',e=>{
  if(['city','report','second'].includes(e.target.id)){draft[e.target.id]=+e.target.value;paint();}
});
window.addEventListener('focus',()=>{if(data)refresh(true);});
refresh();
