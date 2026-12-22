"""Receives corrected word pairs from X-Typing and lists the ones users took back.

XT_REPORT_TOKEN=<what users enter> XT_READ_TOKEN=<only for you> python3 server/report.py [--host 127.0.0.1] [--port 8787] [--db reports.sqlite]

POST /report       what X-Typing sends
GET  /undone.tsv   (with XT_READ_TOKEN) corrections users took back: mistakes of the program, most frequent first
GET  /pairs.tsv    (with XT_READ_TOKEN) corrections users kept, in the format that "Tests.exe Spelling" and "Tests.exe Tune" read
GET  /health       answers "ok" without a token

Both tokens are random texts of at least 16 characters. Without XT_READ_TOKEN nothing can be read
over the network, only in the database itself.

Only the standard library is used. It speaks plain http: put it behind a proxy with https when
it must be reached from outside the local network.
"""
import argparse
import contextlib
import datetime
import hmac
import io
import json
import os
import re
import sqlite3
import threading
import time
import unicodedata
from http.server import BaseHTTPRequestHandler, ThreadingHTTPServer

LARGEST = 256 * 1024
MOST = 2000
CONNECTIONS = 32
SECONDS = 30
WORD = re.compile(r"[^\W\d_]{1,24}")
LABEL = re.compile(r"[\w.:/@ -]{1,100}")


def clean(item):
    """The row for one item, or None when it is not what X-Typing sends."""
    if not isinstance(item, dict):
        return None
    words = [item.get(name) for name in ("from", "to", "before")]
    if not all(isinstance(w, str) for w in words) or not isinstance(item.get("by"), str):
        return None
    wrong, right, before = (unicodedata.normalize("NFC", w).lower() for w in words)
    count, undone = item.get("count"), item.get("undone")
    if (type(count) is not int or type(undone) is not int or not 0 < count <= 100000 or not 0 <= undone <= count
            or not WORD.fullmatch(wrong) or not WORD.fullmatch(right) or before and not WORD.fullmatch(before)
            or not LABEL.fullmatch(item["by"])):
        return None
    return item["by"], wrong, right, before, count, undone


class Store:
    def __init__(self, path):
        self.lock = threading.Lock()
        self.path = path
        with self.open() as db:
            db.execute("CREATE TABLE IF NOT EXISTS fixes (day TEXT, app TEXT, by TEXT, wrong TEXT, right TEXT, before TEXT,"
                       " count INTEGER, undone INTEGER, PRIMARY KEY (day, app, by, wrong, right, before)) WITHOUT ROWID")

    @contextlib.contextmanager
    def open(self):
        with self.lock, contextlib.closing(sqlite3.connect(self.path)) as db, db:
            yield db

    def add(self, app, rows):
        day = datetime.datetime.now(datetime.timezone.utc).date().isoformat()
        with self.open() as db:
            db.executemany("INSERT INTO fixes VALUES (?,?,?,?,?,?,?,?) ON CONFLICT DO UPDATE SET"
                           " count = count + excluded.count, undone = undone + excluded.undone", [(day, app, *row) for row in rows])

    def pairs(self):
        with self.open() as db:
            rows = db.execute("SELECT wrong, right, SUM(count - undone) AS n, before FROM fixes GROUP BY wrong, right, before"
                              " HAVING n > SUM(undone) ORDER BY n DESC, wrong, right, before").fetchall()
        return "".join(f"{wrong}\t{right}\t{n}\t{before}\n" for wrong, right, n, before in rows)

    def undone(self):
        with self.open() as db:
            rows = db.execute("SELECT wrong, right, before, by, SUM(undone) AS n, SUM(count) FROM fixes GROUP BY wrong, right, before, by"
                              " HAVING n > 0 ORDER BY n DESC, wrong, right, before, by").fetchall()
        return "typed\tcorrected\tbefore\tby\tundone\tcount\n" + "".join("\t".join(map(str, row)) + "\n" for row in rows)


class Limited(io.RawIOBase):
    """Reads from a connection until its time is up. The usual timeout starts again with every byte."""
    def __init__(self, link):
        self.link, self.end = link, time.monotonic() + SECONDS

    def readable(self):
        return True

    def readinto(self, buffer):
        self.link.settimeout(max(0.001, self.end - time.monotonic()))
        return self.link.recv_into(buffer)


