import asyncio,sys,os,time,importlib.util
os.environ['OUT']='/home/claude/gc/night/real/multi'; os.environ['GAME_URL']='http://127.0.0.1:8131/'
from drive import serve
s=importlib.util.spec_from_file_location('play_e2e','/home/claude/gc/wt/pr18/Tests/e2e/play.py'); P=importlib.util.module_from_spec(s); s.loader.exec_module(P)
async def main():
    serve(sys.argv[1]); n=int(sys.argv[2]); teams=n>2
    pw=await P.async_playwright().start(); b=await pw.chromium.launch(args=['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist','--disable-background-timer-throttling','--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows'])
    P.context=await b.new_context(viewport=dict(width=960,height=540)); pages=[await P.new(f'm{i}') for i in range(n)]; h=pages[0]
    await P.host(h,teams=teams,extended=True); await P.join(h,pages[1]); await P.start(h,pages[1])
    for g in pages[2:]: await P.join(h,g); await P.phase(g,'play')
    print('all in play',flush=True); await asyncio.sleep(6)
    for t in (.3,.55):
        await h.evaluate("t=>unityQA.SendMessage('ChaosDirector','HoldDay',t)",t)
        for g in pages:
            await g.keyboard.press('d',delay=150); await g.keyboard.press('w',delay=150); await g.keyboard.press('g',delay=150)
        await asyncio.sleep(5); await P.shots(f'{n}-{t}',*pages); print(t,P.decode(await pages[1].evaluate('framesQA.at(-1)[2]')),flush=True)
    await b.close(); await pw.stop()
asyncio.run(main())
