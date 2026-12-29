'use strict'
const $=s=>document.querySelector(s)
const modal=$('dialog'), page=$('#page')
const money=(value,n=2)=>Number(value).toLocaleString('zh-CN',{minimumFractionDigits:n,maximumFractionDigits:n}).replace('-','−')
const wan=(v,n=2)=>money(v/10000,n)
const pct=(v,n=2)=>money(v*100,n)+'%'
const delta=(v,n=2)=>(v>0?'+':'')+money(v,n)
const stamp=n=>`${1028+Math.floor((n-1)/12)} 年 ${(n-1)%12+1} 月`
const first=n=>stamp(n)+' 1 日'
const modes=['完全托管','宏观调控','全面管理']
const labels=['政策利率','月度预算','国债期限','银行券投放','银行监管','年度预算','到期偿还','科目调剂']
const policies=[[0],[1,5,7],[2,6],[3],[4]]
const names=['政策利率','财政预算','国债','货币发行','银行监管']
const industries=['','种植','畜牧','林业','采矿与制盐','农林加工','轻工业','机械制造','法术工业','建筑与公共工程','商业与贸易','运输与仓储','金融','生活服务','教育与医疗','专业与文化','公共行政']
const button=(id,text,cls='',extra='')=>`<button class="${cls}" data-act="${id}" ${extra}>${text}</button>`
const disabled=ok=>ok?'':'disabled'
const sub=(label,text='',kind='')=>`<div class="sub"><h2>${label}</h2><span class="${kind}">${text}</span></div>`
const line=(label,result,style='')=>`<div class="row"><span>${label}</span><b class="${style}">${result}</b></div>`
const tile=(name,result,caption='',style='')=>`<div class="tile"><span>${name}</span><b class="${style}">${result}</b><small>${caption}</small></div>`
const card=(title,body,aside='',cls='')=>`<section class="paper ${cls}">${sub(title,aside)}${body}</section>`
const table=(heads,rows)=>`<div class="scroll"><table><thead><tr>${heads.map(k=>`<th>${k}</th>`).join('')}</tr></thead>
  <tbody>${rows.map(row=>`<tr>${row.map((text,i)=>i?`<td>${text}</td>`:`<th scope="row">${text}</th>`).join('')}</tr>`).join('')}</tbody></table></div>`
