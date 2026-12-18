import asyncio, os, base64, struct
from pathlib import Path
from playwright.async_api import async_playwright

out = Path(os.getenv("OUT", "evidence"))
out.mkdir(exist_ok=True)
url = os.getenv("GAME_URL", "http://127.0.0.1:8123/")
root = Path(__file__).parent

async def new(name, mobile=False, local=True):
    p = await context.new_page()
    p.set_default_timeout(90000)
    p.on("console", lambda m: log(name, m.type, m.text))
    p.on("pageerror", lambda e: log(name, "exception", str(e)))
    p.on("requestfailed", lambda r: log(name, "failed", r.url, r.failure))
    if local:
        await p.add_init_script(path=root/"local.js")
    if mobile:
        await p.set_viewport_size(dict(width=844,height=390))
        session = await context.new_cdp_session(p)
        await session.send("Emulation.setTouchEmulationEnabled", {"enabled": True})
    await p.goto(url)
    await p.wait_for_selector('[data-mode=online]')
    return p

def log(*args):
    with (out/"console.log").open("a") as f:
        print(*args, file=f)

async def host(p, teams=False, extended=True):
    await p.click('[data-mode=teams]' if teams else '[data-mode=online]')
    rule = "extended" if extended else "classic"
    await p.click(f"label:has([value={rule}])")
    await p.click('#team-random' if teams else '#create')

async def init():
    global pw, browser, context
    pw = await async_playwright().start()
    browser = await pw.chromium.launch(executable_path=os.getenv('CHROME','/usr/bin/chromium'),
        args=['--enable-unsafe-swiftshader','--disable-background-timer-throttling','--disable-renderer-backgrounding','--disable-backgrounding-occluded-windows'])
    context = await browser.new_context(viewport=dict(width=800,height=450))

async def join(h, g):
    await h.wait_for_function("window.qaId?.includes('crossing')")
    code = await h.evaluate("qaId.slice(-6)")
    await g.fill('#code', code)
    await g.click('#join')

async def phase(p, view):
    await p.wait_for_selector(f'#game[data-view="{view}"]')

async def shots(name, *pages):
    await asyncio.gather(*(p.screenshot(path=out/f"{name}-{i}.png") for i,p in enumerate(pages)))

async def start(h,*others):
    await asyncio.gather(*(phase(p,'title') for p in (h,*others)))
    await h.click('#advance')
    await asyncio.gather(*(phase(p,'play') for p in (h,*others)))


def decode(packet):
    b = base64.b64decode(packet[1:])
    flags, mask = b[4], b[13]
    n = mask.bit_count()
    d = dict(mask=mask, extended=bool(flags & 4), phase=flags & 3,
             pos=struct.unpack_from('<hh', b, 18))
    i = 18 + n*(12 + bool(flags & 8)) + 50
    if flags & 4:
        day, exploded, count = struct.unpack_from('<HHB', b, i)
        i += 5
        cars = 0
        for _ in range(count):
            active = bool(b[i] & 16)
            cars += active
            exploded |= b[i] & 32
            i += 1 + 5*active
        items = b[i]
        d['targets'] = [struct.unpack_from('<hh', b, i+3+7*j) for j in range(items)]
        d['second'] = struct.unpack_from('<hh', b, 30+bool(flags & 8))
        i += 1 + 7*items
        powers = 0
        for _ in range(n):
            bits = int.from_bytes(b[i:i+2], 'little') & 511
            powers |= bits
            i += 2 + bits.bit_count()
        d.update(day=round(day/65536,3), exploded=exploded, cars=cars,
                 items=items, powers=powers)
    return d

