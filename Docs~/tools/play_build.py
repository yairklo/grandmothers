import time
from playwright.sync_api import sync_playwright
A=['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist']
UA='Mozilla/5.0 (Linux; Android 14; Pixel 7) AppleWebKit/537.36 Chrome/130 Mobile Safari/537.36'
O='shots-'
U='http://127.0.0.1:8123/next/'
view="document.getElementById('game').dataset.view"
def page(b,ph):
    c=b.new_context(viewport={'width':844,'height':390},is_mobile=True,has_touch=True,user_agent=UA) if ph else b.new_context(viewport={'width':1280,'height':720})
    g=c.new_page(); g.errs=[]
    g.on('console',lambda m:g.errs.append(m.text[:300]) if m.type=='error' or 'xception' in m.text or 'Null' in m.text else None); g.on('pageerror',lambda e:g.errs.append('PAGE '+str(e)[:300]))
    g.goto(U); g.wait_for_selector('#menu:not([hidden])',timeout=60000); g.wait_for_timeout(800); return g
def wait_view(g,v,t=15000): g.wait_for_function(f"{view}==='{v}'",timeout=t)
def start(g):
    wait_view(g,'title')
    g.wait_for_timeout(700)
    if g.is_visible('#advance'): g.click('#advance')
    else: g.keyboard.press('x')
    wait_view(g,'play')
def leave(g): g.click('#leave'); g.wait_for_selector('#menu:not([hidden])',timeout=30000); g.wait_for_timeout(700)
def shots(g,n,times):
    t=time.time()
    for a in times:
        while time.time()-t<a: g.wait_for_timeout(300)
        g.screenshot(path=f'{O}{n}-{a}.png')
with sync_playwright() as p:
    b=p.chromium.launch(args=A)
    g=page(b,False); g.screenshot(path=O+'menu.png')
    g.click('[data-mode=local]'); g.check('[name=rules][value=extended]',force=True); g.click('#local'); start(g); print('local extended play')
    shots(g,'x',[9,32,50,75]); leave(g); print('left to menu')
    g.click('[data-mode=local]'); g.check('[name=rules][value=classic]',force=True); g.click('#local'); start(g); print('classic after extended')
    shots(g,'c',[9,50]); leave(g)
    g.click('[data-mode=local]'); g.check('[name=rules][value=extended]',force=True); g.click('#local'); start(g); print('extended again'); shots(g,'x2',[12,50]); leave(g)
    print('errors desktop',g.errs[:8]); g.context.close()
    g=page(b,True); g.screenshot(path=O+'phone-menu.png'); g.click('[data-mode=bot]'); g.check('[name=rules][value=extended]',force=True); g.click('[data-bot=hard]'); start(g); print('phone bot extended')
    shots(g,'pb',[10,40,60]); print('view',g.evaluate(view),g.evaluate("document.getElementById('game').dataset.score")); print('errors phone',g.errs[:8])
    b.close()
