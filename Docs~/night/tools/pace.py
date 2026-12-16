from drive import *
for root in sys.argv[1:]:
    s=serve(root)
    with sync_playwright() as p:
        b=p.chromium.launch(args=A); g=page(b,1280,720,'http://127.0.0.1:8131/',False); start(g); t=time.time(); r=[]
        for a in (8,28,44,60,72):
            while time.time()-t<a: g.wait_for_timeout(200)
            r.append('%d s: %.0f ms'%(a,fps(g,7000)[2]))
        print(root[-12:],r,flush=True); b.close()
    s.shutdown(); s.server_close()
