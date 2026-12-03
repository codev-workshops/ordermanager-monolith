#!/usr/bin/env python3
"""Fail if any feature flag has been in the codebase longer than the allowed age.

Flags are read from the Microsoft.FeatureManagement configuration in every tracked
appsettings*.json under src/:
  "FeatureManagement": { "<Flag>": ... }                       (classic schema)
  "feature_management": { "feature_flags": [{ "id": "<Flag>" }] } (v4 schema)

A flag's age is measured from the most recent commit that introduced its name into
that file (git history is the source of truth; flags not yet committed are age 0).
Requires full git history (actions/checkout with fetch-depth: 0).
"""

import argparse
import json
import subprocess
import sys
from datetime import datetime, timezone


def git(*args, check=True):
    result = subprocess.run(["git", *args], capture_output=True, text=True)
    if check and result.returncode != 0:
        sys.exit(f"git {' '.join(args)} failed: {result.stderr.strip()}")
    return result


def settings_files():
    out = git("ls-files", "--", "src/**/appsettings*.json", "src/appsettings*.json").stdout
    return sorted(set(out.split()))


def flags_in(path):
    with open(path, encoding="utf-8-sig") as f:
        data = json.load(f)
    flags = []
    classic = data.get("FeatureManagement")
    if isinstance(classic, dict):
        flags += [k for k in classic if not k.startswith("$")]
    v4 = data.get("feature_management")
    if isinstance(v4, dict):
        flags += [f["id"] for f in v4.get("feature_flags", []) if isinstance(f, dict) and "id" in f]
    return sorted(set(flags))


def introduced_at(flag, path):
    """Commit time of the latest commit whose parent did not contain the flag."""
    needle = json.dumps(flag)
    log = git("log", "--format=%H %cI", "-S", needle, "--", path).stdout.splitlines()
    for line in log:
        sha, when = line.split(" ", 1)
        parent = git("show", f"{sha}^:{path}", check=False)
        if parent.returncode != 0 or needle not in parent.stdout:
            return sha, datetime.fromisoformat(when)
    return None, None


def line_of(flag, path):
    needle = json.dumps(flag)
    with open(path, encoding="utf-8-sig") as f:
        for number, text in enumerate(f, 1):
            if needle in text:
                return number
    return 1


def main():
    parser = argparse.ArgumentParser(description=__doc__.splitlines()[0])
    parser.add_argument("--max-age-days", type=int, default=30)
    args = parser.parse_args()

    if git("rev-parse", "--is-shallow-repository").stdout.strip() == "true":
        sys.exit("Shallow clone: flag ages need full history (fetch-depth: 0).")

    now = datetime.now(timezone.utc)
    stale = 0
    total = 0
    for path in settings_files():
        for flag in flags_in(path):
            total += 1
            sha, since = introduced_at(flag, path)
            age = (now - since).days if since else 0
            origin = f"since {since.date()} ({sha[:7]})" if since else "not committed yet"
            status = "STALE" if age > args.max_age_days else "ok"
            print(f"{status:5} {flag:30} {age:4} days  {origin}  {path}")
            if age > args.max_age_days:
                stale += 1
                print(
                    f"::error file={path},line={line_of(flag, path)}::Feature flag '{flag}' "
                    f"has been in the codebase for {age} days (limit {args.max_age_days}). "
                    "Remove the flag and its dead code path."
                )

    print(f"{total} feature flag(s) checked, {stale} older than {args.max_age_days} days.")
    return 1 if stale else 0


if __name__ == "__main__":
    sys.exit(main())