const details=(label,body,id)=>`<details id="${id}"><summary>${label}</summary>${body}</details>`
const options=(values,value,format)=>values.map(n=>`<option value="${n}" ${n===value?'selected':''}>${format(n)}</option>`).join('')
const range=(a,b,stride=1)=>Array.from({length:Math.max(0,Math.floor((b-a)/stride)+1)},(_,i)=>a+i*stride)
const seq=(n,f)=>Array.from({length:n},(_,i)=>f(i)).join('')
const select=(id,values,value,format,label,permit=true)=>`<label class="control"><span>${label}</span><select id="${id}" ${disabled(permit)}>${options(values,value,format)}</select></label>`
let data,g,cur,book,tab='outer',instrument=0,measure='real',picked=0,city=1,autoplay=false,timer,toastTimer,busy=false,scale=12
const notify=text=>{
  clearTimeout(toastTimer)
  $('#toast').textContent=text
  if(text)toastTimer=setTimeout(()=>$('#toast').textContent='',4400)
}
const trouble=error=>{pause();notify(error.message||'无法取得回单。请检查本机窗口。')}
async function query(url,command=null){
  const r=await fetch(url,command?{method:'POST',headers:{'Content-Type':'application/json'},
    body:JSON.stringify({version:data.version,command})}:{})
  if(!r.ok)throw Error(r.status===409?'这份记录已更新，重新核对后再办。':r.status===507?'档案目录不可写。':(await r.text()||'本次指令未被受理。'))
  return r.json()
}
function schedule(){
  clearTimeout(timer)
  if(autoplay&&!busy&&g.active&&!g.finished&&g.pending==='None'&&!modal.open)
    timer=setTimeout(()=>send({act:'tick',value:1}),1650)
}
function pause(){
  clearTimeout(timer)
  autoplay=false
  if(g)toolbar()
}
async function send(command){
  if(busy)return
  busy=true;notify('');modal.close()
  const prior=g?.month
  const priorStage=cur?.progress
  try{
    const incoming=await query('act',command)
    const act=command.act
    data=incoming;g=data.state
    const fresh=['open','load','reset','lower'].includes(act)
    if(fresh){
      pause(); instrument=0;measure='real';scale=12;city=1;picked=0
      tab=g.mode===2?'desk':'outer'
    }
    const pending=g.active&&g.pending!=='None'
    const crisis=!pending&&!fresh&&g.mode===2&&priorStage!=='National'&&g.history?.at(-1).progress==='National'
    if(pending||crisis||g.finished)pause()
    if(pending)tab='outer'
    else if(crisis)tab='desk'
    if(act==='tick'||act==='until'||fresh||act==='extend')picked=0
    await show(fresh||pending||crisis)
    if(act==='issue')notify('已登记。到期前仍可按权限撤回。')
    if(act==='save')notify('已保留这份手存。')
    if(act==='load')notify('已恢复到手存或自动存档的时点。')
    if(act==='answer')notify('批复已登记，依约在下期落实。')
    if(act==='recall')notify('已撤回该项待执行指令，现行政策未改。')
    if(act==='retrieve')notify('这项指令已回到草案中，重新签发后才生效。')
    if(crisis)notify('全国工日受损，已暂停。可以改拟恢复安排，或继续原政策。')
    else if(['tick','until'].includes(act)&&!autoplay&&g.pending==='None'&&g.month-prior>1)notify('已连续结清 '+(g.month-prior)+' 个月。')
  }catch(e){trouble(e);try{data=await query('view');g=data.state;await show()}catch{}}
  finally{busy=false;schedule()}
}
function confirm(title,body,command,ok='确认'){
  pause();modal.close()
  modal.innerHTML=`<div class="eyebrow">诺岚帝国　·　核对文书</div><h2 id="question">${title}</h2>${body}
    <div class="buttons">${button('back','返回')}<button id="yes" class="primary">${ok}</button></div>`
  modal.showModal()
  $('#yes').onclick=()=>send(command)
}
function files(){
  pause()
  modal.innerHTML=`<div class="eyebrow">连续经营　/　本机独立记录</div><h2 id="question">存档与读档</h2>
    <p>自动档随每次调整和推进更新。可在手存里保留不同路径。读回旧档会恢复当时的权限、草案、待答事项和债务。</p>
    ${seq(4,i=>{
      const s=data.saves.find(x=>x.slot===i)
      return `<div class="file"><div><b>${i?'手存 '+i:'最近自动档'}</b>
        <small>${!s?'空白':s.mode<0?'首次选择前':stamp(s.month)+'　'+modes[s.mode]+(s.hasDraft?' · 未签草案':'')+(s.pending!=='None'?' · 待决定':'')}</small></div>
        <div class="buttons">${i?button('save-'+i,'存入'):''}${s?button('load-'+i,'读取'):''}</div></div>`
    })}<div class="buttons">${button('back','关闭')}</div>`
  modal.showModal()
}
function toolbar(){
  const nav=[['outer','国家治理'],['desk','帝国银行'],['cities','二十城'],['ledger','历史账册']]
  $('#nav').innerHTML=g.active?nav.map(([k,t])=>button('go-'+k,t,'',k===tab?'aria-current="page"':'')).join(''):''
  $('#actions').innerHTML=`${g.active?(g.mode&&!g.finished?button('lower',modes[g.mode]+' ▾','mode'):`<span class="mode">${modes[g.mode]}</span>`):''}
    ${button('files','存取档')}${g.active?button('reset','新局'):''}`
  if(!g.active){$('#calendar').innerHTML='';return}
  const hold=g.pending!=='None',start=g.month===12
  const view=`<div class="date"><strong>${stamp(g.month)}</strong><small>${start?'上年账已结清':'已结　/　'+(g.month-12)+' 个月'}</small></div>
   <div class="track">${seq(12,i=>`<i class="${(g.month-1)%12>=i?'ink':''}"></i>`)}
    <small>下一期　${g.finished?'本段已结':stamp(g.month+1)}</small></div>`
  const act=g.finished? (g.horizon===60?button('extend','续至 1033 年 →','primary'):button('files','读档再试')) :
   hold?`<strong class="warn">等待决定　·　暂停</strong>${tab==='outer'?'':button('go-outer','回到待决事项','primary')}`:
    `${button('auto',autoplay?'Ⅱ 暂停':'▷ 自动','',autoplay?'aria-pressed="true"':'')}
    ${button('step','推进一月','primary')+button('year','到年末')+button('to','到下一决定')}`
  $('#calendar').innerHTML=`<div class="timeline">${view}</div><div class="buttons">${act}</div>`
}
function landscape(){
  return `<svg class="etch" viewBox="0 0 720 246" aria-hidden="true">
    <defs><pattern id="engrave" width="4" height="4" patternUnits="userSpaceOnUse" patternTransform="rotate(28)"><path d="M0 0V6" stroke="currentColor" stroke-width="1"/></pattern>
    <g id="roof" fill="var(--sheet)" stroke="currentColor" stroke-width="1.5">
    <path d="M0 0v-65l40-16 44 16V0z"/><path d="M-7-64l47-20 51 20z" fill="url(#engrave)"/>
    ${seq(4,i=>`<path d="M${8+i*19} -5v-45q6-10 12 0v45zM${14+i*19}-52v47"/>`)}
    </g></defs>
    <g stroke="currentColor" fill="none" opacity=".45"><circle cx="236" cy="82" r="56"/>${seq(19,i=>`<path d="M${145-(i*29)%80} ${43+i*5}h${230+(i*13)%100}"/>`)}
    <path d="M12 169l68-36 31 9 33-26 66 20 52-13 29 12 64-17 76 20 91-49 51 18 70-34 78 17"/></g>
    <g stroke="currentColor" stroke-width="1.7" fill="var(--sheet)" stroke-linejoin="round">
      <path d="M94 166l4-108h13l4 108zM141 166l4-82h13l4 82z" fill="url(#engrave)"/>
      <path d="M93 59V53h22v6zM140 84v-6h22v6zM110 42q-15 2-29-9T33 24m105 45q-4-12-27-20"/>
      ${seq(7,i=>`<use href="#roof" x="${42+i*88}" y="${192-(i%3)*6}"/>`)}
      <path d="M346 177V77h247v100zM324 76L468 13l147 63zM346 71l122-51 126 51z"/>
      <path d="M366 66l102-42 99 42z" fill="url(#engrave)"/>
      <circle cx="468" cy="48" r="14"/><path d="M468 37l3 8 8 3-8 3-3 8-3-8-8-3 8-3z" fill="currentColor"/>
      <path d="M335 76h266v8H335zM347 89h245v84H347z" fill="url(#engrave)"/>
      ${seq(7,i=>`<path d="M${356+i*35} 85h15v6h-2l2 70h3v7h-21v-7h3l1-70h-2z"/><path d="M${361+i*35} 95v64m4-64v64"/>`)}
      <path d="M321 167h299v6H321zm-6 7h312v5H315zm-8 6h327v5H307zM15 184H700v11H15z"/>
      ${seq(6,i=>`<path d="M${26+i*111} 194v34h11a44 30 0 0 1 88 0h12v-34z" fill="url(#engrave)"/>`)}
      <path d="M8 228h698M23 233h625m-581 5h541"/>
    </g></svg>`
}
function cover(){
  return `<div class="cover paper">
   <div class="hero"><div><div class="eyebrow">帝国历 1029 — 1032　/　四个财政年度</div>
     <h1>帝国银行</h1><p>去年最后一笔账刚刚结清。接下来四年，二十座城的工场能开多少班，国库还得起多少债，都从这本账接着往下算。</p></div>${landscape()}</div>
   <div class="intro">${sub('这些事，你想管到哪一步？','本分支只能降档，金融与预算同时移交')}
    <div class="choices">${[2,1,0].map(i=>button('open-'+i,
     `<span>0${3-i}　/　${['专心国事','要事过问','亲自经营'][i]}</span><b>${modes[i]}</b>
      <p>${['日常收支由各部照办，不进银行也能走完。重大政治取舍仍由你决定。','遇到需要取舍的事，先听清对谁有利、谁要等，再选办法。','随时调利率、排预算，决定国债、银行券和监管安排。持续失误会引发危机。'][i]}</p>
      <strong>${i===2?'打开经济面板':'进入国家治理'}　→</strong>`,'entry')).join('')}</div>
   </div><div class="edge">四年间不预排金融事件。年末可再续一年，接入 1033 年的政治选择。${button('files','读取旧档','link')}</div></div>`
}
function petition(){
  const story=g.pending==='Story'
  const props={
    Story:['秋天的拨款，先照顾谁？','第二次大选过后，各城都在等御前的决定。秋收将至，工人的家用和往来车船都需要钱。这道指令只管九月和十月。',[
      ['先保领薪家庭',[
        '请各城先把钱送到生活困难的人家。',
        '未来两个月，核实过的困难家庭可以先领钱，工场就少了临时加车的机会。要是商店里没有粮，拿到钱也买不到。',
        '两月可动用的机动款优先补助。另订备用运力为零。限核实缺口和实际库款。'][g.mode]],
      ['先保货路和开工',[
        '先替各城订妥运煤运粮的车船。',
        '未来两个月，有煤有粮的地方能尽早把货运来，工场有机会多开几个班。困难家庭要等别的帮助。产地若没有余粮，车船也得空跑。',
        '两月可动用的机动款优先订运力。额外到户补助为零。实到量受余粮和线路限制。'][g.mode]]]],
    Credit:['工场发不出足够的班','若照旧办理，周转吃紧的工场还会继续缩班。已发工钱和既有欠款照旧。',[
      ['先给工场喘息的时间','接下来半年让有生意的工场较容易借到钱。储户新存的钱利息也会少些。若银行自己缺现钱，订单仍旧接不下来。'],
      ['留住储户的钱','未来半年只小幅降低借钱的代价。新存款保留较多利息，工场恢复得慢。真要是没有订单，再便宜也难有新工。']]],
    Necessities:['粮食没送够，先把钱给谁？','按原安排分摊，最缺粮的城和手上没钱的家庭都还要等。财政部只动已经批下的机动款。',[
      ['多订车船，先把货运来','未来三个月多给承运人钱，工场和店铺优先拿到能运来的货。留给穷人家的钱更少。产地也没有余粮时，车船解决不了缺货。'],
      ['先帮手头没钱的家庭','未来三个月先给核实过的家庭补钱，临工能先买急需品。工场少了备用运力。店里没货，拿着钱也买不到。']]],
    Renewal:['拿新借的钱还旧账，借多久？','国库有一笔钱快到期了。原先打算借两年，这次可以借得久些，也可以早些还。借不够的部分仍得拿现钱还。',[
      ['借五年，晚些还','银行能多留些钱借给工场。国库晚些还本，以后每年要多付利息。'],
      ['只借半年，眼下利息少','半年后又得张罗还钱。银行借给国库的钱多了，工场就可能借不到。']]]
  }
  const [title,intro,answers]=props[g.pending]
  return `<section class="paper request"><div class="eyebrow">${story?'1033　/　必经政治选择':'中央政务会议　/　需要你决定'}</div><h1>${title}</h1><p>${intro}</p>
   <div class="two">${answers.map(([name,note],i)=>button('answer-'+i,`<b>${name}</b><p>${note}</p><strong>按此办理　→</strong>`,'entry')).join('')}</div>
   ${g.mode===1?details('查看财务条件',`<p>现行年率 ${pct(g.current.rate/10000)}，三个月内到期本金 ${wan(g.dueSoon)} 万，可用现金 ${wan(cur.freeCash)} 万。年度机动安排 ${g.current.year*3} 万，每月限 ${money(g.current.year*2500,0)} 洛朗。新安排仅对以后新签、未付的合格部分有效。</p>`,'detail'):''}</section>`
}
function outer(){
  if(g.pending!=='None')return petition()
  const headline=g.finished?(g.horizon===60?'四次年结已经办完':'这一段走到了年末'):g.mode===0?'各部照常办事':g.mode===1?'本月没有要你决定的事':'国家治理'
  const text=g.finished?(g.horizon===60?'可以从本月底续行一年，届时面对第二次大选后的政治取舍。':'这一年的回执和旧合同仍可查阅，也可从以前保留的记录继续。'):
    g.mode===0?'你可以直接推进。日常事务由各部照办，须亲自决定的事情会在这里停下。':
    g.mode===1?'照原安排推进。哪件事需要取舍，承办人会在来得及调整时呈报。':
    '已生效的政策继续执行。随时打开帝国银行看账、改拟下一期的安排。'
  const last=g.history.slice(11)
  return `<div class="paper hero outside"><div><div class="eyebrow">国家治理　/　${g.horizon===60?'常年经营':'正篇衔接年'}</div>
    <h1>${headline}</h1><p>${text}</p>
    ${g.warning&&g.mode!==0?`<p class="caution">${g.warning}</p>`:''}
    <div class="buttons">${!g.finished?button('to','走到下一项决定　→','primary'):g.horizon===60?button('extend','再走一年　→','primary'):button('files','查阅存档')}
    ${g.mode===2?button('go-desk','打开帝国银行'):''}</div></div>${landscape()}</div>
    <section class="paper">${sub('各地近况',stamp(cur.month)+' 来报')}
      <div class="tiles">${tile('铎林机械业临工',money(cur.hours)+' 天','本月人均工日')+
      tile('白榆当月工资',wan(cur.elm)+' 万','洛朗 · 全城各业')+
      tile('粮食尚缺',money(cur.unservedTons,0)+' 吨','本收成年供需差额')+
      tile('民生缺口',wan(cur.gap)+' 万','洛朗 · 缺货和缺钱合计')}</div>
      ${g.mandatoryDone?`<p class="note">御前已选${g.approvals.find(x=>x.kind===4).choice===0?'先保领薪家庭':'先保货路和开工'}。指令适用于九月和十月。</p>`:''}
    </section>
    ${g.finished?card('这几年各地怎样了',table(['年末','年内工日 · 万','年末物价指数','年末粮食缺口 · 吨','年末未付 · 万洛朗'],
      last.filter(q=>q.month%12===0&&q.month>12).map(q=>[stamp(q.month),wan(last.filter(r=>r.month>q.month-12&&r.month<=q.month).reduce((s,r)=>s+r.work,0)),money(q.cost),money(q.unservedTons,0),wan(q.payable)]))):''}`
}
function chart(){
  const fields={real:['实际产出',10000,'万洛朗'],cost:['物价指数',1,'1027 年 = 100'],work:['全国工日',10000,'万日'],
    freeCash:['可用现金',10000,'万洛朗'],principal:['公债本金',10000,'万洛朗'],elm:['白榆工资',10000,'万洛朗']}
  const [desc,unit,suffix]=fields[measure]
  const points=g.history.slice(-scale), values=points.map(q=>q[measure]/unit)
  const hi=Math.max(...values),lo=Math.min(...values)
  const pad=(hi-lo)*.08||Math.max(1,Math.abs(hi*.04))
  const high=hi+pad, low=lo-pad
  const x=i=>83+593*i/(values.length-1), y=v=>18+123*(high-v)/(high-low)
  const line=values.map((v,i)=>x(i).toFixed(2)+','+y(v).toFixed(2)).join(' ')
  const latest=values.at(-1), pre=values.at(-2)
  const labels=[0,Math.floor(points.length/2),points.length-1]
  return `<section class="paper figure">
   <div class="switches">${Object.entries(fields).map(([key,[label]])=>button('graph-'+key,label,'',key===measure?'aria-pressed="true"':'')).join('')}</div>
   <div class="split"><div><b class="digit">${money(latest)}</b>　<small>${suffix}　·　较上月 ${delta(latest-pre)}</small></div>
   ${select('scale',[12,24,48],scale,n=>'近 '+n+' 月','')}</div>
   <svg viewBox="0 0 702 181" role="img" aria-label="${desc}，${stamp(points[0].month)}至${stamp(cur.month)}">
    <defs><linearGradient id="fade" x1="0" y1="0" x2="0" y2="1"><stop stop-color="#347c6d" stop-opacity=".25"/><stop offset="1" stop-color="#347c6d" stop-opacity=".03"/></linearGradient></defs>
    ${seq(4,i=>`<path d="M80 ${18+i*41}H682" class="grid"/><text x="70" y="${22+i*41}" text-anchor="end">${money(high-i*(high-low)/3)}</text>`)}
    <polygon fill="url(#fade)" points="83,141 ${line} 676,141"/>
    <polyline points="${line}"/>
    ${points.map((q,i)=>`<circle cx="${x(i)}" cy="${y(values[i])}" r="${i===values.length-1?5:3}"><title>${stamp(q.month)}　${money(values[i])}</title></circle>`).join('')}
    ${labels.map((v,i)=>`<text x="${x(v)}" y="166" text-anchor="${['start','middle','end'][i]}">${stamp(points[v].month)}</text>`).join('')}</svg>
   ${details('核对逐月数值',table(['月份',desc+' · '+suffix,'环比增量'],points.map((q,i)=>[stamp(q.month),money(values[i]),i?delta(values[i]-values[i-1]):'—'])),'rawgraph')}</section>`
}
function number(tool,v,other=0){
  switch(tool){
    case 0:return pct(v/10000,1)
    case 1:return '运 '+v+' 份 · 补 '+other+' 份'
    case 2:return v+' 个月'
    case 3:return v*5+' 万'
    case 4:return v+'%'
    case 5:return v*3+' 万 / 年'
    case 6:return '偿还 '+v+'%'
    case 7:return v? '调出 '+v+'%':'不调剂'
  }
}
const asText=change=>number(change.tool,change.value,change.other)
const rowValue=(p,t)=>[p.rate,p.freight,p.term,p.notes,p.reserve,p.year,p.repay,0][t]
const present=t=>number(t,rowValue(g.current,t),g.current.relief)
function editing(t) {
  return g.draft.find(v=>v.tool===t)||g.queue.find(v=>v.request.tool===t&&v.lockedAfter>g.month)?.request||
    {tool:t,value:rowValue(g.current,t),other:t===1?g.current.relief:0}
}
function due(t){
  const cell=g.cells[t]
  return cell.available?first(cell.due)+(cell.due>g.horizon?' · 需续行':''):'已超经营期限'
}
const input=(tool,values,label,format=n=>number(tool,n))=>
  select('tool'+tool,values,editing(tool).value,format,label,g.cells[tool].available)