async def report(h, g, extended=True, players=2):
    # Read the guest first so in-flight frames don't look like extra packets.
    received = await g.evaluate("framesQA.slice()")
    sent = await h.evaluate("framesQA.slice()")
    from collections import Counter
    assert not (Counter(x[2] for x in received) - Counter(x[2] for x in sent))
    data = [decode(s) for _,_,s in received]
    assert all(d['extended'] == extended for d in data)
    playing = [d for d in data if d['phase']==1 and d['mask'].bit_count()==players]
    assert len(playing) >= 3
    elapsed = (received[-1][1] - received[0][1])/1000
    print(len(data), 'frames', round(len(data)/elapsed,2), 'packets/s',
          len(set(d['pos'] for d in playing)), 'first player positions',
          {k:max(d[k] for d in playing) for k in ('day','items','cars','powers','exploded')} if extended else 'Classic')
    return playing

async def walk(p,key,count):
    for _ in range(count):
        await p.keyboard.press(key,delay=80)
        await asyncio.sleep(.12)

async def teams(h,g,t):
    await host(h, teams=True)
    await join(h,g)
    await start(h,g)
    await join(h,t)
    await phase(t,'play')
    await asyncio.sleep(5)
    await shots('teams',h,g,t)
    for p in (g,t):
        await report(h,p,players=3)
    await t.click('#leave')
    await phase(t,'menu')
    await asyncio.sleep(3)
    assert decode(await g.evaluate("framesQA.at(-1)[2]"))['mask'].bit_count()==2
    await shots('after-leave',h,g)
    await h.evaluate('dropQA()')
    await phase(g,'menu')
    await shots('disconnect',g)

async def collect(p, slot):
    # Read only. Use normal key presses to pursue the nearest visible pickup.
    keys = [('d','a','w','s'), ('ArrowRight','ArrowLeft','ArrowUp','ArrowDown')][slot]
    while True:
        state = decode(await p.evaluate('framesQA.at(-1)[2]'))
        if state['phase'] != 1:
            return
        x,y = state['second' if slot else 'pos']
        if state['powers']:
            await p.keyboard.press('l' if slot else 'g',delay=75)
        elif state['targets']:
            a,c = min(state['targets'],key=lambda pt: abs(x-pt[0])+abs(y-pt[1]))
            key = (0 if a>x else 1) if abs(a-x)>130 else (2 if c>y else 3)
            await p.keyboard.press(keys[key],delay=75)
        await asyncio.sleep(.15)

async def duel(h,g,extended=True):
    await host(h,extended=extended)
    await join(h,g)
    await start(h,g)
    await asyncio.sleep(8)
    await shots('day' if extended else 'classic',h,g)
    await asyncio.gather(walk(h,'d',8),walk(g,'ArrowLeft',8))
    await walk(h,'g',3)
    if extended:
        tasks = [asyncio.create_task(collect(p,i)) for i,p in enumerate((h,g))]
        seen = set()
        try:
            async with asyncio.timeout(600):
                while not {'night','traffic','sunrise'} <= seen:
                    d = decode(await g.evaluate('framesQA.at(-1)[2]'))
                    assert d['phase']==1
                    for name, ready in [('night',.45<d['day']<.7), ('traffic',d['cars']),
                                        ('power',d['powers']), ('explosion',d['exploded']),
                                        ('sunrise','night' in seen and d['day']<.15)]:
                        if ready and name not in seen:
                            await shots(name,h,g)
                            seen.add(name)
                    await asyncio.sleep(.4)
        finally:
            for task in tasks:
                task.cancel()
            for result in await asyncio.gather(*tasks, return_exceptions=True):
                if isinstance(result, Exception):
                    raise result
    data = await report(h,g,extended)
    assert len({d['pos'] for d in data}) > 1
    if extended:
        assert any(d['items'] for d in data)
        assert any(d['cars'] for d in data)
    else:
        await h.evaluate((root/'cross.js').read_text())
        await h.wait_for_selector('#game[data-view="win"]',timeout=600000)
        await phase(g,'win')
        await shots('victory',h,g)
        await h.click('#advance')
        await start(h,g)
        for page in (h,g):
            score = await page.get_attribute('#game','data-score')
            assert score.split(',')[1:] == ['1','0','classic']
        await shots('rematch',h,g)
    await g.click('#leave')
    await phase(h,'menu')

