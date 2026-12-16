"""python3 drive.py <root dir> <prefix> <w> <h> <positions...>   holds the day and takes pictures of the canvas"""
import sys, time, functools, http.server, threading
sys.path.insert(0, '/home/claude/gc/night')
from playwright.sync_api import sync_playwright
A=['--use-gl=angle','--use-angle=swiftshader','--enable-unsafe-swiftshader','--ignore-gpu-blocklist']
HOOK="""if(__KEEP__){const g=HTMLCanvasElement.prototype.getContext;HTMLCanvasElement.prototype.getContext=function(t,o){return g.call(this,t,Object.assign({},o,{preserveDrawingBuffer:true}))}}"""
view="document.getElementById('game').dataset.view"
def serve(root, port=8131):
    class H(http.server.SimpleHTTPRequestHandler):
        extensions_map={**http.server.SimpleHTTPRequestHandler.extensions_map,'.wasm':'application/wasm','.unityweb':'application/octet-stream'}
        def log_message(self,*a): pass
        def do_GET(self):
            if self.path.split('?')[0]!='/': return super().do_GET()
            d=open(root+'/index.html').read(); assert 'createUnityInstance(canvas' in d
            d=d.replace('createUnityInstance(canvas','(function(c,o,p){return createUnityInstance(c,o,p).then(function(u){window.unityQA=u;return u})})(canvas',1).encode()
            self.send_response(200); self.send_header('Content-Type','text/html'); self.send_header('Content-Length',str(len(d))); self.end_headers(); self.wfile.write(d)
    s=http.server.ThreadingHTTPServer(('127.0.0.1',port),functools.partial(H,directory=root)); threading.Thread(target=s.serve_forever,daemon=True).start(); return s
def page(b,w,h,url,keep=True):
    ph=w<1000
    c=b.new_context(viewport={'width':w,'height':h},is_mobile=ph,has_touch=ph) if ph else b.new_context(viewport={'width':w,'height':h})
    g=c.new_page(); g.errs=[]; g.logs=[]
    g.add_init_script(HOOK.replace('__KEEP__','true' if keep else 'false'))
    g.on('console',lambda m:(g.logs.append(m.text[:200]), g.errs.append(m.text[:300]) if m.type=='error' or any(x in m.text for x in ('xception','Null','hader','Night')) else None)); g.on('pageerror',lambda e:g.errs.append('PAGE '+str(e)[:300]))
    g.goto(url); g.wait_for_selector('#menu:not([hidden])',timeout=90000); g.wait_for_timeout(800); return g
def wait_view(g,v,t=30000): g.wait_for_function(f"{view}==='{v}'",timeout=t)
def start(g, rules='extended', mode='local'):
    g.click(f'[data-mode={mode}]'); g.check(f'[name=rules][value={rules}]',force=True); g.click('#local' if mode=='local' else '[data-bot=easy]')
    wait_view(g,'title'); g.wait_for_timeout(700)
    if g.is_visible('#advance'): g.click('#advance')
    else: g.keyboard.press('x')
    wait_view(g,'play')
def leave(g): g.click('#leave'); g.wait_for_selector('#menu:not([hidden])',timeout=40000); g.wait_for_timeout(900)
def send(g,m,v): g.evaluate("([m,v])=>unityQA.SendMessage('ChaosDirector',m,v)",[m,v])
def canvas(g,path):
    import base64
    d=g.evaluate("()=>new Promise(r=>requestAnimationFrame(()=>r(document.getElementById('unity-canvas').toDataURL('image/png'))))")
    open(path,'wb').write(base64.b64decode(d.split(',')[1]))
def fps(g,ms=6000): return g.evaluate("ms=>new Promise(r=>{const t=[];let a=performance.now();const s=a;function f(n){t.push(n-a);a=n;if(n-s<ms)requestAnimationFrame(f);else{t.sort((x,y)=>x-y);r([t.length,t[t.length>>1],t.reduce((x,y)=>x+y)/t.length])}}requestAnimationFrame(f)})",ms)
if __name__=='__main__':
    root,pre,w,h=sys.argv[1:5]; serve(root)
    with sync_playwright() as p:
        b=p.chromium.launch(args=A); g=page(b,int(w),int(h),'http://127.0.0.1:8131/'); start(g); g.wait_for_timeout(5000)
        for t in sys.argv[5:]:
            send(g,'HoldQuality',0); send(g,'HoldDay',float(t)); g.wait_for_timeout(2500)
            canvas(g,f'/home/claude/gc/night/real/{pre}-{t}.png'); g.screenshot(path=f'/home/claude/gc/night/real/{pre}-{t}-page.png'); print(t,fps(g,3000),flush=True)
        print('errors',g.errs[:12]); b.close()
