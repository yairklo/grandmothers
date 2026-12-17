from drive import *
import numpy as np
from PIL import Image
root=sys.argv[1]; R='/home/claude/gc/night/real/'
load=lambda n: np.asarray(Image.open(R+n).convert('RGB')).astype(int)
def scenery(g,n):
    """Median of several frames = the static board without cars."""
    f=[]
    for i in range(7): canvas(g,f'/tmp/sc{i}.png'); f.append(np.asarray(Image.open(f'/tmp/sc{i}.png').convert('RGB'))); g.wait_for_timeout(900)
    m=np.median(np.stack(f),0).astype(np.uint8); Image.fromarray(m).save(R+n); return m.astype(int)
serve(root)
with sync_playwright() as p:
    b=p.chromium.launch(args=A); g=page(b,1280,720,'http://127.0.0.1:8131/')
    start(g,'classic'); g.wait_for_timeout(6000); c0=scenery(g,'v-classic.png'); leave(g)
    start(g); g.wait_for_timeout(2000); send(g,'HoldDay',.05); g.wait_for_timeout(4500); d=scenery(g,'v-day.png')
    send(g,'HoldDay',.5); g.wait_for_timeout(2000); canvas(g,R+'v-night.png'); send(g,'HoldDay',.05); g.wait_for_timeout(1200); d2=scenery(g,'v-day2.png')
    send(g,'HoldDay',.5); g.wait_for_timeout(1500); leave(g); start(g,'classic'); g.wait_for_timeout(6000); c1=scenery(g,'v-classic2.png'); canvas(g,R+'v-classic2-live.png'); leave(g)
    start(g); g.wait_for_timeout(1500); send(g,'HoldDay',.6); g.wait_for_timeout(2500); canvas(g,R+'v-again.png')
    for n,a in (('day',d),('day after night',d2),('classic after leave at night',c1)):
        diff=np.abs(a-c0).max(-1); print(n,'pixels different from Classic: %.3f%%'%(100*(diff>0).mean()), 'outside the river and people: %.4f%%'%(100*(np.delete(diff,np.r_[860:1035,0:120,1780:1920],1)>0).mean()))
    print('errors',[e for e in g.errs if 'EXT_' not in e]); b.close()
