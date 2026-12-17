from drive import *
serve(sys.argv[1]); R='/home/claude/gc/night/real/'
with sync_playwright() as p:
    b=p.chromium.launch(args=A); g=page(b,1280,720,'http://127.0.0.1:8131/'); start(g); t=time.time(); send(g,'HoldDay',.5)
    for a in (60,300,400,430):
        while time.time()-t<a: g.wait_for_timeout(500)
        canvas(g,R+f's-{a}.png'); print(a,[round(x) for x in fps(g,6000)],flush=True)
    send(g,'HoldQuality',1); g.wait_for_timeout(1500); canvas(g,R+'s-cheap.png'); print('cheap',[round(x) for x in fps(g,6000)]); print([e for e in g.errs if 'EXT_' not in e]); b.close()
