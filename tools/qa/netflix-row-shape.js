// Netflix's newer rows: scrambled class names (read from netflix.com on 2026-12-25), so nothing can be found by name.
// Three builds of the same row: a scroller (<ul> with overflow scroll, "Next" button in an aria-hidden box), a sliding
// strip that keeps only the titles in view in the page and shows a nameless arrow on hover, and a clipped strip with no
// arrow. Right must reach the last title and Left must come back and then open the side menu.
const fs = require('fs'), path = require('path'), { chromium } = require('playwright');
const cs = fs.readFileSync(path.join(__dirname, '../../src/KwartoTV.App/Services/TvWebScript.cs'), 'utf8');
const script = cs.match(/public const string Script = @"([\s\S]*?)";\s*\n/)[1].replace(/""/g, '"');
const N = 14, W = 210;
const card = i => `<li class="c-eb0" style="flex:0 0 ${W}px;list-style:none"><a class="c-1es" href="/title/${1000 + i}" aria-label="Title ${i}" style="display:block;width:200px;height:112px;background:#345">T${i}</a></li>`;
const arrow = (side, js) => `<div aria-hidden="true" style="position:absolute;${side}:0;top:0;height:112px;width:36px;z-index:3;background:#0008"><button class="c-bwo" aria-label="${side === 'right' ? 'Next' : 'Previous'}" onclick="${js}" style="width:24px;height:112px"></button></div>`;
const wrap = inner => `<!doctype html><body style="margin:0;background:#111;color:#fff"><div style="height:900px"><div style="height:150px"></div><section><h2>Row</h2><div style="position:relative;margin:0 40px" id="row">${inner}</div></section></div>`;
const all = [...Array(N).keys()].map(card).join('');
const pages = {
  scroller: wrap(`<ul id="u" style="display:flex;overflow-x:scroll;margin:0;padding:0">${all}</ul>${arrow('left', 'u.scrollBy(-800,0)')}${arrow('right', 'u.scrollBy(800,0)')}`),
  virtual: wrap(`<div style="overflow:hidden"><ul id="u" style="display:flex;margin:0;padding:0"></ul></div><div id="ar"></div>`) + `<script>
    var at=0,PER=5,N=${N},hov=false;function draw(){u.innerHTML='';for(var i=at;i<Math.min(N,at+PER);i++)u.insertAdjacentHTML('beforeend',${JSON.stringify(card(777)).replace(/1777/g, '"+(1000+i)+"').replace(/777/g, '"+i+"')});arrows();}
    function arrows(){ar.innerHTML='';if(!hov)return;[['left',at>0,-PER],['right',at+PER<N,PER]].forEach(function(a){if(!a[1])return;var b=document.createElement('button');b.style.cssText='position:absolute;top:0;width:40px;height:112px;'+a[0]+':0';b.onclick=function(){setTimeout(function(){at=Math.max(0,Math.min(N-PER,at+a[2]));draw();},300);};ar.appendChild(b);});}
    row.addEventListener('mouseover',function(){if(!hov){hov=true;setTimeout(arrows,20);}});draw();</script>`,
  clipped: wrap(`<div style="overflow:hidden"><ul style="display:flex;margin:0;padding:0;width:max-content">${all}</ul></div>`),
};
// Netflix's sliding strip: the page before, this one and the next are built; the arrow slides a page with a transition.
pages.paged = wrap(`<div style="overflow:hidden"><ul id="u" style="display:flex;margin:0;padding:0;width:max-content"></ul></div><div id="ar"></div>`) + `<script>
    var at=0,PER=5,N=${N},W=${W},html=${JSON.stringify([...Array(N).keys()].map(card))},first=0;
    function draw(){first=Math.max(0,at-PER);var end=Math.min(N,at+2*PER);[].slice.call(u.children).forEach(function(c){if(c.i<first||c.i>=end)c.remove();});
      for(var i=first;i<end;i++){if([].some.call(u.children,function(c){return c.i===i;}))continue;var d=document.createElement('div');d.innerHTML=html[i];var c=d.firstChild;c.i=i;u.insertBefore(c,[].filter.call(u.children,function(c){return c.i>i;})[0]||null);}
      u.style.transition='none';u.style.transform='translateX('+(-(at-first)*W)+'px)';arrows();}
    function arrows(){ar.innerHTML='';[['left',at>0,-PER],['right',at+PER<N,PER]].forEach(function(a){if(!a[1])return;var b=document.createElement('button');b.style.cssText='position:absolute;top:0;width:40px;height:112px;'+a[0]+':0';b.onclick=function(){window.__pages=(window.__pages||0)+1;at=Math.max(0,Math.min(N-1,at+a[2]));u.style.transition='transform .5s';u.style.transform='translateX('+(-(at-first)*W)+'px)';setTimeout(draw,520);};ar.appendChild(b);});}
    draw();</script>`;
