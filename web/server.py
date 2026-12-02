#!/usr/bin/env python3
"""Serveur HTTP local + proxy CORS /api/tts pour Fish Audio Studio Web (macOS/Linux/Windows)."""
import http.server
import os
import urllib.error
import urllib.request
import webbrowser

PORT = 8765
ROOT = os.path.dirname(os.path.abspath(__file__))


class StudioHandler(http.server.SimpleHTTPRequestHandler):
    def __init__(self, *args, **kwargs):
        super().__init__(*args, directory=ROOT, **kwargs)

    def end_headers(self):
        self.send_header("Access-Control-Allow-Origin", "*")
        self.send_header("Access-Control-Allow-Methods", "GET, POST, OPTIONS")
        self.send_header("Access-Control-Allow-Headers", "Authorization, Content-Type, model")
        super().end_headers()

    def do_OPTIONS(self):
        self.send_response(204)
        self.end_headers()

    def do_POST(self):
        if self.path != "/api/tts":
            self.send_error(404)
            return

        length = int(self.headers.get("Content-Length", "0"))
        body = self.rfile.read(length)
        req = urllib.request.Request(
            "https://api.fish.audio/v1/tts",
            data=body,
            method="POST",
            headers={
                "Authorization": self.headers.get("Authorization", ""),
                "Content-Type": "application/json",
                "model": self.headers.get("model", "s2.1-pro-free"),
            },
        )
        try:
            with urllib.request.urlopen(req, timeout=180) as resp:
                data = resp.read()
                self.send_response(resp.status)
                self.send_header("Content-Type", resp.headers.get("Content-Type", "application/octet-stream"))
                self.send_header("Content-Length", str(len(data)))
                self.end_headers()
                self.wfile.write(data)
        except urllib.error.HTTPError as err:
            data = err.read()
            self.send_response(err.code)
            self.send_header("Content-Type", "text/plain; charset=utf-8")
            self.send_header("Content-Length", str(len(data)))
            self.end_headers()
            self.wfile.write(data)


if __name__ == "__main__":
    webbrowser.open(f"http://127.0.0.1:{PORT}/index.html")
    with http.server.ThreadingHTTPServer(("127.0.0.1", PORT), StudioHandler) as srv:
        print(f"Fish Audio Studio Web actif sur http://127.0.0.1:{PORT}/index.html")
        srv.serve_forever()
