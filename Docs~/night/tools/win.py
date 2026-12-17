"""The hard bot wins at night: win screen, then rematch."""
from drive import *
serve(sys.argv[1]); R='/home/claude/gc/night/real/'
with sync_playwright() as p:
    b=p.chromium.launch(args=A); g=page(b,1280,720,'http://127.0.0.1:8131/')
    g.click('[data-mode=bot]'); g.check('[name=rules][value=extended]',force=True); g.click('[data-bot=hard]'); wait_view(g,'title'); g.wait_for_timeout(700)
    if g.is_visible('#advance'): g.click('#advance')
    else: g.keyboard.press('x')
    wait_view(g,'play'); g.wait_for_timeout(1000); send(g,'HoldDay',.5); send(g,'HoldQuality',0); t=time.time(); n=0
    while time.time()-t<float(sys.argv[2]) and g.evaluate(view)=='play':
        g.keyboard.press('g',delay=120); g.wait_for_timeout(900)
        if time.time()-t>n*9: g.screenshot(path=R+f'w-{n}.png'); n+=1
    print('view',g.evaluate(view),round(time.time()-t)); g.screenshot(path=R+'win-0.png'); send(g,'HoldDay',-1); g.wait_for_timeout(1500); g.screenshot(path=R+'win-1.png'); g.wait_for_timeout(4000); g.screenshot(path=R+'win-2.png')
    if g.evaluate(view)!='play':
        if g.is_visible('#advance'): g.click('#advance')
        else: g.keyboard.press('Space')
        g.wait_for_timeout(4000); print('after',g.evaluate(view)); g.screenshot(path=R+'win-3.png')
    print([e for e in g.errs if 'EXT_' not in e]); b.close()
