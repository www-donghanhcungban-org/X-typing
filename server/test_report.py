"""Tests for report.py over a real connection. Run: python3 server/test_report.py"""
import contextlib
import http.client
import io
import json
import socket
import tempfile
import threading
import time
import unittest
from pathlib import Path

import report

TOKEN = "a-long-enough-token"
READING = "another-long-enough-token"


class Reports(unittest.TestCase):
    def setUp(self):
        folder = tempfile.TemporaryDirectory()
        self.addCleanup(folder.cleanup)
        self.server = report.serve("127.0.0.1", 0, str(Path(folder.name) / "r.sqlite"), TOKEN, READING)
        threading.Thread(target=self.server.serve_forever, daemon=True).start()
        self.addCleanup(self.server.server_close)
        self.addCleanup(self.server.shutdown)

    def ask(self, method, path, body=None, token="", headers=None):
        token = (READING if method == "GET" else TOKEN) if token == "" else token
        link = http.client.HTTPConnection("127.0.0.1", self.server.server_port, timeout=10)
        self.addCleanup(link.close)
        link.request(method, path, body, {**({"Authorization": "Bearer " + token} if token else {}), **(headers or {})})
        answer = link.getresponse()
        return answer.status, answer.read().decode("utf-8")

    def send(self, *items):
        return self.ask("POST", "/report", json.dumps({"app": "1.6.0", "items": items}).encode())

    @staticmethod
    def item(**changes):
        return {"by": "tu", "from": "nghành", "to": "ngành", "before": "các", "count": 3, "undone": 1, **changes}

    def test_counts_add_up(self):
        self.assertEqual(self.send(self.item(), self.item(**{"from": "x", "to": "y", "before": "", "count": 2, "undone": 2}))[0], 200)
        self.assertEqual(self.send(self.item(count=4, undone=0)), (200, '{"stored": 1}'))
        self.assertEqual(self.ask("GET", "/pairs.tsv")[1], "nghành\tngành\t6\tcác\n")
        self.assertEqual(self.ask("GET", "/undone.tsv")[1],
                         "typed\tcorrected\tbefore\tby\tundone\tcount\nx\ty\t\ttu\t2\t2\nnghành\tngành\tcác\ttu\t1\t7\n")

    def test_only_words_are_stored(self):
        bad = [self.item(**{"from": "a b"}), self.item(to="0912345678"), self.item(before="x" * 25), self.item(count=0), self.item(undone=4),
               self.item(count=True), self.item(by="<script>"), self.item(**{"from": None}), "text", None]
        self.assertEqual(self.send(*bad), (200, '{"stored": 0}'))
        self.assertEqual(self.ask("GET", "/pairs.tsv")[1], "")

    def test_token(self):
        for token in (None, " ", "wrong", TOKEN + "x"):
            self.assertEqual(self.ask("GET", "/pairs.tsv", token=token)[0], 401)
            self.assertEqual(self.ask("POST", "/report", b"{}", token=token)[0], 401)
        # Whoever may send may not read what others sent.
        self.assertEqual(self.ask("GET", "/undone.tsv", token=TOKEN)[0], 401)
        self.assertEqual(self.ask("POST", "/report", b"{}", token=READING)[0], 401)
        self.server.reading = ""
        self.assertEqual(self.ask("GET", "/pairs.tsv", token="x")[0], 401)
        self.assertEqual(self.ask("GET", "/health", token=None), (200, "ok\n"))
        with self.assertRaises(SystemExit):
            report.serve("127.0.0.1", 0, ":memory:", "short")
        with self.assertRaises(SystemExit):
            report.serve("127.0.0.1", 0, ":memory:", TOKEN, TOKEN)

    def test_slow_and_rude_clients(self):
        report.SECONDS, old = 1, report.SECONDS
        self.addCleanup(setattr, report, "SECONDS", old)
        said = io.StringIO()
        with contextlib.redirect_stderr(said):
            slow = [socket.create_connection(("127.0.0.1", self.server.server_port), timeout=10) for _ in range(report.CONNECTIONS + 5)]
            for link in slow:
                self.addCleanup(link.close)
                link.sendall(b"POST /report HTTP/1.1\r\n")
            start = time.monotonic()
            for link in slow:
                with contextlib.suppress(OSError):
                    while link.recv(1000):
                        pass
            self.assertLess(time.monotonic() - start, 5)
            # The places are given back right after the connections are cut.
            for _ in range(20):
                with contextlib.suppress(OSError, http.client.HTTPException):
                    if self.ask("GET", "/health")[0] == 200:
                        break
                time.sleep(0.1)
            else:
                self.fail("still full")
        self.assertNotIn("127.0.0.1", said.getvalue())

    def test_not_a_report(self):
        for body in (b"", b"[]", b"{", b"\xff", b'{"app":1,"items":[]}', b'{"app":"1.6.0","items":{}}', b"[" * 60000,
                     json.dumps({"app": "1.6.0", "items": [0] * (report.MOST + 1)}).encode()):
            self.assertEqual(self.ask("POST", "/report", body)[0], 400)
        self.assertEqual(self.ask("POST", "/report", None, headers={"Content-Length": str(report.LARGEST + 1)})[0], 413)
        self.assertEqual(self.ask("POST", "/other", b"{}")[0], 404)
        self.assertEqual(self.ask("GET", "/other")[0], 404)


if __name__ == "__main__":
    unittest.main()
