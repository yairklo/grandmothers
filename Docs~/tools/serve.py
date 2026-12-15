import http.server,sys,functools
class H(http.server.SimpleHTTPRequestHandler):
    extensions_map={**http.server.SimpleHTTPRequestHandler.extensions_map,'.wasm':'application/wasm','.unityweb':'application/octet-stream'}
    def log_message(self,*a): pass
http.server.ThreadingHTTPServer(('127.0.0.1',8123),functools.partial(H,directory=sys.argv[1])).serve_forever()