// A row right under it, whose titles sit closer than the next title of a Top 10 row (wide gaps for the big numbers).
const top10 = [...Array(10).keys()].map(i => `<li style="flex:0 0 330px;list-style:none"><a href="/title/${1000 + i}" aria-label="Title ${i}" style="display:block;margin-left:200px;width:120px;height:170px;background:#345">T${i}</a></li>`).join('');
pages.top10 = wrap(`<ul id="u" style="display:flex;overflow-x:scroll;margin:0;padding:0">${top10}</ul>`).replace('</section>', `</section><section style="margin-top:-6px"><ul style="display:flex;margin:0 40px;padding:0;overflow:hidden">${[...Array(12).keys()].map(i => `<li style="flex:0 0 130px;list-style:none"><a href="/title/${5000 + i}" aria-label="Other ${i}" style="display:block;width:124px;height:170px;background:#543">O${i}</a></li>`).join('')}</ul></section>`);
const COUNT = { top10: 10 };
let fail = 0; const check = (ok, n) => { console.log((ok ? 'PASS ' : 'FAIL ') + n); if (!ok) fail++; };
(async () => {
  const b = await chromium.launch();
  for (const [name, html] of Object.entries(pages)) {
    const N = COUNT[name] || 14, step = name === 'top10' ? 330 : W;
    const p = await b.newPage({ viewport: { width: 1280, height: 720 } });
    await p.route('**/*', r => r.fulfill({ contentType: 'text/html', body: html }));
    await p.addInitScript(() => { window.__m = []; window.chrome = { webview: { postMessage: m => window.__m.push(String(m)) } }; });
    await p.goto('https://www.netflix.com/browse'); await p.evaluate(() => { window.__pv = []; ['mouseover', 'focusin'].forEach(t => document.addEventListener(t, e => { const a = e.target.closest && e.target.closest('a[href]'); if (a) window.__pv.push(t + ' ' + a.getAttribute('aria-label')); })); });
    await p.evaluate(script); await p.mouse.move(600, 300); await p.mouse.move(640, 260);
    const last = () => p.evaluate(() => (window.__m.filter(m => m.startsWith('tvfocus:')).slice(-1)[0] || '').replace(/^tvfocus:/, ''));
    for (let i = 0; i < 6 && !/Title/.test(await last()); i++) { await p.keyboard.press('ArrowDown'); await p.waitForTimeout(200); }
    for (let i = 0; i < 6 && !/Title 0$/.test(await last()); i++) { await p.keyboard.press('ArrowLeft'); await p.waitForTimeout(300); }
    await p.evaluate(() => { window.__pv = []; });
    const at = () => p.evaluate(() => { const a = document.activeElement; window.__was = a; return a.getBoundingClientRect().left; });
    let most = 0; const jump = async x => { const d = await p.evaluate(() => window.__was.isConnected ? window.__was.getBoundingClientRect().left : null); if (d !== null) most = Math.max(most, Math.abs(d - x)); };
    const seen = [await last()];
    for (let i = 0; i < N - 1; i++) { const x = await at(); await p.keyboard.press('ArrowRight'); await p.waitForTimeout(1500); await jump(x); seen.push(await last()); }
    const nums = seen.map(t => +(/Title (\d+)/.exec(t) || [])[1]);
    console.log(name + ' right: ' + nums.join(' '));
    check(nums.every((n, i) => n === i), name + ': Right walks every title to the last');
    const inView = await p.evaluate(() => { const r = document.activeElement.getBoundingClientRect(); return r.left >= 0 && r.right <= innerWidth; });
    check(inView, name + ': the highlighted title is on screen');
    await p.keyboard.press('ArrowRight'); await p.waitForTimeout(1800);
    check(new RegExp('Title ' + (N - 1) + '$').test(await last()), name + ': Right at the last title stays in the row');
    const back = [];
    for (let i = 0; i < N - 1; i++) { const x = await at(); await p.keyboard.press('ArrowLeft'); await p.waitForTimeout(1500); await jump(x); back.push(+(/Title (\d+)/.exec(await last()) || [])[1]); }
    console.log(name + ' left: ' + back.join(' '));
    check(back[N - 2] === 0, name + ': Left walks back to the first');
    check(back.every((n, i) => n === N - 2 - i), name + ': Left goes one title at a time');
    if (name !== 'virtual') check(most <= step * 1.4, name + ': the row moves one title at a time (most ' + Math.round(most) + ' px)');
    const pv = await p.evaluate(() => window.__pv); check(pv.length === 0, name + ': no preview opens while the keys are used ' + pv.slice(0, 3).join(', '));
    await p.keyboard.press('ArrowLeft'); await p.waitForTimeout(4000);
    check(/MENU/.test(await last()), name + ': Left at the start opens the side menu');
    await p.keyboard.press('ArrowRight'); await p.waitForTimeout(600);   // closes the menu
    await p.mouse.move(700, 230); await p.mouse.move(820, 270); await p.waitForTimeout(100);
    if (name === 'scroller') check((await p.evaluate(() => window.__pv.length)) > 0, name + ': a real mouse move still reaches the page');
    console.log((await p.evaluate(() => window.__m.filter(m => m.startsWith('netflix:row')))).slice(-1).join('').slice(0, 400));
    await p.close();
  }
  await b.close(); console.log(fail ? `${fail} FAILED` : 'ALL PASSED'); process.exit(fail ? 1 : 0);
})();
