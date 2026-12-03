# -*- coding: utf-8 -*-
"""
Drive Film Vision from the command line, through its automation pipe (src/AUTOMATION.md).
Standard library only. Every call prints the JSON result.

    python tools/fvctl.py state
    python tools/fvctl.py page model
    python tools/fvctl.py teach "D:/films/golden.png" --wait
    python tools/fvctl.py click FourierModel
    python tools/fvctl.py set SimilarityBox 0.6
    python tools/fvctl.py click "Find regions" --wait
    python tools/fvctl.py pick G2-03
    python tools/fvctl.py screenshot C:/tmp/model.png page
    python tools/fvctl.py controls

Arguments go as positional JSON-RPC params, typed on the way: 12 -> int, 0.6 -> float, true/false -> bool,
anything else a string. --wait calls waitIdle after the command and prints its state instead; --pipe NAME or
--pid N picks a window when several run (default: the one in %LOCALAPPDATA%/FilmVision/automation.json, else
the only FilmVision pipe).
"""
import json
import os
import sys

PIPES = "\\\\.\\pipe\\"


def find_pipe(pid=None, name=None):
    if name:
        return PIPES + name
    if pid:
        return PIPES + "FilmVision.{}".format(pid)
    names = sorted(n for n in os.listdir(PIPES) if n.startswith("FilmVision."))
    discovery = os.path.join(os.environ.get("LOCALAPPDATA", ""), "FilmVision", "automation.json")
    try:
        with open(discovery, encoding="utf-8") as f:
            last = json.load(f)["pipe"]
        if last in names:
            return PIPES + last
    except (OSError, ValueError, KeyError):
        pass
    if len(names) == 1:
        return PIPES + names[0]
    if not names:
        sys.exit("no FilmVision window with automation is running (Debug build, or FILMVISION_AUTOMATION=1)")
    sys.exit("several windows run, pick one with --pid: " + ", ".join(names))


class Client:
    def __init__(self, path):
        self.f = open(path, "r+b", buffering=0)
        self.next_id = 0

    def call(self, method, params):
        self.next_id += 1
        body = json.dumps({"jsonrpc": "2.0", "id": self.next_id, "method": method, "params": params}).encode("utf-8")
        self.f.write(b"Content-Length: %d\r\n\r\n" % len(body) + body)
        reply = json.loads(self._read())
        if "error" in reply:
            err = reply["error"]
            sys.exit("error {}: {}".format(err.get("code"), err.get("message")))
        return reply["result"]

    def _read(self):
        length = None
        while True:
            line = b""
            while not line.endswith(b"\r\n"):
                ch = self.f.read(1)
                if not ch:
                    sys.exit("the window closed the pipe")
                line += ch
            line = line.strip()
            if not line:
                break
            name, _, value = line.partition(b":")
            if name.strip().lower() == b"content-length":
                length = int(value)
        data = b""
        while len(data) < length:
            data += self.f.read(length - len(data))
        return data.decode("utf-8")


def typed(text):
    if text in ("true", "false"):
        return text == "true"
    for kind in (int, float):
        try:
            return kind(text)
        except ValueError:
            pass
    return text


def main(argv):
    args, wait, pid, pipe = [], False, None, None
    it = iter(argv)
    for a in it:
        if a == "--wait":
            wait = True
        elif a == "--pid":
            pid = next(it)
        elif a == "--pipe":
            pipe = next(it)
        else:
            args.append(a)
    if not args or args[0] in ("-h", "--help"):
        print(__doc__)
        return
    client = Client(find_pipe(pid, pipe))
    result = client.call(args[0], [typed(a) for a in args[1:]])
    if wait and args[0] != "waitIdle":
        result = client.call("waitIdle", [])
    json.dump(result, sys.stdout, ensure_ascii=False, indent=1)
    print()


if __name__ == "__main__":
    main(sys.argv[1:])
