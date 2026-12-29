const {chromium}=require("playwright");
const fs=require("node:fs"),path=require("node:path"),{pathToFileURL}=require("node:url");
const assert=require("node:assert/strict");
const {spawn}=require("node:child_process");
const exe=path.resolve(process.argv[2]),html=path.resolve(process.argv[3]),out=path.resolve(process.argv[4]);
const only=process.argv.includes("--offline");
fs.mkdirSync(out,{recursive:true});
let browser,child;
const issues=[];
let firstYear,finalYearJobs;
function observe(p){
    p.setDefaultTimeout(14000);
    p.on("pageerror",e=>issues.push("page "+e.message));
    p.on("response",r=>{if(r.status()>=400) issues.push("HTTP "+r.status()+" "+new URL(r.url()).pathname.split("/").at(-1))});
    p.on("request",r=>{if(r.url().startsWith("http") && new URL(r.url()).hostname!=="127.0.0.1")issues.push("external request")});
}
async function capture(p,tag){
    await p.evaluate(()=>document.fonts.ready);
    const span=await p.evaluate(()=>({
        excess:document.documentElement.scrollWidth-innerWidth,
        bad:/NaN|undefined|Infinity|\uFFFD/.test(document.body.innerText)
    }));
    assert(span.excess<=2,tag+" 横向超出 "+span.excess+"px");
    assert(!span.bad,tag+" 无效内容");
    await p.screenshot({path:path.join(out,tag+".png"),fullPage:true});
}
async function review(){
    const p=await browser.newPage({viewport:{width:1440,height:900}});
    observe(p);
    await p.goto(pathToFileURL(html).href);
    assert.equal(await p.locator("#case option").count(),13);
    const baseline=JSON.parse(await p.locator("#history").textContent()).data.base;
    firstYear=baseline.slice(0,12).reduce((a,m)=>a+Math.round(m.Real*100),0)/100;
    finalYearJobs=baseline[239].Jobs;
    await capture(p,"01-对照册");
    assert.equal(await p.inputValue("#month"),"37");
    const shown=async id=>Number((await p.innerText(id)).replaceAll(",","").match(/[\d.]+/)[0]);
    assert(await shown("#aval")>await shown("#bval"));
    await p.selectOption("#case","7");
    assert((await shown("#bval"))>0);
    await p.locator('#next').click();
    assert.equal(await shown("#bval"),0);
    await p.selectOption("#case","8");
    const money=async k=>{await p.selectOption("#measure",k);return await shown("#bval")};
    assert(Math.abs(await money("CentralCash")-await money("Restricted")-await money("OtherCentral"))<0.011);
    for(let i=0;i<13;i++){
        await p.selectOption("#case",""+i);
        assert((await p.locator("#plot path").count())>2);
        await p.locator('#jumps button').last().click();
        assert((await p.textContent("#stamp")).includes("1047"));
        await p.locator("#prev").click();
        assert.equal(await p.inputValue("#month"),"239");
        await p.locator("#rows button").first().click();
    }
    for(const opt of await p.locator("#measure option").evaluateAll(xs=>xs.map(x=>x.value))){
        await p.selectOption("#measure",opt);
        const amount = await p.innerText("#aval");
        assert(!/NaN|undefined|Infinity/.test(amount),opt);
    }
    await p.selectOption("#case","4");
    await p.setViewportSize({width:390,height:844});
    await capture(p,"02-对照册窄屏");
    await p.close();
    console.log("PASS 13 组离线对照，时段、指标、末月与窄屏。");
}
function start(){
    return new Promise((resolve,reject)=>{
        const timeout=setTimeout(()=>reject(Error("本机年鉴未及时启动")),40000);
        timeout.unref();
        child=spawn(exe,["--headless"],{cwd:path.dirname(exe),windowsHide:true,stdio:["ignore","pipe","pipe"]});
        let log="";
        child.stdout.setEncoding("utf8");
        child.stdout.on("data",x=>{
            log+=x;
            const url=log.match(/http:\/\/127\.0\.0\.1:\d+\/[a-f0-9]{32}\//i);
            if(url){clearTimeout(timeout);resolve(url[0]);}
        });
        child.stderr.on("data",x=>issues.push(x.toString().slice(0,180)));
        child.on("error",reject);
        child.on("exit",code=>reject(Error("年鉴提前退出 "+code)));
    });
}
async function desk(){
    const entry=await start();
    const p=await browser.newPage({viewport:{width:1440,height:900},acceptDownloads:true});
    observe(p);
    await p.goto(entry);
    const ready=()=>p.locator('#veil').waitFor({state:'hidden',timeout:150000});
    const click=(name)=>p.locator('[data-do="'+name+'"]').first().click();
    const nav=async name=>{
        await p.locator('nav [href="#'+name+'"]').first().click();
        await p.waitForURL('**/#'+name);
        await p.locator('#content :is(h1,h2)').first().waitFor();
    };
    const chooseMonth=async(y,m)=>{
        await p.selectOption('#year',String(y));
        await p.selectOption('#month',String(m));
        assert.equal(await p.inputValue('#time'),String((y-1028)*12+m));
    };
    await ready();
    assert.equal(await p.locator('#year option').count(),20);
    await capture(p,'03-全国总览');
    const totals=p.locator('.yearbook .legend strong');
    const yearA=async()=>Number((await totals.first().innerText()).replaceAll(',',''));
    assert.equal(await p.locator('.yearbars button').count(),20);
    await p.locator('.yearbars button').first().click();
    assert.equal(await p.inputValue('#time'),'12');
    assert.equal(await yearA(),firstYear);
    await p.selectOption('#annual','jobs');
    await p.locator('.yearbars button').last().click();
    assert.equal(await p.inputValue('#time'),'240');
    assert.equal(await yearA(),finalYearJobs);
    await p.selectOption('#annual','real');
    await nav('regions');
    assert.equal(await p.locator('#city option').count(),20);
    assert.equal(await p.locator('#trade option').count(),16);
    await p.selectOption('#city','4');
    await p.selectOption('#trade','4');
    await chooseMonth(1028,11);
    await capture(p,'04-白榆磨坊');
    await nav('labor');
    await p.selectOption('#city','1');
    await p.selectOption('#trade','6');
    await chooseMonth(1031,2);
    await capture(p,'05-水相设备');
    assert.match(await p.innerText('#content'),/水相/);
    await nav('finance');
    await click('last');
    assert.equal(await p.inputValue('#year'),'1047');
    assert.equal(await p.inputValue('#month'),'12');
    assert(await p.isDisabled('[data-do=next]'));
    await capture(p,'06-银行与财政');
    await nav('voices');
    assert.equal(await p.locator('[data-do=person]').count(),0);
    await chooseMonth(1028,1);
    const who=async id=>{
        await p.locator('[data-person="'+id+'"]').click();
        await p.locator('#solo').waitFor();
        const view=p.frameLocator('#reading iframe').locator('article');
        await view.waitFor();
        return await view.innerText();
    };
    assert.match(await who(1),/查访|受托|主持/);
    assert.match(await who(3),/前史|尚未/);
    await chooseMonth(1028,11);
    for(let j=0;j<5;j++){
        let msg=await who(j);
        assert(!/NaN|undefined/.test(msg) && msg.length>10);
    }
    await capture(p,'07-五人来报');
    await nav('overview');
    await p.setViewportSize({width:1280,height:720});
    await click('policy');
    await p.selectOption('#right','rateUp');
    await p.selectOption('#left','base');
    await p.fill('#v-rateBps','1.25');
    await p.fill('#seed','2047');
    await p.selectOption('#target','2');
    await p.selectOption('#start','217');
    await p.fill('#duration','12');
    await capture(p,'08-自选条件');
    await p.locator('#controls button[type="submit"]').click();
    await ready();
    assert.equal(await p.inputValue('#time'),'217');
    await click('last');
    for (const kind of ['csv','html']){
        await click('export');
        const [download]=await Promise.all([p.waitForEvent('download'),click(kind)]);
        const filename=path.join(out,'自选对照.'+kind);
        await download.saveAs(filename);
        if(await p.locator('#modal').isVisible())await p.keyboard.press('Escape');
        const raw=fs.readFileSync(filename,'utf8');
        if(kind==='csv'){
            const lines=raw.trim().split(/\r?\n/);
            const keys=lines[0].split(',');
            assert.equal(lines.length,481);
            const rate=keys.findIndex(x=>x.includes('政策利率偏移'));
            assert(rate>=0);
            assert.deepEqual(lines[1].split(',').slice(1,7),['1028','1','2047','维廷根','217','12']);
            assert.deepEqual(lines[480].split(',').slice(1,7),['1047','12','2047','维廷根','217','12']);
            assert.equal(+lines[480].split(',')[rate],125);
            for(const row of lines.slice(1))assert.equal(row.split(',').length,keys.length);
        } else {
            assert(!raw.includes('127.0.0.1:'));
            const view=await browser.newPage();
            observe(view);
            await view.goto(pathToFileURL(filename).href);
            assert.match(await view.innerText('body'),/1047/);
            await view.close();
        }
    }
    // 同一个月缺料和停工并存，互助须在标记的月份支付一次。
    await click('policy');
    await p.selectOption('#right','strike');
    await p.selectOption('#left','base');
    await p.fill('#seed','1028');
    await p.selectOption('#target','1');
    await p.selectOption('#start','120');
    await p.fill('#duration','1');
    await p.locator('#controls button[type="submit"]').click();
    await ready();
    await nav('regions');
    await p.selectOption('#city','1');
    await p.selectOption('#trade','6');
    await chooseMonth(1037,12);
    const strikeRow=()=>p.locator('#content tr').filter({hasText:'停工互助实领'}).first();
    const amount=async()=>Number((await strikeRow().locator('td').nth(1).innerText()).replaceAll(',',''));
    assert((await amount())>0);
    await capture(p,'10-停工专项互助');
    await chooseMonth(1038,1);
    assert.equal(await amount(),0);
    await p.setViewportSize({width:390,height:844});
    await nav('overview');
    await capture(p,'09-年鉴窄屏');
    await p.close();
    console.log("PASS 月账与年度合计、期末人数、五页交互、五人来报、20 城 16 行业、月序、调整利率和种子、重算至第 240 月、导出 480 行与离线打开、十年末停工互助与次月清零。");
}
(async()=>{
    browser=await chromium.launch({channel:'msedge',headless:true,args:['--disable-background-networking','--disable-sync','--no-first-run']});
    await review();
    if(!only)await desk();
    assert.deepEqual(issues,[]);
})().catch(e=>{console.error(e.message,issues);process.exitCode=1}).finally(async()=>{
    if(browser)await browser.close();
    if(child && child.exitCode===null)child.kill();
});
