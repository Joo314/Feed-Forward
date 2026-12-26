import json
import threading
import urllib.error
import urllib.request
from http.server import ThreadingHTTPServer

import pytest

from tools.photo_live import find_photos, make_handler


def fake_check(data):
    if data == b"bad":
        raise ValueError("not a photo")
    return {"decision": "retake", "reasons": ["FACE"], "faceScore": 0.9}


@pytest.fixture
def site(tmp_path):
    (tmp_path / "face").mkdir()
    (tmp_path / "face" / "one 1.jpg").write_bytes(b"jpg")
    (tmp_path / "secret.txt").write_text("no")
    server = ThreadingHTTPServer(("127.0.0.1", 0), make_handler(fake_check, find_photos(tmp_path)))
    threading.Thread(target=server.serve_forever, daemon=True).start()
    yield f"http://127.0.0.1:{server.server_port}"
    server.shutdown()


def get(url, data=None):
    try:
        with urllib.request.urlopen(urllib.request.Request(url, data=data)) as r:
            return r.status, r.read()
    except urllib.error.HTTPError as e:
        return e.code, e.read()


def test_lists_and_serves_only_the_photos(site):
    names = json.loads(get(site + "/list")[1])
    assert names == ["face/one%201.jpg"]
    assert get(site + "/img/" + names[0]) == (200, b"jpg")
    assert get(site + "/img/../secret.txt")[0] == 404
    assert get(site + "/")[0] == 200


def test_check_answers_and_refuses_bad_files(site):
    status, body = get(site + "/check", b"photo")
    assert status == 200 and json.loads(body)["reasons"] == ["FACE"]
    assert get(site + "/check", b"bad")[0] == 422
