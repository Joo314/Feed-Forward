"""Local page that runs the photo check live: first on a folder of test photos, then on your own camera or file.

    python tools/photo_live.py                              camera and file only
    python tools/photo_live.py datasets/people_box_test     also shows every photo of its sub-folders

Open http://localhost:8098. Only this computer can reach it, and it stores no photo.
"""
import argparse
import json
import sys
import threading
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer
from pathlib import Path
from urllib.parse import quote, unquote

sys.path.insert(0, str(Path(__file__).resolve().parents[1]))

PAGE = Path(__file__).with_suffix(".html")
PORT = 8098
MAX_BYTES = 10 * 1024 * 1024
TYPES = {".jpg": "image/jpeg", ".jpeg": "image/jpeg", ".png": "image/png"}


def find_photos(folder: Path | None) -> dict[str, Path]:
    """Photos of the sub-folders, by "group/name". Only these can be served."""
    if folder is None:
        return {}
    return {f"{p.parent.name}/{p.name}": p for p in sorted(folder.glob("*/*")) if p.suffix.lower() in TYPES}


def make_handler(check, photos: dict[str, Path]):
    lock = threading.Lock()

    class Handler(BaseHTTPRequestHandler):
        def log_message(self, *args):
            pass

        def reply(self, body: bytes, kind="application/json", status=200):
            self.send_response(status)
            self.send_header("Content-Type", kind)
            self.send_header("Content-Length", str(len(body)))
            self.end_headers()
            self.wfile.write(body)

        def do_GET(self):
            photo = photos.get(unquote(self.path.removeprefix("/img/")))
            if self.path == "/":
                self.reply(PAGE.read_bytes(), "text/html; charset=utf-8")
            elif self.path == "/list":
                self.reply(json.dumps([quote(name) for name in photos]).encode())
            elif photo:
                self.reply(photo.read_bytes(), TYPES[photo.suffix.lower()])
            else:
                self.reply(b"{}", status=404)

        def do_POST(self):
            size = int(self.headers.get("Content-Length", 0))
            if size > MAX_BYTES:
                self.reply(b"{}", status=413)
                return
            data = self.rfile.read(size)
            try:
                with lock:
                    result = check(data)
                self.reply(json.dumps({k: result.get(k) for k in ("decision", "reasons", "faceScore", "brandScore")}).encode())
            except ValueError as error:      # PhotoError: not a photo the check can read
                self.reply(json.dumps({"error": str(error)}).encode(), status=422)

    return Handler


def main() -> None:
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("folder", type=Path, nargs="?")
    photos = find_photos(parser.parse_args().folder)
    from app.photo import PhotoChecker

    print(f"http://localhost:{PORT}  ({len(photos)} photos)")
    ThreadingHTTPServer(("127.0.0.1", PORT), make_handler(PhotoChecker().check, photos)).serve_forever()


if __name__ == "__main__":
    main()