function editor(i){
  const a=g.activeTools,r=a.report
  let body=''
  if(i===0) {
    const rate=editing(0).value/10000
    body=`<div class="steps"><div class="split"><label for="tool0">拟定年率</label><span>现行 ${pct(g.current.rate/10000,1)}</span></div>
      <div>${button('rate-down','−','adjust','aria-label="下调 0.5 个百分点" '+disabled(editing(0).value>100))}
      <select id="tool0" aria-label="拟定年率">${options(range(100,800,50),editing(0).value,n=>number(0,n))}</select>
      ${button('rate-up','＋','adjust','aria-label="上调 0.5 个百分点" '+disabled(editing(0).value<800))}</div></div>
      <div class="read">${line('企业短期新约参考',pct(rate+.03))+line('存款新约参考',pct(Math.max(0,rate-.02)))}
      ${line('本月旧约付息',r?money(r.oldInterest)+' 洛朗':'待本期结账')}</div>
      <p>政策年率 1% 至 8%，每档 0.5 个百分点。新约须通过商业银行审查。已签三个月固定贷款沿原利率计息。</p>`
  }else if(i===1){
    const edit=editing(1), cap=a.nextCap
    body=`<p>每份 2,500 洛朗，下月最多 ${cap} 份。调高一项时先用余量，再挪另一项未签的份额。</p>
      ${input(1,range(0,cap),'预订运力',n=>n+' 份 · '+money(n*2500,0))}
      ${select('tool1b',range(0,cap),edit.other,n=>n+' 份 · '+money(n*2500,0),'到户补助')}
      <p>未用 ${Math.max(0,cap-edit.value-edit.other)} 份留在国库。补助以核实的实际缺口为限。</p>
      <h4>年度预算　·　${due(5)}</h4>
      ${input(5,[4,6,8],'机动款报请额')}
      <p>财政部十月汇总，十一月提交议会，必要时十二月修订。只有审议通过才能执行。</p>
      ${details('普通科目调剂',`<p>公共建设原批 55 万。每格调出原额 1% 转入邮运。本年累计上限 5%，仅一次支用。已经欠付或全国危机期间缓办。</p>
       ${select('tool7',range(0,a.transferAllowed),Math.min(a.transferAllowed,editing(7).value),n=>n? n+'% · '+money(n*5500,0):'本次不调','拟调出',a.transferAllowed>0)}
       <small>本年度已调 ${a.reserveUsed}%，本次最多 ${a.transferAllowed}%。</small>`,'shift')}`
  }else if(i===2){
    const target=editing(2).value
    body=`${input(2,[6,24,60],'新发与置换期限')+input(6,[0,25,50,75,100],'现款还本目标')}
      <div class="read">${line('最近到期批次',stamp(a.due))+line('该批本金',wan(a.scheduled)+' 万')+
        line('正常信用新券参考',pct(editing(0).value/10000+.01+(target===6?0:target===24?.005:.01)))}</div>
      <p>到期才交割。现金还本目标取决于当时库款。余下按实际认购置换，未售部分再找现款。短券集中在银行，长券利息较高。</p>
      ${button('go-ledger','查到期批次与实付 →','link')}`
  }else if(i===3){
    body=`${input(3,range(0,6),'在外流通目标')}
      <div class="read">${line('合格储备',wan(a.reserves)+' 万')+line('在外流通',wan(a.outstanding)+' 万')+
        line('储备可再覆盖',wan(a.convertibleRoom)+' 万')+line('本期贴现息',r?money(r.noteCost)+' 洛朗':'—')}</div>
      <p>${g.month<19?'发行法将于 1029 年 7 月 1 日生效。此前只能拟订。':'发行法已生效。'}季初按合格票据再贴现，须有四成储备。缩量须收得回周转款。国库不能动用这笔钱。</p>`
  }else{
    body=`${input(4,[15,17,19,22,25,27],'最低现金准备率')}
      <div class="read">${line('账上现金',wan(a.cash)+' 万')+line('按拟值应留',wan(a.deposits*editing(4).value/100)+' 万')+
        line('当下可用余量',wan(a.cash-a.deposits*editing(4).value/100)+' 万',a.cash<a.deposits*editing(4).value/100?'red':'')}</div>
      <p>季初复核，下一季才能再调。新增贷款另须满足 8% 的资本要求。提高准备率会限制新放款，现有存款和未到期贷款仍按原约保留。</p>`
  }
  return `<div class="inside"><div class="effect">最早生效　${due(policies[i][0])}</div>${body}</div>`
}
function tools(){
  const proposed=g.draft.length
  const scheduled=g.queue.filter(v=>v.due>g.month)
  return `<aside class="paper instruments">${sub('常设政策','未签草案不入账')}
    <div class="issue">${button('issue',proposed?'核对并签发 '+proposed+' 项':'沿用原安排','primary',disabled(proposed))}
      ${button('discard','撤回草案','',disabled(proposed))}</div>
    ${proposed?`<div class="draft">${g.draft.map(x=>line(labels[x.tool],asText(x))).join('')}</div>`:''}
    ${scheduled.length?`<div class="future"><h4>已登记　·　待生效</h4>
      ${scheduled.map(x=>`<div><span>${labels[x.request.tool]} · ${asText(x.request)}<small>${dueText(x)}</small></span>
        ${g.month<x.lockedAfter?`<span>${button('retrieve-'+x.request.tool,'取回','link')} ${button('recall-'+x.request.tool,'撤回','link')}</span>`:(g.votes.some(q=>q.due===x.due&&!q.granted)?'待复议':'已通过')}</div>`).join('')}</div>`:''}
    ${names.map((label,i)=>{
      const active=i===instrument
      return `<div class="instrument ${active?'chosen':''}">${button('tool-'+i,
        `<span>${label}</span><b>${present(policies[i][0])}</b><i aria-hidden="true">${active?'▾':'▸'}</i>`,'title','aria-expanded="'+active+'"')}
        ${active?editor(i):''}</div>`
    }).join('')}
    <small>未修改的政策自动延续。原操作可以在已登记的时限内撤回，已付款项不能追改。</small></aside>`
}
function dueText(x){
  const underReview=x.request.tool===5 && (g.month<x.lockedAfter||g.votes.some(v=>v.due===x.due&&!v.granted))
  return (underReview?'拟于 ':'')+first(x.due)+(x.due>g.horizon?' · 续行期':'')
}
const statusLabel={Clear:'常态',Warning:'预警',Local:'局部受阻',Coordination:'跨城协调',National:'全国危机',Recovering:'恢复期'}
function payrollTable(limit=g.month){
  const settled=g.history.filter(v=>v.month>12&&v.month<=limit)
  return settled.length?table(['结账月','政策年率','新贷报价','实际新放 · 万','旧约付息 · 洛朗','铎林工日','临工工资 · 洛朗'],
    settled.slice().reverse().map(v=>[stamp(v.month),pct(v.rate/10000,1),pct(v.rateOffered),wan(v.contracted),
       money(v.oldInterest),money(v.hours,3),money(v.contractPay)])):'<p>首次结账后可查逐月回执。</p>'
}
function overview(){
  const full=g.mode===2 && !g.finished && g.pending==='None'
  const prev=g.history.at(-2),ref=g.history.at(-13)
  const crisis=cur.progress==='National'
  const note=g.warning?`<div class="alert ${crisis?'urgent':''}"><b>${crisis?'全国危机':'办理提醒'}</b>
    <span>${g.warning}</span>${crisis&&full?button('assist','拟定恢复安排','primary'):''}</div>`:''
  const left=`<div class="stats paper"><div class="tiles">
      ${tile('实际产出 · 万洛朗',wan(cur.real),ref?'同比 '+delta((cur.real/ref.real-1)*100)+'%':'1027 年基期价格')+
      tile('物价指数',money(cur.cost),'较上月 '+delta(cur.cost-prev.cost))+
      tile('国库可用 · 万洛朗',wan(cur.freeCash),'专款另存 '+wan(cur.restricted)+' 万')+
      tile('公债本金 · 万洛朗',wan(cur.principal),'债限余量 '+wan(Math.max(0,cur.limit-cur.principal))+' 万')}</div></div>
      ${chart()}
      <div class="two">
      ${card('新旧合同',line('政策年率',pct(g.current.rate/10000))+
        line('本月企业新贷报价',cur.rateOffered==null?'待首月结算':pct(cur.rateOffered))+
        line('本月实际新放',cur.contracted==null?'—':money(cur.contracted))+
        line('旧约本月付息',cur.oldInterest==null?'—':money(cur.oldInterest))+
        line('周转贷款余额',money(cur.turnover)), '洛朗')}
      ${card('周转与开工',line('铎林机械业临工人均工日',money(cur.hours,3)+' 天')+
        line('该业临工工资',money(cur.contractPay)+' 洛朗')+
        line('白榆行业工资合计',wan(cur.elm)+' 万')+
        line('本月基本需要缺口',wan(cur.gap)+' 万')+
        line('全国工日损失',cur.lost==null?'—':pct(cur.lost)),statusLabel[cur.progress]||'本月')}</div>
      ${card('国库和到期款',`<div class="two"><div>
       ${line('本月经常实收',wan(cur.received))+line('本月实际支出',wan(cur.spending))+line('未付到期支出',wan(cur.payable),cur.payable?'red':'')}</div>
       <div>${line('三个月内到期本金',wan(g.dueSoon))+line('本月新借本金',cur.receipt==null?'—':wan(cur.receipt))+
       line('已到期未还本金',wan(cur.overdue||0),cur.overdue?'red':'')}</div></div>`,'万洛朗')}
      ${full?`<section class="paper">${details('利率与排班　·　逐月回单',payrollTable()+'<p>铎林两列只计机械业临工。工日按人均，工资按该业全体临工合计。</p>','loans')}</section>`:''}`
  const readonly=card('国家经济指标',`<p>这里可以回看已经结清的数字。</p>
    <div class="segments">${cur.sectors.map(v=>`<i style="width:${v/cur.real*100}%"></i>`).join('')}</div>
    ${cur.sectors.map((v,i)=>line(['农业','工业','服务'][i]+' · 实际增加值',wan(v)+' 万')).join('')}
    <div class="buttons">${button('go-ledger','看收支账册')}${button('go-outer','回到国家治理')}</div>`,'万洛朗')
  return `<div class="title-row"><h1>帝国银行</h1><span>二十城汇总　/　${stamp(cur.month)} 已结</span>
     ${g.mode===2&&!g.finished?button('go-ledger','调整历史与明细 →','link'):''}</div>
     ${note}<div class="layout"><div class="sections">${left}</div>${full?tools():readonly}</div>`
}
function periodPicker(){
  return `<div class="inline">${button('previous','‹','',disabled(book.month>12))}
    ${select('period',range(12,g.month).reverse(),book.month,stamp,'查阅')}
    ${button('next','›','',disabled(book.month<g.month))}${button('latest','最新')}</div>`
}
function cities(){
  const town=book.local[city],total=g.history[book.month-1]
  return `<div class="title-row"><h1>二十城</h1>${periodPicker()}</div>
   <section class="paper">
   <div class="split">${select('city',range(0,19),city,i=>book.local[i].name,'辖区')}
   <span>${town.name}占当月全国实际产出 ${pct(town.real/total.real)}</span></div>
   <div class="tiles">${tile('本月就业',money(town.jobs,0)+' 人','实际工日 '+money(town.workingDays,1))+
   tile('全城工资 · 万',wan(town.sectorPay),'销售 '+wan(town.retail)+' 万')+
   tile('物价指数',money(town.cost),'缺货 '+wan(town.missingGoods)+' 万')+
   tile('市库现金 · 万',wan(town.cash),'已缴中央 '+wan(town.taxesPaid)+' 万')}</div>
   <div class="note">实际产出按 1027 年价格计算，金额以洛朗计。实际工日含固定雇员。临工工资单列于行业工资之内。</div>
   ${table(['行业','就业人数','实际工日','实际增加值','行业工资','其中临工工资','交付 / 订单'],town.sectors.map(v=>[
     industries[v.branch],money(v.jobs,0),money(v.days,1),money(v.value),money(v.payroll),money(v.temporaryPay),v.orders?pct(v.delivered/v.orders):'—']))}
   </section>
   ${card('各城同月来报',table(['辖区','实际增加值','工资','缺货折价','缺钱未购','实收税费','实缴中央','市库债务'],book.local.map((q,i)=>[
    button('city-'+i,q.name,'link'),...[q.real,q.sectorPay,q.missingGoods,q.shortOfCash,q.newTaxes,q.taxesPaid,q.principal].map(v=>wan(v))])),'万洛朗')}`
}
function historySigned(t){
  if(!g.activeTools)return ''
  const history=g.activeTools.past.filter(x=>x.due<=t).reverse()
  if(!history.length)return ''
  return card('历次调整',table(['生效日','项目','执行安排','登记或审议月','当月铎林机械业临工工日'],
    history.map(d=>[first(d.due),labels[d.request.tool],asText(d.request),stamp(d.filed),money(g.history[d.due-1].hours,3)])),
    '截至所选月份')
}
function ledger(){
  const t=book.month, m=g.history[t-1], f=book.fiscal, r=book.credit
  const schedule=book.issued.map(x=>[stamp(x.starts||1),stamp(x.dueMonth),pct(x.annualRate),money(x.principal),money(x.bankHolds),
    x.dueMonth<=t?'已到期':(x.dueMonth-t)+' 个月'])
  const gross=`<div class="two">
    <div>${line('经常收入',money(m.received))+line('实付支出（含已付息）',money(m.spending))+
     line('本期应计息',money(m.interest))+line('尚欠支出',money(m.payable))}</div>
    <div>${line('月末现金合计',money(m.freeCash+m.restricted))+line('其中限定用途',money(m.restricted))+
      line('可支配现金',money(m.freeCash))+line('未用预算授权',money(m.budget))}</div>
    </div>`
  const cash=f?`<p class="note">期初 ${money(f.opening)} ＋ 实收 ${money(f.revenue)} ＋ 新借 ${money(f.borrowed)}
     − 实付 ${money(f.spending)} − 还本 ${money(f.paidPrincipal)} ＝ 期末 ${money(f.closing)} 洛朗。</p>`:''
  const annual=g.votes.filter(x=>x.decision<=t || (x.returned&&x.decision===t+1))
  const newDebt=f ? line('本月授信提款',money(f.creditDraw))+line('市场新发所得',money(f.issued))+
    line('旧债等额置换',money(f.rollovers))+line('现金还本',money(f.paidPrincipal))+
    line('实付利息',money(f.paidInterest))+line('已到期未偿本金',money(f.overdue),f.overdue?'red':''):''
  const participation=book.effective?.length?
    `<p class="note">本月生效　${book.effective.map(item=>labels[item.request.tool]+' '+asText(item.request)).join('　·　')}</p>`:''
  return `<div class="title-row"><h1>历史账册</h1>${periodPicker()}</div>
    ${participation}
    ${card('中央实收与实付',gross+cash,'洛朗')}
    <div class="two">${card('预算执行',f?
      line('年度预算授权',money(f.annualAuthority))+line('年内已占授权',money(f.annualUsed))+
      line('年度可安排机动款',money(f.votedEnvelope))+line('年内机动款实支',money(f.usedEnvelope))+
      line('本月预订运力',money(f.freight))+line('本月到户补助',money(f.grants))+
      line('本月另从建设调至邮运',money(f.transferred))+line('本年已调出',f.transferUsed+'% / 5%')+
      line('本月未承诺扩建暂缓',money(f.deferred))+line('待补授权的利息',money(f.carry)):
      '<p>上年已结清，次年机动款按现有授权办理。</p>','洛朗')}
    ${card('公债交割',line('未偿本金',money(m.principal))+line('法定上限',money(m.limit))+line('尚可提取授信',money(m.credit))+
      newDebt+'<small>置换只改债券批次，未获认购的本金须用现款偿还，否则仍列到期。</small>','洛朗')}</div>
    ${card('年度预算审议',annual.length?table(['执行年度','报请机动款','初审','获批机动款','依据'],annual.map(x=>{
      const interim=x.decision>t||x.granted==null
      return [stamp(x.due),x.requested*3+' 万',x.returned?'退回修订':'通过',interim?'仍在审议':x.granted*3+' 万',x.reason]
    })):'<p>尚未送审下一年度预算。十月材料收齐后，十一月由财政部呈交议会。</p>','财政部与议会')}
    ${card('公债批次',table(['起息月','到期月','固定年率','未偿本金','银行持有','剩余期限'],schedule)+
      (f?.renewal.length?table(['本月到期','实际置换','现款归还','原债未清','新约年率','新到期月'],f.renewal.map(x=>[
       money(x.due),money(x.issued),money(x.cash),money(x.unpaid),x.issued?pct(x.newRate):'—',x.issued?stamp(x.matures):'—'])):''),
      '洛朗 · 本金不计收入')}
    ${historySigned(t)}
    ${card('利率、贷款与铎林机械业',payrollTable(t)+
      '<p class="note">旧约付息仅计商业银行三个月周转贷款。铎林两列分别为机械业临工人均工日与该业全体临工工资。</p>','截至所选月份')}
    <div class="two">
    ${card('商业银行',line('现金',money(book.cash))+line('存款负债',money(book.deposits))+
      line('在贷本金',money(book.loans))+line('已认损失',money(book.impairment))+line('持有国债',money(book.bonds))+
      line('应还再贴现款',money(book.officialLoan))+line('净资产',money(book.capital))+
      (r?line('本月合格新放',money(r.approved))+line('本月新增损失',money(r.recognizedLoss)):''),
      '洛朗')}
    ${card('帝国银行与银行券',line('在外流通',money(book.outstanding))+line('合格储备',money(book.reserves))+
      (r?line('合格担保折后',money(r.collateral))+line('本月投放',money(r.printed))+line('本月收回',money(r.recalled))+
       line('当月贴现成本',money(r.noteCost)):'')+'<p>以合格商业票据再贴现。流通量与对应借款核对，不拨入国库。</p>','洛朗')}</div>
    ${card('未到期的企业周转贷款',book.paper.length?table(['签约月','到期月','本金','原合同年率'],book.paper.map(v=>[
      stamp(v.start),stamp(v.end),money(v.principal),pct(v.rate)])):'<p>本月没有未到期的周转贷款。</p>','洛朗')}
    ${card('年内与历年',table(['截至','实际增加值','累计实收','累计实付','年末或当月现金','未偿本金'],range(0,Math.floor((t-1)/12)).map(n=>{
       const rows=g.history.filter(x=>x.month>n*12&&x.month<=Math.min(t,n*12+12))
       const sum=key=>wan(rows.reduce((v,q)=>v+q[key],0))
       return [stamp(rows.at(-1).month),sum('real'),sum('received'),sum('spending'),wan(rows.at(-1).freeCash),wan(rows.at(-1).principal)]
    })),'万洛朗 · 现金为可用余额')}`
}
async function show(scroll=false){
  const focused=document.activeElement?.id
  const keep=scroll?[]:[...page.querySelectorAll('details[open][id]')].map(q=>q.id)
  toolbar()
  if(!g.active){page.innerHTML=cover();return}
  cur=g.history.at(-1)
  const place=tab, rev=data.version, selected=picked||g.month
  if(['ledger','cities'].includes(place)){
    const body=await query('book/'+selected+'?version='+rev)
    if(rev!==data.version||tab!==place||selected!==(picked||g.month))return
    book=body
  }
  page.innerHTML=({outer,desk:overview,cities,ledger})[place]()
  for(const id of keep){const el=document.getElementById(id);if(el)el.open=true}
  if(scroll)window.scrollTo(0,0)
  else if(focused)document.getElementById(focused)?.focus({preventScroll:true})
}
function change(tool,value,other=0){
  let pending=g.draft.filter(x=>x.tool!==tool)
  const queued=g.queue.find(x=>x.request.tool===tool&&x.lockedAfter>g.month)?.request
  if(value!==(queued?.value??rowValue(g.current,tool))||tool===1&&other!==(queued?.other??g.current.relief))
    pending.push({tool,value,other})
  if(pending.length)return send({act:'draft',changes:pending})
  if(g.draft.length)return send({act:'discard'})
  return show()
}
function act(action){
  const [id,key]=action.split('-')
  if(id==='auto'){
    if(autoplay)return pause()
    if(!busy){autoplay=true;toolbar();schedule()}
    return
  }
  if(busy)return
  if(['open','save','load','lower','files','reset','recall','retrieve','answer','assist','issue','extend','tool'].includes(id))pause()
  switch(id){
    case 'go':tab=key;return show(true)
    case 'open':return send({act:'open',value:+key})
    case 'back':return modal.close()
    case 'files':return files()
    case 'save':case 'load':{
      const command={act:id,value:+key}
      if(id==='save'&&!data.saves.find(s=>s.slot===+key))return send(command)
      return confirm(id==='save'?'覆盖这份手存？':'回到这份档案？',
        '<p>将按所选时点的余额、权限、承诺和拟案继续。其他手存保持原样。</p>',command)
    }
    case 'reset':return confirm('另起一份经营记录？','<p>开始新局会更新自动档。如要保留当前路径，请先手存。</p>',{act:'reset'})
    case 'lower':
      modal.innerHTML=`<h2 id="question">移交金融和预算</h2><p>确认后不能在本分支升档。未签草案与尚可撤回的专业调节交回部门。已通过的年度预算、已签合同、旧债和已经发生的损失保留。</p>
       <div class="buttons">${button('back','返回')}${g.mode===2?button('handoff-1','降为宏观调控'):''}${button('handoff-0','降为完全托管','primary')}</div>`
      modal.showModal();return
    case 'handoff':return send({act:'lower',value:+key})
    case 'step':case 'year':case 'to':{
      pause()
      return send({act:id==='step'?'tick':'until',value:id==='step'?1:id==='year'?12-(g.month%12):60})
    }
    case 'extend':return send({act:'extend'})
    case 'answer':return confirm('确认这项决定？','<p>本次指示只能签发一次，已经履行的部分不能追改。</p>',{act:'answer',value:+key},'确认决定')
    case 'graph':measure=key;return show()
    case 'rate':pause();return change(0,editing(0).value+(key==='down'?-50:50))
    case 'tool':instrument=instrument===+key?-1:+key;return show()
    case 'assist':{
      const values=[{tool:0,value:200},{tool:1,value:2,other:2},{tool:2,value:60},{tool:3,value:2},{tool:4,value:15}]
        .filter(x=>g.cells[x.tool].available)
      return confirm('另拟一份恢复安排？','<p>改拟年率 2%、准备率 15%、流通目标 10 万、五年新券。运力与补助各两份。超出本期的调节略过。仅替换草案，仍须签发，既有欠款和损失保留。</p>',
        {act:'draft',changes:values},'仅拟草案')
    }
    case 'discard':return send({act:'discard'})
    case 'issue':return confirm('核对拟发政策',g.draft.map(x=>line(labels[x.tool],asText(x)+'<small>'+due(x.tool)+'</small>')).join('')+
      '<p>月度政策按列明日期执行。年度额度须经财政部与议会。新安排不重算旧合同或本期收支。</p>',
      {act:'issue'},'签发')
    case 'retrieve':instrument=policies.findIndex(fields=>fields.includes(+key));return send({act:'retrieve',value:+key})
    case 'recall':return send({act:'recall',value:+key})
    case 'city':city=+key;return show(true)
    case 'previous':case 'next':case 'latest':
      picked=id==='latest'?0:book.month+(id==='next'?1:-1);return show()
  }
}
document.addEventListener('click',e=>{
  const node=e.target.closest('button')
  if(node?.dataset.act&&!node.disabled)Promise.resolve(act(node.dataset.act)).catch(trouble)
})
page.addEventListener('change',e=>{
  if(busy)return
  const id=e.target.id,v=+e.target.value
  if(id.startsWith('tool')){
    pause()
    if(id==='tool1'||id==='tool1b'){
      const cap=g.activeTools.nextCap, old=editing(1)
      change(1,id==='tool1'?v:Math.min(cap-v,old.value),id==='tool1b'?v:Math.min(cap-v,old.other))
    }else change(+id.slice(4),v)
    return
  }
  if(id==='period')picked=v
  if(id==='city')city=v
  if(id==='scale')scale=v
  show().catch(trouble)
})
document.addEventListener('keydown',e=>{
  if(e.key===' '&&!e.repeat&&!modal.open&&e.target===document.body&&g.active&&!g.finished&&g.pending==='None'){
    e.preventDefault();act('auto')
  }
})
document.addEventListener('visibilitychange',()=>{if(document.hidden&&autoplay)pause()})
query('view').then(result=>{
  data=result;g=result.state
  tab=g.mode===2&&g.pending==='None'?'desk':'outer'
  return show()
}).catch(trouble)
