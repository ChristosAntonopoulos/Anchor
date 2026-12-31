#!/usr/bin/env python3
"""Empty deviceKey and anchorApiKey in a shipped appsettings.json.

Never prints secret values. Exit 1 if the file is missing or still has keys.
"""
from __future__ import annotations

import json
import sys

SECRET_KEYS = ("deviceKey", "anchorApiKey")


def nonempty(value: object) -> bool:
    return isinstance(value, str) and value.strip() != ""


def main() -> int:
    if len(sys.argv) != 2:
        print("ERROR: usage: strip-shipped-appsettings.py <appsettings.json>", file=sys.stderr)
        return 1

    path = sys.argv[1]
    try:
        with open(path, "r", encoding="utf-8") as handle:
            cfg = json.load(handle)
    except FileNotFoundError:
        print("ERROR: shipped appsettings missing:", path, file=sys.stderr)
        return 1
    except json.JSONDecodeError:
        print("ERROR: shipped appsettings is not valid JSON:", path, file=sys.stderr)
        return 1

    if not isinstance(cfg, dict):
        print("ERROR: shipped appsettings must be a JSON object:", path, file=sys.stderr)
        return 1

    for key in SECRET_KEYS:
        cfg[key] = ""

    with open(path, "w", encoding="utf-8") as handle:
        json.dump(cfg, handle, indent=2)
        handle.write("\n")

    with open(path, "r", encoding="utf-8") as handle:
        checked = json.load(handle)

    leaked = [key for key in SECRET_KEYS if nonempty(checked.get(key))]
    if leaked:
        print("ERROR: shipped appsettings still contains secret field(s):", ", ".join(leaked), file=sys.stderr)
        return 1

    print("Shipped appsettings secrets emptied (values not shown).")
    return 0


if __name__ == "__main__":
    sys.exit(main())
