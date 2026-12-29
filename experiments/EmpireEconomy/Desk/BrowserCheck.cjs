'use strict';
// 可选的本机界面回归。运行时仅需已打包的程序，本脚本才需 Playwright 和 Edge。
const assert = require('node:assert/strict');
const {spawn} = require('node:child_process');
const path = require('node:path');
const {chromium} = require('playwright');
const exe = process.argv[2];
if (!exe) throw new Error('请指定 NationalDesk.exe 或 NationalDesk.dll 的路径。');

async function test() {
    const dll = exe.endsWith('.dll');
    const proc = spawn(dll?'dotnet':path.resolve(exe),[...(dll?[path.resolve(exe)]:[]),'--headless'],
        {windowsHide:true,stdio:['ignore','pipe','inherit']});
    let browser;
    try {
        const url=await new Promise((resolve,reject)=>{
            const timer=setTimeout(()=>reject(Error('未得到本机地址')),30000);timer.unref();
            let s='';
            proc.stdout.on('data',b=>{
                s+=b.toString();
                const match=s.match(/http:\/\/127\.0\.0\.1:\d+\/[a-f0-9]{32}\//);
                if(match){clearTimeout(timer);resolve(match[0]);}
            });
            proc.once('error',reject);
            proc.once('exit',()=>reject(Error('服务器提前退出')));
        });
        browser=await chromium.launch({channel:'msedge',headless:true,args:['--disable-background-networking']});
        const p=await browser.newPage({viewport:{width:1440,height:900},locale:'zh-CN'});
        const failures=[];
        let runs=0;
        p.on('pageerror',err=>failures.push(err.message));
        p.on('request',r=>{
            if(r.url()===url+'run')runs++;
            if(!r.url().startsWith(new URL(url).origin+'/')&&!/^(blob:|data:|about:)/.test(r.url()))failures.push('外部请求');
        });
        p.on('response',r=>{if(r.status()>=400)failures.push('界面请求失败 '+r.status());});
        const read=q=>p.locator(q).innerText();
        const click=q=>p.locator(q).first().click();
        const act=k=>click('[data-do="'+k+'"]');
        const change=(q,value)=>p.selectOption(q,String(value));
        const ready=async ()=>{
            await p.waitForFunction(()=>document.querySelector('#veil').hidden||document.querySelector('#restart'),null,{timeout:150000});
            assert.equal(await p.locator('#restart').count(),0);
            assert.equal(await p.locator('#toast:visible').count(),0);
            assert.equal(await p.evaluate(()=>A.frames.length===240&&B.frames.length===240&&A.policy.seed===B.policy.seed),true);
        };
        const go=async name=>{
            await click('nav a[href="#'+name+'"]');
            await p.waitForSelector('nav a[href="#'+name+'"][aria-current=page]');
        };
        await p.goto(url);
        await ready();
        assert.equal(runs,2);
        const before=await read('#readout');
        // 改变一笔局内草案再取消，既有底账与条件均须保留。
        await act('policy');await p.fill('#v-rateBps','-1.75');await p.keyboard.press('Escape');
        assert.equal(await read('#readout'),before);
        await act('next');await act('prev');
        assert.equal(await read('#readout'),before);
        await act('delta');await act('zoom');
        assert(await p.locator('#chart path.inkB').count());
        await act('last');
        assert.match(await read('.aside'),/终点/);
        await act('focus');
        await go('regions');await act('more');
        assert.equal(await p.locator('button.barrow').count(),36);
        assert.equal(await p.locator('#city option').count(),20);
        assert.equal(await p.locator('#trade option').count(),16);
        await change('#city',4);await change('#trade',4);
        await change('#scope','city');
        assert.match(await read('.plot h3'),/白榆/);
        await change('#scope','trade');assert.match(await read('.plot h3'),/全国/);
        await go('labor');await act('target');
        assert.match(await read('.work'),/水相术设备检修/);
        assert.match(await read('.power'),/魔力/);
        await change('#trade',11);assert.match(await read('#content'),/没有专门施法工序/);
        await act('target');
        await go('finance');assert.match(await read('#content'),/银行资产与负债/);
        assert.match(await read('#content'),/经营支出/);
        assert.match(await read('#content'),/民生用途受限.*其余现金.*偿债/);
        assert(await p.evaluate(()=>[A,B].every(v=>v.frames.every(m=>
            Math.abs(m.treasury[0]-m.restricted[0]-m.otherCash[0])<.001))));

        for(const [w,h] of [[1280,720],[1536,864],[390,844]]){
            await p.setViewportSize({width:w,height:h});
            for(const tab of ['overview','regions','labor','finance','voices']){
                await go(tab);
                assert(await p.evaluate(()=>document.body.scrollWidth<=innerWidth+1),tab+' 超宽 '+w);
            }
            await act('policy');
            assert(await p.evaluate(()=>{const b=document.querySelector('[type=submit]').getBoundingClientRect();
                return b.top>0&&b.bottom<=innerHeight&&b.right<=innerWidth;}));
            await p.keyboard.press('Escape');
        }
        await p.setViewportSize({width:1366,height:768});
        const letter=async who=>{
            await click('[data-person="'+who+'"]');
            await p.waitForSelector('#solo:not([hidden])');
            const frame=p.frameLocator('#reading iframe');
            const text=await frame.locator('article').innerText();
            assert(text.includes(['奥斯温','伊蕾娜','卡拉','温特','没药'][who]));
            const addr=await p.locator('#solo').getAttribute('href');
            assert.match(addr,/^\/read\/[a-f0-9]{32}$/);
            const source=await (await p.request.get(new URL(addr,url).href)).text();
            assert(!/<script|seed|[\d.]+:\d+\/|\bvalues\b|<iframe/.test(source));
            return text;
        };
        await change('#year',1028);await change('#month',1);
        assert.match(await letter(1),/敕令以前/);
        await change('#month',2);assert.match(await letter(1),/月底已取得/);
        await change('#month',6);assert.match(await letter(4),/前史/);assert.match(await letter(3),/前史/);
        await change('#month',7);
        assert.match(await letter(0),/中央实收/);assert.match(await letter(1),/地方收付/);
        assert.match(await letter(2),/工日/);assert.match(await letter(3),/工日/);assert.match(await letter(4),/试买/);
        await change('#year',1036);assert.match(await letter(0),/交接/);
        await change('#year',1037);await change('#month',11);
        assert.match(await read('#content'),/纯研究期/);assert.equal(await p.locator('iframe').count(),0);
        assert.equal(runs,2,'只读页面引起额外推演');

        await go('overview');await act('focus');
        for(const [key,base] of [['equipment','overload'],['training','overload'],['overload','orders'],['tight','base']]){
            await click('[data-preset="'+key+'"]');
            assert.equal(await p.inputValue('#left'),base);assert.equal(await p.inputValue('#right'),key);
            await p.keyboard.press('Escape');
        }
        await click('[data-preset="rateUp"]');
        await p.fill('#v-rateBps','1.01');await p.fill('#seed','173');
        await click('[type=submit]');await ready();
        assert.equal(runs,4);
        assert(await p.evaluate(()=>{
            const start=B.policy.start;
            return B.policy.seed===173&&B.policy.credit===A.policy.credit&&B.policy.rateBps===101&&
                JSON.stringify(A.frames[start-2])===JSON.stringify(B.frames[start-2])&&
                pair(start,'rate')[2]===1.01&&pair(start+B.policy.duration,'rate')[2]===0;
        }));
        assert.equal(await p.evaluate(()=>location.hash),'#finance');
        await act('policy');await change('#right','training');await click('[type=submit]');await ready();
        assert.equal(await p.evaluate(()=>location.hash),'#labor');
        assert.equal(await p.inputValue('#metric'),'eligible');
        assert(await p.evaluate(()=>B.policy.training>A.policy.training&&A.policy.labor===B.policy.labor&&
            A.policy.equipment===B.policy.equipment&&A.policy.demand===B.policy.demand&&A.policy.seed===B.policy.seed));
        await act('policy');await change('#right','equipment');await click('[type=submit]');
        await click('#cancelRun');await readyAfterCancel();
        async function readyAfterCancel(){
            await p.waitForSelector('#veil[hidden]',{state:'attached'});
            assert(await p.evaluate(()=>A.policy.training<B.policy.training));
        }
        for(const format of ['csv','html']){
            await act('export');
            const event=p.waitForEvent('download');
            await act(format);
            const file=await event;
            const stream=await file.createReadStream();
            let data='';stream.setEncoding('utf8');for await (const chunk of stream)data+=chunk;
            assert(!data.includes(url));
            if(format==='csv'){
                const rows=data.trim().split(/\r?\n/);
                assert.equal(rows.length,481);assert(rows.every(row=>row.split(',').length===rows[0].split(',').length));
                assert(rows[480].startsWith('乙,1047,12,173,'));
            }else{
                assert(!data.includes('<script'));
                const offline=await browser.newPage();
                await offline.setContent(data);
                assert.equal(await offline.locator('table').last().locator('tbody tr').count(),480);
                assert((await offline.locator('svg').count())>=2);
                await offline.close();
            }
        }
        const invalid=await p.request.post(url+'run',{data:{rateBps:501}});
        assert.equal(invalid.status(),400);
        assert.equal((await p.request.post(url+'run',{data:{cash:3}})).status(),400);
        const id=await p.evaluate(()=>B.id);
        assert.equal((await p.request.post(url+'letter',{data:{id,person:1,month:119}})).status(),400);
        assert.deepEqual(failures,[]);
        console.log('PASS · 三轮双局、取消保留原结果、逐月定位、城业下钻、施法与财政、五人单页、细调利率、离线两表、越权输入、三种窗口。');
    } finally {
        if(browser)await browser.close();
        proc.kill();
    }
}
test().catch(e=>{console.error(e);process.exitCode=1;});
