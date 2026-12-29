"use strict";
const page = document.querySelector('#letter');
const money = x => x.toLocaleString('zh-CN', { minimumFractionDigits: 2, maximumFractionDigits: 2 });
const mark = document.querySelector('#alert');
let ticket;
async function read(change) {
  try {
    const response = await fetch(change == null ? 'view' : 'act', change == null ? {} : {
      method: 'POST', headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify({ version: ticket, order: { act:'reply', a:change } })
    });
    if (response.status === 409) return read();
    if (!response.ok) throw Error();
    const { version, letter:l } = await response.json();
    ticket = version;
    const title = { office: '给白榆的复函', union: '工场来信', home: '今天的工资袋' }[l.role];
    document.title = l.recipient + ' · ' + title;
    const date = l.settled ? '十月一日　补交回执' : '九月三十日　午后';
    const reply = ['随原单逐户核对', '请各工场汇总签收单'];
    const method = ['先兑付储户', '先结工资', '先结商户营业款'][l.direction];
    const kind = l.role === 'office' ? `
      <p>御前已批，${method}。两行共应付 ${money(l.total)} 洛朗，现有 ${money(l.awaiting)} 洛朗待付。</p>
      <p class="annotation">${l.canAnswer ? '市政机关等你的复函。可以改用另一种核对办法，已批的顺位与付款照旧。' : '复函已经寄出。'} </p>
      <h3>${l.canAnswer ? '你准备如何核对？' : '执行记录'}</h3>
      ${l.canAnswer ? reply.map((t,i) => `<button data-reply="${i}" aria-pressed="${l.reply === i}" ${l.reply === i ? 'disabled':''}>${l.reply === i ? '现行 · ' : ''}${t}</button>`).join(' ') : `<strong>${reply[l.reply]}</strong>`}
      <p>${l.reply === 0 ? '把未签收的名单逐户送到办事处。' : '请领班将未收足工钱的人数另栏填写。'}</p>` :
      `<p>${l.role === 'union' ? '只收到经甲行发薪的一批工场来信。共 '+l.workers+' 张工资单，其他人的情况还不清楚。' :
        '工场的账上写着 '+money(l.due)+' 洛朗。房东在等 '+money(l.rent)+' 洛朗，我们只数真正拿回家的那一笔。'}</p>
      <section class="sheet rows">${[['本批应领',l.due],['九月三十日领到',l.first],...(l.settled ? [['十月一日补领',l.received-l.first]]:[]),['仍在等',l.due-l.received]]
        .map(([k,v])=>`<div><span>${k}</span><b>${money(v)} 洛朗</b></div>`).join('')}</section>
       <h3>${l.role === 'home' ? l.first < l.rent ? '九月底，房钱还差 ' + money(l.rent - l.first) + ' 洛朗。' : '九月底，房钱已经有了着落。' :
          l.first < l.due ? '来信中提到工钱未足。' : '这批工人的工资当日领清。'}</h3>
      <p>${l.settled ? (l.first < l.received ? '补到的这笔仍算上个月的工钱。' : '这次核对没有新增领款。') : '接下来的事，要等下一张回单。'}</p>`;
    page.innerHTML = `<div class="eyebrow">白榆　/　帝国历 1033 年</div><h1>${title}</h1><p class="muted">${l.recipient}　·　${date}</p>
    <hr>${kind}<hr><button id="reload">重读回执</button> <span class="muted">关闭这页即可回到案头。</span>`;
    mark.textContent = change == null ? '' : '复函已改，原付款记录仍在。';
  } catch {
    page.innerHTML = '<h2>这份文书暂时无法调阅。</h2><p>请从本局案头重新打开。</p>';
  }
}
page.addEventListener('click', e => {
  if (e.target.id === 'reload') read();
  if (e.target.dataset.reply != null) read(Number(e.target.dataset.reply));
});
window.addEventListener('focus',()=>read());
read();
