"""Serves the Web build (Builds/Web) on http://127.0.0.1:8780 with the headers its Brotli files need."""
import functools, http.server, pathlib

TYPES = {".js": "application/javascript", ".wasm": "application/wasm", ".data": "application/octet-stream"}


class Handler(http.server.SimpleHTTPRequestHandler):
    def guess_type(self, path):
        if path.endswith(".br"):
            path = path[:-3]
        for ext, mime in TYPES.items():
            if path.endswith(ext):
                return mime
        return super().guess_type(path)

    def end_headers(self):
        if self.path.split("?")[0].endswith(".br"):
            self.send_header("Content-Encoding", "br")
        self.send_header("Cache-Control", "no-store")
        super().end_headers()


handler = functools.partial(Handler, directory=str(pathlib.Path(__file__).resolve().parent.parent / "Builds" / "Web"))
http.server.ThreadingHTTPServer(("127.0.0.1", 8780), handler).serve_forever()
