# -*- coding: utf-8 -*-
"""
Drive the Line camera lab (its Teach or Inspect part) from the command line, through the part's automation pipe
(AUTOMATION.md). Standard library only. Every call prints the JSON result.

    python tools/ctl.py state
    python tools/ctl.py open E:/pictures/film.png --wait
    python tools/ctl.py do plate E:/pictures/lg_plate.png --wait
    python tools/ctl.py stage 3 --wait
    python tools/ctl.py do teach --wait
    python tools/ctl.py --app inspect do openModel C:/tmp/lg_model --wait
    python tools/ctl.py --app inspect do case open --wait
    python tools/ctl.py set similarity 0.6 --wait
    python tools/ctl.py click "Find again" --wait
    python tools/ctl.py pick 12
    python tools/ctl.py screenshot C:/tmp/map.png map
    python tools/ctl.py controls

Arguments go as positional JSON-RPC params, typed on the way: 12 -> int, 0.6 -> float, true/false -> bool,
anything else a string (a window's own command, do, takes strings only); a relative path (it has a slash or a backslash) is
made absolute, as the window runs in its own folder. --wait calls waitIdle after the command
and prints its state instead. --app teach (the default) or inspect picks the program; --pipe NAME or --pid N picks
a window when several run (default: the one in %LOCALAPPDATA%/LineCameraLab/<app>/automation.json, else the only
pipe of that program).
"""
import json
import os
import sys

PIPES = "\\\\.\\pipe\\"


APPS = {"teach": "LabTeach", "inspect": "LabInspect"}


def find_pipe(app, pid=None, name=None):
    if name:
        return PIPES + name
    if pid:
        return PIPES + "{}.{}".format(app, pid)
    names = sorted(n for n in os.listdir(PIPES) if n.startswith(app + "."))
    discovery = os.path.join(os.environ.get("LOCALAPPDATA", ""), "LineCameraLab", app, "automation.json")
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
        sys.exit("no {} window with automation is running (Debug build, or LAB_AUTOMATION=1)".format(app))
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


def pathish(text):
    """A file or folder path given relative to here: the window has its own working folder, so it goes absolute."""
    return ("/" in text or "\\" in text) and not os.path.isabs(text) and "://" not in text


def typed(text):
    if pathish(text):
        return os.path.abspath(text)
    if text in ("true", "false"):
        return text == "true"
    for kind in (int, float):
        try:
            return kind(text)
        except ValueError:
            pass
    return text


def main(argv):
    args, wait, pid, pipe, app = [], False, None, None, "teach"
    it = iter(argv)
    for a in it:
        if a == "--wait":
            wait = True
        elif a == "--pid":
            pid = next(it)
        elif a == "--pipe":
            pipe = next(it)
        elif a == "--app":
            app = next(it)
            if app not in APPS:
                sys.exit("--app is teach or inspect")
        else:
            args.append(a)
    if not args or args[0] in ("-h", "--help"):
        print(__doc__)
        return
    client = Client(find_pipe(APPS[app], pid, pipe))
    params = [os.path.abspath(a) if pathish(a) else a for a in args[1:]] if args[0] == "do" else [typed(a) for a in args[1:]]
    result = client.call(args[0], params)
    if wait and args[0] != "waitIdle":
        result = client.call("waitIdle", [])
    json.dump(result, sys.stdout, ensure_ascii=False, indent=1)
    print()


if __name__ == "__main__":
    main(sys.argv[1:])
