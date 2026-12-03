# -*- coding: utf-8 -*-
"""
Dependency check for the backend worker - stdlib only, so it still runs when
the very packages it looks for are missing.

The C# UI runs this before starting lab_backend.py and offers to install
whatever it reports. It prints one JSON object on stdout:

    {"python": "3.14.7", "executable": "C:\\...\\python.exe",
     "missing": [{"module": "cv2", "package": "opencv-python-headless",
                  "error": "ModuleNotFoundError: No module named 'cv2'"}]}

Exit code is 0 when everything imports, 1 otherwise.
"""
import importlib
import json
import platform
import sys

# import name -> pip package that provides it. Keep in step with requirements.txt.
REQUIRED = {
    'numpy': 'numpy',
    'cv2': 'opencv-python-headless',
}


def check():
    missing = []
    for module, package in REQUIRED.items():
        try:
            importlib.import_module(module)
        except Exception as exc:              # not installed, or a broken binary wheel
            missing.append({
                'module': module,
                'package': package,
                'error': '{}: {}'.format(type(exc).__name__, exc),
            })
    return {
        'python': platform.python_version(),
        'executable': sys.executable,
        'missing': missing,
    }


if __name__ == '__main__':
    # Anything a package prints while importing goes to stderr, so stdout
    # carries nothing but the report.
    out, sys.stdout = sys.stdout, sys.stderr
    report = check()
    sys.stdout = out
    print(json.dumps(report))
    sys.exit(1 if report['missing'] else 0)
