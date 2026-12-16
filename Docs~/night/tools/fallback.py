from drive import *
serve(sys.argv[1]); R='/home/claude/gc/night/real/'
with sync_playwright() as p:
    b=p.chromium.launch(args=A); g=page(b,1280,720,'http://127.0.0.1:8131/'); start(g,'classic'); g.wait_for_timeout(6000); leave(g); start(g); send(g,'HoldQuality',2); g.wait_for_timeout(3000)
    for t in (.29,.5): send(g,'HoldDay',t); g.wait_for_timeout(2500); canvas(g,R+f'f-{t}.png')
    send(g,'HoldDay',.05); g.wait_for_timeout(1500); canvas(g,R+'f-day.png'); print(g.errs[-3:]); b.close()