class Handler(BaseHTTPRequestHandler):
    def setup(self):
        super().setup()
        self.rfile = io.BufferedReader(Limited(self.connection))

    server_version = "X-Typing-report"
    sys_version = ""

    def answer(self, status, text="", kind="text/plain; charset=utf-8"):
        body = text.encode("utf-8")
        self.send_response(status)
        self.send_header("Content-Type", kind)
        self.send_header("Content-Length", str(len(body)))
        self.send_header("X-Content-Type-Options", "nosniff")
        self.send_header("Cache-Control", "no-store")
        self.end_headers()
        self.wfile.write(body)

    def known(self, token):
        given = self.headers.get("Authorization", "").encode("utf-8", "replace")
        return bool(token) and hmac.compare_digest(given, b"Bearer " + token.encode("utf-8"))

    def do_GET(self):
        if self.path == "/health":
            return self.answer(200, "ok\n")
        if not self.known(self.server.reading):
            return self.answer(401, "wrong token\n")
        if self.path == "/pairs.tsv":
            return self.answer(200, self.server.store.pairs())
        if self.path == "/undone.tsv":
            return self.answer(200, self.server.store.undone())
        return self.answer(404)

    def do_POST(self):
        self.close_connection = True
        length = self.headers.get("Content-Length", "")
        if not re.fullmatch(r"[0-9]{1,9}", length) or int(length) > LARGEST:
            return self.answer(413)
        # Read before any refusal: closing with bytes unread would lose the answer on the way.
        body = self.rfile.read(int(length))
        if self.path != "/report":
            return self.answer(404)
        if not self.known(self.server.sending):
            return self.answer(401, "wrong token\n")
        try:
            report = json.loads(body)
            items, app = report["items"], report["app"]
        except (ValueError, KeyError, TypeError, RecursionError):
            return self.answer(400, "not a report\n")
        if not isinstance(items, list) or len(items) > MOST or not isinstance(app, str) or not re.fullmatch(r"[0-9.]{1,20}", app):
            return self.answer(400, "not a report\n")
        rows = [row for row in map(clean, items) if row]
        self.server.store.add(app, rows)
        return self.answer(200, json.dumps({"stored": len(rows)}), "application/json")

    def log_message(self, format, *args):
        """Keeps addresses of users out of any log."""


class Server(ThreadingHTTPServer):
    daemon_threads = True

    def __init__(self, address, store, sending, reading):
        super().__init__(address, Handler)
        self.store, self.sending, self.reading = store, sending, reading
        self.places = threading.BoundedSemaphore(CONNECTIONS)

    def process_request(self, request, client_address):
        if not self.places.acquire(blocking=False):
            return self.shutdown_request(request)
        try:
            super().process_request(request, client_address)
        except BaseException:
            self.places.release()
            raise

    def process_request_thread(self, request, client_address):
        try:
            super().process_request_thread(request, client_address)
        finally:
            self.places.release()

    def handle_error(self, request, client_address):
        """Says nothing: the default would print the address of the user."""


def serve(host, port, path, sending, reading=""):
    if len(sending) < 16 or reading and (len(reading) < 16 or reading == sending):
        raise SystemExit("Set XT_REPORT_TOKEN, and XT_READ_TOKEN if you want to read over the network, "
                         "to two different random texts of at least 16 characters.")
    return Server((host, port), Store(path), sending, reading)


def main():
    parser = argparse.ArgumentParser(description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    parser.add_argument("--host", default="127.0.0.1")
    parser.add_argument("--port", type=int, default=8787)
    parser.add_argument("--db", default="reports.sqlite")
    args = parser.parse_args()
    server = serve(args.host, args.port, args.db, os.environ.get("XT_REPORT_TOKEN", ""), os.environ.get("XT_READ_TOKEN", ""))
    print(f"Listening on http://{args.host}:{server.server_port}")
    try:
        server.serve_forever()
    except KeyboardInterrupt:
        pass


if __name__ == "__main__":
    main()