async def set_name(p, value):
    await p.fill('#player-name', value)
    await p.locator('#player-name').blur()

async def read_stats_table(p):
    return await p.evaluate("""() => {
        const rows = [...document.querySelectorAll('#stats-table tbody tr')].map(tr => ({
            name: tr.querySelector('.pname')?.textContent?.replace(/ \\(you\\)$/, '') || '',
            cells: [...tr.querySelectorAll('td.col-num')].map(td => td.textContent.trim())
        }));
        const totals = [...document.querySelectorAll('#stats-table tfoot tr')].map(tr => ({
            team: tr.querySelector('th')?.textContent?.trim() || '',
            cells: [...tr.querySelectorAll('td.col-num')].map(td => td.textContent.trim())
        }));
        const awards = [...document.querySelectorAll('#stats-awards .award')].map(a => a.textContent.trim());
        const score = document.getElementById('stats-score')?.textContent?.trim() || '';
        return { rows, totals, awards, score };
    }""")

async def names_stats(h, g, t):
    # Host + 2 guests: names arrive in lobby, appear during play, and end-of-round stats match on all 3 screens.
    names = ('Host Bea', 'Guest Dot', 'Guest Lou')
    for page, name in zip((h, g, t), names):
        await set_name(page, name)
    await host(h, teams=True, extended=False)
    await join(h, g)
    await join(h, t)
    for page in (h, g, t):
        await phase(page, 'title')
        await page.wait_for_function(
            "expected => expected.every(n => document.getElementById('teams').textContent.includes(n))",
            arg=list(names), timeout=30000
        )
    await shots('names-lobby', h, g, t)
    await start(h, g, t)
    await asyncio.sleep(5)
    await shots('names-play', h, g, t)
    # Drive host (P1) across to win while guests stay active.
    await h.evaluate((root/'cross.js').read_text())
    await asyncio.gather(*(p.wait_for_selector('#stats-screen:not([hidden])', timeout=600000) for p in (h, g, t)))
    await asyncio.sleep(0.5)
    await shots('names-stats-round', h, g, t)
    round_views = await asyncio.gather(*(read_stats_table(p) for p in (h, g, t)))
    assert round_views[0] == round_views[1] == round_views[2], f"round stats mismatch: {round_views}"
    assert set(r['name'] for r in round_views[0]['rows']) == set(names), f"missing names: {round_views[0]['rows']}"
    assert len(round_views[0]['totals']) == 2, f"expected team totals: {round_views[0]['totals']}"
    assert len(round_views[0]['awards']) >= 1, f"expected awards: {round_views[0]['awards']}"
    # Switch all 3 screens to All rounds and verify session totals also match.
    for page in (h, g, t):
        await page.click('#stats-scope [data-scope="total"]')
    await shots('names-stats-total', h, g, t)
    total_views = await asyncio.gather(*(read_stats_table(p) for p in (h, g, t)))
    assert total_views[0] == total_views[1] == total_views[2], f"total stats mismatch: {total_views}"
    print('PASS names_stats: 3 screens matched names, round stats, awards and session totals', round_views[0])
    await h.evaluate('dropQA()')
    await asyncio.gather(phase(g, 'menu'), phase(t, 'menu'))

async def main():
    await init()
    scenarios = os.getenv('SCENARIOS', 'extended,teams,classic,names_stats').split(',')
    try:
        for scenario in scenarios:
            scenario = scenario.strip()
            if not scenario:
                continue
            pages = await asyncio.gather(*(new(scenario+str(i), i==1)
                                           for i in range(3 if scenario in ('teams', 'names_stats') else 2)))
            try:
                if scenario == 'teams':
                    await teams(*pages)
                elif scenario == 'names_stats':
                    await names_stats(*pages)
                else:
                    await duel(*pages, extended=scenario=='extended')
            finally:
                await asyncio.gather(*(p.close() for p in pages))
    finally:
        await browser.close()
        await pw.stop()

if __name__ == '__main__':
    asyncio.run(main())
