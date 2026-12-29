const {chromium}=require("playwright"),{spawn}=require("child_process"),fs=require("fs"),url=require("url"),path=require("path"),assert=require("assert").strict;
const root=path.resolve(__dirname,'../..','artifacts','两城经济');
const audit=path.resolve(root,'../two-cities-checks');
fs.mkdirSync(audit,{recursive:true});
const offline=url.pathToFileURL(path.join(root,'白榆与铎林-离线对照.html')).href;
let br, proc;
// 用本机 Edge 检查单文件程序和离线页。试验结果留在工程的 artifacts。
(async()=>{
 let errors=[];
 const launch=()=>new Promise((resolve,reject)=>{
    proc=spawn(path.join(root,"Windows","TwoCities.exe"),["--headless"],{windowsHide:true,cwd:audit,stdio:["ignore","pipe","pipe"]});
    const timer=setTimeout(()=>reject(Error("No server URL")),30000);timer.unref();
    let data="";proc.stdout.on("data",x=>{data+=x;let mat=data.match(/http:\/\/127\.0\.0\.1:\d+\/[a-f0-9]{32}\//);if(mat){clearTimeout(timer);resolve(mat[0]);}});
    proc.on("error",reject);proc.stderr.on("data",x=>errors.push(x.toString().slice(0,220)));
    proc.on("exit",code=>{if(code) reject(Error("server exited "+code))})
 });
 let live=await launch();
 br=await chromium.launch({channel:"msedge",headless:true,args:["--disable-background-networking","--no-first-run"]});
 const ctx=await br.newContext({viewport:{width:1410,height:909},locale:"zh-CN",acceptDownloads:true});
 const p=await ctx.newPage();
 p.setDefaultTimeout(6000);
 p.on("pageerror",e=>errors.push(e.message));p.on("console",m=>{if(m.type()==="error"&&!m.text().includes("favicon")&&!m.text().includes("404"))errors.push(m.text().slice(0,158))});
 p.on("request",r=>{if(!/^(http:\/\/127\.0\.0\.1:|file:|data:|blob:)/.test(r.url()))errors.push("external request")});
 const act=id=>p.locator('[data-act="'+id+'"]').first().click();
 const ready=async()=>await p.waitForFunction(()=>!busy&&document.querySelector("#content").textContent.length>6);
 const go=async id=>{await act(id);await ready()};
 const val=async (sel,v)=>{await p.selectOption(sel,v);await ready()};
 const shot=async name=>{await p.screenshot({path:path.join(audit,name+".png"),animations:"disabled"})};
 const all=async()=>await p.locator("#content").innerText();
 const state=async()=>p.evaluate(()=>JSON.parse(JSON.stringify(s)));
 const load=async dest=>{await p.goto(dest,{waitUntil:"load"});await ready()};
 try{
const clean=async(stage)=>{
 let found=await all();
 assert(!/NaN|undefined|暂时无法读取|Infinity|null /.test(found),stage+" render error "+found.slice(0,138));
 const ok=await p.evaluate(()=>[document.documentElement.scrollWidth<=innerWidth,document.querySelector('#nav').scrollWidth<=document.querySelector('#nav').clientWidth+1]);
 assert(ok[0]&&ok[1],stage+" viewport or header overflow "+ok);
};
const compare=[];
for(let [key,where] of [["live",live],["offline",offline]]){
 await p.setViewportSize({width:1366,height:850}); await load(where);
 if(key==="live")await shot("full");
 await clean(key);assert((await all()).includes("17,445.64"));
 const names=await p.locator('#pairs option').evaluateAll(ops=>ops.map(x=>x.value));assert.equal(names.length,12);
 const heard=[];
 for (const code of names){
   await val('#pairs',code);await clean(code);
   const str=await all();heard.push(str);
   if(code==='order'){
     assert(str.includes("18,514.07") && str.includes("22,527.47")&&str.includes('18,532.85'));
     await go("tab:0");assert((await all()).includes("356.59"));
   }
 }
 compare.push(heard);
 await val('#pairs','timing');
 for(let tab=0;tab<4;tab++){await go('tab:'+tab);for(let mo of [1,11,12,13,20,21,24]){
    await go('go:'+mo);await clean([key,tab,mo]);
 }}
 await go("tab:0");await val("#pairs","timing");await go("tab:1");await go('group:1');assert((await all()).includes("654 户"));
 await go("group:0");assert((await all()).includes("164 户"));
 await go("city:1");await go("go:20");await go("tab:2");await clean("employer");assert((await all()).includes("42,405.64"));
 if(key==="live")await shot("forge");
 await go("tab:3");await go("go:24");assert((await all()).includes("未推演 1030"));
 await go("tab:0");await go("go:11");await go("city:0");await val("#measure","localRevenue");assert((await state()).measure==="localRevenue");
 await go("tab:4");assert.equal(await p.locator("#planA").count(),0);assert((await all()).includes("财政部"));
 await go("role:2");assert((await all()).includes("尚未"));
 await go("role:4");const priv1=await all();assert(priv1.includes("没有收到"));await p.check("#permit");await ready();
 const priv2=await all();assert(priv2.includes("出示"));await go("role:5");assert(!(await all()).includes("出示"));
 await go("role:4");assert.equal(await all(),priv2);await p.uncheck("#permit");await ready();assert.equal(await all(),priv1);
 await go("role:3");await go("go:20");assert((await all()).includes("重合"));await go("go:21");assert((await all()).includes("42,405.64"));
 await go("tab:0");await go("reset");

 // 无拨款、在途、已到站和收到上月清册必须给出不同的回执。
 await go('tab:0');await go("reset");
 for (const name of ['empty','watch','late','regular','waiting']) {
    await val('#planA',name); await go('go:11');await go('tab:4');await go('role:2');
    const nov=await all();assert(nov.includes(['empty','watch'].includes(name)?'没有拨出':name==='late'?'仍在路上':'市府已确认'));
    await go('go:12');assert.equal((await all()).includes('清册现已送到'),['regular','waiting'].includes(name));
    await go('tab:0');
 }
 await go('reset');
 await go('tab:4');await go('go:1');await go('role:2');assert((await all()).includes('呈报意见'));
 await go('go:2');assert((await all()).includes('敕令已经生效'));
 await go('role:4');assert((await all()).includes('尚未赴任'));
 await go('role:5');assert((await all()).includes('尚未搬入'));await go('go:11');const shop=await all();
 await go('tab:0');await val('#planA','freight');assert((await all()).includes('674.76'));
 await go('tab:4');await go('role:5');assert.equal(await all(),shop);
 await go('tab:0');await val('#planA','onTime');await go('go:21');await go('tab:4');
 await go('role:2');assert((await all()).includes('月底没有未付'));
 await go('tab:0');await go("reset");
 await go("pin");assert.deepEqual((await state()).a,(await state()).b);
 await go("edit");
 if(key==="live"){
    await p.selectOption("#relief","2");await p.selectOption("#cut","4");await p.selectOption("#strike","8");await p.uncheck("#pact");await p.check("#freight");await p.uncheck("#transfer");await p.selectOption("#priority","1");
 } else await p.selectOption('#offlinePlan','overlap');
 await go('apply');assert.equal((await state()).a.policy.strike,8);assert.equal((await state()).b.policy.strike,4);
 await go('swap');assert.equal((await state()).a.policy.strike,4);await go('swap');
 await go("go:20");assert((await all()).includes("少做")&&(await all()).includes("10 班"));
 const old=await state(),oldtext=await all();
 const down=p.waitForEvent("download");await act("save");const d=await down;
 const saved=path.join(audit,key+'.json');await d.saveAs(saved);
 await go("reset");await p.setInputFiles("#loadFile",saved);
 await p.waitForFunction(()=>!busy&&s.month===20&&s.a.policy.strike===8);
 assert.deepEqual(await state(),old);assert.equal(await all(),oldtext);
 await act('about');assert(await p.locator('#dialog').isVisible());await p.keyboard.press('Escape');assert(!await p.locator('#dialog').isVisible());
 await go("reset");
 for(const [w,h] of [[1920,1080],[1280,720],[1024,720],[900,800],[768,900],[540,760],[390,844],[360,740],[320,715]]){
    await p.setViewportSize({width:w,height:h});
    for(let tab=0;tab<5;tab++){
        await go("tab:"+tab);await clean(key+" "+w+":"+tab);
        if(tab===0&&key==="live"&&[390,900].includes(w))await shot("width"+w);
    }
    await go("tab:0");
 }
 console.log(key,"12 comparisons, 5 tabs, 5 roles, privacy, pin, swap, edit, download & restore, 9 layouts OK");
}
assert.deepEqual(compare[0],compare[1]);console.log('12 scenario snapshots match');

 if(errors.length)throw Error("UI errors");
 }finally{if(errors.length)console.log(errors.slice(0,5))}
})().catch(e=>{console.error(e.stack?.split("\n").slice(0,6).join("\n"));process.exitCode=1}).finally(async()=>{try{if(br)await br.close()}finally{if(proc)proc.kill()}});
