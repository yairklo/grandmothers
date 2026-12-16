"""Host and guest with the local transport: the host walks to every pickup at night and throws. Pictures whenever a power is on or a car is gone."""
import asyncio,sys,os,time
sys.argv=[sys.argv[0]]+sys.argv[1:]
import importlib.util
os.environ['OUT']='/home/claude/gc/night/real/multi'; os.environ['GAME_URL']='http://127.0.0.1:8131/'
from drive import serve
s=importlib.util.spec_from_file_location('play_e2e','/home/claude/gc/wt/pr18/Tests/e2e/play.py'); P=importlib.util.module_from_spec(s); s.loader.exec_module(P)
async def main():
    serve(sys.argv[1]); pw=await P.async_playwright().start(); b=await pw.chromium.launch(args=['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist','--disable-background-timer-throttling','--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows'])
    P.context=await b.new_context(viewport=dict(width=960,height=540)); h,g=[await P.new(f'w{i}') for i in (0,1)]; await g.set_viewport_size(dict(width=320,height=180))
    await P.host(h,extended=True); await P.join(h,g); await P.start(h,g); await asyncio.sleep(5)
    for m,v in (('HoldDay',.5),('HoldQuality',0)): await h.evaluate("([m,v])=>unityQA.SendMessage('ChaosDirector',m,v)",[m,v])
    t=time.time(); n=0; seen=set(); won=False
    while time.time()-t<float(sys.argv[2]):
        await h.bring_to_front(); await asyncio.sleep(.15)
        d=P.decode(await h.evaluate('framesQA.at(-1)[2]'))
        if d['phase']!=1: await asyncio.sleep(1); await h.screenshot(path=P.out/'win.png'); print('phase',d['phase']); won=True; break
        print(round(time.time()-t),d['pos'],d['targets'],d['powers'],flush=True)
        key=(d['powers'],bool(d['exploded']))
        if (d['powers'] or d['exploded']) and (key not in seen or time.time()-last>6): seen.add(key); last=time.time(); await h.screenshot(path=P.out/f'pw-{n}.png'); print(n,bin(d['powers']),d['exploded'],flush=True); n+=1
        import base64,struct
        raw=base64.b64decode((await h.evaluate('framesQA.at(-1)[2]'))[1:]); i0=18+d['mask'].bit_count()*(12+bool(raw[4]&8))
        x,y=d['pos']; cy=min((struct.unpack_from('<hh',raw,i0+5*j+o) for j in range(1) for o in (0,1)),key=lambda q:abs(q[0]+3680))[1]
        T=sorted([q for q in d['targets'] if q[0]<-2750],key=lambda q:abs(q[0]-x)); road=-4130<x<-3230
        if not T and not road:
            if d['powers']&7: await h.keyboard.press('g',delay=130)
            continue
        tx,ty=T[0] if T else (-3000 if x>-3700 else -4400,y)
        safe=road or cy>y+500 or (tx<-4130)
        if abs(ty-y)>200 and not road: k='w' if ty>y else 's'
        elif not safe: continue
        else: k='d' if tx>x+100 else 'a' if tx<x-100 else 'w' if ty>y else 's'
        for _ in range(2): await h.keyboard.press(k,delay=110); await asyncio.sleep(.05)
    await h.screenshot(path=P.out/'pw-last.png'); await b.close(); await pw.stop()
asyncio.run(main())
