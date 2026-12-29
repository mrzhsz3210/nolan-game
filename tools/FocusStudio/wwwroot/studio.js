import {draw} from './graph.js';
const $=s=>document.querySelector(s), el=id=>document.getElementById(id);
const esc=s=>String(s??'').replace(/[&<>"']/g,c=>({'&':'&amp;','<':'&lt;','>':'&gt;','"':'&quot;',"'":'&#39;'}[c]));
const clone=structuredClone, roles=['奥斯温','伊蕾娜','卡拉'], roots=['Writ','IHome','K01'];
const words=v=>[...new Set(v.trim().split(/[\s,，、]+/).filter(Boolean))];
const btn=(name,op,arg='',cls='',disabled=false)=>'<button class="'+cls+'" data-op="'+op+'" data-arg="'+esc(arg)+'" '+(disabled?'disabled':'')+'>'+esc(name)+'</button>';
const opts=(list,v)=>list.map(x=>'<option '+(x===v?'selected':'')+'>'+esc(x)+'</option>').join('');
const row=(...v)=>'<div class="row">'+v.join('')+'</div>', quiet=s=>'<div class="quiet">'+esc(s)+'</div>';
const token=location.hash.slice(1);
let doc,seed,version,home,role=roles[0],branch='',selected='',mode='设计',view='树图',tab='节点',filter='全部类型',sim=null,issues=[],orders=[],undo=[],redo=[],busy=false;
let change=0,written=0,timer,saving,tipTimer,checkTimer,activeEdit='',fault=false;
const byId=id=>doc.nodes.find(n=>n.id===id), current=()=>byId(selected);
const preview=()=>mode==='角色预览', testing=()=>mode!=='设计';
const status=id=>sim?.status[id]??{};
const cleanDoc=nodes=>({format:1,nodes,settings:{start:30,daily:1,upkeep:.01,cooldown:15},runs:{}});
function toast(s){clearTimeout(tipTimer);el('toast').hidden=false;el('toast').textContent=s;tipTimer=setTimeout(()=>el('toast').hidden=true,4300)}
async function api(path,body){
 const res=await fetch('/api/'+path,{method:body?'POST':'GET',headers:{'X-Studio':token,'Content-Type':'application/json'},body:body?JSON.stringify(body):undefined});
 const out=await res.json().catch(()=>({error:'请从本机启动器重新打开'}));
 if(!res.ok||out.error)throw Error(out.error||'请求未成功');
 return out;
}
function modal(title,html){
 $('#dialog strong').textContent=title;$('article').innerHTML=html;if(!el('dialog').open)el('dialog').showModal();$('article').scrollTop=0;
}
el('close').onclick=()=>el('dialog').close();
function history(){
 el('undo').disabled=testing()||!undo.length;el('redo').disabled=testing()||!redo.length;
}
function checkpoint(){undo.push(JSON.stringify(doc));if(undo.length>45)undo.shift();redo=[];history()}
function changed(){
 change++;el('saved').textContent='未保存';clearTimeout(timer);timer=setTimeout(save,850);
 clearTimeout(checkTimer);checkTimer=setTimeout(validate,380);
}
async function save(){
 while(saving)await saving;
 if(fault){toast('原稿读取异常，请先导出或导入可用的稿件');return}
 if(change===written&&written)return;
 const seq=change;el('saved').textContent='保存中…';
 saving=api('save',{version,doc}).then(r=>{
 version=r.version;written=seq;el('saved').textContent=seq===change?'已保存到本机':'未保存';
 }).catch(e=>{el('saved').textContent='保存失败';toast(e.message)}).finally(()=>saving=null);
 await saving;
}
window.onbeforeunload=e=>{if(change!==written){e.preventDefault();e.returnValue=''}};
function edit(fn,focus=false){checkpoint();fn();changed();render(focus)}
function back(forward=false){
 if(testing())return;
 let a=forward?redo:undo,b=forward?undo:redo;if(!a.length)return;
 b.push(JSON.stringify(doc));doc=JSON.parse(a.pop());changed();render(true);
}
el('undo').onclick=()=>back();el('redo').onclick=()=>back(true);el('save').onclick=save;
document.addEventListener('keydown',e=>{
 if(e.ctrlKey&&e.key.toLowerCase()==='s'){e.preventDefault();save()}
 if(e.ctrlKey&&!e.target.matches('input,textarea,select')&&['z','y'].includes(e.key)){e.preventDefault();back(e.key==='y'||e.shiftKey)}
});
async function validate(){
 const seq=change;
 try{const result=await api('check',{nodes:doc.nodes});if(seq===change){issues=result;const b=$('[data-op="check"]');if(b)b.textContent="结构检查  "+(issues.length?issues.length+" 项":"✓")}}
 catch(e){issues=[{id:'',reason:e.message,error:true}];asideFoot()}
}
function asideFoot(){
 el('asideFoot').innerHTML=preview()?'':btn('排期比较','pace')+btn('结构检查  '+(issues.length?issues.length+' 项':'✓'),'check')+
 (testing()?btn('试排日志','log'):btn('＋ 新建节点','add','','primary'));
}
function link(id,label){return btn(label||id+' '+(byId(id)?.title??'缺失'),'jump',id,'link')}
function select(id,focus=false){
 const n=byId(id);if(!n || preview()&&!status(id).visible)return;
 if(role!==n.tree||!visible().some(v=>v.id===id)){role=n.tree;branch='';filter='全部类型';el('search').value=''}
 selected=id;render(focus);el('body').scrollTop=0;
}
function jump(id){el('dialog').close();select(id,true)}
function setRole(name){
 role=name;branch='';mode='设计';view='树图';tab='节点';sim=null;filter='全部类型';el('search').value='';
 selected=roots[roles.indexOf(role)];orders=doc.runs[role]||[];render(true)
}
function list(){return doc.nodes.filter(n=>n.tree===role&&(!preview()||status(n.id).visible))}
function visible(){
 const term=el('search').value.toLowerCase().trim();
 return list().filter(n=>(!branch||branch===n.branch)&&(filter==='全部类型'||filter===n.kind||filter===status(n.id).label||filter==='含事件'&&n.groups?.length)&&
 (!term||(preview()?n.title+' '+(n.copy||''):JSON.stringify(n)).toLowerCase().includes(term)));
}
function sidebar(){
 const all=list(),bs=[...new Set(all.map(n=>n.branch))];
 if(branch&&!bs.includes(branch))branch='';
 el('roles').innerHTML=roles.map((r,i)=>btn(r+(i===1?' · 行政':' · 国策'),'role',r,role===r?'on':'')).join('');
 el('branches').innerHTML='<h3>分支目录</h3>'+['',...bs].map(b=>'<button data-op="branch" data-arg="'+esc(b)+'" class="'+(b===branch?'on':'')+'"><span>'+esc(b||'完整树')+'</span><small>'+all.filter(n=>!b||n.branch===b).length+'</small></button>').join('');
 asideFoot();
}
function graph(focus=false){
 const nodes=visible(),table=view==='清单';
 el('graph').hidden=table;el('sheet').hidden=!table;
 if(table){
 el('sheet').innerHTML='<table><thead><tr><th>编号</th><th>名称 / 分支</th><th>天数</th><th>全部 / 任选</th><th>剧情用途</th></tr></thead><tbody>'+nodes.map(n=>'<tr data-id="'+esc(n.id)+'" class="'+(n.id===selected?'chosen':'')+'"><td>'+esc(n.id)+'</td><td><b>'+esc(n.title)+'</b>'+quiet(n.branch)+'</td><td>'+n.days+'</td><td>'+esc(n.all.join(' + '))+quiet((n.any||[]).join(' / '))+'</td><td>'+esc(n.purpose)+'</td></tr>').join('')+'</tbody></table>';
 if(focus)$('#sheet tr.chosen')?.scrollIntoView({block:'center'});
 }else if(nodes.length){
 draw({nodes,selected,select:id=>select(id),move:(id,x,y)=>edit(()=>Object.assign(byId(id),{x,y})),
 connect:(from,to)=>{let n=byId(to);if(from===to||n.all.includes(from)||n.any?.includes(from))return toast('已有连线或指向自身');
 edit(()=>{n.all.push(from);selected=to;tab='关系'});toast('已增加必要前置，可在「关系」改为任选')},
 key:[role,branch,filter,mode,el('search').value].join('/'),readonly:testing(),focus,
 states:Object.fromEntries(nodes.map(n=>[n.id,testing()?status(n.id).label:issues.some(i=>i.id===n.id)?'待核':'']))});
 }else el('graph').innerHTML='<div class="notice">没有符合条件的节点。</div>';
 el('foot').innerHTML=preview()?'角色预览 · 仅显示已揭示节点':('<span>'+nodes.length+' 个节点 · '+nodes.reduce((a,n)=>a+(n.groups?.length||0),0)+' 组事件</span><span>'+(testing()?'独立试排 · 不写入正篇':'工期与效果均供试排 · 本机私稿')+'</span>');
}
function render(focus=false){
 history();sidebar();
 if(!visible().some(n=>n.id===selected))selected=visible()[0]?.id||'';
 el('bar').innerHTML=['设计','试排','角色预览'].map(name=>btn(name,'mode',name,mode===name?'on':'')).join('')+
 '<div class="spacer"></div>'+(preview()?'':'<select id="filter">'+opts(['全部类型','常规','亲办','部门','叙事','危机','强制','含事件',...(testing()?['可办','已办','在办','候办']:[])],filter)+'</select>'+btn(view==='清单'?'树图':'清单','view'))+btn('定位','center');
 if(el('filter'))el('filter').onchange=e=>{filter=e.target.value;render(true)};
 el('search').placeholder=preview()?'查找可见标题':'检索标题、编号、文案';
 el('runbar').hidden=!testing();
 if(testing())runbar();
 graph(focus);inspector();
}
el('search').oninput=()=>render(true);
function field(path,title,type='text',hint=''){
 let v=path.split('.').reduce((a,k)=>a?.[k],current())??'';
 const attrs=' data-path="'+path+'" placeholder="'+esc(hint)+'" ';
 if(type==='check')return '<label><input type="checkbox" '+attrs+(v?'checked':'')+'> '+esc(title)+'</label>';
 let control=Array.isArray(type)?'<select '+attrs+'>'+opts(type,v)+'</select>':
 typeof type==='number'?'<textarea rows="'+type+'" '+attrs+'>'+esc(v)+'</textarea>':
 '<input type="'+(type==='list'?'text':type)+'" data-type="'+type+'" '+attrs+' value="'+esc(Array.isArray(v)?v.join(' '):v)+'" '+(type==='number'?'step="any"':'')+'>';
 return '<label>'+esc(title)+control+'</label>';
}
function inspector(){
 const n=current(),panel=el('body'),scroll=panel.scrollTop;
 if(!n){el('intro').innerHTML='';el('tabs').innerHTML='';panel.innerHTML=testing()?promptHtml():quiet('在左侧选择分支');return}
 el('intro').innerHTML='<small>'+esc((preview()?'':n.id+'　/　')+n.branch)+'</small><h2>'+esc(n.title)+'</h2>';
 el('tabs').innerHTML=testing()?'':['节点','关系','文案','事件','数值'].map(t=>btn(t,'tab',t,t===tab?'on':'')).join('');
 if(testing()){panel.innerHTML=simulation(n);return}
 let html='',f=field;
 if(tab==='节点'){
 html=f('title','节点标题')+row(f('branch','所在分支'),f('kind','办理方式',['常规','亲办','部门','叙事','危机','强制']))+
 row(f('days','全速工期 · 日','number'),n.kind==='部门'?f('dept','承办部门'):f('date','最早启动','date'))+
 f('purpose','剧情用途 · 作者可见',4)+f('effect','完成效果说明',3)+quiet(n.source+' '+(n.sourceNote||''))+
 '<div class="line"></div>'+row(btn('复制节点','copy'),btn('移除节点','remove','','danger'),n.x!=null?btn('自动位置','auto'):'');
 }else if(tab==='关系'){
 const after=doc.nodes.filter(x=>[...x.all,...x.any||[],...x.altAll||[]].includes(n.id));
 html=quiet('每项用空格隔开。图上连线会添加必要前置。')+f('all','全部完成 · 编号','list')+n.all.map(x=>link(x)).join('')+
 f('any','任选一项 · 编号','list')+(n.any||[]).map(x=>link(x)).join('')+
 f('exclude','已完成任一项即排除 · 编号','list')+f('mutex','互斥组 · 正式受理时锁定')+f('facts','启动所需事实 · 全部具备','list')+f('show','揭示所需事实')+f('grant','完成写入的事实')+
 row(f('date','最早启动','date'),f('until','最晚启动','date'))+row(f('fixed','不可打断','check'),f('autoStart','自动接办','check'))+
 (role==='卡拉'?f('altAll','地下替代前置','list')+f('altDays','地下工期','number'):role==='奥斯温'?f('prologue','黄金年代收起','check'):'')+
 '<h3>直接后续</h3>'+after.map(x=>link(x.id)).join('');
 }else if(tab==='文案'){
 html=f('copy','国策正文 · 角色可读',6,'留空时只显示标题与效果')+f('finish','办结时的演出',5)+f('purpose','剧情用途 · 仅作者',4)+f('notes','修改笔记',3)+btn('阅读校样','proof');
 }else if(tab==='数值'){
 html=f('days','全速工期 · 日','number')+row(f('cost','受理扣点','number','0'),f('reward','完成得点','number','0'))+f('upkeep','每槽日耗 · 留空采用全局','number')+
 (role==='卡拉'?row(f('income','提高日收入','check'),f('storage','提高储量','check')):'')+
 quiet('卡拉国策只占时间。收入前三项分别加 0.05、0.03、0.02，储量只计前两项。部门任务不另计主持日耗。')+
 '<h3>整局试算</h3>'+btn('调整初值、日增与冷却','settings');
 }else html=events(n);
 panel.innerHTML=html;panel.scrollTop=scroll;
}
function events(n){
 return (n.groups?.length?btn('查看选项分支图','eventMap','','wide'):'')+quiet('按累计工作量依次提问。每组只选一个，回答会写入事实。优先序越小越先问，同序按受理次序。')+
 (n.groups||[]).map((g,i)=>{
 const p='groups.'+i+'.';
 return '<div class="event">'+row('<b>第 '+(i+1)+' 组</b>','<div class="spacer"></div>',btn('上移','up',i,'',!i),btn('移除组','delgroup',i))+
 row(field(p+'at','触发 %','number'),field(p+'priority','优先序','number','0'))+field(p+'body','事件正文',5)+
 g.options.map((o,j)=>{
 const k=p+'options.'+j+'.';
 return '<div class="option">'+field(k+'text','选项 '+(j+1),2)+field(k+'grant','选择后写入的事实')+
 '<details><summary>条件、代价与回文</summary>'+field(k+'need','需要全部事实')+field(k+'forbid','任一事实存在则禁用')+
 field(k+'cost','另付点数','number','0')+field(k+'result','答复后文案',3)+'</details>'+btn('移除选项','delopt',i+','+j,'link',g.options.length<=2)+'</div>'
 }).join('')+btn('＋ 添加选项','opt',i)+'</div>'
 }).join('')+btn('＋ 添加事件组','group','','primary',n.kind==='叙事')+btn('阅读校样','proof');
}
el('body').addEventListener('focusin',e=>{activeEdit=''});
el('body').addEventListener('input',e=>{
 let t=e.target,path=t.dataset.path;if(!path)return;
 if(activeEdit!==path){checkpoint();activeEdit=path}
 const keys=path.split('.'),last=keys.pop(),n=current(),o=keys.reduce((a,k)=>a[k],n);
 if(t.type==='number'&&t.value==='')delete o[last];
 else o[last]=t.type==='checkbox'?t.checked:t.type==='number'?Number(t.value):t.dataset.type==='list'?words(t.value):t.value;
 if(last==='altAll'&&!o[last].length)delete o[last];
 if(path==='kind'&&t.value==='叙事')n.days=0;
 if(path==='title')$('#intro h2').textContent=n.title;
 changed();
});
el('body').addEventListener('change',e=>{
 if(!e.target.dataset.path)return;
 if(e.target.dataset.path==='branch'&&branch)branch=current().branch;
 if(e.target.dataset.path==='branch')sidebar();
 if(['title','days','all','any','altAll','kind'].includes(e.target.dataset.path))graph();
 if(e.target.dataset.path==='kind')inspector();
});
function proof(n){
 modal(n.title,'<div class="paper">'+esc(n.copy||'〔待写国策正文〕')+'</div>'+quiet(n.purpose)+
 (n.groups||[]).map((g,i)=>'<h3>第 '+(i+1)+' 组 · '+g.at+'%</h3><div class="paper">'+esc(g.body)+'</div>'+g.options.map(o=>'<p>◇ '+esc(o.text)+'</p>'+quiet(o.result||o.grant)).join('')).join('')+
 '<h3>办结</h3><p>'+esc(n.finish||n.effect)+'</p>');
}
function runbar(){
 const s=sim,read=preview();
 let slots=Array.from({length:s.slots},(_,i)=>{
 const j=s.jobs.find(w=>w.slot===i&&status(w.id).label==='在办');
 return btn((role==='奥斯温'&&!s.crisis?['首槽','次槽'][i]:'第 '+(i+1)+' 槽')+'　'+(j?byId(j.id).title+(read?'':' · '+j.halfDays/2+'/'+j.duration+' 日'):'空闲'),j?'jump':'idle',j?.id,'slot',!j)
 }).join('');
 let time=read?s.day.slice(0,7):s.day;
 el('runbar').innerHTML=row('<b>'+esc(time)+'</b>',...([1,7,30,90].map(x=>btn('+'+x+'日','days',x,'',s.pending||s.ended))),
 read?'':btn('至日期','to'),read?'':btn('撤一步','prev','','',!orders.length),
 read?'':btn('试排工具','tools','','primary'))+row(slots)+
 row('<small>'+(role==='卡拉'?'行动点':'政治点')+' '+s.points.toFixed(2)+(role==='卡拉'?' / '+s.cap:'')+'　日增 '+s.income.toFixed(2)+'</small>',
 role==='奥斯温'&&s.slots===2?btn('调换主次','swap','','',s.cooldown>0):'',
 s.canReconsider?btn('重新考虑','reconsider'):'',
 s.queue.length?btn('候办 '+s.queue.length,'queueList'):'',
 s.jobs.some(w=>w.slot<0||status(w.id).label==='暂停')?btn('部门与暂停','jobs'):'',
 s.ended?'<b>本篇结束</b>':s.ending?'<b>终局接续</b>':s.crisis?'<b>危机接管</b>':s.winter?'<b>地下时期</b>':'',
 !read&&s.reminder?'<span class="danger">'+esc(s.reminder)+'</span>':'');
}
function promptHtml(){
 const p=sim?.pending;if(!p)return '';
 let n=byId(p.id),g=n.groups[p.group];
 return '<div class="event"><b>'+esc(n.title)+'</b><div class="paper">'+esc(p.body)+'</div><div class="stack">'+p.allowed.map(i=>btn(g.options[i].text+(g.options[i].cost?'　−'+g.options[i].cost:''),'answer',i,'wrap')).join('')+'</div>'+
 (!p.allowed.length?'当前没有可选答复，请检查选项条件。':'')+'</div>';
}
function simulation(n){
 const s=status(n.id),read=preview(),a=sim.answers[n.id]||sim.jobs.find(j=>j.id===n.id)?.answers||[];
 return promptHtml()+'<p><span class="tag">'+esc(s.label)+'</span> '+esc(read?'':s.reason)+'</p>'+
 (n.copy?'<div class="paper">'+esc(n.copy)+'</div>':'')+
 (read?'':'<h3>剧情用途</h3><p>'+esc(n.purpose)+'</p>')+
 '<h3>效果</h3><p>'+esc(n.effect)+'</p>'+
 (s.label==='已办'&&n.finish?'<div class="paper">'+esc(n.finish)+'</div>':'')+
 row(s.canStart?btn(n.id==='K32'?'亲自执行 · 不可撤销':'立即办理','start',n.id,'primary'):'',
 s.canQueue?btn('加入计划','queue',n.id):'',s.canCancel?btn('取消并清零','cancel',n.id):'',
 s.label==='候办'?btn('撤回计划','drop',n.id):'')+
 (!read&&s.reason==='没有空槽'&&(n.kind==='强制'||n.id==='K09'||role==='伊蕾娜'&&n.kind==='亲办')?btn('紧急让路','insertList',n.id):'')+
 ((n.groups||[]).length?'<h3>事件记录</h3>'+(read?'':btn('查看选项分支图','eventMap')):'')+(n.groups||[]).map((g,i)=>'<div class="line">'+
 (a[i]!=null?'<b>✓ '+esc(g.options[a[i]].text)+'</b><p>'+esc(g.options[a[i]].result)+'</p>':read?'待决定':quiet(g.at+'% · '+g.body))+'</div>').join('')+
 (!read?'<h3>本项记录</h3>'+sim.log.filter(x=>x.id===n.id).map(x=>quiet(x.day+'　'+x.text)).join(''):'');
}
function packet(extra={}){return {tree:role,nodes:doc.nodes.filter(n=>n.tree===role),settings:doc.settings,orders,...extra}}
async function run(next=orders,target=mode,focus=false){
 if(busy)return;
 busy=true;
 try{
 const s=await api('run',packet({orders:next}));
 if(next!==orders){orders=next;doc.runs[role]=orders;changed()}
 sim=s;mode=target;
 if(target==='角色预览'&&focus){filter='全部类型';view='树图';el('search').value=''}
 if(s.pending){selected=s.pending.id;branch='';filter='全部类型';el('search').value='';focus=true}
 render(focus);el('body').scrollTop=0;
 }catch(e){
 modal('试排未执行','<p>'+esc(e.message)+'</p>'+quiet('改过节点后，旧操作可能不再适用。可以保留稿件并从元旦重排。')+btn('从头试排','reset')+btn('回到设计','mode','设计'));
 }finally{busy=false}
}
function act(op,id='',value=0,target=''){return run([...orders,{op,id,value,target}])}
function tools(){
 const rs=role==='卡拉'?['成立','受限','地下','再议','终局','大会']:role==='奥斯温'?['途中','开局','修宪','两令','北进','取缔']:['开局','交接'];
 let keys=new Set(['完全收权','首年核查','危机承办授权','地下','退位交接'].filter(x=>role==='卡拉'?['地下','退位交接'].includes(x):x!=='地下'));
 const collect=x=>words(x||'').forEach(y=>keys.add(y));
 for(let n of list()){
 n.facts.forEach(x=>keys.add(x));collect(n.show);
 for(let g of n.groups||[])for(let o of g.options){collect(o.need);collect(o.forbid)}
 }
 modal('试排工具 · '+role,'<h3>载入可回退的试排</h3>'+quiet('替换本篇试排，保留设计稿。示例会按当前工期重走，关键日期赶不上会报告。')+
 row(...rs.map(r=>btn(({开局:role==='奥斯温'?'铁路与监察同日办完':'白榆上门',途中:'铁路第一问',修宪:'设相修宪第一问',两令:'两令冲突与被迫退位',北进:'北进与主动退位',取缔:'取缔后三条路',交接:'打开第三主持槽',再议:'暂缓后再议',成立:'成立大会第一问',受限:'受限过冬',地下:'地下过冬',终局:'执行前的选择',大会:'十月大会'})[r],'example',r)))+
 '<h3>外部事实</h3>'+quiet('仅供作者模拟其他系统与历史。下方选中后加入，点击已加入的事实可移除。实际完成和已答选项另有记录。')+
 row('<input id="fact" style="flex:1" list="factlist" placeholder="输入或选择一项事实"><datalist id="factlist">'+opts([...keys].filter(x=>x!=='赞成立即行动'&&x!=='已执行').sort())+'</datalist>',btn('加入','fact'))+
 sim.external.map(k=>btn(k+' ×','unfact',k,'wrap')).join('')+
 '<h3>接管及复核</h3>'+row(btn(sim.crisis?'退出危机':'危机接管','crisis'),btn('完整日志','log'),btn('导出试排','exportRun'),btn('清空本篇试排','reset','','danger'),role==='卡拉'&&doc.beforeEnding?btn('载入行动前副本','fork'):'')+
 '<details><summary>已写入的事实</summary>'+esc(sim.facts.join('　'))+'</details>');
}
function download(name,data){
 const link=document.createElement('a');link.download=name;
 link.href=URL.createObjectURL(new Blob([typeof data==='string'?data:JSON.stringify(data,null,2)],{type:'application/octet-stream'}));
 link.click();setTimeout(()=>URL.revokeObjectURL(link.href),5000)
}
function files(){
 modal('本机稿件','<p>当前稿件与最近 25 次轮换备份位于</p><p>'+esc(home)+'</p>'+
 row(btn('导出完整 JSON','export','','primary'),btn('导入 JSON','import'),btn('导出全篇文案','text'),btn('对照修改','changes'),btn('备份','backups'))+
 '<h3>底稿</h3>'+quiet('私人修改仅写入本机。导入或恢复前请先导出需要保留的稿件。')+
 row(btn('恢复三篇样稿','restore'),btn('保存并退出服务','quit')));
}
el('files').onclick=files;
el('help').onclick=()=>modal('国策与文案编辑室',`<h3>一　选一段来改</h3>
<p>先选角色和分支，滚轮缩放，拖空白平移，点卡片阅读。想逐行核对可切换清单。节点标题可改，编号用于连线与排期，创建后保持稳定。</p>
<h3>二　接线和写文案</h3><p>树图点「连线」，依次点前置与目标。右侧「关系」里用空格分隔编号。需要 A 以及 B、C 中任一个时，把 A 写进全部，把 B C 写进任选。用事实表示批复、交付和材料送达。互斥组在正式受理时锁定。</p>
<p>剧情用途留给作者。角色正文和办结演出写在「文案」，每次提问在「事件」单独成组。选项写入的事实可给后续问题使用。结构检查会列出循环、矛盾和无效工期。</p>
<h3>三　试一次</h3><p>点「试排」再点「试排工具」，可选预设排期或输入外部事实。从 1028 年元旦起逐日推演，遇到问题就停。候办按序跳过暂不符合的项目，亲办与事件项手动开始。角色预览隐藏作者字段和精确进度。试排记录随稿保存，修改规则后可从头再试。</p>
<p>这是一份独立样稿。政治反制与亲署裁定、实际经济、法律及跨篇送达仍靠外部事实。未填写的国策正文留空，剧情用途不会替代正文。退出时从「稿件」关闭本机服务。</p>`);
el('import').onchange=async e=>{
 const file=e.target.files[0];if(!file)return;e.target.value='';
 try{
 const d=JSON.parse((await file.text()).replace(/^\uFEFF/,''));
 if(d.format!==1||!Array.isArray(d.nodes)||!d.nodes.length||d.nodes.length>4000||!d.settings||!d.runs)throw Error('请选本编辑室导出的完整稿件');
 if(!roles.every(t=>d.nodes.some(n=>n.tree===t))||!d.nodes.every(n=>Array.isArray(n.all)&&Array.isArray(n.facts)&&Number.isInteger(n.days)))throw Error('缺少必要数据');
 const check=await api('check',{nodes:d.nodes});
 if(check.some(i=>i.error))throw Error('请先修正 '+check.find(i=>i.error).reason);
 if(confirm('用导入稿替换当前工作稿？')){checkpoint();doc=d;fault=false;changed();setRole(role)}
 }catch(e){toast(e.message)}
};
function settings(){
 const labels={start:'初始点数',daily:'每日基础增长',upkeep:'每槽日耗',cooldown:'换位冷却 · 日'};
 modal('试算参数',Object.entries(labels).map(([k,name])=>'<label>'+name+'<input id="s-'+k+'" type="number" min="0" step="any" value="'+esc(doc.settings[k])+'"></label>').join('')+btn('应用','apply','','primary'));
}
function newNode(copy){
 let id=prompt('填写唯一编号，可用汉字、字母、数字、横线或下划线');if(!id)return;
 if(!/^[\p{L}\p{N}_-]{1,72}$/u.test(id)||byId(id)||['constructor','prototype','__proto__'].includes(id))return toast('编号无效或已存在');
 let n=copy?clone(current()):{tree:role,branch:branch||current()?.branch||'新增分支',kind:'常规',all:[],facts:[],title:'新国策',days:28,purpose:'',effect:'',source:'个人试稿'};
 if(copy){n.title+=' · 副本';delete n.x;delete n.y}
 n.id=id;
 edit(()=>{doc.nodes.push(n);selected=id;filter='全部类型';tab='节点';el('search').value=''},true);
}
async function dispatch(op,arg){
 const n=current(),i=Number(arg);
 switch(op){
 case 'role':setRole(arg);break;
 case 'mode':
 if(arg==='设计'){mode=arg;sim=null;filter='全部类型';render(true)}
 else {orders=doc.runs[role]||[];await run(orders,arg,true)}break;
 case 'tab':tab=arg;inspector();el('body').scrollTop=0;break;
 case 'branch':branch=arg;filter='全部类型';el('search').value='';render(true);break;
 case 'center':render(true);break;
 case 'view':view=view==='清单'?'树图':'清单';graph(true);break;
 case 'jump':jump(arg);break;
 case 'add':case 'copy':newNode(op==='copy');break;
 case 'remove':
 if(doc.nodes.filter(a=>a.tree===role).length<2)return toast('请保留至少一项');
 if(confirm('从个人稿移除 '+n.title+' 及其连线？可用撤销恢复。'))edit(()=>{
 doc.nodes=doc.nodes.filter(a=>a!==n);for(let a of doc.nodes)for(let k of ['all','any','altAll','exclude'])if(a[k])a[k]=a[k].filter(id=>id!==n.id);
 },true);break;
 case 'auto':edit(()=>{delete n.x;delete n.y},true);break;
 case 'pace':await pace();break;
 case 'paceExport':download(role+'-排期比较.json',el('dialog').pace);break;
 case 'eventMap':modal(n.title+' · 组内互斥，组间依次作答',eventMap(n));break;
 case 'goGroup':if(!testing()){$('#body [data-path="groups.'+i+'.body"]')?.focus()}break;
 case 'proof':proof(n);break;
 case 'group':{
 let at=Math.floor(((n.groups?.at(-1)?.at||0)+100)/2);
 if(at<=(n.groups?.at(-1)?.at||0))return toast('请先调低最后一组的触发百分比');
 edit(()=>{(n.groups??=[]).push({at,body:'',options:[{text:''},{text:''}]})});el('body').scrollTop=el('body').scrollHeight;break}
 case 'opt':edit(()=>n.groups[i].options.push({text:''}));break;
 case 'up':edit(()=>{const gs=n.groups,ts=gs.map(g=>g.at);[gs[i-1],gs[i]]=[gs[i],gs[i-1]];gs.forEach((g,j)=>g.at=ts[j])});break;
 case 'delgroup':if(confirm('移除整组事件及选项？'))edit(()=>n.groups.splice(i,1));break;
 case 'delopt':{const [g,j]=arg.split(',');edit(()=>n.groups[g].options.splice(+j,1));break}
 case 'check':await validate();modal('结构检查 · 三篇共 '+doc.nodes.length+' 项',issues.length?issues.map(it=>'<div class="line">'+link(it.id)+' '+esc(it.reason)+'</div>').join(''):'<p class="ok">编号、引用、必要路径、工期和事件组检查通过。</p>'+quiet('外部事实的来源、历史窗口和全部选项组合仍需试排。'));break;
 case 'settings':settings();break;
 case 'apply':{
 const v=Object.fromEntries(['start','daily','upkeep','cooldown'].map(k=>[k,el('s-'+k).valueAsNumber]));
 if(!Number.isInteger(v.cooldown)||!Object.values(v).every(x=>Number.isFinite(x)&&x>=0))throw Error('参数不能为负，冷却须填整数');
 edit(()=>doc.settings=v);break}
 case 'days':await act('days','',i);break;
 case 'to':{
 const date=prompt('试排至哪天？例如 1028-06-18，遇到必答事件或首次期限提醒会暂停。',sim.day);if(!date)break;
 const diff=(Date.parse(date)-Date.parse(sim.day))/86400000;
 if(!Number.isInteger(diff)||diff<1)throw Error('请输入有效的未来日期');await act('days','',diff);break}
 case 'prev':await run(orders.slice(0,-1));break;
 case 'fork':if(confirm('另从行动前的作者副本试排？'))await run(clone(doc.beforeEnding));break;
 case 'reset':if(!orders.length||confirm('从元旦重新试排？保留设计稿。'))await run([],testing()?mode:'试排',true);break;
 case 'reconsider':modal('组织里的分歧','<p>局势已经变了。此前的谈话仍然算数，你也可以重新考虑是否立即行动。现在表态只会开放一项新的选择。</p>'+row(btn('保留原决定','think','0'),btn('赞成立即行动','think','1')));break;
 case 'think':await act('reconsider','',i);if(i===1)select('K32',true);break;
 case 'answer':await act('answer',sim.pending.id,i);break;
 case 'start':
 if(arg==='K32'){
 if(confirm('执行后将放弃原有全国联合计划，进入不可撤销的剧情。仍要亲自执行？')){
 doc.beforeEnding=clone(orders);await act('execute',arg)}
 }else await act('start',arg);break;
 case 'cancel':if(confirm('清零当前进度？'))await act('cancel',arg);break;
 case 'swap':case 'queue':case 'top':case 'drop':await act(op,arg);break;
 case 'queueList':modal('候办顺序',sim.queue.map(id=>row(link(id),btn('置顶','top',id),btn('撤回','drop',id))).join(''));break;
 case 'jobs':modal('部门与暂停事项',sim.jobs.map(w=>row(link(w.id,byId(w.id).title),esc(byId(w.id).dept||''),esc(status(w.id).label))).join(''));break;
 case 'insertList':modal('选择暂缓事项',sim.jobs.filter(w=>w.slot>=0&&!byId(w.id).fixed&&status(w.id).label==='在办').map(w=>btn(byId(w.id).title,'insert',w.id)).join(''));break;
 case 'insert':await act('insert',n.id,0,arg);break;
 case 'tools':tools();break;
 case 'fact':case 'unfact':{let fact=arg||el('fact').value.trim();if(fact)await act('fact',fact,op==='fact'?1:0);break}
 case 'crisis':await act('crisis','',sim.crisis?0:1);break;
 case 'example':if(!orders.length||confirm('载入排期示例，替换本篇试排记录？'))await run(await api('example',packet({route:arg})),mode,true);break;
 case 'log':modal('试排日志 · '+sim.day,sim.log.slice().reverse().map(l=>'<div class="line">'+esc(l.day)+' '+(l.id?link(l.id,l.id):'')+esc(l.text)+'</div>').join(''));break;
 case 'exportRun':download(role+'试排.json',{orders,sim});break;
 case 'backups':{
 const items=await api('backups');
 modal('本机备份',items.length?items.map(x=>row('<span>'+esc(x.time)+'</span>','<div class="spacer"></div>',btn('另存','getbackup',x.index),btn('恢复','usebackup',x.index))).join(''):'保存第二次时会备份上一份稿件。');break}
 case 'usebackup':case 'getbackup':{
 const d=await api('backup/'+i);
 if(op==='getbackup')download('国策备份-'+i+'.json',d);
 else if(confirm('恢复这份本机稿件？当前稿件将在下次保存时备份。')){checkpoint();doc=d;fault=false;changed();setRole(role)}
 break}
 case 'changes':changes();break;
 case 'revert':{
 if(!confirm('还原此节点的底稿？其他节点上的连线请另行核对。'))break;
 const orig=clone(seed.find(x=>x.id===arg));if(!orig)break;
 checkpoint();const pos=doc.nodes.findIndex(x=>x.id===arg);if(pos>=0)doc.nodes[pos]=orig;else doc.nodes.push(orig);
 changed();setRole(orig.tree);jump(arg);break}
 case 'export':download('道阻且长-国策私稿.json',doc);break;
 case 'import':el('import').click();break;
 case 'restore':if(confirm('用三篇样稿覆盖当前工作稿？')){checkpoint();fault=false;doc=cleanDoc(clone(seed));changed();setRole(role)}break;
 case 'text':download(role+'-国策文案.md',doc.nodes.filter(x=>x.tree===role).map(x=>
 '# '+x.id+'　'+x.title+'\n\n'+x.branch+' · '+x.days+' 日\n\n剧情用途　'+x.purpose+'\n\n'+(x.copy||'〔待写〕')+'\n\n'+
 (x.groups||[]).map(g=>'## '+g.body+'\n\n'+g.options.map(y=>'- '+y.text+'　'+(y.result||'')).join('\n')).join('\n\n')+'\n\n'+(x.finish||'')+'\n\n效果　'+x.effect).join('\n\n'));break;
 case 'quit':await save();if(change!==written)return;await api('quit',{});document.body.textContent='本机服务已关闭，可以关闭此页。';break;
 }
}
document.addEventListener('click',async e=>{
 let b=e.target.closest('[data-op]'),tr=e.target.closest('tr[data-id]');if(busy)return;
 if(tr){select(tr.dataset.id);return}
 if(!b)return;
 try{
 if(b.closest('dialog'))el('dialog').close();
 await dispatch(b.dataset.op,b.dataset.arg||'')
 }catch(e){if(el('dialog').open)el('dialog').close();toast(e.message)}
});
try{
 let data=await api('load');({seed,home,version}=data);
 try{doc=data.raw?JSON.parse(data.raw):cleanDoc(clone(seed));if(doc.format!==1||!doc.nodes.length)throw Error()}
 catch{fault=true;doc=cleanDoc(clone(seed));toast('私人稿件异常，已保护原文件。请从备份导入。')}
 el('saved').textContent=fault?'原稿受保护':data.raw?'本机私稿':'内置试排稿';
 setRole(doc.nodes.some(n=>n.tree===roles[0])?roles[0]:'卡拉');validate();
}catch(e){document.body.textContent='打开失败，请重新启动编辑器。'+e.message}
async function pace(){
 modal('排期比较 · '+role,quiet('正在按当前稿件逐日计算四种安排…'));
 const data=await api('pacing',packet());
 if(!el('dialog').open)return;
 const max=Math.max(1,...data.rows.flatMap(r=>r.outputs));
 modal('排期比较 · '+role,'<p>每个时点已办完的常驻主项</p>'+
 '<table class="pace"><thead><tr><th>接办方式</th>'+data.dates.map(x=>'<th>'+esc(x.slice(0,7))+'</th>').join('')+'</tr></thead><tbody>'+
 data.rows.map(r=>'<tr><td>'+(r.shortFirst?'短项优先':r.rest?'留 '+r.rest+' 日':'均衡')+'</td>'+
 r.outputs.map(x=>'<td>'+x+'<div style="width:'+x/max*100+'%"></div></td>').join('')+'</tr>').join('')+'</tbody></table>'+
 '<h3>读数条件</h3><p>'+({奥斯温:'从铁路和监察同日办完的例子接着走，首槽全速、次槽半速。含开局已办的常驻事项。未另扣政治改革、危机与交接时间。',伊蕾娜:'接续白榆上门示例。部门独立排程，表内只计六项事业的个人主持。没有预设御前批复、失权和危机，前期是较宽松的上界。',卡拉:'从成立会议继续，按受限路线保留 K15 至 K29 的主线时段。只数建党后五条发展线。未占用可选危机接管的两槽。'})[role]+'</p>'+
 quiet('每七日尝试安排常驻事项。均衡优先安排已投入天数较少的方向，另两行在办结后预留空档。短项优先只看工期。事件取当下第一个可行答复，未取得的外部实绩不会凭空发生。模拟不修改稿件与试排。')+
 '<h3>核对停滞</h3>'+quiet('均衡样本最后还有 '+data.rows[0].unresolved+' 项未完成且列有外部条件。请检查条件和后续是否仍有来源。')+
 btn('导出比较数据','paceExport'));
 el('dialog').pace=data;
}
function eventMap(n){
 const ans=sim?.answers[n.id]||sim?.jobs.find(j=>j.id===n.id)?.answers||[];
 return '<section class="eventmap"><div class="master">'+esc(n.title)+'</div>'+
 (n.groups||[]).map((g,i)=>'<div class="step"><div class="gate">第 '+(i+1)+' 组 · '+(testing()?ans[i]!=null?'已决定':'待决定':esc(g.at)+'%')+'</div><p>'+esc(g.body)+'</p><div class="choices">'+
 g.options.map((o,j)=>'<button class="'+(ans[i]===j?'on':ans[i]!=null?'muted':'')+'" data-op="goGroup" data-arg="'+i+'">'+esc(o.text)+
 (o.grant&&!testing()?'<small>'+esc(o.grant)+'</small>':'')+'</button>').join('')+'</div></div>').join('')+
 '<div class="master">办结 · '+esc(n.effect)+'</div></section>';
}
function changes(){
 const base=new Map(seed.map(n=>[n.id,n])), mine=new Map(doc.nodes.map(n=>[n.id,n]));
 const edits=[];
 const captions={copy:'正文',title:'标题',purpose:'剧情用途',finish:'收尾',kind:'类型',effect:'效果',facts:'所需事实',all:'必要前置',any:'任选前置',groups:'事件',days:'天数',branch:'分支',date:'开始',until:'截止',grant:'事实写入',cost:'费用',x:'横坐标',y:'纵坐标',show:'显示条件',notes:'个人笔记'};
 for(const [id,n] of mine){
 const orig=base.get(id);
 if(!orig){edits.push(row(link(id),'新增'));continue}
 const keys=[...new Set([...Object.keys(orig),...Object.keys(n)])].filter(k=>JSON.stringify(orig[k])!==JSON.stringify(n[k]));
 if(!keys.length)continue;
 edits.push('<div class="line">'+row(link(id),btn('还原此项','revert',id))+
 keys.map(k=>'<details><summary>'+esc(captions[k]||k)+'</summary><p>底稿　'+esc(JSON.stringify(orig[k])??'未填')+'</p><p>现稿　'+esc(JSON.stringify(n[k])??'未填')+'</p></details>').join('')+'</div>');
 }
 for(const [id,n] of base)if(!mine.has(id))edits.push(row('已移除 '+esc(n.title),btn('恢复此项','revert',id)));
 modal('与内置样稿对照 · '+edits.length+' 项',edits.join('')||'<p>三篇节点都与样稿一致。仅操作试排不会改变节点。</p>');
}
